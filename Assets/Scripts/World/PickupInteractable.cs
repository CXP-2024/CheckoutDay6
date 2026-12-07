using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>An item the player picks up once (key, medkit).</summary>
    public class PickupInteractable : MonoBehaviour, IInteractable
    {
        public ItemId Item = ItemId.ServiceKey;
        public string Prompt = "[E] 拿起";
        public string PersistId = "";

        private void Start()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.IsConsumed(PersistId)) gameObject.SetActive(false);
        }

        public string GetPromptText(FirstPersonController player) => Prompt;
        public string GetSecondaryPromptText(FirstPersonController player) => "";

        public void Interact(FirstPersonController player)
        {
            ProceduralAudio.Instance?.PlayChime();
            GameManager.Instance?.OnItemPicked(Item, PersistId);
            gameObject.SetActive(false);
        }

        public void SecondaryInteract(FirstPersonController player) { }
    }
}
