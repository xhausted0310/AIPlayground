using System;
using System.Collections.Generic;
using AIPlayground.AI.BehaviorTree;
using AIPlayground.AI.Navigation;
using AIPlayground.AI.Perception;
using AIPlayground.AI.Utility;
using AIPlayground.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace AIPlayground.Enemy
{
    /// <summary>
    /// Enemy brain. The behavior tree gives the structure:
    ///
    ///   Root (Selector)
    ///   ├── Down (Sequence): IsDead or rising → WaitForRespawn → rise
    ///   └── Brain (UtilitySelector) — picks the best scored branch every tick
    ///       ├── Patrol:      MoveTo waypoint → next waypoint → look around
    ///       ├── Investigate: MoveTo last known position → look around → forget
    ///       ├── Chase:       MoveTo target (repaths while it moves)
    ///       ├── Attack:      stand, face and shoot while the target is visible
    ///       └── Take cover:  pick cover on NavMesh → run → hold (reload / heal)
    ///
    /// The Utility AI decides *what* to do, the behavior tree branches describe *how*.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health), typeof(Weapon))]
    [RequireComponent(typeof(Sensor), typeof(Team))]
    public class EnemyAI : MonoBehaviour
    {
        private static readonly List<EnemyAI> All = new();
        public static IReadOnlyList<EnemyAI> Instances => All;

        [Header("Patrol")]
        [SerializeField] private Transform[] patrolPoints;
        [SerializeField] private float wanderRadius = 10f;
        [SerializeField] private float lookAroundTime = 1.5f;

        [Header("Movement")]
        [SerializeField] private float patrolSpeed = 2.2f;
        [SerializeField] private float chaseSpeed = 4.5f;
        [SerializeField] private float coverSpeed = 5.5f;

        [Header("Combat")]
        [SerializeField] private float attackRange = 14f;
        [SerializeField, Range(0f, 1f)] private float lowHealth = 0.4f;
        [SerializeField] private float healPerSecond = 15f;
        [SerializeField] private float healDelay = 1.5f;
        [SerializeField] private float allyAlertRadius = 15f;
        [SerializeField] private float respawnDelay = 8f;
        [SerializeField, Tooltip("Time the respawn (rise) animation takes before the AI acts again")] private float riseDuration = 2.5f;

        [Header("Visuals")]
        [SerializeField, Tooltip("Renderer tinted with the colour of the current decision")] private Renderer stateIndicator;

        public UtilitySelector Brain { get; private set; }
        public Sensor Sensor { get; private set; }
        public Health Health { get; private set; }
        public Weapon Weapon { get; private set; }
        public string Status { get; private set; } = "-";
        public bool IsAiming => Status == "Attack";
        public bool IsHoldingCover => _holdingCover;
        public bool IsRising => Time.time < _risingUntil;

        /// <summary>Raised when the enemy comes back after death (start of the rise animation).</summary>
        public event Action Respawned;

        private NavMeshAgent _agent;
        private BehaviorTree _tree;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private int _patrolIndex;
        private CoverPoint _cover;
        private bool _holdingCover;
        private float _lastDamageTime = float.NegativeInfinity;
        private float _respawnAt;
        private float _risingUntil;
        private bool _hasAnimator;
        private bool _wasTargetVisible;
        private float _nextCoverQuery;
        private bool _coverAvailable;
        private Vector3? _wanderPoint;
        private MaterialPropertyBlock _propertyBlock;
        private Collider[] _colliders;

        private static readonly int ColorId = Shader.PropertyToID("_Color");

        #region Unity lifecycle

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            Health = GetComponent<Health>();
            Weapon = GetComponent<Weapon>();
            Sensor = GetComponent<Sensor>();
            _colliders = GetComponentsInChildren<Collider>();
            _propertyBlock = new MaterialPropertyBlock();
            _hasAnimator = GetComponentInChildren<Animator>() != null;
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;

            Health.Damaged += OnDamaged;
            _tree = new BehaviorTree(BuildTree());
        }

        private void OnEnable() => All.Add(this);

        private void OnDisable()
        {
            All.Remove(this);
            ReleaseCover();
        }

        private void Start()
        {
            if (Sensor.Target == null)
            {
                var player = FindFirstObjectByType<PlayerController>();
                if (player != null)
                    Sensor.Target = player.GetComponent<Team>();
            }

            if (!_agent.isOnNavMesh)
                _agent.Warp(transform.position);
        }

        private void Update()
        {
            if (!Health.IsDead)
                AlertAlliesOnFirstSight();
            _tree.Tick();
            RegenerateHealth();
            UpdateStatus();
        }

        #endregion

        #region Tree

        private Node BuildTree()
        {
            Brain = new UtilitySelector("Brain", inertia: 0.1f);

            Brain.Add(new UtilityAction("Patrol", 0.35f)
                    .With(new Consideration("Calm", () => Sensor.Awareness, ResponseCurves.InverseLinear)),
                PatrolBranch());

            Brain.Add(new UtilityAction("Investigate", 0.7f)
                    .With(new Consideration("Has clue", () => Sensor.HasLastKnownPosition ? 1f : 0f, ResponseCurves.Step(0.5f)))
                    .With(new Consideration("Target hidden", () => Sensor.TargetVisible ? 0f : 1f, ResponseCurves.Step(0.5f)))
                    .With(new Consideration("Awareness", () => Sensor.Awareness, ResponseCurves.Range(ResponseCurves.Linear, 0.3f, 1f))),
                InvestigateBranch());

            Brain.Add(new UtilityAction("Chase", 0.8f)
                    .With(new Consideration("Target visible", () => Sensor.TargetVisible ? 1f : 0f, ResponseCurves.Step(0.5f)))
                    .With(new Consideration("Far away", () => DistanceToTarget() / (attackRange * 2f), ResponseCurves.Logistic(0.5f, 12f)))
                    .With(new Consideration("Healthy", () => Health.Normalized, ResponseCurves.Range(ResponseCurves.Linear, 0.4f, 1f))),
                ChaseBranch());

            Brain.Add(new UtilityAction("Attack", 0.9f)
                    .With(new Consideration("Target visible", () => Sensor.TargetVisible ? 1f : 0f, ResponseCurves.Step(0.5f)))
                    .With(new Consideration("In range", () => DistanceToTarget() / (attackRange * 2f), ResponseCurves.InverseLogistic(0.5f, 12f)))
                    .With(new Consideration("Has ammo", () => Weapon.IsReloading ? 0f : Weapon.AmmoNormalized, ResponseCurves.Step(0.01f)))
                    .With(new Consideration("Healthy", () => Health.Normalized, ResponseCurves.Logistic(lowHealth, 12f))),
                AttackBranch());

            Brain.Add(new UtilityAction("Take cover", 1f)
                    .With(new Consideration("Threat", () => Sensor.Awareness, ResponseCurves.Step(0.01f)))
                    .With(new Consideration("Vulnerable", Vulnerability, ResponseCurves.Linear))
                    .With(new Consideration("Cover available", () => IsCoverAvailable() ? 1f : 0f, ResponseCurves.Step(0.5f))),
                TakeCoverBranch());

            return new Selector("Root",
                new Sequence("Down",
                    new Condition("Is dead or rising", () => Health.IsDead || IsRising),
                    new ActionNode("Wait for respawn", WaitForRespawn, OnDeath)),
                Brain);
        }

        private Node PatrolBranch() =>
            new Sequence("Patrol",
                new MoveToNode("Go to waypoint", _agent, PatrolDestination, patrolSpeed),
                new ActionNode("Next waypoint", () =>
                {
                    _patrolIndex++;
                    _wanderPoint = null;
                    return NodeState.Success;
                }),
                new Wait("Look around", () => lookAroundTime, () => Time.time));

        private Node InvestigateBranch() =>
            new Sequence("Investigate",
                new MoveToNode("Go to last known position", _agent,
                    () => Sensor.HasLastKnownPosition ? Sensor.LastKnownPosition : null, chaseSpeed * 0.75f, 1f),
                LookAround(2.5f),
                new ActionNode("Forget", () =>
                {
                    Sensor.Forget();
                    return NodeState.Success;
                }));

        private Node ChaseBranch() =>
            new MoveToNode("Chase target", _agent,
                () => Sensor.Target != null ? Sensor.Target.transform.position : null, chaseSpeed, attackRange * 0.6f);

        private Node AttackBranch() =>
            new ActionNode("Shoot", () =>
                {
                    if (!Sensor.TargetVisible)
                        return NodeState.Failure;

                    FaceTowards(Sensor.Target.transform.position);
                    if (IsFacing(Sensor.Target.transform.position, 12f))
                        Weapon.TryFire(Sensor.Target.AimPoint);
                    return NodeState.Running;
                },
                enter: StopMoving,
                exit: ResumeMoving);

        private Node TakeCoverBranch() =>
            new Finally(
                new Sequence("Take cover",
                    new ActionNode("Pick cover", PickCover),
                    new MoveToNode("Run to cover", _agent, () => _cover != null ? _cover.Position : null, coverSpeed, 0.3f),
                    new ActionNode("Hold cover", HoldCover,
                        enter: () =>
                        {
                            _holdingCover = true;
                            StopMoving();
                        },
                        exit: () =>
                        {
                            _holdingCover = false;
                            ResumeMoving();
                        })),
                ReleaseCover);

        private Node LookAround(float duration)
        {
            var endTime = 0f;
            var startYaw = 0f;
            return new ActionNode("Look around", () =>
                {
                    var t = 1f - (endTime - Time.time) / duration;
                    var yaw = startYaw + Mathf.Sin(t * Mathf.PI * 2f) * 70f;
                    transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    return Time.time >= endTime ? NodeState.Success : NodeState.Running;
                },
                enter: () =>
                {
                    endTime = Time.time + duration;
                    startYaw = transform.eulerAngles.y;
                    StopMoving();
                },
                exit: ResumeMoving);
        }

        #endregion

        #region Actions

        private Vector3? PatrolDestination()
        {
            if (patrolPoints != null && patrolPoints.Length > 0)
                return patrolPoints[_patrolIndex % patrolPoints.Length].position;

            if (!_wanderPoint.HasValue)
            {
                var random = _spawnPosition + Random.insideUnitSphere * wanderRadius;
                if (NavMesh.SamplePosition(random, out var hit, wanderRadius, NavMesh.AllAreas))
                    _wanderPoint = hit.position;
            }

            return _wanderPoint;
        }

        private NodeState PickCover()
        {
            ReleaseCover();
            var cover = CoverFinder.FindBest(transform.position, ThreatEye(), this);
            if (cover == null || !cover.TryClaim(this))
                return NodeState.Failure;

            _cover = cover;
            return NodeState.Success;
        }

        private NodeState HoldCover()
        {
            if (_cover == null)
                return NodeState.Failure;

            // Threat moved and the spot is exposed now: fail so the branch can be re-picked.
            if (!CoverFinder.IsHiddenFrom(_cover.Position, ThreatEye()))
                return NodeState.Failure;

            if (Sensor.HasLastKnownPosition)
                FaceTowards(Sensor.LastKnownPosition);

            if (!Weapon.IsReloading && Weapon.Ammo < Weapon.MagazineSize)
                Weapon.StartReload();

            return NodeState.Running;
        }

        private void OnDeath()
        {
            ReleaseCover();
            _respawnAt = Time.time + respawnDelay;
            if (_agent.isOnNavMesh)
                _agent.ResetPath();
            _agent.enabled = false;
            SetCollidersEnabled(false);

            // Without an animated model, at least tip the placeholder body over.
            if (!_hasAnimator)
                transform.rotation = Quaternion.Euler(90f, transform.eulerAngles.y, 0f);
        }

        private NodeState WaitForRespawn()
        {
            if (Health.IsDead)
            {
                if (Time.time >= _respawnAt)
                    Respawn();
                return NodeState.Running;
            }

            if (IsRising)
                return NodeState.Running;

            _agent.enabled = true;
            _agent.Warp(transform.position);
            SetCollidersEnabled(true);
            return NodeState.Success;
        }

        private void Respawn()
        {
            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            Health.ResetHealth();
            Weapon.StartReload();
            Sensor.Forget();
            _patrolIndex = 0;
            _risingUntil = Time.time + (_hasAnimator ? riseDuration : 0f);
            Respawned?.Invoke();
        }

        #endregion

        #region Inputs for considerations

        private float DistanceToTarget() =>
            Sensor.Target != null ? Vector3.Distance(transform.position, Sensor.Target.transform.position) : float.MaxValue;

        /// <summary>How exposed the agent feels: low health, an empty gun or a reload in progress.</summary>
        private float Vulnerability()
        {
            var wounded = ResponseCurves.InverseLogistic(lowHealth, 12f)(Health.Normalized);
            var reloading = Weapon.IsReloading ? 0.85f : 0f;
            return Mathf.Max(wounded, reloading);
        }

        private bool IsCoverAvailable()
        {
            if (_cover != null)
                return true;

            // Path queries are not free: refresh the answer a few times per second only.
            if (Time.time >= _nextCoverQuery)
            {
                _nextCoverQuery = Time.time + 0.5f;
                _coverAvailable = Sensor.Awareness > 0f && CoverFinder.FindBest(transform.position, ThreatEye(), this) != null;
            }

            return _coverAvailable;
        }

        private Vector3 ThreatEye()
        {
            if (Sensor.TargetVisible)
                return Sensor.Target.AimPoint;
            if (Sensor.HasLastKnownPosition)
                return Sensor.LastKnownPosition + Vector3.up * 1.3f;
            return Sensor.Target != null ? Sensor.Target.AimPoint : transform.position + transform.forward * 10f;
        }

        #endregion

        #region Helpers

        private void OnDamaged(float amount, GameObject attacker)
        {
            _lastDamageTime = Time.time;
            if (attacker != null)
                Sensor.Remember(attacker.transform.position);
        }

        private void AlertAlliesOnFirstSight()
        {
            var visible = Sensor.TargetVisible;
            if (visible && !_wasTargetVisible)
            {
                foreach (var ally in All)
                {
                    if (ally == this || ally.Health.IsDead)
                        continue;
                    if ((ally.transform.position - transform.position).sqrMagnitude <= allyAlertRadius * allyAlertRadius)
                        ally.Sensor.Remember(Sensor.LastKnownPosition);
                }
            }

            _wasTargetVisible = visible;
        }

        private void RegenerateHealth()
        {
            if (_holdingCover && Time.time - _lastDamageTime >= healDelay)
                Health.Heal(healPerSecond * Time.deltaTime);
        }

        private void ReleaseCover()
        {
            if (_cover != null)
                _cover.Release(this);
            _cover = null;
        }

        private void StopMoving()
        {
            if (!_agent.isOnNavMesh)
                return;
            _agent.isStopped = true;
            _agent.ResetPath();
        }

        private void ResumeMoving()
        {
            if (_agent.isOnNavMesh)
                _agent.isStopped = false;
        }

        private void FaceTowards(Vector3 point)
        {
            var direction = point - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f)
                return;
            var target = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, 360f * Time.deltaTime);
        }

        private bool IsFacing(Vector3 point, float toleranceDegrees)
        {
            var direction = point - transform.position;
            direction.y = 0f;
            return Vector3.Angle(transform.forward, direction) <= toleranceDegrees;
        }

        private void SetCollidersEnabled(bool value)
        {
            foreach (var c in _colliders)
                c.enabled = value;
        }

        private void UpdateStatus()
        {
            Status = Health.IsDead ? "Dead" : IsRising ? "Rising" : Brain.LastAction?.Name ?? "-";

            if (stateIndicator == null)
                return;

            var color = Status switch
            {
                "Patrol" => new Color(0.3f, 0.8f, 0.3f),
                "Investigate" => new Color(0.95f, 0.85f, 0.2f),
                "Chase" => new Color(1f, 0.55f, 0.1f),
                "Attack" => new Color(0.9f, 0.15f, 0.15f),
                "Take cover" => new Color(0.3f, 0.5f, 1f),
                "Dead" or "Rising" => new Color(0.3f, 0.3f, 0.3f),
                _ => Color.white
            };

            stateIndicator.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(ColorId, color);
            stateIndicator.SetPropertyBlock(_propertyBlock);
        }

        private void OnDrawGizmos()
        {
            if (_cover != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(transform.position + Vector3.up, _cover.Position + Vector3.up * 0.1f);
            }

            if (patrolPoints == null)
                return;

            Gizmos.color = new Color(0.3f, 0.8f, 0.3f, 0.6f);
            for (var i = 0; i < patrolPoints.Length; i++)
            {
                if (patrolPoints[i] == null || patrolPoints[(i + 1) % patrolPoints.Length] == null)
                    continue;
                Gizmos.DrawLine(patrolPoints[i].position, patrolPoints[(i + 1) % patrolPoints.Length].position);
            }
        }

        #endregion

        /// <summary>Used by the scene builder.</summary>
        public void Configure(Transform[] waypoints, Renderer indicator)
        {
            patrolPoints = waypoints;
            stateIndicator = indicator;
        }
    }
}
