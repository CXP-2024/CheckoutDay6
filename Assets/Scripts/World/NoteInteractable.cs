using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// A readable paper. The sheet itself carries the text (baked into its texture when the
    /// scene is generated); reading means picking it up and holding it to the light. Time
    /// does not stop. What the paper unlocks is decided by <see cref="GameManager.CloseNote"/>
    /// from <see cref="NoteId"/>.
    /// </summary>
    public class NoteInteractable : MonoBehaviour, IInteractable
    {
        public string NoteId = "";
        public string Title = "纸条";
        [TextArea(6, 16)] public string Body = "";
        public string Prompt = "[E] 看纸条";
        /// <summary>Width and length of the sheet in metres (local X and Z).</summary>
        public Vector2 Size = new Vector2(0.21f, 0.297f);
        /// <summary>How much of the light a page gives back while it lies where it was left.</summary>
        public const float RestTone = 0.46f;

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
            if (player != null && player.Actions != null) player.Actions.ReadNote(this);
            else GameManager.Instance?.OpenNote(this);
        }

        public void SecondaryInteract(FirstPersonController player) { }

        /// <summary>Called once when the player pockets the paper.</summary>
        public void OnTaken()
        {
            if (!TakenAfterRead) return;
            if (NoiseOnTake > 0f)
            {
                GameAudio.Instance?.PlayDrawerSlam(transform.position);
                SoundEmitter.Emit(transform.position, NoiseOnTake, SoundCategory.PlayerDoorOrProp, gameObject);
            }
            if (!string.IsNullOrEmpty(LineOnTake)) GameManager.Instance?.Say("", LineOnTake, 3.2f);
            gameObject.SetActive(false);
        }
    }
}
