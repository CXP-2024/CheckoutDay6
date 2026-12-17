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

        public enum Press { None, Flashlight, Click, WheelUp, WheelDown }
        private static Press _simulated;
        private static int _simulatedFrame = -1;

        /// <summary>Self-test hook: behave as if this were pressed during the whole next frame.</summary>
        public static void SimulateNextFrame(Press press) { _simulated = press; _simulatedFrame = Time.frameCount + 1; }
        private static bool Simulated(Press press) => _simulatedFrame == Time.frameCount && _simulated == press;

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
            if (Simulated(Press.Flashlight)) return true;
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
            if (Simulated(Press.Click)) return true;
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null) return mouse.leftButton.wasPressedThisFrame;
#endif
            return Input.GetMouseButtonDown(0);
        }

        // ---- menus ----

        private static float _lastNotch = -1f;

        /// <summary>
        /// The wheel as a menu key: -1 up, +1 down. A free-spinning wheel or a touchpad sends a
        /// stream of small turns; one line at a time is as fast as anyone can read.
        /// </summary>
        private static int WheelStep()
        {
            if (Simulated(Press.WheelUp)) return -1;
            if (Simulated(Press.WheelDown)) return 1;
            if (Suppressed) return 0;
            float turn = 0f;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null) turn = mouse.scroll.ReadValue().y;
#else
            turn = Input.mouseScrollDelta.y;
#endif
            if (Mathf.Approximately(turn, 0f) || Time.unscaledTime - _lastNotch < 0.1f) return 0;
            _lastNotch = Time.unscaledTime;
            return turn > 0f ? -1 : 1;
        }

        /// <summary>-1 for "up one item", +1 for "down one item": the wheel, W/S or the arrow keys.</summary>
        public static int GetMenuStep()
        {
            int wheel = WheelStep();
            if (wheel != 0) return wheel;
            if (Suppressed) return 0;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) return -1;
                if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) return 1;
                return 0;
            }
#endif
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) return -1;
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) return 1;
            return 0;
        }

        /// <summary>-1 for "less", +1 for "more", on the frame the key goes down: A/D or the arrow keys.</summary>
        public static int GetMenuSide()
        {
            if (Suppressed) return 0;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) return -1;
                if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) return 1;
                return 0;
            }
#endif
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) return -1;
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) return 1;
            return 0;
        }

        public static bool GetConfirmPressed()
        {
            if (Suppressed) return default;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null) return kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame;
#endif
            return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E);
        }

        /// <summary>Where the mouse pointer is, in screen pixels. False when there is none to read.</summary>
        public static bool GetPointer(out Vector2 position)
        {
            position = default;
            if (Suppressed) return false;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null) { position = mouse.position.ReadValue(); return true; }
#endif
            position = Input.mousePosition;
            return true;
        }
    }
}
