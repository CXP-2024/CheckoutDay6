using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CheckoutDay6
{
    /// <summary>
    /// The armed night inspector.
    ///
    /// Fairness rules this class is built around:
    ///  - He only knows where the player is while he can actually see them. After that he
    ///    works from the last place he saw or heard something.
    ///  - Hearing goes through <see cref="Hearing"/>, so walls and closed doors muffle noise.
    ///  - Before every shot he stops, shouts and holds a visible laser on the player for a
    ///    fixed time. Nothing interrupts that count except losing sight of the player, and
    ///    breaking line of sight before it ends makes the shot miss.
    ///  - A hiding spot is opened straight away only if he watched the player get in;
    ///    otherwise he checks the nearest few spots, in order, and then gives up.
    /// </summary>
    public class InspectorAI : MonoBehaviour
    {
        public enum State { Patrol, Investigate, LookAround, CheckSpot, Aim, Recover, Chase, Suppress, Steady, Held, Repair }

        public static readonly List<InspectorAI> All = new List<InspectorAI>();

        [Header("References")]
        public NavMeshAgent Agent;
        public Animator Anim;
        public AimRig Rig;
        public Transform Eye;
        public Light Torch;
        public Light MuzzleLight;
        public GunEffects Effects;
        public Transform[] PatrolPoints;

        [Header("Movement (m/s, matched to the animation clips)")]
        public float PatrolSpeed = 1.25f;
        public float InvestigateSpeed = 1.9f;
        public float ChaseSpeed = 4.0f;

        [Header("Sight")]
        public float ConeAngle = 32f;
        public float ConeRange = 15f;
        public float PeripheralAngle = 75f;
        public float PeripheralRange = 6f;
        public float CloseRange = 1.7f;
        public LayerMask Occluders = 1;

        [Header("Gun")]
        public float FirstAimTime = 1.4f;
        public float FollowUpAimTime = 1.0f;
        public float RecoverTime = 1.3f;
        public float ShotDamage = 50f;
        public float GunRange = 26f;
        public float StopAndAimRange = 13f;

        [Header("Search")]
        public int SpotsAfterNoise = 2;
        public int SpotsAfterChase = 3;
        public float SpotSearchRadius = 8f;
        public float FoundInSpotDamage = 40f;

        public State Current { get; private set; } = State.Patrol;
        public float Detection { get; private set; }
        public bool SeesPlayer { get; private set; }
        public Vector3 LastKnownPosition { get; private set; }
        public float AimProgress => Current == State.Aim ? 1f - Mathf.Clamp01(_stateTimer / Mathf.Max(0.01f, _aimDuration)) : 0f;
        public bool IsAlerted => Current == State.Aim || Current == State.Recover || Current == State.Chase;

        // Counters read by the self-test.
        public int ShotsFired { get; private set; }
        public int ShotsHit { get; private set; }
        public int SoundsHeard { get; private set; }
        public int SoundsIgnoredWhileAiming { get; private set; }
        public int SpotsChecked { get; private set; }
        public int DoorsOpened { get; private set; }
        public int GuestsShot { get; private set; }
        public int TimesGrabbed { get; private set; }
        public int Repairs { get; private set; }
        public float DistanceWalked { get; private set; }

        public static float MaxDetection
        {
            get
            {
                float m = 0f;
                for (int i = 0; i < All.Count; i++) m = Mathf.Max(m, All[i].IsAlerted ? 1f : All[i].Detection);
                return m;
            }
        }

        public static bool AnyoneAlerted
        {
            get
            {
                for (int i = 0; i < All.Count; i++) if (All[i].IsAlerted) return true;
                return false;
            }
        }

        public static bool AnyoneSeesPlayer
        {
            get
            {
                for (int i = 0; i < All.Count; i++) if (All[i].SeesPlayer) return true;
                return false;
            }
        }

        /// <summary>Distance from a point to the closest inspector, or a large number if there is none.</summary>
        public static float NearestDistance(Vector3 point)
        {
            float best = 999f;
            for (int i = 0; i < All.Count; i++) best = Mathf.Min(best, Vector3.Distance(point, All[i].transform.position));
            return best;
        }

        public static void NotifyPlayerHid(HidingSpot spot, bool seen)
        {
            if (!seen) return;
            for (int i = 0; i < All.Count; i++) All[i].OnWatchedPlayerHide(spot);
        }

        private FirstPersonController _player;
        private float _stateTimer;
        private float _aimDuration;
        private float _lostSightFor;
        private float _waitTimer;
        private int _patrolIndex;
        private int _patrolDir = 1;
        private bool _afterChase;
        private readonly List<HidingSpot> _spotQueue = new List<HidingSpot>();
        private HidingSpot _spot;
        private bool _spotReached;
        private float _investigateTimeout;
        private float _nextBarkAt;
        private InfectedAI _foe;
        private float _unawareUntil, _repairAt = -1f, _foeLost;
        private float _stepAccum;
        private float _doorPause;
        private float _muzzleUntil;
        private Vector3 _lastPos;
        private Vector3 _lastSeenVelocity;
        private float _torchPitch;
        private bool _suspicionRaised;
        private bool _spotOpened;
        private bool _walkedToBody;

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int LookId = Animator.StringToHash("Look");
        private static readonly int TryDoorId = Animator.StringToHash("TryDoor");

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
            if (Agent == null) Agent = GetComponent<NavMeshAgent>();
            // The agent is saved disabled: the baked NavMesh is only registered once the
            // scene's loader has run, and an agent enabled before that never binds to it.
            if (NavMesh.SamplePosition(transform.position, out var hit, 3f, NavMesh.AllAreas))
                transform.position = hit.position;
            Agent.enabled = true;
            Agent.updateRotation = true;
            _lastPos = transform.position;
            LastKnownPosition = transform.position;
            if (MuzzleLight != null) MuzzleLight.enabled = false;
            EnterPatrol(false);
        }

        private void Update()
        {
            if (_player == null || Agent == null || !Agent.enabled) return;
            var gm = GameManager.Instance;
            if (gm != null && (gm.IsOver || gm.IsDead))
            {
                // It is over. If he shot them he lowers the gun and walks up to look.
                if (gm.IsDead && !_walkedToBody && gm.DeathAge > 0.7f && IsAlerted)
                {
                    _walkedToBody = true;
                    Agent.updateRotation = true;
                    Agent.speed = PatrolSpeed;
                    Agent.stoppingDistance = 1.5f;
                    SetDestination(_player.transform.position);
                }
                else if (!gm.IsDead || !_walkedToBody)
                {
                    Agent.isStopped = true;
                }
                if (Rig != null) Rig.Weight = 0f;
                if (MuzzleLight != null && MuzzleLight.enabled && Time.time > _muzzleUntil) MuzzleLight.enabled = false;
                UpdateAnimation();
                UpdateFootsteps();
                return;
            }

            if (Talk.Active)
            {
                Agent.isStopped = true;
                UpdateAnimation();
                return;
            }

            float dt = Time.deltaTime;
            UpdateSight(dt);
            WatchForGuests();

            switch (Current)
            {
                case State.Suppress: TickSuppress(dt); break;
                case State.Steady: TickSteady(dt); break;
                case State.Held: TickHeld(dt); break;
                case State.Repair: TickRepair(dt); break;
                case State.Patrol: TickPatrol(dt); break;
                case State.Investigate: TickInvestigate(dt); break;
                case State.LookAround: TickLookAround(dt); break;
                case State.CheckSpot: TickCheckSpot(dt); break;
                case State.Aim: TickAim(dt); break;
                case State.Recover: TickRecover(dt); break;
                case State.Chase: TickChase(dt); break;
            }

            UpdateDoors(dt);
            UpdateAnimation();
            UpdateFootsteps();
            UpdateTorchAndAim(dt);
        }

        // ------------------------------------------------------------------ senses

        private bool Clear(Vector3 from, Vector3 to)
        {
            return !Physics.Linecast(from, to, Occluders, QueryTriggerInteraction.Ignore);
        }

        private void UpdateSight(float dt)
        {
            bool visibleTarget = !_player.IsDead && !_player.IsConcealed;
            Vector3 eye = Eye != null ? Eye.position : transform.position + Vector3.up * 1.65f;
            Vector3 head = _player.PlayerCamera != null ? _player.PlayerCamera.transform.position : _player.transform.position + Vector3.up * 1.6f;
            Vector3 chest = _player.transform.position + Vector3.up * (_player.IsCrouching ? 0.5f : 1.0f);

            Vector3 to = head - eye;
            float dist = to.magnitude;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float angle = flat.sqrMagnitude > 1e-4f ? Vector3.Angle(transform.forward, flat) : 0f;
            float vis = _player.CurrentVisibilityMultiplier;

            bool inView = false;
            float rate = 0f;
            if (IsAlerted)
            {
                // Once he is on to the player he keeps track of them much more easily.
                inView = dist < 24f && angle < 110f;
                rate = 4f;
            }
            else if (dist < CloseRange && angle < 135f)
            {
                inView = true;
                rate = 5f;
            }
            else if (angle < ConeAngle && dist < ConeRange * Mathf.Clamp(vis, 0.6f, 1.3f))
            {
                inView = true;
                rate = Mathf.Lerp(3.2f, 0.75f, dist / ConeRange) * vis;
            }
            else if (angle < PeripheralAngle && dist < PeripheralRange * vis)
            {
                inView = true;
                rate = 1.1f * vis;
            }

            SeesPlayer = visibleTarget && inView && Time.time > _unawareUntil && (Clear(eye, head) || Clear(eye, chest));

            if (SeesPlayer)
            {
                Detection = Mathf.Min(1f, Detection + rate * dt);
                LastKnownPosition = _player.transform.position;
                _lastSeenVelocity = _player.Velocity;
            }
            else
            {
                Detection = Mathf.Max(0f, Detection - (IsAlerted ? 0.15f : 0.4f) * dt);
                if (Detection < 0.2f) _suspicionRaised = false;
            }

            if (IsAlerted || Busy) return;

            if (Detection >= 1f)
            {
                Spot();
            }
            else if (Detection > 0.5f && !_suspicionRaised && (Current == State.Patrol || Current == State.LookAround))
            {
                // Half a glimpse: walk over for a closer look instead of opening fire.
                _suspicionRaised = true;
                Bark("……那边是哪位？");
                BeginInvestigate(LastKnownPosition, InvestigateSpeed, false);
            }
        }

        private void OnSound(SoundEvent e)
        {
            if (!isActiveAndEnabled || e.Source == gameObject || Agent == null || !Agent.enabled) return;
            Vector3 ear = Eye != null ? Eye.position : transform.position + Vector3.up * 1.6f;
            if (Time.time < _drawnUntil) return;
            if (!Hearing.CanHear(e.Position, e.Radius, ear)) return;

            if (Busy) return;
            // Nothing he hears interrupts an aim that has already started.
            if (Current == State.Aim || Current == State.Recover)
            {
                SoundsIgnoredWhileAiming++;
                return;
            }
            SoundsHeard++;

            if (Current == State.Chase)
            {
                // Mid-chase a noise only matters if he has lost the player.
                if (!SeesPlayer && IsPlayerNoise(e.Category))
                {
                    LastKnownPosition = e.Position;
                    SetDestination(e.Position);
                }
                return;
            }

            if (Current == State.CheckSpot && _spotReached) return;

            bool loud = e.Category == SoundCategory.InfectedNoise || e.Radius >= 10f;
            if (Current == State.Patrol || Current == State.LookAround) Bark(loud ? "……什么动静？" : "……谁还没睡？");
            LastKnownPosition = e.Position;
            BeginInvestigate(e.Position, loud ? InvestigateSpeed * 1.25f : InvestigateSpeed, false);
        }

        private static bool IsPlayerNoise(SoundCategory c)
        {
            return c == SoundCategory.PlayerFootstep || c == SoundCategory.PlayerDoorOrProp || c == SoundCategory.PlayerHiding;
        }

        private void OnWatchedPlayerHide(HidingSpot spot)
        {
            if (!SeesPlayer && !IsAlerted) return;
            _spotQueue.Clear();
            _afterChase = true;
            Bark("出来吧。我看见你了。");
            BeginCheckSpot(spot);
        }

        // ------------------------------------------------------------------ states

        private void SetState(State s)
        {
            Current = s;
            bool aiming = s == State.Aim || s == State.Recover || s == State.Suppress || s == State.Steady || s == State.Held;
            Agent.updateRotation = !aiming;
            if (aiming)
            {
                Agent.isStopped = true;
                Agent.velocity = Vector3.zero;
            }
            else
            {
                Agent.isStopped = false;
            }
        }

        private void EnterPatrol(bool announce)
        {
            if (announce) Bark(_afterChase ? "……跑不远的。" : "……没人。");
            _afterChase = false;
            _spotQueue.Clear();
            _spot = null;
            SetState(State.Patrol);
            Agent.speed = PatrolSpeed;
            _waitTimer = 0f;
            // The lights are still out: that comes before the rounds.
            if (PowerGrid.Instance != null && PowerGrid.Instance.IsCut && _repairAt >= 0f) { BeginRepair(); return; }
            if (PatrolPoints == null || PatrolPoints.Length == 0) return;

            float best = float.MaxValue;
            for (int i = 0; i < PatrolPoints.Length; i++)
            {
                float d = (PatrolPoints[i].position - transform.position).sqrMagnitude;
                if (d < best) { best = d; _patrolIndex = i; }
            }
            SetDestination(PatrolPoints[_patrolIndex].position);
        }

        private void TickPatrol(float dt)
        {
            if (PatrolPoints == null || PatrolPoints.Length == 0) return;
            if (_waitTimer > 0f)
            {
                _waitTimer -= dt;
                if (_waitTimer <= 0f) SetDestination(PatrolPoints[_patrolIndex].position);
                return;
            }
            if (Arrived(0.45f))
            {
                // Stop at every other point; now and then turn round and walk the loop backwards.
                bool pause = _patrolIndex % 2 == 0;
                if (Random.value < 0.18f) _patrolDir = -_patrolDir;
                _patrolIndex = (_patrolIndex + _patrolDir + PatrolPoints.Length) % PatrolPoints.Length;
                if (pause)
                {
                    _waitTimer = Random.Range(2.2f, 3.6f);
                    Agent.ResetPath();
                    if (Anim != null) Anim.SetTrigger(LookId);
                }
                else
                {
                    SetDestination(PatrolPoints[_patrolIndex].position);
                }
            }
        }

        public void BeginInvestigate(Vector3 where, float speed, bool afterChase)
        {
            _afterChase = afterChase;
            SetState(State.Investigate);
            Agent.speed = speed;
            _investigateTimeout = 16f;
            SetDestination(where);
        }

        private void TickInvestigate(float dt)
        {
            _investigateTimeout -= dt;
            // Called away for good: she does not settle for half the way there.
            if (Time.time < _drawnUntil && _investigateTimeout > 0f && Vector3.Distance(transform.position, _drawnTo) > 2.5f)
            {
                if (!Agent.pathPending && (!Agent.hasPath || Agent.remainingDistance < 0.7f)) SetDestination(_drawnTo);
                return;
            }
            if (Arrived(0.7f) || _investigateTimeout <= 0f)
            {
                BuildSpotQueue(transform.position, _afterChase ? SpotsAfterChase : SpotsAfterNoise);
                BeginLookAround(_afterChase ? 2.0f : 2.8f);
            }
        }

        private void BeginLookAround(float seconds)
        {
            SetState(State.LookAround);
            Agent.ResetPath();
            _stateTimer = seconds;
            if (Anim != null) Anim.SetTrigger(LookId);
        }

        private void TickLookAround(float dt)
        {
            _stateTimer -= dt;
            if (_stateTimer > 0f) return;
            NextSpotOrPatrol();
        }

        private void NextSpotOrPatrol()
        {
            if (_spotQueue.Count > 0)
            {
                var next = _spotQueue[0];
                _spotQueue.RemoveAt(0);
                BeginCheckSpot(next);
            }
            else
            {
                EnterPatrol(true);
            }
        }

        private void BuildSpotQueue(Vector3 around, int max)
        {
            _spotQueue.Clear();
            var candidates = new List<HidingSpot>();
            foreach (var s in HidingSpot.AllSpots)
            {
                if (s == null) continue;
                if ((s.transform.position - around).sqrMagnitude <= SpotSearchRadius * SpotSearchRadius) candidates.Add(s);
            }
            candidates.Sort((a, b) =>
                (a.transform.position - around).sqrMagnitude.CompareTo((b.transform.position - around).sqrMagnitude));
            for (int i = 0; i < candidates.Count && i < max; i++) _spotQueue.Add(candidates[i]);
        }

        private void BeginCheckSpot(HidingSpot spot)
        {
            _spot = spot;
            _spotReached = false;
            _spotOpened = false;
            SetState(State.CheckSpot);
            Agent.speed = InvestigateSpeed;
            _investigateTimeout = 12f;
            Vector3 stand = spot.CheckPoint != null ? spot.CheckPoint.position : spot.transform.position;
            SetDestination(stand);
        }

        private void TickCheckSpot(float dt)
        {
            if (_spot == null) { NextSpotOrPatrol(); return; }

            if (!_spotReached)
            {
                _investigateTimeout -= dt;
                if (Arrived(0.6f) || _investigateTimeout <= 0f)
                {
                    _spotReached = true;
                    _stateTimer = 1.4f;
                    Agent.ResetPath();
                    if (Anim != null) Anim.SetTrigger(TryDoorId);
                    GameAudio.Instance?.PlaySpotCheck(_spot.transform.position);
                }
                return;
            }

            FaceTowards(_spot.transform.position, dt, 6f);
            _stateTimer -= dt;
            // His hand reaches the door about half a second in; that is when it swings.
            if (!_spotOpened && _stateTimer < 0.85f)
            {
                _spotOpened = true;
                _spot.SetOpen(1f, true, 0.45f);
            }
            if (_stateTimer > 0f) return;

            SpotsChecked++;
            var checkedSpot = _spot;
            _spot = null;
            if (checkedSpot.IsOccupied && _player.IsHiding && _player.CurrentHidingSpot == checkedSpot)
            {
                Bark("出来。");
                _player.TakeDamage(FoundInSpotDamage, "你被夜班护士从" + checkedSpot.DisplayName + "里拖了出来。", transform.position);
                GameManager.Instance?.NotifySpotted();
                Detection = 1f;
                LastKnownPosition = _player.transform.position;
                // A beat to run before he raises the gun.
                SetState(State.Recover);
                _stateTimer = RecoverTime + 0.5f;
                return;
            }
            // Nothing. He lets it swing shut and moves on.
            checkedSpot.SetOpen(0f, true, 0.6f);
            NextSpotOrPatrol();
        }

        private void Spot()
        {
            GameManager.Instance?.NotifySpotted();
            Bark("站住。别动。", true);
            BeginAim(FirstAimTime);
        }

        private void BeginAim(float seconds)
        {
            SetState(State.Aim);
            _aimDuration = seconds;
            _stateTimer = seconds;
            _lostSightFor = 0f;
            GameAudio.Instance?.PlayGunCock(transform.position);
        }

        private void TickAim(float dt)
        {
            FaceTowards(LastKnownPosition, dt, 9f);
            if (SeesPlayer) _lostSightFor = 0f;
            else _lostSightFor += dt;

            // The player broke line of sight: no shot, go after them.
            if (_lostSightFor > 0.35f)
            {
                BeginChase();
                return;
            }

            _stateTimer -= dt;
            if (_stateTimer <= 0f) Fire();
        }

        private void Fire()
        {
            ShotsFired++;
            Vector3 muzzle = Rig != null && Rig.Muzzle != null ? Rig.Muzzle.position : transform.position + Vector3.up * 1.4f;
            GameAudio.Instance?.PlayGunshot(muzzle);
            SoundEmitter.Emit(transform.position, 34f, SoundCategory.InspectorGunshot, gameObject);
            if (MuzzleLight != null)
            {
                MuzzleLight.enabled = true;
                _muzzleUntil = Time.time + 0.05f;
            }

            float dist = Vector3.Distance(transform.position, _player.transform.position);
            bool hit = SeesPlayer && dist <= GunRange;
            Vector3 aimPoint = hit
                ? _player.transform.position + Vector3.up * (_player.IsCrouching ? 0.6f : 1.15f)
                : LastKnownPosition + Vector3.up * 1.15f;
            if (Rig != null) Rig.Kick();
            if (Effects != null) Effects.Fire(muzzle, aimPoint, hit, Occluders);
            if (hit)
            {
                ShotsHit++;
                GameManager.Instance?.NotifyShot();
                _player.TakeDamage(ShotDamage, "你被夜班护士开枪击中了。", muzzle);
            }

            SetState(State.Recover);
            _stateTimer = RecoverTime;
        }

        private void TickRecover(float dt)
        {
            if (SeesPlayer) FaceTowards(LastKnownPosition, dt, 6f);
            _stateTimer -= dt;
            if (_stateTimer > 0f) return;
            if (_player.IsDead) { EnterPatrol(false); return; }
            if (SeesPlayer) BeginAim(FollowUpAimTime);
            else BeginChase();
        }

        private void BeginChase()
        {
            _afterChase = true;
            SetState(State.Chase);
            Agent.speed = ChaseSpeed;
            _investigateTimeout = 14f;
            // Head for where the player was going, not just where they were.
            Vector3 guess = LastKnownPosition + Vector3.ClampMagnitude(new Vector3(_lastSeenVelocity.x, 0f, _lastSeenVelocity.z) * 0.7f, 3f);
            SetDestination(guess);
        }

        private void TickChase(float dt)
        {
            if (SeesPlayer)
            {
                float dist = Vector3.Distance(transform.position, _player.transform.position);
                if (dist <= StopAndAimRange)
                {
                    BeginAim(FollowUpAimTime);
                    return;
                }
                SetDestination(LastKnownPosition);
                _investigateTimeout = 14f;
                return;
            }

            _investigateTimeout -= dt;
            if (Arrived(0.8f) || _investigateTimeout <= 0f)
            {
                Detection = 0.3f;
                BuildSpotQueue(transform.position, SpotsAfterChase);
                BeginLookAround(2.0f);
            }
        }

        // ------------------------------------------------------------------ the guests, and the lights

        /// <summary>Taken up with something other than the player.</summary>
        private bool Busy => Current == State.Suppress || Current == State.Steady || Current == State.Held;

        /// <summary>Staging: put her here, going about her round.</summary>
        public void PutAt(Vector3 where, float yaw)
        {
            if (NavMesh.SamplePosition(where, out var hit, 1.5f, NavMesh.AllAreas)) where = hit.position;
            if (Agent.enabled) Agent.Warp(where); else transform.position = where;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _lastPos = transform.position;
        }

        /// <summary>Her mind is elsewhere: she does not take the player in for this long.</summary>
        public void Unaware(float seconds) => _unawareUntil = Time.time + seconds;

        private float _drawnUntil = -1f;
        private Vector3 _drawnTo;
        public int TimesDrawnAway { get; private set; }

        /// <summary>
        /// Somebody has called her off, loudly and on purpose: she lowers the gun and goes, and
        /// for that long nothing the player does brings her back.
        /// </summary>
        public void DrawAway(Vector3 where, float seconds)
        {
            TimesDrawnAway++;
            _drawnUntil = Time.time + seconds;
            _drawnTo = where;
            Unaware(seconds);
            SeesPlayer = false;
            Detection = 0f;
            _suspicionRaised = false;
            _spotQueue.Clear();
            _spot = null;
            _doorPause = 0f;
            _repairAt = -1f;
            BeginInvestigate(where, ChaseSpeed * 0.85f, false);
            _investigateTimeout = seconds + 14f;
        }

        private void WatchForGuests()
        {
            if (Busy || Current == State.Aim || InfectedAI.All.Count == 0) return;
            Vector3 eye = Eye != null ? Eye.position : transform.position + Vector3.up * 1.6f;
            InfectedAI near = null;
            float best = SeesPlayer && IsAlerted ? Vector3.Distance(transform.position, _player.transform.position) : 12f;
            for (int i = 0; i < InfectedAI.All.Count; i++)
            {
                var g = InfectedAI.All[i];
                if (g.IsDown) continue;
                Vector3 to = g.transform.position + Vector3.up * 1.2f - eye;
                if (to.magnitude > best) continue;
                if (to.magnitude > 2.4f && Vector3.Angle(transform.forward, new Vector3(to.x, 0f, to.z)) > 62f) continue;
                if (!Clear(eye, eye + to)) continue;
                best = to.magnitude;
                near = g;
            }
            if (near == null) return;
            _foe = near;
            Bark(near.Id == "lin" ? "林女士。请回房间。" : "这位先生。请回房间。", true);
            SetState(State.Suppress);
            _stateTimer = _aimDuration = 1.25f;
            _foeLost = 0f;
            GameAudio.Instance?.PlayGunCock(transform.position);
        }

        private void TickSuppress(float dt)
        {
            if (_foe == null || _foe.IsDown) { AfterGuest(); return; }
            Vector3 chest = _foe.transform.position + Vector3.up * 1.2f;
            FaceTowards(_foe.transform.position, dt, 10f);
            _foeLost = Clear(Eye.position, chest) ? 0f : _foeLost + dt;
            if (_foeLost > 0.6f)
            {
                BeginInvestigate(_foe.transform.position, InvestigateSpeed, false);
                return;
            }
            _stateTimer -= dt;
            if (_stateTimer > 0f) return;

            ShotsFired++;
            GuestsShot++;
            Vector3 muzzle = Rig != null && Rig.Muzzle != null ? Rig.Muzzle.position : transform.position + Vector3.up * 1.4f;
            GameAudio.Instance?.PlayGunshot(muzzle);
            if (MuzzleLight != null) { MuzzleLight.enabled = true; _muzzleUntil = Time.time + 0.05f; }
            if (Rig != null) Rig.Kick();
            if (Effects != null) Effects.Fire(muzzle, chest, true, Occluders);
            _foe.Shot(muzzle);
            SoundEmitter.Emit(transform.position, 34f, SoundCategory.InspectorGunshot, gameObject);
            SetState(State.Steady);
            _stateTimer = 2.4f;
        }

        private void TickSteady(float dt)
        {
            _stateTimer -= dt;
            if (_stateTimer <= 0f) AfterGuest();
        }

        private void AfterGuest()
        {
            _foe = null;
            Bark("各位住客，请不要惊慌。");
            EnterPatrol(false);
        }

        /// <summary>One of them has got hold of her. The torch goes wild; then she is angry.</summary>
        public void Grabbed(InfectedAI by)
        {
            TimesGrabbed++;
            _foe = by;
            SetState(State.Held);
            _stateTimer = 1.5f;
            GameAudio.Instance?.PlayHurtAt(transform.position);
        }

        private void TickHeld(float dt)
        {
            transform.Rotate(0f, Mathf.Sin(Time.time * 9f) * 160f * dt, 0f);
            _stateTimer -= dt;
            if (_stateTimer > 0f) return;
            SetState(State.Suppress);
            _stateTimer = _aimDuration = 0.55f;
            _foeLost = 0f;
        }

        public void OnPowerCut()
        {
            _repairAt = Time.time;
            if (IsAlerted || Busy) return;
            Bark("……又跳闸。", true);
            BeginRepair();
        }

        private bool _atBox;

        private void BeginRepair()
        {
            var grid = PowerGrid.Instance;
            if (grid == null || grid.RepairPoint == null) return;
            SetState(State.Repair);
            _atBox = false;
            Agent.speed = InvestigateSpeed;
            SetDestination(grid.RepairPoint.position);
        }

        private void TickRepair(float dt)
        {
            var grid = PowerGrid.Instance;
            if (grid == null || !grid.IsCut) { _repairAt = -1f; EnterPatrol(false); return; }
            if (!_atBox)
            {
                if (!Arrived(0.5f)) return;
                if (Vector3.Distance(transform.position, grid.RepairPoint.position) > 1.6f) { SetDestination(grid.RepairPoint.position); return; }
                _atBox = true;
                _stateTimer = grid.RepairSeconds;
                Agent.ResetPath();
                if (Anim != null) Anim.SetTrigger(TryDoorId);
                return;
            }
            if (grid.Box != null) FaceTowards(grid.Box.position, dt, 6f);
            _stateTimer -= dt;
            if (_stateTimer > 0f) return;
            Repairs++;
            _repairAt = -1f;
            grid.Restore();
            EnterPatrol(false);
        }

        // ------------------------------------------------------------------ helpers

        private void SetDestination(Vector3 where)
        {
            if (NavMesh.SamplePosition(where, out var hit, 2.5f, NavMesh.AllAreas)) where = hit.position;
            Agent.isStopped = false;
            Agent.SetDestination(where);
        }

        private bool Arrived(float tolerance)
        {
            if (Agent.pathPending) return false;
            if (!Agent.hasPath) return true;
            return Agent.remainingDistance <= Mathf.Max(tolerance, Agent.stoppingDistance);
        }

        private void FaceTowards(Vector3 point, float dt, float speed)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), dt * speed);
        }

        private void Bark(string text, bool force = false)
        {
            if (!force && Time.time < _nextBarkAt) return;
            _nextBarkAt = Time.time + 5f;
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (force) gm.SayNow("夜班护士", text, 2.4f);
            else gm.Say("夜班护士", text, 2.4f);
        }

        /// <summary>Opens any closed door the current path is about to pass through.</summary>
        private void UpdateDoors(float dt)
        {
            if (_doorPause > 0f)
            {
                _doorPause -= dt;
                if (_doorPause <= 0f && Current != State.Aim && Current != State.Recover && !Busy) Agent.isStopped = false;
                return;
            }
            if (!Agent.hasPath || Agent.isStopped) return;

            Vector3 a = transform.position;
            Vector3 b = Agent.steeringTarget;
            Vector3 dir = b - a;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            b = a + dir.normalized * Mathf.Min(dir.magnitude, 1.5f);

            var doors = DoorInteractable.All;
            for (int i = 0; i < doors.Count; i++)
            {
                var door = doors[i];
                if (door.IsOpen) continue;
                if ((door.DoorwayCenter - a).sqrMagnitude > 9f) continue;
                if (!SegmentsCross(a, b, door.JambA, door.JambB)) continue;
                if (door.OpenByEnemy(gameObject))
                {
                    DoorsOpened++;
                    Agent.isStopped = true;
                    _doorPause = 0.55f;
                }
                else
                {
                    // Sealed: nothing behind it for him. Give up on this target.
                    Agent.ResetPath();
                }
                return;
            }
        }

        public static bool SegmentsCross(Vector3 p1, Vector3 p2, Vector3 q1, Vector3 q2)
        {
            float d1 = Side(q1, q2, p1), d2 = Side(q1, q2, p2);
            float d3 = Side(p1, p2, q1), d4 = Side(p1, p2, q2);
            return d1 * d2 < 0f && d3 * d4 < 0f;
        }

        private static float Side(Vector3 a, Vector3 b, Vector3 p)
        {
            return (b.x - a.x) * (p.z - a.z) - (b.z - a.z) * (p.x - a.x);
        }

        private void UpdateAnimation()
        {
            if (Anim == null) return;
            float speed = Agent.enabled && !Agent.isStopped ? Agent.velocity.magnitude : 0f;
            Anim.SetFloat(SpeedId, speed, 0.12f, Time.deltaTime);
        }

        private void UpdateFootsteps()
        {
            float moved = Vector3.Distance(transform.position, _lastPos);
            _lastPos = transform.position;
            DistanceWalked += moved;
            _stepAccum += moved;
            float stride = Current == State.Chase ? 1.05f : 0.72f;
            if (_stepAccum >= stride)
            {
                _stepAccum = 0f;
                GameAudio.Instance?.PlayHeavyStep(transform.position, Current == State.Chase ? 0.9f : 0.6f);
            }
        }

        private void UpdateTorchAndAim(float dt)
        {
            bool atGuest = Current == State.Suppress || (Current == State.Steady && _foe != null && !_foe.IsDown);
            bool aiming = atGuest || Current == State.Aim || (Current == State.Recover && SeesPlayer);
            Vector3 target = atGuest && _foe != null ? _foe.transform.position + Vector3.up * 1.15f
                : LastKnownPosition + Vector3.up * (_player.IsCrouching ? 0.6f : 1.15f);

            if (Rig != null)
            {
                Rig.Weight = aiming ? 1f : 0f;
                Rig.TargetPosition = target;
            }

            if (Torch != null)
            {
                float wantPitch = 12f;
                if (IsAlerted || atGuest)
                {
                    Vector3 to = target - Torch.transform.position;
                    wantPitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                }
                _torchPitch = Mathf.Lerp(_torchPitch, wantPitch, dt * 6f);
                Torch.transform.localRotation = Quaternion.Euler(_torchPitch, 0f, 0f);
            }

            if (MuzzleLight != null && MuzzleLight.enabled && Time.time > _muzzleUntil) MuzzleLight.enabled = false;
        }
    }
}
