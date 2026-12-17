using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>A clock that tells the time the story is at, and can be heard doing it.</summary>
    public class WallClock : MonoBehaviour
    {
        public Transform Hour, Minute, Second;
        public AudioClip[] Ticks;
        public float Volume = 0.35f;

        private AudioSource _voice;
        private int _shown = -1;

        private void Start()
        {
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.spatialBlend = 1f;
            _voice.dopplerLevel = 0f;
            _voice.rolloffMode = AudioRolloffMode.Linear;
            _voice.minDistance = 1f;
            _voice.maxDistance = 9f;
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Chapter == null || gm.IsPaused) return;
            float t = Mathf.Repeat(gm.Chapter.ClockNow(gm.NightElapsed), 43200f);
            Show(t);
            // The second hand keeps real time, whatever the hour is doing.
            int beat = Mathf.FloorToInt(Time.time);
            if (beat == _shown) return;
            _shown = beat;
            if (Second != null) Second.localRotation = Quaternion.Euler(0f, 0f, beat % 60 * 6f);
            if (Ticks != null && Ticks.Length > 0 && _voice != null) _voice.PlayOneShot(Ticks[beat % Ticks.Length], Volume);
        }

        /// <summary>Seconds since twelve. The dial faces +Z, so its hands go round the other way about that axis.</summary>
        public void Show(float t)
        {
            if (Hour != null) Hour.localRotation = Quaternion.Euler(0f, 0f, t / 43200f * 360f);
            if (Minute != null) Minute.localRotation = Quaternion.Euler(0f, 0f, t / 3600f * 360f);
        }
    }
}
