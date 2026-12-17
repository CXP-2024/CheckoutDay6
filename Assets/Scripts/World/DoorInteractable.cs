using System.Collections.Generic;
using UnityEngine;

namespace CheckoutDay6
{
    public enum DoorLock
    {
        None,
        NeedsServiceKey,
        /// <summary>Never opens in this slice; interacting only plays a line.</summary>
        Sealed
    }

    /// <summary>
    /// Hinged door. The root sits at the middle of the doorway with +Z along the wall normal,
    /// and the leaf always swings away from whoever opens it.
    /// </summary>
    public class DoorInteractable : MonoBehaviour, IInteractable
    {
        public static readonly List<DoorInteractable> All = new List<DoorInteractable>();

        public string DoorName = "房门";
        public Transform HingePivot;
        public float Width = 0.9f;
        public float OpenAngle = 96f;
        /// <summary>The two lever handles (one per face). Pressed down before the leaf moves.</summary>
        public Transform[] Levers;
        public DoorLock Lock = DoorLock.None;
        public bool IsOpen;

        [Header("Sealed doors")]
        public string SealedSpeaker = "";
        [TextArea(2, 4)] public string SealedMessage = "";
        public NoiseReactiveDoor Thumper;
        /// <summary>Stage dressing holds the leaf where it put it (the title screen's door ajar).</summary>
        [System.NonSerialized] public bool Frozen;
        /// <summary>Held on the chain: open this many degrees into the room, though it counts as shut.</summary>
        [System.NonSerialized] public float AjarAngle;
        /// <summary>Holds however long it is beaten on.</summary>
        public bool Sturdy;
        /// <summary>The other leaf of a pair: it does whatever this one does, the other way round.</summary>
        public Transform MirrorPivot;
        /// <summary>1 or -1 for a door that can only go one way, 0 for one that swings away from whoever pushes it.</summary>
        public int SwingOnly;
        /// <summary>Locked to the player, but the nurse has the key.</summary>
        public bool EnemyHasKey;

        [Header("Noise (metres)")]
        public float OpenNoise = 7f;
        public float QuietOpenNoise = 2.4f;

        private Quaternion _closedRot, _mirrorRot;
        private Quaternion[] _leverRest;
        private float _swingSign = 1f;
        private float _angle, _angleVel;
        private float _delay;
        private float _stiffness = 34f;
        private float _lever, _leverHold;
        private float _rattle;

        public Vector3 DoorwayCenter => transform.position;
        public Vector3 JambA => transform.position - transform.right * (Width * 0.5f);
        public Vector3 JambB => transform.position + transform.right * (Width * 0.5f);
        public Quaternion ClosedLocalRotation => _closedRot;

        private void Awake()
        {
            if (HingePivot == null) HingePivot = transform;
            _closedRot = HingePivot.localRotation;
            if (MirrorPivot != null) _mirrorRot = MirrorPivot.localRotation;
            if (Levers == null) Levers = new Transform[0];
            _leverRest = new Quaternion[Levers.Length];
            for (int i = 0; i < Levers.Length; i++) _leverRest[i] = Levers[i] != null ? Levers[i].localRotation : Quaternion.identity;
            if (IsOpen) _angle = OpenAngle * _swingSign;
        }

        private void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
        }

        private void Update()
        {
            if (Frozen) return;
            float dt = Time.deltaTime;

            // The handle goes down first and comes back up once the leaf is on its way.
            _leverHold -= dt;
            _lever = Mathf.MoveTowards(_lever, _leverHold > 0f ? 1f : 0f, dt * (_leverHold > 0f ? 14f : 5f));
            _rattle = Mathf.Max(0f, _rattle - dt);
            float shake = _rattle > 0f ? Mathf.Sin(_rattle * 42f) * Mathf.Clamp01(_rattle * 3f) : 0f;
            for (int i = 0; i < Levers.Length; i++)
                if (Levers[i] != null)
                    Levers[i].localRotation = _leverRest[i] * Quaternion.Euler(0f, 0f, _lever * 30f + shake * 9f);

            if (_delay > 0f) { _delay -= dt; return; }

            // A weighted leaf on a spring: it gathers speed, swings a touch past and settles,
            // and when it closes it meets the frame and stops dead.
            float target = IsOpen ? OpenAngle * _swingSign : AjarAngle * _swingSign;
            // The last few degrees of a closing door are pulled home by the latch.
            float stiffness = !IsOpen && Mathf.Abs(_angle) < 9f ? Mathf.Max(_stiffness, 70f) : _stiffness;
            float damping = 2f * Mathf.Sqrt(stiffness) * (IsOpen ? 0.82f : 1.0f);
            _angleVel += ((target - _angle) * stiffness - _angleVel * damping) * dt;
            _angle += _angleVel * dt;
            if (!IsOpen && AjarAngle <= 0f && Mathf.Abs(_angle) < 1.6f && Mathf.Abs(_angleVel) < 40f) { _angle = 0f; _angleVel = 0f; }
            if (!IsOpen && _angle * _swingSign < 0f) { _angle = 0f; _angleVel = 0f; }
            Pose(_angle + shake * 0.5f);
        }

        private void Pose(float angle)
        {
            HingePivot.localRotation = _closedRot * Quaternion.Euler(0f, angle, 0f);
            if (MirrorPivot != null) MirrorPivot.localRotation = _mirrorRot * Quaternion.Euler(0f, -angle, 0f);
        }

