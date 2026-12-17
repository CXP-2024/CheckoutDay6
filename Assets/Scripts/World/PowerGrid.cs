using System.Collections;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Circuit two: every lamp on the guest floor and the magnetic lock of the treatment room.
    /// It can be tripped or pulled; the nurse walks down to the box and puts it back.
    /// </summary>
    public class PowerGrid : MonoBehaviour
    {
        public static PowerGrid Instance { get; private set; }

        public Light[] Lights;
        /// <summary>Lamp shades and tubes that glow with them.</summary>
        public Renderer[] Glows;
        public GameObject LockLamp;
        /// <summary>Battery lamps that come on when the circuit goes: just enough red to see a wall by.</summary>
        public GameObject Emergency;
        /// <summary>Where one stands to work the box.</summary>
        public Transform RepairPoint;
        public Transform Box;

        /// <summary>How long the nurse is at the box before it is right again.</summary>
        public float RepairSeconds = 6f;

        public bool IsCut { get; private set; }
        public int TimesCut { get; private set; }

        private FlickerLight[] _flickers;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private bool _pending;

        private void Awake()
        {
            Instance = this;
            _flickers = FindObjectsByType<FlickerLight>(FindObjectsSortMode.None);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>The box has more than one circuit in it. Tonight this is the one that matters.</summary>
        public void Serve(PowerCircuit other)
        {
            if (other == null || IsCut) return;
            Lights = other.Lights;
            Glows = other.Glows;
            LockLamp = other.LockLamp;
            Emergency = other.Emergency;
            RepairSeconds = other.RepairSeconds;
            _lampDead = false;
        }

        /// <summary>The line is overloaded: the lamps sag, and then it goes.</summary>
        public void CutSoon(float seconds)
        {
            if (IsCut || _pending) return;
            StartCoroutine(Sag(seconds));
        }

        private IEnumerator Sag(float seconds)
        {
            _pending = true;
            float end = Time.time + seconds;
            while (Time.time < end && !IsCut)
            {
                Show(false);
                yield return new WaitForSeconds(Random.Range(0.04f, 0.12f));
                if (IsCut) break;
                Show(true);
                yield return new WaitForSeconds(Random.Range(0.3f, 0.9f));
            }
            _pending = false;
            if (!IsCut) Cut(false);
        }

        /// <param name="byHand">Pulled at the box, which everyone near it hears.</param>
        public void Cut(bool byHand)
        {
            if (IsCut) return;
            IsCut = true;
            TimesCut++;
            Show(false);
            if (LockLamp != null) LockLamp.SetActive(false);
            if (Emergency != null) Emergency.SetActive(true);
            Vector3 box = Box != null ? Box.position : transform.position;
            GameAudio.Instance?.PlayPowerDown(box);
            if (byHand) SoundEmitter.Emit(box, 12f, SoundCategory.ElectricalSabotage, gameObject);
            foreach (var nurse in InspectorAI.All) nurse.OnPowerCut();
        }

        public void Restore()
        {
            if (!IsCut) return;
            IsCut = false;
            Show(true);
            if (Emergency != null) Emergency.SetActive(false);
            if (LockLamp != null && !_lampDead) LockLamp.SetActive(true);
            GameAudio.Instance?.PlayPowerUp(Box != null ? Box.position : transform.position);
        }

        private bool _lampDead;

        /// <summary>The lock has been forced: its lamp has nothing left to say.</summary>
        public void KillLockLamp()
        {
            _lampDead = true;
            if (LockLamp != null) LockLamp.SetActive(false);
        }

        private void Show(bool on)
        {
            if (Lights != null) foreach (var l in Lights) if (l != null) l.enabled = on;
            foreach (var f in _flickers) if (f != null && f.gameObject.activeInHierarchy && Owns(f)) f.enabled = on;
            if (Glows == null) return;
            var b = new MaterialPropertyBlock();
            b.SetColor(EmissionId, Color.black);
            foreach (var g in Glows) if (g != null) g.SetPropertyBlock(on ? null : b);
        }

        private bool Owns(FlickerLight f)
        {
            if (Lights == null) return false;
            foreach (var l in Lights) if (l != null && l == f.Target) return true;
            return false;
        }
    }
}
