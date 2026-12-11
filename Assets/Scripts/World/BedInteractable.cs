using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>The dormitory bed: lying down ends the night once the objective is done.</summary>
    public class BedInteractable : MonoBehaviour, IInteractable
    {
        /// <summary>Where the head ends up, looking along +Z toward the foot of the bed.</summary>
        public Transform Pillow;

        public string GetPromptText(FirstPersonController player)
        {
            var gm = GameManager.Instance;
            return gm != null && gm.Stage == NightStage.ReturnToDorm ? "[E] 躺下，等天亮" : "[E] 床";
        }

        public string GetSecondaryPromptText(FirstPersonController player) => "";

        public void Interact(FirstPersonController player)
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.TryCompleteNight()) return;
            if (player != null && player.Actions != null && Pillow != null) player.Actions.PlayLieDown(Pillow);
        }

        public void SecondaryInteract(FirstPersonController player) { }
    }
}