        /// <summary>The handle on the face nearest to a point, for a hand to land on.</summary>
        public Transform LeverFacing(Vector3 worldPos)
        {
            if (Levers == null || Levers.Length == 0) return HingePivot;
            bool front = Vector3.Dot(worldPos - transform.position, transform.forward) >= 0f;
            return Levers[Mathf.Min(front ? 0 : 1, Levers.Length - 1)];
        }

        private void PressLever(float seconds) => _leverHold = seconds;

        public string GetPromptText(FirstPersonController player)
        {
            string told = GameManager.Instance?.Chapter?.DoorPrompt(this);
            if (told != null) return told;
            if (Lock == DoorLock.Sealed) return $"[E] {DoorName}";
            if (Lock == DoorLock.NeedsServiceKey)
            {
                var gm = GameManager.Instance;
                return gm != null && gm.HasServiceKey ? $"[E] 用钥匙开{DoorName}" : $"[E] {DoorName}（锁着）";
            }
            if (IsOpen) return $"[E] 关上{DoorName}";
            return player.IsCrouching ? $"[E] 轻轻推开{DoorName}" : $"[E] 打开{DoorName}";
        }

        public string GetSecondaryPromptText(FirstPersonController player) => "";

        public void Interact(FirstPersonController player)
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.Chapter.DoorUsed(this)) return;

            if (Lock == DoorLock.Sealed)
            {
                GameAudio.Instance?.PlayRattle(transform.position);
                Rattle(player);
                SoundEmitter.Emit(transform.position, 4.5f, SoundCategory.PlayerDoorOrProp, player.gameObject);
                if (!string.IsNullOrEmpty(SealedMessage)) gm?.SayNow(SealedSpeaker, SealedMessage, 4f);
                if (Thumper != null) Thumper.TriggerSoon(1.1f);
                return;
            }

            if (Lock == DoorLock.NeedsServiceKey)
            {
                if (gm == null || !gm.HasServiceKey)
                {
                    GameAudio.Instance?.PlayRattle(transform.position);
                    Rattle(player);
                    SoundEmitter.Emit(transform.position, 4.5f, SoundCategory.PlayerDoorOrProp, player.gameObject);
                    gm?.SayNow("", "锁着。得找到钥匙。", 2.2f);
                    return;
                }
                Lock = DoorLock.None;
                gm.UseServiceKeyOn(this);
            }

            Toggle(player.gameObject, player.IsCrouching);
            if (player.Actions != null) player.Actions.TouchDoor(this, 0.5f);
        }

        /// <summary>Locked: the handle goes down, the leaf shudders against the bolt, nothing gives.</summary>
        private void Rattle(FirstPersonController player)
        {
            _rattle = 0.55f;
            PressLever(0.45f);
            if (player != null && player.Actions != null) player.Actions.TouchDoor(this, 0.55f);
        }

        public void SecondaryInteract(FirstPersonController player) { }

        /// <summary>Open or close. <paramref name="quiet"/> is the crouched, careful version.</summary>
        public void Toggle(GameObject actor, bool quiet)
        {
            if (!IsOpen) SetSwingAwayFrom(actor.transform.position);
            IsOpen = !IsOpen;
            // Careful hands move a door slowly; a normal push lets it go.
            _stiffness = quiet ? 13f : 34f;
            if (IsOpen)
            {
                _delay = quiet ? 0.2f : 0.13f;
                PressLever(quiet ? 0.5f : 0.3f);
            }
            GameAudio.Instance?.PlayDoor(transform.position, quiet, !IsOpen);
            SoundEmitter.Emit(transform.position, quiet ? QuietOpenNoise : OpenNoise, SoundCategory.PlayerDoorOrProp, actor);
        }

        /// <summary>Dressing the scene: open or shut already, with nobody's hand on it.</summary>
        public void SetOpenNow(bool open, float sign = 1f)
        {
            IsOpen = open;
            _swingSign = SwingOnly != 0 ? SwingOnly : sign;
            _angle = open ? OpenAngle * _swingSign : 0f;
            _angleVel = 0f;
            Pose(_angle);
        }

        /// <summary>Something has thrown its weight against the leaf.</summary>
        public void Shudder()
        {
            _rattle = 0.35f;
            _angleVel += 60f * _swingSign;
        }

        /// <summary>The inspector carries keys, so only sealed doors stop him.</summary>
        public bool OpenByEnemy(GameObject enemy)
        {
            if (IsOpen) return true;
            if (Lock == DoorLock.Sealed && !(EnemyHasKey && enemy.GetComponent<InspectorAI>() != null)) return false;
            if (Lock == DoorLock.Sealed) { Lock = DoorLock.None; GameAudio.Instance?.PlayUnlock(transform.position); }
            SetSwingAwayFrom(enemy.transform.position);
            IsOpen = true;
            _stiffness = 30f;
            _delay = 0.1f;
            PressLever(0.3f);
            GameAudio.Instance?.PlayDoor(transform.position, false, false);
            return true;
        }

        private void SetSwingAwayFrom(Vector3 actorPos)
        {
            if (SwingOnly != 0) { _swingSign = SwingOnly; return; }
            // Hinge is on the -X jamb with the leaf along +X: a positive yaw swings it toward -Z.
            float side = Vector3.Dot(actorPos - transform.position, transform.forward);
            _swingSign = side >= 0f ? 1f : -1f;
        }
    }
}
