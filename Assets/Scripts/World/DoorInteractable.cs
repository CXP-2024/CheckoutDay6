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
        public float SwingSpeed = 5.5f;
        public DoorLock Lock = DoorLock.None;
        public bool IsOpen;

        [Header("Sealed doors")]
        public string SealedSpeaker = "";
        [TextArea(2, 4)] public string SealedMessage = "";
        public NoiseReactiveDoor Thumper;

        [Header("Noise (metres)")]
        public float OpenNoise = 7f;
        public float QuietOpenNoise = 2.4f;

        private Quaternion _closedRot;
        private float _swingSign = 1f;

        public Vector3 DoorwayCenter => transform.position;
        public Vector3 JambA => transform.position - transform.right * (Width * 0.5f);
        public Vector3 JambB => transform.position + transform.right * (Width * 0.5f);
        public Quaternion ClosedLocalRotation => _closedRot;

        private void Awake()
        {
            if (HingePivot == null) HingePivot = transform;
            _closedRot = HingePivot.localRotation;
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
            Quaternion target = IsOpen ? _closedRot * Quaternion.Euler(0f, OpenAngle * _swingSign, 0f) : _closedRot;
            HingePivot.localRotation = Quaternion.Slerp(HingePivot.localRotation, target, Time.deltaTime * SwingSpeed);
        }

        public string GetPromptText(FirstPersonController player)
        {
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

            if (Lock == DoorLock.Sealed)
            {
                ProceduralAudio.Instance?.PlayLocker(transform.position);
                SoundEmitter.Emit(transform.position, 4.5f, SoundCategory.PlayerDoorOrProp, player.gameObject);
                if (!string.IsNullOrEmpty(SealedMessage)) gm?.SayNow(SealedSpeaker, SealedMessage, 4f);
                if (Thumper != null) Thumper.TriggerSoon(1.1f);
                return;
            }

            if (Lock == DoorLock.NeedsServiceKey)
            {
                if (gm == null || !gm.HasServiceKey)
                {
                    ProceduralAudio.Instance?.PlayLocker(transform.position);
                    SoundEmitter.Emit(transform.position, 4.5f, SoundCategory.PlayerDoorOrProp, player.gameObject);
                    gm?.SayNow("", "锁着。得找到钥匙。", 2.2f);
                    return;
                }
                Lock = DoorLock.None;
                gm.UseServiceKeyOn(this);
            }

            Toggle(player.gameObject, player.IsCrouching);
        }

        public void SecondaryInteract(FirstPersonController player) { }

        /// <summary>Open or close. <paramref name="quiet"/> is the crouched, careful version.</summary>
        public void Toggle(GameObject actor, bool quiet)
        {
            if (!IsOpen) SetSwingAwayFrom(actor.transform.position);
            IsOpen = !IsOpen;
            ProceduralAudio.Instance?.PlayDoor(transform.position, quiet);
            SoundEmitter.Emit(transform.position, quiet ? QuietOpenNoise : OpenNoise, SoundCategory.PlayerDoorOrProp, actor);
        }

        /// <summary>The inspector carries keys, so only sealed doors stop him.</summary>
        public bool OpenByEnemy(GameObject enemy)
        {
            if (IsOpen) return true;
            if (Lock == DoorLock.Sealed) return false;
            SetSwingAwayFrom(enemy.transform.position);
            IsOpen = true;
            ProceduralAudio.Instance?.PlayDoor(transform.position, false);
            return true;
        }

        private void SetSwingAwayFrom(Vector3 actorPos)
        {
            // Hinge is on the -X jamb with the leaf along +X: a positive yaw swings it toward -Z.
            float side = Vector3.Dot(actorPos - transform.position, transform.forward);
            _swingSign = side >= 0f ? 1f : -1f;
        }
    }
}
