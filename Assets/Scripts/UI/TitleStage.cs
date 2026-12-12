using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// What the title screen is filmed on: the corridor outside 008, the door a hand's width
    /// open with a lamp burning behind it. Nothing here exists once the night starts — the
    /// door is shut and sealed again, the lamp and the dust are gone, and the picture goes
    /// back to the player's own eyes.
    /// Runs on unscaled time: the game clock is stopped while the title is up.
    /// </summary>
    public class TitleStage : MonoBehaviour
    {
        public Camera StageCamera;
        public Camera PlayerCamera;
        public DoorInteractable Door;
        /// <summary>Hinge angle while the title is up. Negative swings into the room.</summary>
        public float Ajar = -13f;
        /// <summary>The lamp, its glow behind the gap, the dust: everything that is only there for the title.</summary>
        public GameObject Set;
        public Light Spill;
        /// <summary>The lamp's light inside the room, on what the open door shows.</summary>
        public Light Lamp;
        /// <summary>Something that crosses between the lamp and the gap now and then.</summary>
        public Transform Passer;
        public Vector3 PasserFrom, PasserTo;
        /// <summary>Things in the corridor that would spoil the shot.</summary>
        public Renderer[] Hidden;

        public bool Active { get; private set; }

        /// <summary>The door is left alone for the first look at the picture.</summary>
        private const float FirstPass = 13f;

        /// <summary>For the photographs: whatever is inside comes to the door now.</summary>
        public void DebugPass()
        {
            _passAt = _since;
            _nextPass = _since + 20f;
        }

        private Vector3 _camPos;
        private Quaternion _camRot, _doorClosed;
        private float _spill, _lamp, _since, _nextPass = FirstPass, _passAt = -100f;
        private Vector2 _look;
        private bool[] _wasShown;

        private void Start()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.AtTitle) Enter();
            else Dress(false);
        }

        private void Enter()
        {
            Active = true;
            _since = 0f;
            Dress(true);
            if (PlayerCamera != null) PlayerCamera.enabled = false;
            if (StageCamera != null) StageCamera.enabled = true;
        }

        private void Leave()
        {
            Active = false;
            Dress(false);
            if (StageCamera != null) StageCamera.enabled = false;
            if (PlayerCamera != null) PlayerCamera.enabled = true;
        }

        /// <summary>Sets the corridor up for the shot, or puts it back. Also used to render the shot in the editor.</summary>
        public void Dress(bool on)
        {
            if (on && StageCamera != null)
            {
                _camPos = StageCamera.transform.position;
                _camRot = StageCamera.transform.rotation;
            }
            if (Spill != null && on) _spill = Spill.intensity;
            if (Lamp != null && on) _lamp = Lamp.intensity;
            if (Set != null) Set.SetActive(on);
            if (Hidden != null)
            {
                if (on)
                {
                    _wasShown = new bool[Hidden.Length];
                    for (int i = 0; i < Hidden.Length; i++)
                    {
                        if (Hidden[i] == null) continue;
                        _wasShown[i] = Hidden[i].enabled;
                        Hidden[i].enabled = false;
                    }
                }
                else if (_wasShown != null)
                {
                    for (int i = 0; i < Hidden.Length; i++)
                        if (Hidden[i] != null) Hidden[i].enabled = _wasShown[i];
                    _wasShown = null;
                }
            }
            if (Door != null && Door.HingePivot != null)
            {
                if (on)
                {
                    _doorClosed = Door.HingePivot.localRotation;
                    Door.Frozen = true;
                    Door.HingePivot.localRotation = _doorClosed * Quaternion.Euler(0f, Ajar, 0f);
                }
                else if (Door.Frozen)
                {
                    Door.HingePivot.localRotation = _doorClosed;
                    Door.Frozen = false;
                }
            }
            if (Passer != null) Passer.localPosition = PasserFrom;
        }

        private void Update()
        {
            if (!Active) return;
            var gm = GameManager.Instance;
            if (gm == null || !gm.AtTitle) { Leave(); return; }
            // A stall while the scene loads is not time anyone watched go by.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _since += dt;
            float t = Time.unscaledTime;

            // The camera is hand-held and tired: it drifts, and leans a little after the pointer.
            if (StageCamera != null)
            {
                Vector2 want = Vector2.zero;
                if (GameInput.GetPointer(out var p) && Screen.width > 0 && Screen.height > 0)
                    want = new Vector2(Mathf.Clamp(p.x / Screen.width * 2f - 1f, -1f, 1f), Mathf.Clamp(p.y / Screen.height * 2f - 1f, -1f, 1f));
                _look = Vector2.Lerp(_look, want, 1f - Mathf.Exp(-dt * 1.6f));
                Vector3 sway = new Vector3(Mathf.Sin(t * 0.21f) * 0.012f, Mathf.Sin(t * 0.33f + 1.3f) * 0.007f, Mathf.Sin(t * 0.17f + 0.6f) * 0.016f);
                // A very slow creep toward the door, forever starting over.
                float creep = Mathf.SmoothStep(0f, 1f, Mathf.PingPong(t * 0.018f, 1f)) * 0.14f;
                StageCamera.transform.position = _camPos + _camRot * (sway + Vector3.forward * creep);
                StageCamera.transform.rotation = _camRot * Quaternion.Euler(
                    Mathf.Sin(t * 0.27f) * 0.16f - _look.y * 0.5f,
                    Mathf.Sin(t * 0.19f + 2f) * 0.22f + _look.x * 0.7f,
                    Mathf.Sin(t * 0.13f) * 0.12f);
            }

            // Every so often something inside comes up to the door, stands in the light, and goes away.
            float block = 0f;
            if (Passer != null)
            {
                if (_since > _nextPass)
                {
                    _passAt = _since;
                    _nextPass = _since + Random.Range(14f, 24f);
                }
                float k = (_since - _passAt) / 5.5f;
                if (k >= 0f && k <= 1f)
                    block = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.3f, k)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.74f, k));
                Passer.localPosition = Vector3.Lerp(PasserFrom, PasserTo, block);
            }

            // An old filament: mostly steady, never quite.
            if (Spill != null)
            {
                float n = Mathf.PerlinNoise(t * 7.3f, 0.37f);
                float dip = Mathf.PerlinNoise(t * 0.9f, 4.1f) > 0.78f ? 0.72f : 1f;
                float lit = (0.9f + 0.1f * n) * dip * (1f - 0.9f * block * block);
                Spill.intensity = _spill * lit;
                if (Lamp != null) Lamp.intensity = _lamp * lit;
            }
        }
    }
}
