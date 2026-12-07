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

        public bool IsOccupied { get; private set; }
        public bool WasPlayerSeenEntering { get; private set; }

        private void OnEnable()
        {
            if (!AllSpots.Contains(this)) AllSpots.Add(this);
        }

        private void OnDisable()
        {
            AllSpots.Remove(this);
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

        public string GetPromptText(FirstPersonController player) => $"[E] 躲进{DisplayName}";

        public string GetSecondaryPromptText(FirstPersonController player) => "";

        public void Interact(FirstPersonController player)
        {
            if (!IsOccupied) player.EnterHiding(this);
        }

        public void SecondaryInteract(FirstPersonController player) { }
    }
}
