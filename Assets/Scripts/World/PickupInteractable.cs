using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>An item the player picks up once (key, medkit).</summary>
    public class PickupInteractable : MonoBehaviour, IInteractable
    {
        public ItemId Item = ItemId.ServiceKey;
        public string Prompt = "[E] 拿起";
        public string PersistId = "";
        /// <summary>The part that goes into the hand. Defaults to this object.</summary>
        public Transform Carried;
        /// <summary>Roughly how big the thing is, so the hand knows how far to close.</summary>
        public float GripSize = 0.04f;

        private bool _taken;

        private void Start()
        {
            if (Carried == null) Carried = transform;
            var gm = GameManager.Instance;
            if (gm != null && gm.IsConsumed(PersistId)) Vanish();
        }

        public string GetPromptText(FirstPersonController player) => _taken ? "" : Prompt;
        public string GetSecondaryPromptText(FirstPersonController player) => "";

        public void Interact(FirstPersonController player)
        {
            if (_taken) return;
            _taken = true;
            // It is the player's from the moment they close their hand on it; the rest is show.
            foreach (var col in GetComponents<Collider>()) col.enabled = false;
            GameManager.Instance?.OnItemPicked(Item, PersistId);
            if (player != null && player.Actions != null) player.Actions.Pickup(this);
            else
            {
                GameAudio.Instance?.PlayPickup(Item);
                Vanish();
            }
        }

        public void SecondaryInteract(FirstPersonController player) { }

        /// <summary>Remove what was carried; whatever it was lying under stays.</summary>
        public void Vanish()
        {
            _taken = true;
            foreach (var col in GetComponents<Collider>()) col.enabled = false;
            if (Carried == null || Carried == transform) gameObject.SetActive(false);
            else Carried.gameObject.SetActive(false);
        }
    }
}
