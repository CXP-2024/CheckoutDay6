using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>The dormitory bed: lying down ends the night once the objective is done.</summary>
    public class BedInteractable : MonoBehaviour, IInteractable
    {
        public string GetPromptText(FirstPersonController player)
        {
            var gm = GameManager.Instance;
            return gm != null && gm.Stage == NightStage.ReturnToDorm ? "[E] 躺下，等天亮" : "[E] 床";
        }

        public string GetSecondaryPromptText(FirstPersonController player) => "";

        public void Interact(FirstPersonController player)
        {
            GameManager.Instance?.TryCompleteNight();
        }

        public void SecondaryInteract(FirstPersonController player) { }
    }
}
