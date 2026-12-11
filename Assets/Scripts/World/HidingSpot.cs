using System.Collections.Generic;
using UnityEngine;

namespace CheckoutDay6
{
    public enum HidingType
    {
        Wardrobe,
        WoodenCrate
    }

    /// <summary>
    /// A place the player can hide in. Enemies that watched the player climb in go straight
    /// to it; enemies that only heard something check the nearest few spots in order.
    ///
    /// The doors or the lid are real moving parts ("leaves"): the player opens them to get
    /// in, pulls them shut from inside, and the inspector opens them to look.
    /// </summary>
    public class HidingSpot : MonoBehaviour, IInteractable
    {
        public static readonly List<HidingSpot> AllSpots = new List<HidingSpot>();

        public string DisplayName = "衣柜";
        public HidingType SpotType = HidingType.Wardrobe;
        public float EntryNoiseRadius = 4.5f;
        public float EyeHeight = 1.4f;
        public Transform HidePoint;
        public Transform ExitPoint;
        /// <summary>Where an enemy stands to open and look inside.</summary>
        public Transform CheckPoint;

        [Header("Moving parts")]
        public Transform[] Leaves;
        /// <summary>Local rotation of each leaf when fully open, as Euler angles from closed.</summary>
        public Vector3[] LeafOpenEuler;
        /// <summary>Handles on the outside, one per hand (left, right). The second may repeat the first.</summary>
        public Transform[] OuterGrips;
        /// <summary>Where the hands hold the leaves from inside.</summary>
        public Transform[] InnerGrips;

        public bool IsOccupied { get; private set; }
        public bool WasPlayerSeenEntering { get; private set; }
        public float OpenAmount { get; private set; }

        private Quaternion[] _closed;
        private float _target, _vel, _smooth = 0.14f;

        private void Awake()
        {
            if (Leaves == null) Leaves = new Transform[0];
            _closed = new Quaternion[Leaves.Length];
            for (int i = 0; i < Leaves.Length; i++) _closed[i] = Leaves[i] != null ? Leaves[i].localRotation : Quaternion.identity;
        }

        private void OnEnable()
        {
            if (!AllSpots.Contains(this)) AllSpots.Add(this);
        }

        private void OnDisable()
        {
            AllSpots.Remove(this);
        }

        private void Update()
        {
            if (Mathf.Approximately(OpenAmount, _target) && Mathf.Abs(_vel) < 0.001f) return;
            OpenAmount = Mathf.SmoothDamp(OpenAmount, _target, ref _vel, _smooth);
            if (Mathf.Abs(OpenAmount - _target) < 0.0015f) { OpenAmount = _target; _vel = 0f; }
            ApplyLeaves();
        }

        private void ApplyLeaves()
        {
            for (int i = 0; i < Leaves.Length; i++)
            {
                if (Leaves[i] == null) continue;
                Vector3 e = LeafOpenEuler != null && i < LeafOpenEuler.Length ? LeafOpenEuler[i] : Vector3.zero;
                Leaves[i].localRotation = _closed[i] * Quaternion.Euler(e * OpenAmount);
            }
        }

        /// <summary>Swing the doors or the lid. <paramref name="seconds"/> is roughly how long the move takes.</summary>
        public void SetOpen(float amount, bool animate = true, float seconds = 0.4f)
        {
            _target = Mathf.Clamp01(amount);
            _smooth = Mathf.Max(0.03f, seconds * 0.32f);
            if (animate) return;
            OpenAmount = _target;
            _vel = 0f;
            if (_closed != null) ApplyLeaves();
        }

        public void RegisterEntry(bool seenByEnemy)
        {
            IsOccupied = true;
            WasPlayerSeenEntering = seenByEnemy;
        }

        public void ClearOccupant()
        {
            IsOccupied = false;
            WasPlayerSeenEntering = false;
        }

        public Transform Grip(bool inside, bool left)
        {
            var set = inside ? InnerGrips : OuterGrips;
            if (set == null || set.Length == 0) return transform;
            return set[Mathf.Min(left ? 0 : 1, set.Length - 1)];
        }

        public string GetPromptText(FirstPersonController player) => $"[E] 躲进{DisplayName}";

        public string GetSecondaryPromptText(FirstPersonController player) => "";

        public void Interact(FirstPersonController player)
        {
            if (!IsOccupied) player.EnterHiding(this);
        }

        public void SecondaryInteract(FirstPersonController player) { }
    }
}
