using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// First-person stealth controller: walk / sprint / crouch with inertia, a layered camera
    /// (stride bob, strafe lean, landing dip, recoil spring), flashlight, health and medkits.
    /// Anything that moves the player along a fixed path (climbing into a wardrobe, picking a
    /// paper off a desk, falling over dead) lives in <see cref="PlayerActions"/> and drives
    /// this class through the "scripted" methods at the bottom.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("References")]
        public Camera PlayerCamera;
        public Light Flashlight;
        /// <summary>A little light that leaks back onto the hand holding the torch.</summary>
        public Light FlashlightSpill;
        public ViewArms Arms;

        [Header("Movement")]
        public float WalkSpeed = 3.0f;
        public float SprintSpeed = 5.4f;
        public float CrouchSpeed = 1.6f;
        public float Acceleration = 26f;
        public float Deceleration = 20f;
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
        /// <summary>True from the moment the player starts climbing in until they start climbing out.</summary>
        public bool IsHiding { get; private set; }
        /// <summary>True only while the player is shut inside: this is what makes them invisible.</summary>
        public bool IsConcealed { get; private set; }
        public bool IsFlashlightOn { get; private set; }
        public bool IsDead { get; private set; }
        public HidingSpot CurrentHidingSpot { get; private set; }
        public float LastDamageFlash { get; private set; }
        /// <summary>Screen-space side the last hit came from: -1 left, +1 right, 0 ahead or behind.</summary>
        public float LastDamageSide { get; private set; }
        public Vector3 Velocity => _cc != null && _cc.enabled ? _cc.velocity : Vector3.zero;
        public PlayerActions Actions { get; private set; }
        public CharacterController Controller => _cc;

        /// <summary>A scripted move is in progress: input is ignored and the path owns the camera.</summary>
        public bool Scripted { get; private set; }
        /// <summary>Input is ignored but the player stays on the controller (reaching for something).</summary>
        [HideInInspector] public bool Frozen;
        /// <summary>Kept for callers that only ask "is the player mid-move".</summary>
        public bool IsGliding => Actions != null && Actions.Busy;

        /// <summary>Stride phase in steps (one unit per footfall) and how much of the bob is applied.</summary>
        public float StridePhase { get; private set; }
        public float BobWeight { get; private set; }

        // Extra camera offset and tilt added by scripted moves (lean toward a desk, fall over).
        [HideInInspector] public Vector3 ScriptCamOffset;
        [HideInInspector] public Vector3 ScriptCamEuler;

        private CharacterController _cc;
        private float _flashlightFull;
        private float _pitch;
        private float _verticalVelocity;
        private Vector3 _planarVel;
        private float _camY, _camYVel;
        private float _tilt;
        private float _fovBase;
        private Vector3 _kick, _kickVel;
        private float _landDip, _landVel;
        private bool _wasGrounded = true;
        private float _fallSpeed;
        private float _slowUntil;
        private float _hideBaseYaw;
        private float _hideYawOffset;
        private float _breath;
        private Vector3 _assistPoint;
        private float _assistStop, _assistUntil;

        /// <summary>How easy the player is to see: 0 hidden, 1 standing in the open.</summary>
        public float CurrentVisibilityMultiplier
        {
            get
            {
                if (IsConcealed) return 0f;
                float mult = IsCrouching ? 0.6f : 1.0f;
                if (IsFlashlightOn) mult *= 1.5f;
                return mult;
            }
        }

        public float Pitch
        {
            get => _pitch;
            set => _pitch = Mathf.Clamp(value, -89f, 89f);
        }

        public float CamHeight
        {
            get => _camY;
            set { _camY = value; _camYVel = 0f; }
        }

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            Actions = GetComponent<PlayerActions>();
            if (PlayerCamera == null) PlayerCamera = GetComponentInChildren<Camera>();
            if (Arms == null) Arms = GetComponentInChildren<ViewArms>();
            if (Flashlight == null && PlayerCamera != null) Flashlight = PlayerCamera.GetComponentInChildren<Light>();
            if (Flashlight != null) _flashlightFull = Flashlight.intensity;
            if (PlayerCamera != null) _fovBase = PlayerCamera.fieldOfView;
            _camY = StandCamY;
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

            var gm = GameManager.Instance;
            bool blocked = Scripted || Frozen || IsDead || (gm != null && gm.InputBlocked);
            if (blocked)
            {
                // Nobody is steering: let the walk settle instead of freezing mid-stride.
                _planarVel = Vector3.MoveTowards(_planarVel, Vector3.zero, Deceleration * Time.deltaTime);
                IsSprinting = false;
                ApplyCamera(0f, 0f);
                return;
            }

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
                ApplyCamera(0f, 0f);
                return;
            }

            HandleCrouch();
            HandleMovement();
        }

        private void HandleLook()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;
            Vector2 delta = GameInput.GetLookDelta() * (MouseSensitivity * GameSettings.LookScale);

            if (IsHiding)
            {
                _hideYawOffset = Mathf.Clamp(_hideYawOffset + delta.x, -38f, 38f);
                _pitch = Mathf.Clamp(_pitch - delta.y, -24f, 24f);
                transform.rotation = Quaternion.Euler(0f, _hideBaseYaw + _hideYawOffset, 0f);
                return;
            }

            transform.Rotate(Vector3.up * delta.x);
            _pitch = Mathf.Clamp(_pitch - delta.y, -MaxPitch, MaxPitch);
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
            float dt = Time.deltaTime;
            Vector2 input = GameInput.GetMoveAxis();
            bool wantsSprint = GameInput.GetSprintHeld() && !IsCrouching && input.y > 0.1f;
            IsSprinting = wantsSprint && input.sqrMagnitude > 0.05f;

            float speed = IsCrouching ? CrouchSpeed : (IsSprinting ? SprintSpeed : WalkSpeed);
            // A bullet takes the legs out from under you for a moment.
            if (Time.time < _slowUntil) speed *= 0.55f;
            Vector3 want = (transform.right * input.x + transform.forward * input.y) * speed;

            // A helping half-step toward something being reached for, unless the player is
            // already walking somewhere of their own accord.
            if (Time.time < _assistUntil && input.sqrMagnitude < 0.02f)
            {
                Vector3 to = _assistPoint - transform.position;
                to.y = 0f;
                if (to.magnitude > _assistStop) want = to.normalized * Mathf.Min(2.2f, (to.magnitude - _assistStop) * 7f);
            }

            float rate = want.sqrMagnitude > _planarVel.sqrMagnitude ? Acceleration : Deceleration;
            _planarVel = Vector3.MoveTowards(_planarVel, want, rate * dt);

            if (_cc.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
            _verticalVelocity += Gravity * dt;
            Vector3 move = _planarVel;
            move.y = _verticalVelocity;
            _cc.Move(move * dt);

            // Landing: the knees take it.
            if (!_cc.isGrounded) _fallSpeed = Mathf.Min(_fallSpeed, _cc.velocity.y);
            if (_cc.isGrounded && !_wasGrounded && _fallSpeed < -2.5f) _landVel -= Mathf.Clamp(-_fallSpeed * 0.12f, 0.2f, 1.2f);
            if (_cc.isGrounded) _fallSpeed = 0f;
            _wasGrounded = _cc.isGrounded;

            float horizSpeed = new Vector3(_cc.velocity.x, 0f, _cc.velocity.z).magnitude;
            float strafe = Vector3.Dot(_cc.velocity, transform.right);
            UpdateStride(horizSpeed);
            ApplyCamera(horizSpeed, strafe);
        }

        /// <summary>
        /// One stride unit per footfall. The footstep sound and noise fire when the phase
        /// crosses a whole number, which is also where the camera bob bottoms out, so what
        /// you hear and what you see are the same step.
        /// </summary>
        private void UpdateStride(float horizSpeed)
        {
            bool moving = horizSpeed > 0.35f && _cc.isGrounded;
            if (!moving)
            {
                // Finish the half-step in progress rather than stopping with a foot in the air.
                // Rest just short of the next footfall so the first step comes promptly.
                float rest = Mathf.Floor(StridePhase) + 0.72f;
                StridePhase = Mathf.MoveTowards(StridePhase, rest, Time.deltaTime * 2.2f);
                return;
            }

            float interval = IsSprinting ? SprintStepInterval : (IsCrouching ? CrouchStepInterval : WalkStepInterval);
            float nominal = IsSprinting ? SprintSpeed : (IsCrouching ? CrouchSpeed : WalkSpeed);
            float before = StridePhase;
            StridePhase += Time.deltaTime / interval * Mathf.Clamp(horizSpeed / nominal, 0.4f, 1.2f);
            if (Mathf.Floor(StridePhase) > Mathf.Floor(before))
            {
                float radius = IsSprinting ? SprintNoiseRadius : (IsCrouching ? CrouchNoiseRadius : WalkNoiseRadius);
                SoundEmitter.Emit(transform.position, radius, SoundCategory.PlayerFootstep, gameObject);
                GameAudio.Instance?.PlayFootstep(transform.position, IsSprinting, IsCrouching);
            }
            if (StridePhase > 1000f) StridePhase -= 1000f;
        }

        /// <summary>Composes the camera pose from its layers. Runs every frame, steering or not.</summary>
        private void ApplyCamera(float horizSpeed, float strafe)
        {
            if (PlayerCamera == null) return;
            float dt = Time.deltaTime;

            if (!Scripted && !IsHiding)
            {
                float targetY = IsCrouching ? CrouchCamY : StandCamY;
                _camY = Mathf.SmoothDamp(_camY, targetY, ref _camYVel, 0.11f);
            }

            bool striding = horizSpeed > 0.35f && !Scripted;
            BobWeight = Mathf.MoveTowards(BobWeight, striding ? 1f : 0f, dt * (striding ? 5f : 3.5f));
            float amp = IsSprinting ? 0.045f : (IsCrouching ? 0.016f : 0.026f);
            float phase = StridePhase * Mathf.PI * 2f;
            // Lowest at each footfall (whole numbers), one sideways sway per pair of steps.
            float bobY = -Mathf.Cos(phase) * amp * BobWeight;
            float bobX = Mathf.Sin(phase * 0.5f) * amp * 0.55f * BobWeight;
            float bobRoll = Mathf.Sin(phase * 0.5f) * (IsSprinting ? 0.9f : 0.45f) * BobWeight;

            float wantTilt = Scripted ? 0f : Mathf.Clamp(-strafe * 0.55f, -2.2f, 2.2f);
            _tilt = Mathf.Lerp(_tilt, wantTilt, dt * 7f);

            // Recoil spring: anything that hits the player kicks this and it rings down.
            _kickVel += (-_kick * 120f - _kickVel * 13f) * dt;
            _kick += _kickVel * dt;
            _landVel += (-_landDip * 140f - _landVel * 16f) * dt;
            _landDip += _landVel * dt;

            _breath += dt;
            float breathY = Mathf.Sin(_breath * 1.35f) * 0.0035f * (1f - BobWeight);

            PlayerCamera.transform.localPosition = new Vector3(bobX, _camY + bobY + _landDip + breathY, 0f) + ScriptCamOffset;
            PlayerCamera.transform.localRotation = Quaternion.Euler(
                _pitch + _kick.x + ScriptCamEuler.x,
                _kick.y + ScriptCamEuler.y,
                _tilt + bobRoll + _kick.z + ScriptCamEuler.z);

            float wantFov = _fovBase + (IsSprinting && horizSpeed > WalkSpeed ? 7f : 0f) - (IsConcealed ? 4f : 0f);
            float lean = Talk.Active ? Talk.Instance.Lean : 0f;
            PlayerCamera.fieldOfView = Mathf.Lerp(PlayerCamera.fieldOfView, wantFov - lean, dt * (lean > 0f ? 2.6f : 5f));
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
            // Measured from the torch itself: it is held well in front of the eyes, so what
            // it lights up close is much nearer to it than to the camera.
            Transform beam = Flashlight.transform;
            float d = Physics.SphereCast(beam.position - beam.forward * 0.1f, 0.1f, beam.forward, out var hit, fullAt, 1, QueryTriggerInteraction.Ignore)
                ? hit.distance : fullAt;
            // A paper held up to read counts as the nearest thing in the beam.
            if (Actions != null && Actions.HoldingPaper) d = Mathf.Min(d, 0.35f);
            // Someone coming at you down the beam has a face, not a white blaze.
            foreach (var sick in InfectedAI.All)
            {
                if (sick == null || !sick.isActiveAndEnabled && !sick.gameObject.activeInHierarchy) continue;
                Vector3 to = sick.HeadAt - beam.position;
                if (to.sqrMagnitude < fullAt * fullAt && Vector3.Angle(beam.forward, to) < 30f) d = Mathf.Min(d, Mathf.Max(0.6f, to.magnitude * 1.05f));
            }
            float level = Mathf.Clamp((d * d) / (fullAt * fullAt), 0.004f, 1f);
            Flashlight.intensity = Mathf.Lerp(Flashlight.intensity, _flashlightFull * level, Time.unscaledDeltaTime * 7f);
        }

        public void SetFlashlight(bool on)
        {
            IsFlashlightOn = on;
            if (Flashlight != null) Flashlight.enabled = on;
            if (FlashlightSpill != null) FlashlightSpill.enabled = on;
            if (Arms != null) Arms.TorchUp = on;
        }

        // ------------------------------------------------------------------ hiding

        public void EnterHiding(HidingSpot spot)
        {
            if (IsHiding || IsDead || spot == null) return;
            if (Actions != null && Actions.Busy) return;

            var gm = GameManager.Instance;
            if (gm != null) gm.TimesHid++;

            CurrentHidingSpot = spot;
            IsHiding = true;
            IsConcealed = false;
            IsSprinting = false;
            IsCrouching = false;
            spot.RegisterEntry(false);
            _hideBaseYaw = spot.HidePoint.eulerAngles.y;
            _hideYawOffset = 0f;
            SetFlashlight(false);

            if (Actions != null) Actions.PlayEnterHide(spot);
            else
            {
                BeginScripted();
                SetRoot(spot.HidePoint.position, _hideBaseYaw);
                _pitch = 0f;
                CamHeight = spot.EyeHeight;
                EndScripted(false);
                OnConcealed(Threats.AnyoneSeesPlayer);
            }
        }

        /// <summary>The lid or the doors have shut behind the player.</summary>
        public void OnConcealed(bool seen)
        {
            var spot = CurrentHidingSpot;
            if (!IsHiding || spot == null) return;
            IsConcealed = true;
            _hideYawOffset = 0f;
            if (seen)
            {
                spot.RegisterEntry(true);
                Threats.NotifyPlayerHid(spot, true);
                GameManager.Instance?.Say("", GameManager.Instance.IsNight && InfectedAI.AnyoneHunting ? "外面的东西看见你躲进去了。" : "她看见你躲进去了。", 2.4f);
            }
        }

        public void ExitHiding(bool silent = false)
        {
            if (!IsHiding) return;
            if (!silent && Actions != null && Actions.Busy) return;
            var spot = CurrentHidingSpot;
            IsHiding = false;
            IsConcealed = false;
            CurrentHidingSpot = null;
            if (spot != null) spot.ClearOccupant();

            _cc.height = StandHeight;
            _cc.center = new Vector3(0f, StandHeight * 0.5f, 0f);

            if (silent || Actions == null)
            {
                // Dragged out or teleported: no time for a careful climb.
                if (Actions != null) Actions.Abort();
                Vector3 exitPos = spot != null && spot.ExitPoint != null ? spot.ExitPoint.position : transform.position;
                float exitYaw = spot != null && spot.ExitPoint != null ? spot.ExitPoint.eulerAngles.y : transform.eulerAngles.y;
                Scripted = false;
                ScriptCamOffset = Vector3.zero;
                ScriptCamEuler = Vector3.zero;
                transform.SetPositionAndRotation(exitPos, Quaternion.Euler(0f, exitYaw, 0f));
                _pitch = 0f;
                CamHeight = StandCamY;
                _cc.enabled = true;
                if (spot != null) spot.SetOpen(1f, false);
                return;
            }

            Actions.PlayExitHide(spot);
        }

        // ------------------------------------------------------------------ survival

        public void TakeDamage(float amount, string cause) => TakeDamage(amount, cause, Vector3.zero);

        /// <param name="from">Where the hurt came from in the world, or zero if it has no direction.</param>
        public void TakeDamage(float amount, string cause, Vector3 from)
        {
            if (IsDead) return;
            if (IsHiding) ExitHiding(true);
            else if (Actions != null) Actions.Abort();

            Health = Mathf.Max(0f, Health - amount);
            LastDamageFlash = 1f;
            GameAudio.Instance?.PlayHurt();

            // Thrown back and sideways, away from the shot.
            float side = 0f;
            if (from != Vector3.zero)
            {
                Vector3 local = transform.InverseTransformDirection((from - transform.position).normalized);
                side = Mathf.Clamp(local.x * 1.5f, -1f, 1f);
            }
            LastDamageSide = side;
            float strength = Mathf.Clamp01(amount / 50f);
            float roll = side != 0f ? -side : (Random.value < 0.5f ? -1f : 1f);
            AddKick(new Vector3(-9f, -side * 6f, roll * 7f) * strength);
            _slowUntil = Time.time + 1.1f;
            _planarVel *= 0.3f;
            GameAudio.Instance?.Stun(strength);

            if (Health <= 0f)
            {
                IsDead = true;
                SetFlashlight(false);
                GameManager.Instance?.OnPlayerDied(cause);
                if (Actions != null) Actions.PlayDeath(from);
            }
        }

        /// <summary>Impulse on the camera's recoil spring, in degrees (pitch, yaw, roll).</summary>
        public void AddKick(Vector3 euler) => _kickVel += euler * 14f;

        public void UseMedkit()
        {
            if (IsDead || Medkits <= 0 || Health >= MaxHealth - 1f) return;
            Medkits--;
            Health = Mathf.Min(MaxHealth, Health + 60f);
            GameAudio.Instance?.PlayHeal();
            GameManager.Instance?.Say("", "你用掉了一个医疗包。", 2.2f);
        }

        // ------------------------------------------------------------------ scripted moves

        /// <summary>Take the player off the controller for a move along a fixed path.</summary>
        public void BeginScripted()
        {
            Scripted = true;
            _cc.enabled = false;
            _planarVel = Vector3.zero;
            _verticalVelocity = 0f;
            IsSprinting = false;
        }

        public void EndScripted(bool enableController)
        {
            Scripted = false;
            ScriptCamOffset = Vector3.zero;
            ScriptCamEuler = Vector3.zero;
            _cc.enabled = enableController;
        }

        public void SetRoot(Vector3 pos, float yaw)
        {
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        }

        /// <summary>Lets the player keep control but nudges them toward a point for a moment.</summary>
        public void AssistToward(Vector3 point, float stopDistance, float seconds)
        {
            // Only a half-step: never walk the player across a room.
            Vector3 flat = point - transform.position;
            flat.y = 0f;
            if (flat.magnitude > 1.9f) return;
            _assistPoint = point;
            _assistStop = stopDistance;
            _assistUntil = Time.time + seconds;
        }

        public void TeleportTo(Vector3 pos, Quaternion rot)
        {
            if (IsHiding) ExitHiding(true);
            if (Actions != null) Actions.Abort();
            Scripted = false;
            ScriptCamOffset = Vector3.zero;
            ScriptCamEuler = Vector3.zero;
            _cc.enabled = false;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, rot.eulerAngles.y, 0f);
            _pitch = 0f;
            _planarVel = Vector3.zero;
            _verticalVelocity = 0f;
            _kick = _kickVel = Vector3.zero;
            _assistUntil = 0f;
            _cc.enabled = true;
        }

        /// <summary>Moved without being told: the floor, the walls and everything in sight came along.</summary>
        public void Shift(Vector3 by)
        {
            bool on = _cc.enabled;
            _cc.enabled = false;
            transform.position += by;
            _cc.enabled = on;
        }

        /// <summary>Test hook: aim the view without mouse input.</summary>
        public void SetLook(float yaw, float pitch)
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _pitch = Mathf.Clamp(pitch, -MaxPitch, MaxPitch);
            if (PlayerCamera != null) PlayerCamera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        public bool OnGround => _cc != null && _cc.isGrounded;

        /// <summary>Test hook: force the crouch state.</summary>
        public void SetCrouching(bool crouch) => IsCrouching = crouch;
    }
}
