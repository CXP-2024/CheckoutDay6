using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CheckoutDay6
{
    /// <summary>
    /// Unified input helper compatible with both Unity 6 New Input System and legacy Input.
    /// </summary>
    public static class GameInput
    {
        /// <summary>
        /// When true every query reports "nothing pressed". The self-test sets this so a
        /// person touching the keyboard or mouse cannot disturb an unattended run.
        /// </summary>
        public static bool Suppressed;

        public static Vector2 GetMoveAxis()
        {
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                float x = 0f, y = 0f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
                return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
            }
#endif
            return Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
        }

        public static Vector2 GetLookDelta()
        {
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null)
            {
                // Scale mouse delta to match comfortable FPS feel
                return mouse.delta.ReadValue() * 0.12f;
            }
#endif
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 2.0f;
        }

        public static bool GetSprintHeld()
        {
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null) return kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
#endif
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        }

        public static bool GetCrouchPressed()
        {
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null) return kb.cKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame;
#endif
            return Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.LeftControl);
        }

        private static int _interactConsumedFrame = -1;
        private static int _interactSimulatedFrame = -1;

        /// <summary>
        /// Marks this frame's E press as used. Several components poll the key in the same
        /// frame; without this, closing a note would immediately reopen it (the crosshair is
        /// still on it), and climbing into a wardrobe could throw the player straight back out.
        /// </summary>
        public static void ConsumeInteract() => _interactConsumedFrame = Time.frameCount;

        /// <summary>Self-test hook: behave as if E were pressed during the whole next frame.</summary>
        public static void SimulateInteractNextFrame() => _interactSimulatedFrame = Time.frameCount + 1;

        public static bool GetInteractPressed()
        {
            if (_interactConsumedFrame == Time.frameCount) return false;
            if (_interactSimulatedFrame == Time.frameCount) return true;
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null) return kb.eKey.wasPressedThisFrame;
#endif
            return Input.GetKeyDown(KeyCode.E);
        }

        public static bool GetInteractHeld()
        {
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null) return kb.eKey.isPressed;
#endif
            return Input.GetKey(KeyCode.E);
        }

        public static bool GetSecondaryInteractPressed()
        {
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null) return kb.qKey.wasPressedThisFrame;
#endif
            return Input.GetKeyDown(KeyCode.Q);
        }

        public static bool GetFlashlightPressed()
        {
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null) return kb.fKey.wasPressedThisFrame;
#endif
            return Input.GetKeyDown(KeyCode.F);
        }

        public static bool GetHealPressed()
        {
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null) return kb.hKey.wasPressedThisFrame;
#endif
            return Input.GetKeyDown(KeyCode.H);
        }

        public static bool GetPausePressed()
        {
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null) return kb.escapeKey.wasPressedThisFrame;
#endif
            return Input.GetKeyDown(KeyCode.Escape);
        }

        public static bool GetQuitPressed()
        {
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null) return kb.qKey.wasPressedThisFrame;
#endif
            return Input.GetKeyDown(KeyCode.Q);
        }

        public static bool GetObjectiveHeld()
        {
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null) return kb.tabKey.isPressed;
#endif
            return Input.GetKey(KeyCode.Tab);
        }

        public static bool GetRestartPressed()
        {
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null) return kb.rKey.wasPressedThisFrame;
#endif
            return Input.GetKeyDown(KeyCode.R);
        }

        public static bool GetLeftClickPressed()
        {
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null) return mouse.leftButton.wasPressedThisFrame;
#endif
            return Input.GetMouseButtonDown(0);
        }
    }
}
