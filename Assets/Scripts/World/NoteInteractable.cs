using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// A readable paper. Reading pauses time; what it unlocks is decided by
    /// <see cref="GameManager.CloseNote"/> from <see cref="NoteId"/>.
    /// </summary>
    public class NoteInteractable : MonoBehaviour, IInteractable
    {
        public string NoteId = "";
        public string Title = "纸条";
        [TextArea(6, 16)] public string Body = "";
        public string Prompt = "[E] 看纸条";

        [Header("Taken by the player after reading")]
        public bool TakenAfterRead;
        public string PersistId = "";
        public float NoiseOnTake;
        public string LineOnTake = "";

        private void Start()
        {
            var gm = GameManager.Instance;
            if (TakenAfterRead && gm != null && gm.IsConsumed(PersistId)) gameObject.SetActive(false);
        }

        public string GetPromptText(FirstPersonController player) => Prompt;
        public string GetSecondaryPromptText(FirstPersonController player) => "";

        public void Interact(FirstPersonController player)
        {
            GameManager.Instance?.OpenNote(this);
        }

        public void SecondaryInteract(FirstPersonController player) { }

        /// <summary>Called once when the player pockets the paper.</summary>
        public void OnTaken()
        {
            if (!TakenAfterRead) return;
            if (NoiseOnTake > 0f)
            {
                ProceduralAudio.Instance?.PlayLocker(transform.position);
                SoundEmitter.Emit(transform.position, NoiseOnTake, SoundCategory.PlayerDoorOrProp, gameObject);
            }
            if (!string.IsNullOrEmpty(LineOnTake)) GameManager.Instance?.Say("", LineOnTake, 3.2f);
            gameObject.SetActive(false);
        }
    }
}
