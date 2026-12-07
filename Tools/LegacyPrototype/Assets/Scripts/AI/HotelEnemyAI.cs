using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CheckoutDay6
{
    public enum EnemyRole
    {
        Inspector,
        Infected
    }

    public enum EnemyState
    {
        Patrol,
        InvestigateSound,
        Chase,
        SearchLastKnown,
        CheckHidingSpot,
        AimAndShoot,
        EngageInfected,
        Stunned
    }

    /// <summary>
    /// Fair, clue-driven hotel enemy AI supporting both Armed Inspector and Nighttime Infected Guest.
    /// Never sees through walls, responds to acoustic events, searches hiding spots logically,
    /// and supports three-way interaction (gunshots attract Infected; Inspector shoots nearby Infected).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class HotelEnemyAI : MonoBehaviour
    {
        public static readonly List<HotelEnemyAI> ActiveEnemies = new List<HotelEnemyAI>();

        [Header("Role")]
        public EnemyRole Role = EnemyRole.Inspector;
        public string DisplayName = "持枪检查员";

        [Header("Movement Speeds")]
        public float PatrolSpeed = 2.4f;
        public float InvestigateSpeed = 3.2f;
        public float ChaseSpeed = 4.6f;

        [Header("Vision")]
        public float BaseSightRange = 13f;
        public float FieldOfView = 105f;
        public float EyeHeight = 1.55f;

        [Header("Hearing")]
        public float HearingMultiplier = 1.0f;

        [Header("Combat")]
        public float AttackRange = 1.85f;
        public float ShootRange = 11.5f;
        public float AimTelegraphDuration = 1.15f;
        public float AttackDamage = 40f;
        public float AttackCooldown = 2.0f;

        [Header("Patrol")]
        public Transform[] Waypoints;
        public Light EnemyFlashlight;

        public EnemyState CurrentState { get; private set; } = EnemyState.Patrol;
        public bool CanSeePlayerNow { get; private set; }

        private NavMeshAgent _agent;
        private FirstPersonController _player;
        private int _waypointIndex;
        private Vector3 _investigatePos;
        private Vector3 _lastKnownPlayerPos;
        private float _stateTimer;
        private float _aimTimer;
        private float _attackCooldownTimer;
        private float _stepTimer;
        private float _doorCheckTimer;
        private HidingSpot _targetHidingSpot;
        private readonly Queue<HidingSpot> _candidateHidingSpots = new Queue<HidingSpot>();
        private HotelEnemyAI _targetInfected;
        private Vector3 _spawnPos;
        private Quaternion _spawnRot;
        private bool _hasRecordedSpawn;

        private void RecordSpawnIfNeeded()
        {
            if (!_hasRecordedSpawn)
            {
                _spawnPos = transform.position;
                _spawnRot = transform.rotation;
                _hasRecordedSpawn = true;
            }
        }

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            RecordSpawnIfNeeded();
        }

        private void OnEnable()
        {
            RuntimeNavMeshBaker.EnsureBaked();
            if (!ActiveEnemies.Contains(this)) ActiveEnemies.Add(this);
            SoundEmitter.OnSoundEmitted += HandleSoundEvent;
            _player = FindAnyObjectByType<FirstPersonController>();
            ResetToPatrol();
        }

        private void OnDisable()
        {
            ActiveEnemies.Remove(this);
            SoundEmitter.OnSoundEmitted -= HandleSoundEvent;
            if (Role == EnemyRole.Inspector)
                GameManager.Instance?.SetAimWarning(false, 0f);
        }

        public static bool WasPlayerSeenByAnyEnemy(Vector3 playerPos)
        {
            foreach (var e in ActiveEnemies)
            {
                if (e == null || !e.isActiveAndEnabled) continue;
                if (e.CanSeePlayerNow || e.CurrentState == EnemyState.Chase || e.CurrentState == EnemyState.AimAndShoot)
                {
                    if (Vector3.Distance(e.transform.position, playerPos) <= e.BaseSightRange * 1.25f)
                        return true;
                }
            }
            return false;
        }

        public static float GetClosestDanger01(Vector3 playerPos)
        {
            float best = 0f;
            foreach (var e in ActiveEnemies)
            {
                if (e == null || !e.isActiveAndEnabled) continue;
                float d = Vector3.Distance(e.transform.position, playerPos);
                float proximity = Mathf.Clamp01(1f - (d / 16f));
                if (e.CurrentState == EnemyState.Chase || e.CurrentState == EnemyState.AimAndShoot)
                    proximity = Mathf.Max(proximity, 0.78f);
                if (proximity > best) best = proximity;
            }
            return best;
        }

        public void ResetToSpawn()
        {
            RecordSpawnIfNeeded();
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.Warp(_spawnPos);
            }
            else
            {
                transform.position = _spawnPos;
            }
            transform.rotation = _spawnRot;
            ResetToPatrol();
        }

        private void ResetToPatrol()
        {
            CurrentState = EnemyState.Patrol;
            CanSeePlayerNow = false;
            _targetHidingSpot = null;
            _candidateHidingSpots.Clear();
            _aimTimer = 0f;
            _stateTimer = 0f;
            if (_agent != null && _agent.isOnNavMesh)
            {
                _agent.isStopped = false;
                _agent.speed = PatrolSpeed;
                MoveToCurrentWaypoint();
            }
        }

        public void Stun(float duration)
        {
            CurrentState = EnemyState.Stunned;
            _stateTimer = duration;
            if (_agent.isOnNavMesh) _agent.isStopped = true;
            if (Role == EnemyRole.Inspector) GameManager.Instance?.SetAimWarning(false, 0f);
        }

        private void Update()
        {
            if (_player == null) _player = FindAnyObjectByType<FirstPersonController>();
            var gm = GameManager.Instance;
            if (gm != null && (gm.IsReadingNote || gm.IsEnded || (_player != null && _player.IsDead)))
            {
                if (_agent.isOnNavMesh) _agent.isStopped = true;
                return;
            }

            if (!_agent.isOnNavMesh) return;

            if (_attackCooldownTimer > 0f) _attackCooldownTimer -= Time.deltaTime;

            UpdateFootstepAudio();
            CheckNearbyClosedDoors();

            if (CurrentState == EnemyState.Stunned)
            {
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f) ResetToPatrol();
                return;
            }

            CanSeePlayerNow = EvaluateVisionOnPlayer();

            if (CanSeePlayerNow)
            {
                _lastKnownPlayerPos = _player.transform.position;
                if (CurrentState != EnemyState.Chase && CurrentState != EnemyState.AimAndShoot)
                {
                    if (gm != null) gm.TimesSpotted++;
                    if (Role == EnemyRole.Infected)
                        ProceduralAudio.Instance?.PlayInfectedGrowl(transform.position);
                    CurrentState = EnemyState.Chase;
                }
            }
            else if (Role == EnemyRole.Inspector && CurrentState != EnemyState.Chase && CurrentState != EnemyState.AimAndShoot)
            {
                CheckForNearbyInfectedToEngage();
            }

            switch (CurrentState)
            {
                case EnemyState.Patrol:
                    TickPatrol();
                    break;
                case EnemyState.InvestigateSound:
                    TickInvestigate();
                    break;
                case EnemyState.Chase:
                    TickChase();
                    break;
                case EnemyState.SearchLastKnown:
                    TickSearchLastKnown();
                    break;
                case EnemyState.CheckHidingSpot:
                    TickCheckHidingSpot();
                    break;
                case EnemyState.AimAndShoot:
                    TickAimAndShoot();
                    break;
                case EnemyState.EngageInfected:
                    TickEngageInfected();
                    break;
            }
        }

        private bool EvaluateVisionOnPlayer()
        {
            if (_player == null || _player.IsHiding || _player.IsDead) return false;

            float range = BaseSightRange * _player.CurrentVisibilityMultiplier;
            if (GameManager.Instance != null && GameManager.Instance.CorridorLightsOut && !_player.IsFlashlightOn)
                range *= 0.65f;

            Vector3 eyePos = transform.position + Vector3.up * EyeHeight;
            Vector3 targetPos = _player.transform.position + Vector3.up * (_player.IsCrouching ? 0.65f : 1.35f);
            Vector3 toPlayer = targetPos - eyePos;
            float dist = toPlayer.magnitude;
            if (dist > range) return false;

            float angle = Vector3.Angle(transform.forward, toPlayer.normalized);
            if (angle > FieldOfView * 0.5f && dist > 2.2f) return false;

            // Strict raycast line-of-sight: never sees through walls!
            if (Physics.Raycast(eyePos, toPlayer.normalized, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.collider.GetComponentInParent<FirstPersonController>() != null;
            }
            return false;
        }

        private void HandleSoundEvent(SoundEvent evt)
        {
            if (!isActiveAndEnabled || CurrentState == EnemyState.Stunned) return;
            if (evt.Source == gameObject) return;

            float dist = Vector3.Distance(transform.position, evt.Position);
            float effectiveRadius = evt.Radius * HearingMultiplier;

            // Proposal feature: Inspector gunshots strongly attract Infected!
            if (Role == EnemyRole.Infected && evt.Category == SoundCategory.InspectorGunshot)
            {
                effectiveRadius = 38f;
            }
            else if (Role == EnemyRole.Inspector && evt.Category == SoundCategory.ElectricalSabotage)
            {
                effectiveRadius = 42f;
            }

            if (dist > effectiveRadius) return;

            // Don't drop active visual chase unless lured by major electrical sabotage while sight lost
            if (CurrentState == EnemyState.Chase && CanSeePlayerNow) return;

            if (evt.Category == SoundCategory.PlayerHiding && _player != null && _player.IsHiding && _player.CurrentHidingSpot != null)
            {
                if (_player.CurrentHidingSpot.WasPlayerSeenEntering)
                {
                    _targetHidingSpot = _player.CurrentHidingSpot;
                    CurrentState = EnemyState.CheckHidingSpot;
                    _agent.isStopped = false;
                    _agent.speed = ChaseSpeed;
                    _agent.SetDestination(_targetHidingSpot.ExitPoint.position);
                    return;
                }
            }

            _investigatePos = evt.Position;
            CurrentState = EnemyState.InvestigateSound;
            _stateTimer = 4.5f;
            _agent.isStopped = false;
            _agent.speed = InvestigateSpeed;
            _agent.SetDestination(_investigatePos);
        }

        private void TickPatrol()
        {
            _agent.isStopped = false;
            _agent.speed = PatrolSpeed;
            if (Waypoints == null || Waypoints.Length == 0) return;

            if (!_agent.pathPending && _agent.remainingDistance < 0.7f)
            {
                _stateTimer += Time.deltaTime;
                if (_stateTimer >= 1.2f)
                {
                    _stateTimer = 0f;
                    _waypointIndex = (_waypointIndex + 1) % Waypoints.Length;
                    MoveToCurrentWaypoint();
                }
            }
        }

        private void MoveToCurrentWaypoint()
        {
            if (Waypoints == null || Waypoints.Length == 0 || !_agent.isOnNavMesh) return;
            Transform wp = Waypoints[_waypointIndex % Waypoints.Length];
            if (wp != null) _agent.SetDestination(wp.position);
        }

        private void TickInvestigate()
        {
            _agent.isStopped = false;
            _agent.speed = InvestigateSpeed;
            if (!_agent.pathPending && _agent.remainingDistance < 1.1f)
            {
                transform.Rotate(Vector3.up * 55f * Time.deltaTime);
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f)
                {
                    // Queue at most 1 nearby hiding spot if noise came near one
                    EnqueueNearbyHidingSpots(_investigatePos, 4.2f, 1);
                    if (_candidateHidingSpots.Count > 0)
                    {
                        _targetHidingSpot = _candidateHidingSpots.Dequeue();
                        CurrentState = EnemyState.CheckHidingSpot;
                        _agent.SetDestination(_targetHidingSpot.ExitPoint.position);
                    }
                    else
                    {
                        ResetToPatrol();
                    }
                }
            }
        }

        private void TickChase()
        {
            _agent.isStopped = false;
            _agent.speed = ChaseSpeed;

            if (CanSeePlayerNow)
            {
                _agent.SetDestination(_player.transform.position);
                float dist = Vector3.Distance(transform.position, _player.transform.position);

                if (Role == EnemyRole.Inspector && dist <= ShootRange && dist > AttackRange * 1.4f && _attackCooldownTimer <= 0f)
                {
                    CurrentState = EnemyState.AimAndShoot;
                    _aimTimer = 0f;
                    _agent.isStopped = true;
                    ProceduralAudio.Instance?.PlayGunCock(transform.position);
                    GameManager.Instance?.ShowToast("警告！持枪检查员正在举枪瞄准——立刻寻找墙角掩体！", 1.5f);
                    return;
                }

                if (dist <= AttackRange && _attackCooldownTimer <= 0f)
                {
                    _attackCooldownTimer = AttackCooldown;
                    _player.TakeDamage(AttackDamage, DisplayName);
                    if (Role == EnemyRole.Infected)
                        ProceduralAudio.Instance?.PlayInfectedGrowl(transform.position);
                }
            }
            else
            {
                // Lost sight: check if player was seen slipping into a hiding spot
                if (_player != null && _player.IsHiding && _player.CurrentHidingSpot != null && _player.CurrentHidingSpot.WasPlayerSeenEntering)
                {
                    _targetHidingSpot = _player.CurrentHidingSpot;
                    CurrentState = EnemyState.CheckHidingSpot;
                    _agent.SetDestination(_targetHidingSpot.ExitPoint.position);
                    return;
                }

                CurrentState = EnemyState.SearchLastKnown;
                _stateTimer = 3.8f;
                _agent.SetDestination(_lastKnownPlayerPos);
            }
        }

        private void TickAimAndShoot()
        {
            if (!CanSeePlayerNow)
            {
                GameManager.Instance?.SetAimWarning(false, 0f);
                CurrentState = EnemyState.SearchLastKnown;
                _stateTimer = 3.2f;
                _agent.isStopped = false;
                _agent.SetDestination(_lastKnownPlayerPos);
                return;
            }

            Vector3 look = _player.transform.position - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 8f);

            _aimTimer += Time.deltaTime;
            float progress = Mathf.Clamp01(_aimTimer / AimTelegraphDuration);
            GameManager.Instance?.SetAimWarning(true, progress);

            if (_aimTimer >= AimTelegraphDuration)
            {
                GameManager.Instance?.SetAimWarning(false, 0f);
                _attackCooldownTimer = AttackCooldown + 0.8f;
                FireInspectorShot(_player.transform.position, hitPlayer: true);
                CurrentState = EnemyState.Chase;
                _agent.isStopped = false;
            }
        }

        private void FireInspectorShot(Vector3 targetPos, bool hitPlayer)
        {
            ProceduralAudio.Instance?.PlayGunshot(transform.position);
            // Gunshot echoes across the hotel and draws Infected!
            SoundEmitter.Emit(transform.position, 32f, SoundCategory.InspectorGunshot, gameObject);

            if (hitPlayer && _player != null && EvaluateVisionOnPlayer())
            {
                _player.TakeDamage(45f, "检查员的枪击");
            }
        }

        private void TickSearchLastKnown()
        {
            _agent.isStopped = false;
            _agent.speed = InvestigateSpeed;
            if (!_agent.pathPending && _agent.remainingDistance < 1.1f)
            {
                transform.Rotate(Vector3.up * 70f * Time.deltaTime);
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f)
                {
                    EnqueueNearbyHidingSpots(_lastKnownPlayerPos, 5.5f, 2);
                    if (_candidateHidingSpots.Count > 0)
                    {
                        _targetHidingSpot = _candidateHidingSpots.Dequeue();
                        CurrentState = EnemyState.CheckHidingSpot;
                        _agent.SetDestination(_targetHidingSpot.ExitPoint.position);
                    }
                    else
                    {
                        ResetToPatrol();
                    }
                }
            }
        }

        private void TickCheckHidingSpot()
        {
            if (_targetHidingSpot == null)
            {
                ResetToPatrol();
                return;
            }

            _agent.isStopped = false;
            _agent.speed = InvestigateSpeed;

            if (!_agent.pathPending && _agent.remainingDistance < 1.35f)
            {
                ProceduralAudio.Instance?.PlayLocker(_targetHidingSpot.transform.position);
                if (_targetHidingSpot.IsOccupied && _player != null && _player.CurrentHidingSpot == _targetHidingSpot)
                {
                    // Yanked out of hiding!
                    _player.ExitHiding(true);
                    _player.TakeDamage(AttackDamage, DisplayName);
                    _attackCooldownTimer = AttackCooldown;
                    CurrentState = EnemyState.Chase;
                    _targetHidingSpot = null;
                    return;
                }

                if (_candidateHidingSpots.Count > 0)
                {
                    _targetHidingSpot = _candidateHidingSpots.Dequeue();
                    _agent.SetDestination(_targetHidingSpot.ExitPoint.position);
                }
                else
                {
                    _targetHidingSpot = null;
                    ResetToPatrol();
                }
            }
        }

        private void EnqueueNearbyHidingSpots(Vector3 center, float radius, int maxCount)
        {
            _candidateHidingSpots.Clear();
            var nearby = new List<HidingSpot>();
            foreach (var spot in HidingSpot.AllSpots)
            {
                if (spot == null) continue;
                if (Vector3.Distance(center, spot.transform.position) <= radius)
                    nearby.Add(spot);
            }

            // Shuffled order search per Proposal ("随机性用于搜索顺序，不持续随机开箱")
            for (int i = nearby.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (nearby[i], nearby[j]) = (nearby[j], nearby[i]);
            }

            for (int i = 0; i < Mathf.Min(maxCount, nearby.Count); i++)
                _candidateHidingSpots.Enqueue(nearby[i]);
        }

        private void CheckForNearbyInfectedToEngage()
        {
            if (_attackCooldownTimer > 0f) return;
            foreach (var other in ActiveEnemies)
            {
                if (other == null || other == this || !other.isActiveAndEnabled) continue;
                if (other.Role != EnemyRole.Infected || other.CurrentState == EnemyState.Stunned) continue;
                float dist = Vector3.Distance(transform.position, other.transform.position);
                if (dist < 9.5f)
                {
                    Vector3 eye = transform.position + Vector3.up * EyeHeight;
                    Vector3 toOther = (other.transform.position + Vector3.up * 1.2f) - eye;
                    if (Physics.Raycast(eye, toOther.normalized, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.collider.GetComponentInParent<HotelEnemyAI>() == other)
                        {
                            _targetInfected = other;
                            CurrentState = EnemyState.EngageInfected;
                            _stateTimer = 0.7f;
                            _agent.isStopped = true;
                            ProceduralAudio.Instance?.PlayGunCock(transform.position);
                            return;
                        }
                    }
                }
            }
        }

        private void TickEngageInfected()
        {
            if (_targetInfected == null || !_targetInfected.isActiveAndEnabled)
            {
                ResetToPatrol();
                return;
            }

            Vector3 dir = _targetInfected.transform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 8f);

            _stateTimer -= Time.deltaTime;
            if (_stateTimer <= 0f)
            {
                _attackCooldownTimer = 4.0f;
                FireInspectorShot(_targetInfected.transform.position, hitPlayer: false);
                _targetInfected.Stun(5.5f);
                GameManager.Instance?.ShowToast("远处传来枪声与嘶吼！检查员和感染游客交火了——趁机绕行！", 3.2f);
                _targetInfected = null;
                ResetToPatrol();
            }
        }

        private void CheckNearbyClosedDoors()
        {
            _doorCheckTimer -= Time.deltaTime;
            if (_doorCheckTimer > 0f) return;
            _doorCheckTimer = 0.35f;

            Vector3 eye = transform.position + Vector3.up * 1.1f;
            if (Physics.Raycast(eye, transform.forward, out RaycastHit hit, 1.5f))
            {
                var door = hit.collider.GetComponentInParent<DoorInteractable>();
                if (door != null && !door.IsOpen && !door.IsLocked && !door.IsMainExit)
                {
                    door.ForceOpenByEnemy(gameObject);
                }
            }
        }

        private void UpdateFootstepAudio()
        {
            if (_agent.velocity.magnitude < 0.4f) return;
            _stepTimer -= Time.deltaTime;
            if (_stepTimer <= 0f)
            {
                _stepTimer = CurrentState == EnemyState.Chase ? 0.34f : 0.62f;
                if (Role == EnemyRole.Inspector)
                    ProceduralAudio.Instance?.PlayHeavyStep(transform.position);
                else
                    ProceduralAudio.Instance?.PlayFootstep(transform.position, true);
            }
        }
    }
}
