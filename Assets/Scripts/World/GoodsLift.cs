using System;
using System.Collections;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// The goods lift. There is a cabin standing on each floor, all three alike; a ride is a
    /// shut door, a noise, and the player put down in the next one. It is slow and it can be
    /// heard on the floor it leaves and the floor it comes to, but nobody can follow in it.
    /// </summary>
    public class GoodsLift : MonoBehaviour
    {
        public static GoodsLift Instance { get; private set; }

        [Serializable]
        public class Landing
        {
            public string Name = "";
            /// <summary>The two leaves, sliding apart along the wall.</summary>
            public Transform LeafA, LeafB;
            public Transform Needle;
            /// <summary>The middle of the cabin floor, and where one stands to call it.</summary>
            public Transform Cabin, Outside;
        }

        /// <summary>From the bottom up.</summary>
        public Landing[] Floors;
        public float Slide = 0.68f;
        public float SecondsPerFloor = 3.4f;
        public float Noise = 11f;
        public float[] NeedleAngles = { -60f, 0f, 60f };

        /// <summary>The floor it stands at.</summary>
        public int At { get; private set; }
        public bool Busy { get; private set; }
        public int Rides { get; private set; }

        private float[] _open;
        private float _needle;
        private Vector3[] _restA, _restB;
        private FirstPersonController _player;

        private void Awake()
        {
            Instance = this;
            int n = Floors.Length;
            _open = new float[n];
            _restA = new Vector3[n];
            _restB = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                _restA[i] = Floors[i].LeafA.localPosition;
                _restB[i] = Floors[i].LeafB.localPosition;
            }
            _needle = NeedleAngles[At];
            Pose();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private static bool Works => GameManager.Instance != null && GameManager.Instance.Story.LiftRepaired;

        /// <summary>Dressing the scene: here, with its doors shut.</summary>
        public void StandAt(int floor)
        {
            At = Mathf.Clamp(floor, 0, Floors.Length - 1);
            _needle = NeedleAngles[At];
            Pose();
        }

        public bool IsOpen(int floor) => _open[floor] > 0.9f;

        /// <summary>The floor whose cabin the player is standing in, or -1.</summary>
        public int PlayerIn
        {
            get
            {
                if (_player == null) _player = GameManager.Instance != null ? GameManager.Instance.Player : null;
                if (_player == null) return -1;
                for (int i = 0; i < Floors.Length; i++)
                {
                    Vector3 p = Floors[i].Cabin.InverseTransformPoint(_player.transform.position);
                    if (Mathf.Abs(p.x) < 0.8f && Mathf.Abs(p.z) < 0.78f && p.y > -0.4f && p.y < 1.5f) return i;
                }
                return -1;
            }
        }

        // ------------------------------------------------------------------ buttons

        /// <summary>Its buttons have nothing to say about a burnt fuse any more.</summary>
        public static bool Speechless(string id) => Works && id != null && id.StartsWith("lift_");

        public string Prompt(string id)
        {
            if (!Works || Busy || id == null || !id.StartsWith("lift_")) return "";
            if (id.StartsWith("lift_call_"))
            {
                int floor = id[10] - '0';
                return At == floor && IsOpen(floor) ? "" : "[E] 叫货梯";
            }
            if (id.StartsWith("lift_go_"))
            {
                int floor = id[8] - '0';
                return PlayerIn >= 0 && PlayerIn != floor ? "[E] 去" + Floors[floor].Name : "";
            }
            return "";
        }

        public void Use(StoryProp button)
        {
            string id = button.Id;
            if (Prompt(id).Length == 0) return;
            var gm = GameManager.Instance;
            gm.Player.Actions.Handle(button.Hand, 0.08f, false, () =>
            {
                GameAudio.Instance?.PlaySwitch(button.transform.position);
                if (id.StartsWith("lift_call_")) Call(id[10] - '0');
                else Go(id[8] - '0');
            });
        }

        public void Call(int floor)
        {
            if (Busy) return;
            StartCoroutine(At == floor ? Open(floor) : Travel(floor, false));
        }

        public void Go(int floor)
        {
            if (Busy || PlayerIn < 0 || PlayerIn == floor) return;
            StartCoroutine(Travel(floor, true));
        }

        // ------------------------------------------------------------------ moving

        private IEnumerator Open(int floor)
        {
            Busy = true;
            yield return Doors(floor, 1f);
            Busy = false;
        }

        private IEnumerator Travel(int to, bool carrying)
        {
            Busy = true;
            Rides++;
            int from = At;
            if (_open[from] > 0f) yield return Doors(from, 0f);
            // Whoever stepped out, or in, while the doors were closing goes where they are.
            carrying = PlayerIn == from;
            float seconds = Mathf.Abs(to - from) * SecondsPerFloor;
            var audio = GameAudio.Instance;
            audio?.PlayLiftRide(carrying ? Floors[from].Cabin.position : Floors[to].Outside.position, seconds + 0.6f, carrying);
            Emit(from);
            float a = _needle, b = NeedleAngles[to];
            bool moved = false;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / seconds);
                _needle = Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, k));
                if (carrying && !moved && k > 0.5f)
                {
                    moved = true;
                    _player.Shift(Floors[to].Cabin.position - Floors[from].Cabin.position);
                }
                if (carrying && _player != null && !_player.Scripted)
                {
                    // A jolt leaving, a jolt arriving, and cables in between.
                    float ends = Mathf.Exp(-t * 5f) + Mathf.Exp(-(seconds - t) * 6f);
                    _player.AddKick(new Vector3(Mathf.Sin(t * 31f), Mathf.Sin(t * 23f), Mathf.Sin(t * 17f)) * (0.01f + ends * 0.09f));
                }
                Pose();
                yield return null;
            }
            if (carrying && !moved) _player.Shift(Floors[to].Cabin.position - Floors[from].Cabin.position);
            At = to;
            _needle = b;
            Pose();
            audio?.PlayLiftBell(Floors[to].Outside.position);
            Emit(to);
            yield return new WaitForSeconds(0.35f);
            yield return Doors(to, 1f);
            Busy = false;
        }

        private void Emit(int floor) => SoundEmitter.Emit(Floors[floor].Outside.position, Noise, SoundCategory.PlayerDoorOrProp, gameObject);

        private IEnumerator Doors(int floor, float want)
        {
            GameAudio.Instance?.PlayLiftDoor(Floors[floor].Outside.position);
            float from = _open[floor];
            for (float t = 0f; t < 1.35f; t += Time.deltaTime)
            {
                // Heavy: slow to start, and it runs on until it hits the stop.
                float k = t / 1.35f;
                if (want < 0.5f && Standing(floor)) { t -= Time.deltaTime; yield return null; continue; }
                _open[floor] = Mathf.Lerp(from, want, k * k * (3f - 2f * k));
                Pose();
                yield return null;
            }
            _open[floor] = want;
            Pose();
        }

        /// <summary>Somebody is in the doorway.</summary>
        private bool Standing(int floor)
        {
            if (_player == null && GameManager.Instance != null) _player = GameManager.Instance.Player;
            if (_player == null) return false;
            Vector3 p = Floors[floor].Cabin.InverseTransformPoint(_player.transform.position);
            return Mathf.Abs(p.x) < 0.95f && p.z >= 0.78f && p.z < 1.35f && Mathf.Abs(p.y) < 1.2f;
        }

        private void Pose()
        {
            if (_open == null) return;
            for (int i = 0; i < Floors.Length; i++)
            {
                Floors[i].LeafA.localPosition = _restA[i] + Vector3.left * (Slide * _open[i]);
                Floors[i].LeafB.localPosition = _restB[i] + Vector3.right * (Slide * _open[i]);
                if (Floors[i].Needle != null) Floors[i].Needle.localRotation = Quaternion.Euler(0f, 0f, _needle);
            }
        }
    }
}
