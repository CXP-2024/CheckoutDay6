using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Synthesizes crisp horror/stealth sound effects procedurally at runtime
    /// so the prototype has immediate audio feedback without external assets.
    /// </summary>
    public class ProceduralAudio : MonoBehaviour
    {
        public static ProceduralAudio Instance { get; private set; }

        private AudioClip _footstepClip;
        private AudioClip _heavyStepClip;
        private AudioClip _bangClip;
        private AudioClip _doorCreakClip;
        private AudioClip _lockerClip;
        private AudioClip _flashlightClip;
        private AudioClip _breakerClip;
        private AudioClip _gunCockClip;
        private AudioClip _gunshotClip;
        private AudioClip _infectedGrowlClip;
        private AudioClip _heartbeatClip;
        private AudioClip _paperClip;
        private AudioClip _hurtClip;
        private AudioClip _chimeClip;
        private AudioClip _ambientClip;

        private AudioSource _uiSource;
        private AudioSource _ambientSource;
        private AudioSource _heartbeatSource;
        private float _nextHeartbeatTime;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            BuildAllClips();

            _uiSource = gameObject.AddComponent<AudioSource>();
            _uiSource.spatialBlend = 0f;
            _uiSource.playOnAwake = false;

            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.clip = _ambientClip;
            _ambientSource.loop = true;
            _ambientSource.spatialBlend = 0f;
            _ambientSource.volume = 0.14f;
            _ambientSource.Play();

            _heartbeatSource = gameObject.AddComponent<AudioSource>();
            _heartbeatSource.spatialBlend = 0f;
            _heartbeatSource.playOnAwake = false;
        }

        public void SetNightAmbience(bool isNight)
        {
            if (_ambientSource == null) return;
            _ambientSource.volume = isNight ? 0.24f : 0.08f;
            _ambientSource.pitch = isNight ? 0.85f : 1.05f;
        }

        public void UpdateHeartbeat(float danger01)
        {
            if (danger01 <= 0.12f || _heartbeatClip == null) return;
            float interval = Mathf.Lerp(1.05f, 0.36f, danger01);
            if (Time.time >= _nextHeartbeatTime)
            {
                _nextHeartbeatTime = Time.time + interval;
                _heartbeatSource.pitch = Mathf.Lerp(0.9f, 1.18f, danger01);
                _heartbeatSource.PlayOneShot(_heartbeatClip, Mathf.Lerp(0.15f, 0.65f, danger01));
            }
        }

        public void PlayAt(AudioClip clip, Vector3 pos, float volume = 0.7f, float pitchJitter = 0.08f, float maxDist = 22f)
        {
            if (clip == null) return;
            var go = new GameObject("SFX_OneShot");
            go.transform.position = pos;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1.5f;
            src.maxDistance = maxDist;
            src.volume = volume;
            src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            src.Play();
            Destroy(go, clip.length + 0.15f);
        }

        public void PlayFootstep(Vector3 pos, bool loud, bool soft = false) => PlayAt(_footstepClip, pos, loud ? 0.45f : (soft ? 0.07f : 0.2f), 0.12f, loud ? 16f : 8f);
        public void PlayHeavyStep(Vector3 pos, float volume = 0.72f) => PlayAt(_heavyStepClip, pos, volume, 0.08f, 24f);
        public void PlayBang(Vector3 pos) => PlayAt(_bangClip, pos, 1.0f, 0.06f, 34f);
        public void PlayDoor(Vector3 pos, bool quiet = false) => PlayAt(_doorCreakClip, pos, quiet ? 0.2f : 0.65f, 0.1f, quiet ? 9f : 20f);
        public void PlayLocker(Vector3 pos) => PlayAt(_lockerClip, pos, 0.65f, 0.06f, 18f);
        public void PlayFlashlight() => _uiSource.PlayOneShot(_flashlightClip, 0.45f);
        public void PlayBreaker(Vector3 pos) => PlayAt(_breakerClip, pos, 0.85f, 0.04f, 28f);
        public void PlayGunCock(Vector3 pos) => PlayAt(_gunCockClip, pos, 0.85f, 0.03f, 26f);
        public void PlayGunshot(Vector3 pos) => PlayAt(_gunshotClip, pos, 1.0f, 0.05f, 45f);
        public void PlayInfectedGrowl(Vector3 pos) => PlayAt(_infectedGrowlClip, pos, 0.85f, 0.12f, 28f);
        public void PlayPaper() => _uiSource.PlayOneShot(_paperClip, 0.55f);
        public void PlayHurt() => _uiSource.PlayOneShot(_hurtClip, 0.8f);
        public void PlayChime() => _uiSource.PlayOneShot(_chimeClip, 0.55f);

        private void BuildAllClips()
        {
            _footstepClip = MakeFilteredNoise("Footstep", 0.11f, 160f, 0.9f);
            _heavyStepClip = MakeThump("HeavyStep", 0.18f, 95f, 45f);
            _bangClip = MakeThump("Bang", 0.34f, 150f, 38f);
            _doorCreakClip = MakeSweep("DoorCreak", 0.35f, 210f, 340f, 0.4f);
            _lockerClip = MakeMetalClank("Locker", 0.24f);
            _flashlightClip = MakeClick("Flashlight", 0.04f, 1800f);
            _breakerClip = MakeMetalClank("Breaker", 0.32f);
            _gunCockClip = MakeClick("GunCock", 0.12f, 920f);
            _gunshotClip = MakeGunshot("Gunshot", 0.42f);
            _infectedGrowlClip = MakeGrowl("Growl", 0.65f);
            _heartbeatClip = MakeHeartbeat("Heartbeat", 0.26f);
            _paperClip = MakeFilteredNoise("Paper", 0.16f, 900f, 0.5f);
            _hurtClip = MakeThump("Hurt", 0.28f, 130f, 42f);
            _chimeClip = MakeBell("Chime", 0.75f, 520f);
            _ambientClip = MakeAmbientDrone("Ambient", 4.0f);
        }

        private static AudioClip MakeFilteredNoise(string name, float dur, float toneHz, float amp)
        {
            int sr = 22050;
            int n = Mathf.Max(64, (int)(sr * dur));
            float[] d = new float[n];
            float prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * (5.5f / dur));
                float rnd = Random.Range(-1f, 1f);
                prev = Mathf.Lerp(prev, rnd, 0.25f);
                float tone = Mathf.Sin(2f * Mathf.PI * toneHz * t) * 0.35f;
                d[i] = (prev * 0.7f + tone) * env * amp;
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeThump(string name, float dur, float f0, float f1)
        {
            int sr = 22050;
            int n = (int)(sr * dur);
            float[] d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float freq = Mathf.Lerp(f0, f1, u);
                phase += 2f * Mathf.PI * freq / sr;
                float env = Mathf.Exp(-u * 6f);
                d[i] = (Mathf.Sin(phase) * 0.85f + Random.Range(-0.2f, 0.2f)) * env;
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeSweep(string name, float dur, float f0, float f1, float amp)
        {
            int sr = 22050;
            int n = (int)(sr * dur);
            float[] d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float freq = Mathf.Lerp(f0, f1, u) + Mathf.Sin(u * 40f) * 18f;
                phase += 2f * Mathf.PI * freq / sr;
                float env = Mathf.Sin(u * Mathf.PI);
                d[i] = (Mathf.Sin(phase) * 0.6f + Mathf.Sin(phase * 2.1f) * 0.3f) * env * amp;
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeMetalClank(string name, float dur)
        {
            int sr = 22050;
            int n = (int)(sr * dur);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 14f);
                float s = Mathf.Sin(2f * Mathf.PI * 310f * t) * 0.4f +
                          Mathf.Sin(2f * Mathf.PI * 587f * t) * 0.35f +
                          Mathf.Sin(2f * Mathf.PI * 912f * t) * 0.2f +
                          Random.Range(-0.35f, 0.35f) * Mathf.Exp(-t * 35f);
                d[i] = s * env * 0.8f;
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeClick(string name, float dur, float freq)
        {
            int sr = 22050;
            int n = (int)(sr * dur);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float env = Mathf.Exp(-u * 12f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * freq * (i / (float)sr)) * 0.6f + Random.Range(-0.4f, 0.4f)) * env;
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeGunshot(string name, float dur)
        {
            int sr = 22050;
            int n = (int)(sr * dur);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float crack = Random.Range(-1f, 1f) * Mathf.Exp(-t * 16f);
                float boom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 45f, t / dur) * t) * Mathf.Exp(-t * 9f);
                d[i] = Mathf.Clamp((crack * 0.85f + boom * 0.7f), -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeGrowl(string name, float dur)
        {
            int sr = 22050;
            int n = (int)(sr * dur);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)n;
                float env = Mathf.Sin(u * Mathf.PI);
                float baseWave = Mathf.Sin(2f * Mathf.PI * (78f + Mathf.Sin(t * 18f) * 14f) * t);
                float rasp = Mathf.Sin(2f * Mathf.PI * 163f * t) * 0.5f + Random.Range(-0.35f, 0.35f);
                d[i] = Mathf.Clamp((baseWave * 0.6f + rasp * 0.4f) * env, -1f, 1f) * 0.85f;
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeHeartbeat(string name, float dur)
        {
            int sr = 22050;
            int n = (int)(sr * dur);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float b1 = Mathf.Sin(2f * Mathf.PI * 52f * t) * Mathf.Exp(-t * 28f);
                float t2 = t - 0.11f;
                float b2 = t2 > 0f ? Mathf.Sin(2f * Mathf.PI * 46f * t2) * Mathf.Exp(-t2 * 30f) * 0.75f : 0f;
                d[i] = Mathf.Clamp(b1 + b2, -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeBell(string name, float dur, float freq)
        {
            int sr = 22050;
            int n = (int)(sr * dur);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 4.5f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t) * 0.3f) * env;
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeAmbientDrone(string name, float dur)
        {
            int sr = 22050;
            int n = (int)(sr * dur);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                // Seamless looping low drone (integer cycles over 4 seconds)
                float s = Mathf.Sin(2f * Mathf.PI * 42f * t) * 0.45f +
                          Mathf.Sin(2f * Mathf.PI * 63f * t) * 0.3f +
                          Mathf.Sin(2f * Mathf.PI * 84.5f * t) * 0.15f * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 0.25f * t));
                d[i] = s * 0.5f;
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
