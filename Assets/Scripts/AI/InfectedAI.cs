using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CheckoutDay6
{
    /// <summary>
    /// A guest on a bad night. The rules a player can learn:
    ///  - They go to noise, and a gunshot is the loudest thing in the building.
    ///  - They cannot work a door handle. A shut door holds them until they have beaten it
    ///    open, and everyone hears them do it.
    ///  - Light hurts them. A torch in the eyes stops one for a moment, once; then it is angry.
    ///  - They do not care who it is. The nurse shoots them down; they do not stay down.
    /// </summary>
    public class InfectedAI : MonoBehaviour
    {
        public enum State { Stand, Wander, Investigate, Scream, Chase, Attack, Recover, Cower, Pound, Search, DragOut, Down, Rise }

        public static readonly List<InfectedAI> All = new List<InfectedAI>();

        public string Id = "";
        public string DisplayName = "住客";
        public NavMeshAgent Agent;
        public Animator Anim;
        public Transform Eye;
        public Transform[] Haunts;

        [Header("Movement (m/s)")]
        public float WalkSpeed = 0.75f;
        public float StalkSpeed = 1.3f;
        public float RunSpeed = 4.1f;

        [Header("Senses")]
        public float SightRange = 8.5f;
        public float SightAngle = 62f;
        public float CloseRange = 1.5f;
        public LayerMask Occluders = 1;

        [Header("Harm")]
        public float Reach = 1.35f;
        public float Damage = 35f;
        public float WindUp = 0.42f;
        public float AfterBlow = 1.5f;

        [Header("What it takes")]
        public float DownTime = 14f;
        public float GlareTime = 0.22f;
        public float CowerTime = 1.5f;
        public float GlareRest = 7f;
        public int BlowsToBreakDoor = 5;
        /// <summary>Goes down weeping instead of falling: there is somebody left in there.</summary>
        public bool Weeps;

        public State Current { get; private set; } = State.Wander;
        public bool SeesPlayer { get; private set; }
        public float Detection { get; private set; }
        public bool IsDown => Current == State.Down || Current == State.Rise;
        public bool Hunting => (Current == State.Chase || Current == State.Attack || Current == State.Scream || Current == State.DragOut) && !_preyIsNurse;

        // Counters read by the self-test.
        public int Blows { get; private set; }
        public int TimesShot { get; private set; }
        public int TimesDazzled { get; private set; }
        public int DoorBlows { get; private set; }
        public int SoundsHeard { get; private set; }

        public static bool AnyoneHunting { get { foreach (var i in All) if (i.Hunting) return true; return false; } }
        public static bool AnyoneSeesPlayer { get { foreach (var i in All) if (i.SeesPlayer) return true; return false; } }
        public static float MaxDetection
        {
            get
            {
                float m = 0f;
                foreach (var i in All) if (!i.IsDown) m = Mathf.Max(m, i.Hunting ? 1f : i.Detection);
                return m;
            }
        }
        public static float NearestDistance(Vector3 p)
        {
            float best = 999f;
            foreach (var i in All) if (!i.IsDown) best = Mathf.Min(best, Vector3.Distance(p, i.transform.position));
            return best;
        }

        private FirstPersonController _player;
        private InspectorAI _nurse;
        private bool _preyIsNurse;
        private Vector3 _lastKnown;
        private float _timer, _lost, _glare, _glareOkAt, _nextMoan, _stepAccum, _patience;
        private bool _struck;
        private Vector3 _lastPos;
        private DoorInteractable _door;
        private State _afterDoor;
        private float _nextBlow;
        private int _doorCount;
        private HidingSpot _spot;

        private static readonly int SpeedId = Animator.StringToHash("Speed");

        private void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
            SoundEmitter.OnSoundEmitted += OnSound;
        }

        private void OnDisable()
        {
            All.Remove(this);
            SoundEmitter.OnSoundEmitted -= OnSound;
        }

        private void Start()
        {
            _player = FindFirstObjectByType<FirstPersonController>();
            if (NavMesh.SamplePosition(transform.position, out var hit, 2f, NavMesh.AllAreas)) transform.position = hit.position;
            Agent.enabled = true;
            _lastPos = transform.position;
            _nextMoan = Time.time + Random.Range(4f, 10f);
            if (Current == State.Wander) Set(State.Stand, Random.Range(4f, 9f));
        }

        // ------------------------------------------------------------------ staging

        /// <summary>Where the face is, however bent over the rest of them may be.</summary>
        public Vector3 HeadAt
        {
            get
            {
                if (_head == null && Anim != null) _head = Anim.GetBoneTransform(HumanBodyBones.Head);
                return _head != null ? _head.position : transform.position + Vector3.up * 1.4f;
            }
        }
        private Transform _head;

        /// <summary>Put here with their back to the world, to stay until something happens.</summary>
        public void StandAt(Vector3 where, float yaw)
        {
            Warp(where);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Set(State.Stand, 30f);
        }

        /// <summary>Something over there is louder than anything here.</summary>
        public void DrawAway(Vector3 where)
        {
            if (IsDown || !Agent.enabled) return;
            _preyIsNurse = false;
            Detection = 0f;
            Set(State.Investigate);
            Play("Move");
            _patience = 20f;
            Agent.speed = StalkSpeed;
            Go(where);
        }

        /// <summary>Dressing the scene: somewhere else, with nothing made of it.</summary>
        public void PutAt(Vector3 where) => Warp(where);

        private void Warp(Vector3 where)
        {
            if (NavMesh.SamplePosition(where, out var hit, 1.5f, NavMesh.AllAreas)) where = hit.position;
            if (Agent.enabled) Agent.Warp(where); else transform.position = where;
            _lastPos = transform.position;
        }

        // ------------------------------------------------------------------ the loop

        private void Update()
        {
            if (_player == null || !Agent.enabled) return;
            var gm = GameManager.Instance;
            if (gm != null && (gm.IsOver || gm.IsDead || Talk.Active))
            {
                Agent.isStopped = true;
                Animate();
                return;
            }
            float dt = Time.deltaTime;
            Look(dt);

            switch (Current)
            {
                case State.Stand:
                    _timer -= dt;
                    if (_timer <= 0f) Wander();
                    break;
                case State.Wander:
                    if (Arrived(0.6f)) Set(State.Stand, Random.Range(3f, 8f));
                    break;
                case State.Investigate:
                    _patience -= dt;
                    if (Arrived(0.8f) || _patience <= 0f) Set(State.Search, 3.2f);
                    break;
                case State.Search:
                    _timer -= dt;
                    transform.Rotate(0f, Mathf.Sin(Time.time * 1.3f) * 55f * dt, 0f);
                    if (_timer <= 0f) Wander();
                    break;
                case State.Scream:
                    _timer -= dt;
                    FacePrey(dt, 7f);
                    if (_timer <= 0f) Chase();
                    break;
                case State.Chase: TickChase(dt); break;
                case State.Attack: TickAttack(dt); break;
                case State.Recover:
                    _timer -= dt;
                    if (_timer <= 0f) Chase();
                    break;
                case State.Cower:
                    _timer -= dt;
                    if (_timer <= 0f) { _preyIsNurse = false; Chase(); }
                    break;
                case State.Pound: TickPound(dt); break;
                case State.DragOut: TickDragOut(dt); break;
                case State.Down:
                    _timer -= dt;
                    if (_timer <= 0f) { Set(State.Rise, 2.6f); Play("Rise"); GameAudio.Instance?.PlayInfected(transform.position, false); }
                    break;
                case State.Rise:
                    _timer -= dt;
                    if (_timer <= 0f) Wander();
                    break;
            }

            Doors();
            Animate();
            Steps();
            if (!IsDown && Time.time > _nextMoan && Current != State.Attack)
            {
                _nextMoan = Time.time + (Current == State.Chase ? Random.Range(2.2f, 4f) : Random.Range(7f, 15f));
                GameAudio.Instance?.PlayInfected(Eye.position, Current == State.Chase);
            }
        }

        private void Set(State s, float seconds = 0f)
        {
            Current = s;
            _timer = seconds;
            bool moving = s == State.Wander || s == State.Investigate || s == State.Chase || s == State.DragOut;
            Agent.isStopped = !moving;
            if (!moving) { Agent.ResetPath(); Agent.velocity = Vector3.zero; }
        }

        private void Wander()
        {
            _preyIsNurse = false;
            Detection = 0f;
            Set(State.Wander);
            Play("Move");
            Agent.speed = WalkSpeed;
            if (Haunts == null || Haunts.Length == 0) { Set(State.Stand, 6f); return; }
            Go(Haunts[Random.Range(0, Haunts.Length)].position);
        }

        private void Go(Vector3 where)
        {
            if (NavMesh.SamplePosition(where, out var hit, 2f, NavMesh.AllAreas)) where = hit.position;
            Agent.isStopped = false;
            Agent.SetDestination(where);
        }

        private bool Arrived(float tolerance) => !Agent.pathPending && (!Agent.hasPath || Agent.remainingDistance <= tolerance);

        private void Play(string state, float fade = 0.2f)
        {
            if (Anim != null) Anim.CrossFadeInFixedTime(state, fade);
        }

        // ------------------------------------------------------------------ senses

        private bool Clear(Vector3 a, Vector3 b) => !Physics.Linecast(a, b, Occluders, QueryTriggerInteraction.Ignore);

        private void Look(float dt)
        {
            SeesPlayer = false;
            if (IsDown) { Detection = 0f; return; }
            Vector3 eye = Eye.position;
            Vector3 head = _player.PlayerCamera.transform.position;
            Vector3 to = head - eye;
            float dist = to.magnitude;
            float angle = Vector3.Angle(transform.forward, new Vector3(to.x, 0f, to.z));
            float vis = _player.CurrentVisibilityMultiplier;

            if (!_player.IsConcealed && !_player.IsDead)
            {
                bool hunting = Hunting;
                bool inView = hunting ? dist < 14f && angle < 120f
                    : dist < CloseRange || (angle < SightAngle && dist < SightRange * Mathf.Clamp(vis, 0.5f, 1.4f));
                SeesPlayer = inView && (Clear(eye, head) || Clear(eye, _player.transform.position + Vector3.up * 0.6f));
            }
            if (SeesPlayer)
            {
                _lastKnown = _player.transform.position;
                Detection = Mathf.Min(1f, Detection + dt * Mathf.Lerp(2.6f, 0.9f, dist / SightRange) * Mathf.Max(0.5f, vis));
            }
            else Detection = Mathf.Max(0f, Detection - dt * 0.35f);

            Glare(eye, head, dist, dt);

            bool busy = Current == State.Attack || Current == State.Recover || Current == State.Cower || Current == State.Scream || Current == State.DragOut;
            if (busy) return;
            if (Detection >= 1f && (!Hunting || Current == State.Pound))
            {
                if (Current == State.Pound && SeesPlayer == false) return;
                if (Current != State.Chase || _preyIsNurse) { _preyIsNurse = false; Notice(); }
                return;
            }
            // The nurse is as good as anyone, and she carries a light and makes a noise.
            if (Current == State.Chase || Current == State.Pound) return;
            if (_nurse == null || !_nurse.isActiveAndEnabled) _nurse = InspectorAI.All.Count > 0 ? InspectorAI.All[0] : null;
            if (_nurse != null)
            {
                Vector3 n = _nurse.transform.position + Vector3.up * 1.2f;
                if (Vector3.Distance(n, eye) < 5.5f && Clear(eye, n))
                {
                    _preyIsNurse = true;
                    _lastKnown = _nurse.transform.position;
                    Notice();
                }
            }
        }

        /// <summary>A torch held in their eyes. It buys one moment, and then nothing for a while.</summary>
        private void Glare(Vector3 eye, Vector3 head, float dist, float dt)
        {
            bool lit = _player.IsFlashlightOn && !_player.IsHiding && dist < 6.5f &&
                       Vector3.Angle(_player.PlayerCamera.transform.forward, eye - head) < 13f &&
                       Vector3.Angle(transform.forward, head - eye) < 85f && Clear(head, eye);
            _glare = lit ? _glare + dt : 0f;
            if (_glare < GlareTime || Time.time < _glareOkAt) return;
            if (Current == State.Attack && _struck) return;
            _glareOkAt = Time.time + CowerTime + GlareRest;
            TimesDazzled++;
            _lastKnown = _player.transform.position;
            Detection = 1f;
            Set(State.Cower, CowerTime);
            Play("Cower", 0.12f);
            GameAudio.Instance?.PlayInfected(eye, false);
        }

        private void OnSound(SoundEvent e)
        {
            if (!isActiveAndEnabled || e.Source == gameObject || !Agent.enabled || IsDown) return;
            if (Current != State.Stand && Current != State.Wander && Current != State.Investigate && Current != State.Search) return;
            // Their own kind beating on doors is not news; a gun is.
            if (e.Category == SoundCategory.InfectedNoise) return;
            if (!Hearing.CanHear(e.Position, e.Radius, Eye.position)) return;
            SoundsHeard++;
            Set(State.Investigate);
            Play("Move");
            Agent.speed = e.Category == SoundCategory.InspectorGunshot || e.Radius >= 12f ? Mathf.Lerp(StalkSpeed, RunSpeed, 0.5f) : StalkSpeed;
            _patience = 22f;
            _lastKnown = e.Position;
            Go(e.Position);
        }

        public void OnWatchedPlayerHide(HidingSpot spot)
        {
            if (!Hunting) return;
            _spot = spot;
            Set(State.DragOut);
            Agent.speed = RunSpeed;
            _struck = false;
            Go(spot.CheckPoint.position);
        }

        // ------------------------------------------------------------------ the hunt

        private Vector3 Prey => _preyIsNurse && _nurse != null ? _nurse.transform.position : _player.transform.position;

        private void FacePrey(float dt, float speed)
        {
            Vector3 d = (_preyIsNurse ? Prey : _lastKnown) - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), dt * speed);
        }

        private void Notice()
        {
            Set(State.Scream, 0.95f);
            Play("Scream", 0.15f);
            GameAudio.Instance?.PlayScream(Eye.position);
            SoundEmitter.Emit(transform.position, 15f, SoundCategory.InfectedNoise, gameObject);
            if (!_preyIsNurse) GameManager.Instance?.NotifySpotted();
        }

        private void Chase()
        {
            Set(State.Chase);
            Play("Move");
            Agent.speed = RunSpeed;
            _lost = 0f;
            Go(_preyIsNurse ? Prey : _lastKnown);
        }

        private void TickChase(float dt)
        {
            bool seen = _preyIsNurse ? _nurse != null && Clear(Eye.position, _nurse.transform.position + Vector3.up * 1.2f) : SeesPlayer;
            if (seen)
            {
                _lost = 0f;
                if (_preyIsNurse) _lastKnown = Prey;
                Go(_lastKnown);
                if (Vector3.Distance(transform.position, Prey) < Reach)
                {
                    _struck = false;
                    Set(State.Attack, WindUp + 0.55f);
                    Play("Attack", 0.1f);
                    GameAudio.Instance?.PlayInfected(Eye.position, true);
                }
                return;
            }
            _lost += dt;
            if (Arrived(0.8f) || _lost > 9f)
            {
                _preyIsNurse = false;
                Detection = 0.2f;
                Set(State.Search, 4f);
            }
        }

        private void TickAttack(float dt)
        {
            _timer -= dt;
            if (!_struck) FacePrey(dt, 6f);
            if (!_struck && _timer <= 0.55f)
            {
                _struck = true;
                Vector3 to = Prey - transform.position;
                to.y = 0f;
                if (to.magnitude < Reach + 0.35f && Vector3.Angle(transform.forward, to) < 70f)
                {
                    Blows++;
                    if (_preyIsNurse) _nurse.Grabbed(this);
                    else if (!_player.IsConcealed) _player.TakeDamage(Damage, "你被" + DisplayName + "扑倒了。", Eye.position);
                }
            }
            if (_timer <= 0f) { Set(State.Recover, AfterBlow); Play("Move"); }
        }

        private void TickDragOut(float dt)
        {
            if (_spot == null || !_player.IsHiding) { Chase(); return; }
            if (!Arrived(0.6f) && !_struck) return;
            if (!_struck)
            {
                _struck = true;
                Agent.isStopped = true;
                _timer = 0.7f;
                _spot.SetOpen(1f, true, 0.3f);
                GameAudio.Instance?.PlaySpotCheck(_spot.transform.position);
            }
            _timer -= dt;
            Vector3 d = _spot.transform.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), dt * 8f);
            if (_timer > 0f) return;
            _player.TakeDamage(Damage, "你被" + DisplayName + "从" + _spot.DisplayName + "里拖了出来。", transform.position);
            _spot = null;
            Set(State.Recover, AfterBlow + 0.5f);
            Play("Move");
        }

        /// <summary>She has put a round into them. They go down; they will not stay down.</summary>
        public void Shot(Vector3 from)
        {
            if (IsDown) return;
            TimesShot++;
            _door = null;
            Set(State.Down, DownTime);
            Play("Down", 0.12f);
            GameAudio.Instance?.PlayFall(transform.position);
            if (Weeps) GameAudio.Instance?.PlayWeeping(transform, DownTime - 1f);
        }

        // ------------------------------------------------------------------ doors

        private void Doors()
        {
            if (Current != State.Wander && Current != State.Investigate && Current != State.Chase && Current != State.DragOut) return;
            if (!Agent.hasPath) return;
            Vector3 a = transform.position, b = Agent.steeringTarget, dir = b - a;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            b = a + dir.normalized * Mathf.Min(dir.magnitude, 0.95f);
            foreach (var door in DoorInteractable.All)
            {
                if (door.IsOpen || (door.DoorwayCenter - a).sqrMagnitude > 4f) continue;
                if (!InspectorAI.SegmentsCross(a, b, door.JambA, door.JambB)) continue;
                if (Current == State.Wander) { Set(State.Stand, Random.Range(2f, 5f)); return; }
                _door = door;
                _afterDoor = Current;
                _doorCount = 0;
                _nextBlow = Time.time + 0.5f;
                Set(State.Pound);
                return;
            }
        }

        private void TickPound(float dt)
        {
            if (_door == null || _door.IsOpen) { Resume(); return; }
            Vector3 d = _door.DoorwayCenter - transform.position;
            d.y = 0f;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), dt * 8f);
            if (Time.time < _nextBlow) return;
            _nextBlow = Time.time + Random.Range(0.75f, 1.15f);
            _doorCount++;
            DoorBlows++;
            Play("Attack", 0.08f);
            _door.Shudder();
            GameAudio.Instance?.PlayBang(_door.transform.position);
            SoundEmitter.Emit(_door.transform.position, 14f, SoundCategory.InfectedNoise, gameObject);
            if (_doorCount < BlowsToBreakDoor) return;
            if (_door.Sturdy || !_door.OpenByEnemy(gameObject))
            {
                // It holds. After a while even they lose interest.
                _door = null;
                Detection = 0f;
                _preyIsNurse = false;
                Set(State.Search, 2.5f);
                Play("Move");
                return;
            }
            _door = null;
            Resume();
        }

        private void Resume()
        {
            _door = null;
            if (_afterDoor == State.Chase) { Chase(); return; }
            Set(State.Investigate);
            Play("Move");
            Agent.speed = StalkSpeed;
            _patience = 10f;
            Go(_lastKnown != Vector3.zero ? _lastKnown : transform.position + transform.forward * 2f);
        }

        // ------------------------------------------------------------------ body

        private void Animate()
        {
            if (Anim == null) return;
            Anim.SetFloat(SpeedId, Agent.isStopped ? 0f : Agent.velocity.magnitude, 0.1f, Time.deltaTime);
        }

        private void Steps()
        {
            float moved = Vector3.Distance(transform.position, _lastPos);
            _lastPos = transform.position;
            if (moved > 0.5f) return;
            _stepAccum += moved;
            if (_stepAccum < (Agent.velocity.magnitude > 2f ? 1.0f : 0.55f)) return;
            _stepAccum = 0f;
            GameAudio.Instance?.PlayBareStep(transform.position, Agent.velocity.magnitude > 2f);
        }
    }
}
