using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Someone who lives or works here, by daylight. They keep to their place, turn their
    /// head to whoever comes near, move their jaw while they speak, and can be spoken to.
    /// What they say belongs to the chapter.
    /// </summary>
    public class Npc : MonoBehaviour, IInteractable
    {
        public string Id = "";
        public string DisplayName = "";
        public Animator Anim;
        public Transform Head, Jaw;
        /// <summary>The jaw shut. No clip moves this bone, so nothing puts it back but this.</summary>
        public Quaternion JawShut = Quaternion.identity;
        /// <summary>A point on the face, for the player to look at.</summary>
        public Transform Face;
        /// <summary>What they look at while nobody is talking to them: something in their own lap, say.</summary>
        public Transform Gaze;
        /// <summary>Animator state held while nobody is talking to them, and while they speak.</summary>
        public string Rest = "Rest", Speaking = "Talk";
        /// <summary>0 = never looks up, 1 = follows the player with the whole head.</summary>
        [Range(0f, 1f)] public float Attention = 0.8f;
        public float NoticeRange = 3.2f;
        /// <summary>
        /// A tremor of the hands, in degrees at its worst. It comes in spells of a couple of
        /// seconds and is held down in between: shaking that never stops reads as a fault.
        /// The right hand is the bad one.
        /// </summary>
        public float Tremor;
        public Transform RightHand, LeftHand;
        /// <summary>Something done with the hands now and then while nobody is talking.</summary>
        public string Fidget = "";
        public float FidgetSeconds;

        private float _look, _speakUntil, _jaw;
        private float _spellAt, _spellEnds, _fidgetAt, _fidgetEnds;
        private Quaternion _lookNow = Quaternion.identity;
        private string _playing = "";
        private Transform _eyes;

        private void Start()
        {
            Play(Rest, 0f);
            _spellAt = Time.time + 3f;
            _fidgetAt = Time.time + Random.Range(4f, 7f);
            // A room of people breathing in step is a room of dolls.
            if (Anim != null) Anim.Update(Random.Range(0f, 4f));
            var p = FindFirstObjectByType<FirstPersonController>();
            if (p != null && p.PlayerCamera != null) _eyes = p.PlayerCamera.transform;
        }

        public void Play(string state, float fade = 0.35f)
        {
            if (Anim == null || _playing == state || !isActiveAndEnabled) return;
            if (!Anim.HasState(0, Animator.StringToHash(state))) return;
            _playing = state;
            Anim.CrossFadeInFixedTime(state, fade);
        }

        public void Speak(string text)
        {
            _speakUntil = Time.time + Mathf.Clamp((text ?? "").Length * 0.14f, 0.6f, 6f);
            Play(Speaking);
        }

        public void Hush()
        {
            _speakUntil = 0f;
            Play(Rest, 0.5f);
            _fidgetAt = Mathf.Max(_fidgetAt, Time.time + 3f);
        }

        /// <summary>The shaking starts now.</summary>
        public void Shiver(float seconds = 2.6f)
        {
            _spellAt = Time.time;
            _spellEnds = Time.time + seconds;
        }

        private void Shake()
        {
            if (Tremor <= 0f) return;
            float t = Time.time;
            if (t > _spellAt && t > _spellEnds)
            {
                if (_spellEnds < _spellAt) Shiver(Random.Range(1.6f, 2.8f));
                else _spellAt = t + Random.Range(6f, 11f);
            }
            // Swells and dies away; about five and a half beats a second, as a hand does it.
            float much = t >= _spellAt && t < _spellEnds ? Mathf.Sin(Mathf.PI * Mathf.InverseLerp(_spellAt, _spellEnds, t)) : 0f;
            if (much <= 0f) return;
            much *= Tremor * (0.75f + 0.25f * Mathf.Sin(t * 4.1f));
            float beat = Mathf.Sin(t * 5.5f * 2f * Mathf.PI), after = Mathf.Sin(t * 5.5f * 2f * Mathf.PI - 1.1f);
            Turn(RightHand, beat * much, after * much * 0.5f);
            Turn(LeftHand, after * much * 0.35f, 0f);
        }

        /// <summary>Roll the hand about the forearm's own line, and nod it a little.</summary>
        private static void Turn(Transform hand, float roll, float nod)
        {
            if (hand == null || hand.parent == null) return;
            Vector3 along = (hand.position - hand.parent.position).normalized;
            Vector3 across = Vector3.Cross(along, Vector3.up);
            hand.rotation = Quaternion.AngleAxis(roll, along) * (across.sqrMagnitude > 0.01f ? Quaternion.AngleAxis(nod, across.normalized) : Quaternion.identity) * hand.rotation;
        }

        private void Update()
        {
            if (Fidget.Length == 0 || FidgetSeconds <= 0f) return;
            if (_playing == Fidget)
            {
                if (Time.time > _fidgetEnds) Play(Rest, 0.5f);
            }
            else if (_playing == Rest && Time.time > _fidgetAt)
                DoFidget();
        }

        public void DoFidget()
        {
            Play(Fidget, 0.45f);
            _fidgetEnds = Time.time + FidgetSeconds - 0.5f;
            _fidgetAt = _fidgetEnds + Random.Range(9f, 16f);
        }

        private void LateUpdate()
        {
            if (Head == null || _eyes == null) return;
            bool away = Gaze != null && Time.time > _speakUntil + 0.8f;
            Vector3 to = (away ? Gaze.position : _eyes.position) - Head.position;
            float off = Vector3.Angle(Vector3.ProjectOnPlane(transform.forward, Vector3.up), Vector3.ProjectOnPlane(to, Vector3.up));
            bool notice = away || (to.magnitude < NoticeRange && off < 100f);
            _look = Mathf.MoveTowards(_look, notice ? Attention : 0f, Time.deltaTime * 1.5f);
            if (_look > 0.001f && Face != null)
            {
                // Swing the whole head so the face points at the player, never past what a neck does.
                Vector3 forward = Face.forward;
                Quaternion.FromToRotation(forward, to.normalized).ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180f) angle -= 360f;
                var swing = Quaternion.AngleAxis(Mathf.Clamp(angle, away ? -34f : -48f, away ? 34f : 48f) * Mathf.SmoothStep(0f, 1f, _look), axis);
                _lookNow = Quaternion.Slerp(_lookNow, swing, 1f - Mathf.Exp(-Time.deltaTime * 6f));
                Head.rotation = _lookNow * Head.rotation;
            }
            else _lookNow = Quaternion.identity;

            float want = Time.time < _speakUntil ? Mathf.Abs(Mathf.Sin(Time.time * 11f)) * Mathf.PerlinNoise(Time.time * 5f, 0.4f) * 9f : 0f;
            _jaw = Mathf.Lerp(_jaw, want, Time.deltaTime * 18f);
            if (Jaw != null)
            {
                Jaw.localRotation = JawShut;
                if (_jaw > 0.05f) Jaw.rotation = Quaternion.AngleAxis(_jaw, Face != null ? Face.right : transform.right) * Jaw.rotation;
            }

            Shake();
        }

        public string GetPromptText(FirstPersonController player) => GameManager.Instance?.Chapter?.NpcPrompt(this) ?? "";
        public string GetSecondaryPromptText(FirstPersonController player) => "";
        public void Interact(FirstPersonController player) => GameManager.Instance?.Chapter?.NpcUsed(this);
        public void SecondaryInteract(FirstPersonController player) { }
    }
}
