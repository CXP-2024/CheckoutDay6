using System;
using System.Collections;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// The last pictures. Each ending is two or three of them, held long enough to be read and
    /// hardly moving: a place, a sound, a line or two underneath. What it all came to is on the
    /// page after them.
    /// </summary>
    public class EndingStage : MonoBehaviour
    {
        public static EndingStage Instance { get; private set; }

        [Serializable]
        public class Line
        {
            public float At, For = 4f;
            public string Who = "", Text = "";
        }

        /// <summary>One thing that moves while the picture is up, and the noise it makes.</summary>
        [Serializable]
        public class Move
        {
            public Transform What;
            public Vector3 By, Turn;
            public float At, Seconds = 1f;
            /// <summary>It falls, and stops dead, rather than easing.</summary>
            public bool Drops;
            public AudioClip Sound;
            public float Volume = 0.8f;
        }

        [Serializable]
        public class Cut
        {
            public Ending Ending;
            public GameObject Set;
            public Transform From, To;
            public float Fov = 40f, FovTo;
            public float Seconds = 10f;
            /// <summary>How long the camera takes over its way; 0 = the whole of the picture.</summary>
            public float MoveSeconds;
            public PhaseLook Look;
            public Line[] Lines;
            public Move[] Moves;
            public AudioClip Bed;
            public float BedVolume = 0.5f;
            /// <summary>Filmed in the building itself, dressed as on the fifth morning.</summary>
            public bool InHouse;
            /// <summary>In the building: a door that is somebody else's this time, and the plate it has then.</summary>
            public DoorInteractable Door;
            public Mesh Plate;
            /// <summary>Whoever is filming is on foot.</summary>
            public bool Walking;
            /// <summary>Filmed before the house as it stands at that moment: its lamps as they are, nobody about.</summary>
            public bool Outside;
            /// <summary>What is not to be in this picture, nor in any after it.</summary>
            public GameObject[] Hide;
        }

        public Cut[] Cuts;
        public Camera StageCamera;
        public Camera PlayerCamera;
        /// <summary>Every lamp and loop of the house, switched off for pictures taken elsewhere.</summary>
        public GameObject HouseLights;
        public AudioClip Theme;
        public float ThemeVolume = 0.34f;

        public string Who { get; private set; } = "";
        public string Text { get; private set; } = "";
        public float TextAlpha { get; private set; }
        /// <summary>Seconds since the first picture came up.</summary>
        public float Age { get; private set; }
        /// <summary>For the self-test: which picture is up, and how far into it.</summary>
        public int Showing { get; private set; } = -1;
        public float ShowingFor { get; private set; }
        /// <summary>Self-test: nobody is watching, do not hold them.</summary>
        public static float Speed = 1f;

        private bool _hurry;
        private AudioSource _theme, _bed, _fx;

        private void Awake()
        {
            Instance = this;
            if (StageCamera != null) StageCamera.enabled = false;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Hurry() => _hurry = true;

        private AudioSource Source(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.bypassReverbZones = true;
            return s;
        }

        public IEnumerator Play(Ending ending)
        {
            var gm = GameManager.Instance;
            _theme = Source(false);
            _bed = Source(true);
            _fx = Source(false);
            GameAudio.Instance?.Hush();
            if (PlayerCamera != null)
            {
                foreach (var r in PlayerCamera.transform.root.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                foreach (var l in PlayerCamera.transform.root.GetComponentsInChildren<Light>(true)) l.enabled = false;
                PlayerCamera.enabled = false;
            }
            StageCamera.enabled = true;
            if (Theme != null)
            {
                _theme.clip = Theme;
                _theme.volume = 0f;
                _theme.Play();
            }
            for (int i = 0; i < Cuts.Length; i++)
            {
                if (Cuts[i].Ending != ending) continue;
                yield return Show(Cuts[i], i, gm);
                if (_hurry) break;
            }
            TextAlpha = 0f;
            StartCoroutine(FadeOut());
        }

        private IEnumerator FadeOut()
        {
            // The music is let run under the page.
            for (float t = 0f; t < 3f; t += Time.unscaledDeltaTime)
            {
                _bed.volume = Mathf.MoveTowards(_bed.volume, 0f, Time.unscaledDeltaTime * 0.2f);
                yield return null;
            }
        }

        private IEnumerator Show(Cut cut, int index, GameManager gm)
        {
            foreach (var c in Cuts) if (c.Set != null && c.Set != cut.Set) c.Set.SetActive(false);
            if (cut.Set != null) cut.Set.SetActive(true);
            if (HouseLights != null) HouseLights.SetActive(cut.InHouse || cut.Outside);
            if (cut.InHouse) Morning(cut);
            if (cut.Outside) Empty();
            if (cut.Hide != null) foreach (var h in cut.Hide) if (h != null) h.SetActive(false);
            var look = PhaseDirector.Instance;
            if (look != null) look.ApplyLook(cut.Look);
            PhaseDirector.Open(StageCamera, cut.Look);
            if (cut.Bed != null) { _bed.clip = cut.Bed; _bed.volume = 0f; _bed.Play(); } else _bed.Stop();

            var rest = new Vector3[cut.Moves.Length];
            var turn = new Quaternion[cut.Moves.Length];
            var heard = new bool[cut.Moves.Length];
            for (int i = 0; i < cut.Moves.Length; i++)
            {
                if (cut.Moves[i].What == null) continue;
                rest[i] = cut.Moves[i].What.localPosition;
                turn[i] = cut.Moves[i].What.localRotation;
            }

            Showing = index;
            const float fade = 1.1f;
            for (float t = 0f; t < cut.Seconds && !_hurry; t += Time.deltaTime * Speed)
            {
                ShowingFor = t;
                Age += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / (cut.MoveSeconds > 0f ? cut.MoveSeconds : cut.Seconds));
                Vector3 sway = new Vector3(Mathf.Sin(t * 0.43f) * 0.006f, Mathf.Sin(t * 0.61f + 1f) * 0.005f, 0f);
                if (cut.Walking)
                {
                    float gait = Mathf.Clamp01(1.4f - Mathf.Abs(k - 0.4f) * 2.6f);
                    sway.y += Mathf.Abs(Mathf.Sin(t * 5.4f)) * 0.022f * gait;
                    sway.x += Mathf.Sin(t * 5.4f) * 0.012f * gait;
                }
                // On foot one looks where one is going, and turns on arriving.
                float turnBy = cut.Walking ? Mathf.SmoothStep(0f, 1f, (k - 0.6f) / 0.4f) : k;
                var cam = StageCamera.transform;
                cam.SetPositionAndRotation(Vector3.Lerp(cut.From.position, cut.To.position, k), Quaternion.Slerp(cut.From.rotation, cut.To.rotation, turnBy));
                cam.position += cam.rotation * sway;
                StageCamera.fieldOfView = Mathf.Lerp(cut.Fov, cut.FovTo > 0f ? cut.FovTo : cut.Fov, k);

                for (int i = 0; i < cut.Moves.Length; i++)
                {
                    var m = cut.Moves[i];
                    if (t < m.At) continue;
                    if (!heard[i])
                    {
                        heard[i] = true;
                        if (m.Sound != null) _fx.PlayOneShot(m.Sound, m.Volume);
                    }
                    if (m.What == null) continue;
                    float u = Mathf.Clamp01((t - m.At) / Mathf.Max(0.01f, m.Seconds));
                    u = m.Drops ? u * u : Mathf.SmoothStep(0f, 1f, u);
                    m.What.localPosition = rest[i] + m.By * u;
                    m.What.localRotation = turn[i] * Quaternion.Euler(m.Turn * u);
                }

                Who = Text = "";
                TextAlpha = 0f;
                foreach (var l in cut.Lines)
                {
                    if (t < l.At || t > l.At + l.For) continue;
                    Who = l.Who;
                    Text = l.Text;
                    TextAlpha = Mathf.Clamp01((t - l.At) * 2f) * Mathf.Clamp01((l.At + l.For - t) * 2f);
                }
                float lit = Mathf.Clamp01(t / fade) * Mathf.Clamp01((cut.Seconds - t) / fade);
                gm.SetBlackout(1f - lit);
                _bed.volume = cut.BedVolume * lit;
                if (_theme.clip != null) _theme.volume = Mathf.MoveTowards(_theme.volume, ThemeVolume, Time.deltaTime * 0.1f);
                yield return null;
            }
            TextAlpha = 0f;
            gm.SetBlackout(1f);
        }

        /// <summary>Nobody comes out after you while the house is looked back at.</summary>
        private void Empty()
        {
            foreach (var a in FindObjectsByType<InfectedAI>(FindObjectsSortMode.None)) a.gameObject.SetActive(false);
            foreach (var a in FindObjectsByType<InspectorAI>(FindObjectsSortMode.None)) a.gameObject.SetActive(false);
            foreach (var npc in FindObjectsByType<Npc>(FindObjectsSortMode.None)) npc.gameObject.SetActive(false);
        }

        /// <summary>The corridor as it was on the fifth morning, lamps on, nobody in it.</summary>
        private void Morning(Cut cut)
        {
            PhaseDirector.Instance?.Show(new StoryState { Phase = StoryPhase.DayFive, StainWiped = true, FedLin = true, FedZhou = true });
            foreach (var npc in FindObjectsByType<Npc>(FindObjectsSortMode.None)) npc.gameObject.SetActive(false);
            foreach (var d in DoorInteractable.All) d.SetOpenNow(false);
            if (cut.Door == null) return;
            cut.Door.Frozen = true;
            foreach (var part in cut.Door.GetComponentsInChildren<MeshFilter>())
                if (part.name == "Plate" && cut.Plate != null) part.sharedMesh = cut.Plate;
        }
    }
}
