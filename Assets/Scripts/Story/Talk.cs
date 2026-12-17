using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// A conversation. Chapters write them as coroutines that read like a script:
    /// <code>
    /// yield return T.Say("管家", "早上好。");
    /// yield return T.Ask("睡得很好。", "外面很吵。");
    /// if (T.Choice == 1) ...
    /// </code>
    /// While one runs the player stands still with their eyes on whoever is speaking. Lines
    /// are the game's ordinary subtitles, kept up until the player moves on; the answers are
    /// drawn by the HUD from <see cref="Options"/>.
    /// </summary>
    public class Talk : MonoBehaviour
    {
        public static Talk Instance { get; private set; }
        public static bool Active => Instance != null && Instance._running;

        /// <summary>Self-test: answers to give, in order; with this set, lines pass by themselves.</summary>
        public static Queue<int> Auto;
        /// <summary>Seconds a line stays up when the self-test is doing the talking.</summary>
        public static float AutoPace = 0.2f;

        public string[] Options { get; private set; }
        public int Choice { get; private set; }
        /// <summary>A line is up and waiting for the player to move on.</summary>
        public bool Waiting { get; private set; }
        public float WaitingSince { get; private set; }

        private bool _running;
        private Transform _focus;
        private Npc _npc;
        private FirstPersonController _player;
        private float _turn;

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        /// <param name="focus">What the player looks at; null leaves the view alone.</param>
        public void Run(IEnumerator script, Transform focus, Npc npc = null)
        {
            if (_running || script == null) return;
            StartCoroutine(Wrap(script, focus, npc));
        }

        private IEnumerator Wrap(IEnumerator script, Transform focus, Npc npc)
        {
            _running = true;
            _player = GameManager.Instance.Player;
            Look(focus, npc);
            yield return script;
            Look(null, null);
            Options = null;
            Waiting = false;
            // One frame longer, so the press that ended it does not start it again.
            yield return null;
            _running = false;
        }

        /// <summary>Degrees of view given up to see something closer.</summary>
        public float Lean { get; private set; }

        /// <summary>Turn the player's eyes to someone or something else, mid-conversation.</summary>
        public void Look(Transform focus, Npc npc = null)
        {
            // A small thing pointed out is leant in to; a face is not.
            Lean = focus != null && npc != null && npc.Face != null && focus != npc.Face ? 24f : 0f;
            if (_npc != null && _npc != npc) _npc.Hush();
            _focus = focus;
            _npc = npc;
            _turn = 0f;
        }

        public IEnumerator Say(string who, string text)
        {
            var gm = GameManager.Instance;
            bool theirs = _npc != null && !string.IsNullOrEmpty(who);
            if (theirs) _npc.Speak(text);
            gm.SayNow(who, text, 3600f);
            Waiting = true;
            WaitingSince = Time.time;
            yield return null;
            float shown = 0f;
            while (true)
            {
                shown += Time.deltaTime;
                if (Auto != null) { if (shown > AutoPace) break; }
                else if (shown > 0.25f && !gm.IsPaused && (GameInput.GetInteractPressed() || GameInput.GetFlashlightPressed() || GameInput.GetLeftClickPressed()))
                {
                    GameInput.ConsumeInteract();
                    break;
                }
                yield return null;
            }
            Waiting = false;
            gm.ClearLine();
            if (theirs) _npc.Hush();
        }

        public IEnumerator Ask(params string[] options)
        {
            Choice = -1;
            Options = options;
            if (Auto != null)
            {
                yield return new WaitForSeconds(AutoPace);
                Choice = Auto != null && Auto.Count > 0 ? Mathf.Clamp(Auto.Dequeue(), 0, options.Length - 1) : 0;
            }
            while (Choice < 0) yield return null;
            Options = null;
            yield return null;
        }

        /// <summary>From the HUD: the player picked this line.</summary>
        public void Pick(int index)
        {
            if (Options == null || index < 0 || index >= Options.Length) return;
            Choice = index;
        }

        private void Update()
        {
            if (!_running || _focus == null || _player == null || _player.IsDead || _player.Scripted) return;
            if (_player.Actions != null && _player.Actions.Busy) return;
            // The eyes settle on a face the way eyes do: slowly at first, then they hold it.
            _turn = Mathf.MoveTowards(_turn, 1f, Time.deltaTime * 1.8f);
            Vector3 eye = _player.transform.position + Vector3.up * _player.CamHeight;
            Vector3 d = _focus.position - eye;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            float k = 1f - Mathf.Exp(-Time.deltaTime * Mathf.Lerp(2f, 7f, _turn));
            _player.SetRoot(_player.transform.position, Mathf.LerpAngle(_player.transform.eulerAngles.y, yaw, k));
            _player.Pitch = Mathf.Lerp(_player.Pitch, pitch, k);
        }
    }
}
