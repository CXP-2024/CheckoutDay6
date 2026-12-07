using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// First-person stealth controller: walk / sprint / crouch, head-bob, flashlight,
    /// hiding, footstep noise events, health and medkits.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("References")]
        public Camera PlayerCamera;
        public Light Flashlight;

        [Header("Movement")]
        public float WalkSpeed = 3.0f;
        public float SprintSpeed = 5.4f;
        public float CrouchSpeed = 1.6f;
        public float Gravity = -18f;

        [Header("Crouch Dimensions")]
        public float StandHeight = 1.8f;
        public float CrouchHeight = 1.0f;
        public float StandCamY = 1.62f;
        public float CrouchCamY = 0.86f;

        [Header("Look")]
        public float MouseSensitivity = 1.6f;
        public float MaxPitch = 82f;

        [Header("Footstep Noise (metres the sound carries in open air)")]
        public float WalkStepInterval = 0.54f;
        public float SprintStepInterval = 0.33f;
        public float CrouchStepInterval = 0.78f;
        public float WalkNoiseRadius = 6.0f;
        public float SprintNoiseRadius = 15.0f;
        public float CrouchNoiseRadius = 2.2f;

        [Header("Survival")]
        public float MaxHealth = 100f;
        public float Health = 100f;
        public int Medkits = 1;

        public bool IsCrouching { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsHiding { get; private set; }
        public bool IsFlashlightOn { get; private set; }
        public bool IsDead { get; private set; }
        public HidingSpot CurrentHidingSpot { get; private set; }
        public float LastDamageFlash { get; private set; }
        public Vector3 Velocity => _cc != null && _cc.enabled ? _cc.velocity : Vector3.zero;

        private CharacterController _cc;
        private float _flashlightFull;
        private float _pitch;
        private float _verticalVelocity;
        private float _stepTimer;
        private float _bobTimer;
        private float _hideBaseYaw;
        private float _hideYawOffset;
        private Vector3 _savedPreHidePos;
        private Quaternion _savedPreHideRot;

        // Short camera move used when climbing into or out of a hiding spot.
        private const float GlideTime = 0.32f;
        private float _glideT = 1f;
        private Vector3 _glideFromPos, _glideToPos;
        private Quaternion _glideFromRot, _glideToRot, _glideFromCamRot;
        private float _glideFromCamY, _glideToCamY;
        private bool _glideEnablesController;

        public bool IsGliding => _glideT < 1f;

        /// <summary>How easy the player is to see: 0 hidden, 1 standing in the open.</summary>
        public float CurrentVisibilityMultiplier
        {
            get
            {
                if (IsHiding) return 0f;
                float mult = IsCrouching ? 0.6f : 1.0f;
                if (IsFlashlightOn) mult *= 1.5f;
                return mult;
            }
        }

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (PlayerCamera == null) PlayerCamera = GetComponentInChildren<Camera>();
            if (Flashlight == null && PlayerCamera != null) Flashlight = PlayerCamera.GetComponentInChildren<Light>();
            if (Flashlight != null) _flashlightFull = Flashlight.intensity;
        }

        private void Start()
        {
            SetFlashlight(false);
        }

        private void Update()
        {
            if (LastDamageFlash > 0f)
                LastDamageFlash = Mathf.Max(0f, LastDamageFlash - Time.deltaTime * 1.6f);

            UpdateFlashlightLevel();
            if (UpdateGlide()) return;

            var gm = GameManager.Instance;
            if (gm != null && gm.InputBlocked) return;

            if (GameInput.GetFlashlightPressed() && !IsHiding)
            {
                SetFlashlight(!IsFlashlightOn);
                GameAudio.Instance?.PlayFlashlight(IsFlashlightOn);
            }

            if (GameInput.GetHealPressed()) UseMedkit();

            HandleLook();

            if (IsHiding)
            {
                if (GameInput.GetInteractPressed())
                {
                    GameInput.ConsumeInteract();
                    ExitHiding();
                }
                return;
            }

            HandleCrouch();
            HandleMovement();
        }

        private void HandleLook()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;
            Vector2 delta = GameInput.GetLookDelta() * MouseSensitivity;

            if (IsHiding)
            {
                _hideYawOffset = Mathf.Clamp(_hideYawOffset + delta.x, -38f, 38f);
                _pitch = Mathf.Clamp(_pitch - delta.y, -24f, 24f);
                transform.rotation = Quaternion.Euler(0f, _hideBaseYaw + _hideYawOffset, 0f);
                if (PlayerCamera != null)
                    PlayerCamera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
                return;
            }

            transform.Rotate(Vector3.up * delta.x);
            _pitch = Mathf.Clamp(_pitch - delta.y, -MaxPitch, MaxPitch);
            if (PlayerCamera != null)
                PlayerCamera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void HandleCrouch()
        {
            if (GameInput.GetCrouchPressed())
            {
                if (!IsCrouching) IsCrouching = true;
                else if (CanStandUp()) IsCrouching = false;
            }

            float targetHeight = IsCrouching ? CrouchHeight : StandHeight;
            _cc.height = Mathf.Lerp(_cc.height, targetHeight, Time.deltaTime * 12f);
            _cc.center = new Vector3(0f, _cc.height * 0.5f, 0f);
        }

        private bool CanStandUp()
        {
            Vector3 start = transform.position + Vector3.up * (CrouchHeight - 0.1f);
            float checkDist = (StandHeight - CrouchHeight) + 0.12f;
            return !Physics.SphereCast(start, _cc.radius * 0.85f, Vector3.up, out _, checkDist, 1, QueryTriggerInteraction.Ignore);
        }

        private void HandleMovement()
        {
            Vector2 input = GameInput.GetMoveAxis();
            bool wantsSprint = GameInput.GetSprintHeld() && !IsCrouching && input.y > 0.1f;
            IsSprinting = wantsSprint && input.sqrMagnitude > 0.05f;

            float speed = IsCrouching ? CrouchSpeed : (IsSprinting ? SprintSpeed : WalkSpeed);
            Vector3 move = (transform.right * input.x + transform.forward * input.y) * speed;

            if (_cc.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
            _verticalVelocity += Gravity * Time.deltaTime;
            move.y = _verticalVelocity;

            _cc.Move(move * Time.deltaTime);

            float horizSpeed = new Vector3(_cc.velocity.x, 0f, _cc.velocity.z).magnitude;
            UpdateCameraBob(horizSpeed);
            UpdateFootsteps(horizSpeed);
        }

        private void UpdateCameraBob(float horizSpeed)
        {
            if (PlayerCamera == null) return;
            float baseCamY = IsCrouching ? CrouchCamY : StandCamY;
            float bobOffset = 0f;
            if (horizSpeed > 0.25f && _cc.isGrounded)
            {
                float freq = IsSprinting ? 13.5f : (IsCrouching ? 6.5f : 9.2f);
                float amp = IsSprinting ? 0.05f : (IsCrouching ? 0.018f : 0.028f);
                _bobTimer += Time.deltaTime * freq;
                bobOffset = Mathf.Sin(_bobTimer) * amp;
            }
            Vector3 p = PlayerCamera.transform.localPosition;
            p.y = Mathf.Lerp(p.y, baseCamY + bobOffset, Time.deltaTime * 12f);
            PlayerCamera.transform.localPosition = p;
        }

        private void UpdateFootsteps(float horizSpeed)
        {
            if (horizSpeed < 0.35f || !_cc.isGrounded)
            {
                _stepTimer = Mathf.Min(_stepTimer, 0.15f);
                return;
            }

            _stepTimer -= Time.deltaTime;
            if (_stepTimer <= 0f)
            {
                _stepTimer = IsSprinting ? SprintStepInterval : (IsCrouching ? CrouchStepInterval : WalkStepInterval);
                float radius = IsSprinting ? SprintNoiseRadius : (IsCrouching ? CrouchNoiseRadius : WalkNoiseRadius);
                SoundEmitter.Emit(transform.position, radius, SoundCategory.PlayerFootstep, gameObject);
                GameAudio.Instance?.PlayFootstep(transform.position, IsSprinting, IsCrouching);
            }
        }

        /// <summary>
        /// A torch bright enough to light the end of a corridor burns out anything held a metre
        /// from it. Dim it by distance to whatever is in the middle of the beam, the way eyes
        /// adjust, so a shelf or a sheet of paper up close stays readable.
        /// </summary>
        private void UpdateFlashlightLevel()
        {
            if (Flashlight == null || !Flashlight.enabled || PlayerCamera == null || _flashlightFull <= 0f) return;
            const float fullAt = 4.5f;
            Transform cam = PlayerCamera.transform;
            float d = Physics.SphereCast(cam.position, 0.12f, cam.forward, out var hit, fullAt, 1, QueryTriggerInteraction.Ignore)
                ? hit.distance + 0.12f : fullAt;
            float level = Mathf.Clamp((d * d) / (fullAt * fullAt), 0.06f, 1f);
            Flashlight.intensity = Mathf.Lerp(Flashlight.intensity, _flashlightFull * level, Time.unscaledDeltaTime * 7f);
        }

        public void SetFlashlight(bool on)
        {
            IsFlashlightOn = on;
            if (Flashlight != null) Flashlight.enabled = on;
        }

        public void EnterHiding(HidingSpot spot)
        {
            if (IsHiding || spot == null) return;

            bool seen = InspectorAI.AnyoneSeesPlayer;
            spot.RegisterEntry(seen);
            var gm = GameManager.Instance;
            if (gm != null) gm.TimesHid++;

            _savedPreHidePos = transform.position;
            _savedPreHideRot = transform.rotation;
            CurrentHidingSpot = spot;
            IsHiding = true;
            IsSprinting = false;
            IsCrouching = false;

            _cc.enabled = false;
            _hideBaseYaw = spot.HidePoint.eulerAngles.y;
            _hideYawOffset = 0f;
            _pitch = 0f;
            StartGlide(spot.HidePoint.position, Quaternion.Euler(0f, _hideBaseYaw, 0f), spot.EyeHeight, false);

            SetFlashlight(false);
            GameAudio.Instance?.PlayHide(spot.transform.position);
            SoundEmitter.Emit(spot.transform.position, spot.EntryNoiseRadius, SoundCategory.PlayerHiding, gameObject);
            InspectorAI.NotifyPlayerHid(spot, seen);

            if (seen) gm?.Say("", "他看见你躲进去了。", 2.4f);
        }

        public void ExitHiding(bool silent = false)
        {
            if (!IsHiding) return;
            var spot = CurrentHidingSpot;
            IsHiding = false;
            CurrentHidingSpot = null;

            Vector3 exitPos = spot != null && spot.ExitPoint != null ? spot.ExitPoint.position : _savedPreHidePos;
            Quaternion exitRot = spot != null && spot.ExitPoint != null ? spot.ExitPoint.rotation : _savedPreHideRot;
            _pitch = 0f;
            _cc.height = StandHeight;
            _cc.center = new Vector3(0f, StandHeight * 0.5f, 0f);
            Quaternion outRot = Quaternion.Euler(0f, exitRot.eulerAngles.y, 0f);
            if (silent)
            {
                // Dragged out or teleported: no time for a camera move.
                _glideT = 1f;
                transform.SetPositionAndRotation(exitPos, outRot);
                _cc.enabled = true;
                if (PlayerCamera != null)
                {
                    PlayerCamera.transform.localPosition = new Vector3(0f, StandCamY, 0f);
                    PlayerCamera.transform.localRotation = Quaternion.identity;
                }
            }
            else
            {
                StartGlide(exitPos, outRot, StandCamY, true);
            }

            if (spot != null)
            {
                spot.ClearOccupant();
                if (!silent)
                {
                    GameAudio.Instance?.PlayHide(spot.transform.position);
                    SoundEmitter.Emit(spot.transform.position, spot.EntryNoiseRadius * 0.85f, SoundCategory.PlayerHiding, gameObject);
                }
            }
        }

        private void StartGlide(Vector3 toPos, Quaternion toRot, float toCamY, bool enableControllerAtEnd)
        {
            _glideT = 0f;
            _glideFromPos = transform.position;
            _glideFromRot = transform.rotation;
            _glideToPos = toPos;
            _glideToRot = toRot;
            _glideToCamY = toCamY;
            _glideEnablesController = enableControllerAtEnd;
            if (PlayerCamera != null)
            {
                _glideFromCamY = PlayerCamera.transform.localPosition.y;
                _glideFromCamRot = PlayerCamera.transform.localRotation;
            }
        }

        /// <summary>Returns true while the camera move is in progress (input is ignored meanwhile).</summary>
        private bool UpdateGlide()
        {
            if (_glideT >= 1f) return false;
            _glideT = Mathf.Min(1f, _glideT + Time.deltaTime / GlideTime);
            float k = Mathf.SmoothStep(0f, 1f, _glideT);
            transform.SetPositionAndRotation(Vector3.Lerp(_glideFromPos, _glideToPos, k), Quaternion.Slerp(_glideFromRot, _glideToRot, k));
            if (PlayerCamera != null)
            {
                PlayerCamera.transform.localPosition = new Vector3(0f, Mathf.Lerp(_glideFromCamY, _glideToCamY, k), 0f);
                PlayerCamera.transform.localRotation = Quaternion.Slerp(_glideFromCamRot, Quaternion.identity, k);
            }
            if (_glideT >= 1f && _glideEnablesController) _cc.enabled = true;
            return true;
        }

        public void TakeDamage(float amount, string cause)
        {
            if (IsDead) return;
            if (IsHiding) ExitHiding(true);

            Health = Mathf.Max(0f, Health - amount);
            LastDamageFlash = 1f;
            GameAudio.Instance?.PlayHurt();

            if (Health <= 0f)
            {
                IsDead = true;
                SetFlashlight(false);
                GameManager.Instance?.OnPlayerDied(cause);
            }
        }

        public void UseMedkit()
        {
            if (IsDead || Medkits <= 0 || Health >= MaxHealth - 1f) return;
            Medkits--;
            Health = Mathf.Min(MaxHealth, Health + 60f);
            GameAudio.Instance?.PlayHeal();
            GameManager.Instance?.Say("", "你用掉了一个医疗包。", 2.2f);
        }

        public void TeleportTo(Vector3 pos, Quaternion rot)
        {
            if (IsHiding) ExitHiding(true);
            _glideT = 1f;
            _cc.enabled = false;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, rot.eulerAngles.y, 0f);
            _pitch = 0f;
            if (PlayerCamera != null) PlayerCamera.transform.localRotation = Quaternion.identity;
            _verticalVelocity = 0f;
            _cc.enabled = true;
        }

        /// <summary>Test hook: aim the view without mouse input.</summary>
        public void SetLook(float yaw, float pitch)
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _pitch = Mathf.Clamp(pitch, -MaxPitch, MaxPitch);
            if (PlayerCamera != null) PlayerCamera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        /// <summary>Test hook: force the crouch state.</summary>
        public void SetCrouching(bool crouch) => IsCrouching = crouch;
    }
}
