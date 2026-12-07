namespace CheckoutDay6
{
    public interface IInteractable
    {
        string GetPromptText(FirstPersonController player);
        string GetSecondaryPromptText(FirstPersonController player);
        void Interact(FirstPersonController player);
        void SecondaryInteract(FirstPersonController player);
    }
}
