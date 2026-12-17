using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Raycasts from the camera centre to find the interactable the player is looking at.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        public float InteractRange = 2.4f;
        public LayerMask InteractLayers = 1;

        public IInteractable CurrentTarget { get; private set; }
        public string PrimaryPrompt { get; private set; } = "";

        private FirstPersonController _player;

        private void Awake()
        {
            _player = GetComponent<FirstPersonController>();
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.InputBlocked)
            {
                CurrentTarget = null;
                PrimaryPrompt = "";
                return;
            }

            // Hands full or body mid-move: nothing to offer until it is done.
            if (_player.Scripted || _player.Frozen || (_player.Actions != null && _player.Actions.Busy))
            {
                CurrentTarget = null;
                PrimaryPrompt = "";
                return;
            }

            if (_player.IsHiding)
            {
                CurrentTarget = null;
                PrimaryPrompt = "[E] 出来";
                return;
            }

            ScanTarget();

            if (CurrentTarget != null && GameInput.GetInteractPressed())
            {
                GameInput.ConsumeInteract();
                CurrentTarget.Interact(_player);
            }
        }

        private void ScanTarget()
        {
            CurrentTarget = null;
            PrimaryPrompt = "";

            Camera cam = _player.PlayerCamera;
            if (cam == null) return;

            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, InteractRange, InteractLayers, QueryTriggerInteraction.Collide))
            {
                IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
                // With a tray in the hand there is no third thing the player can do with it.
                bool full = _player.Actions != null && _player.Actions.Carrying &&
                            (interactable is NoteInteractable || interactable is PickupInteractable || interactable is HidingSpot || interactable is BedInteractable);
                if (interactable != null && !full)
                {
                    CurrentTarget = interactable;
                    PrimaryPrompt = interactable.GetPromptText(_player) ?? "";
                    if (PrimaryPrompt.Length == 0) CurrentTarget = null;
                }
            }
        }
    }
}
