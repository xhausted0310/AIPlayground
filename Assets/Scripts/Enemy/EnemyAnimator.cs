using System.Collections.Generic;
using AIPlayground.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace AIPlayground.Enemy
{
    /// <summary>
    /// Drives the enemy's <see cref="Animator"/> from gameplay state. The AI knows nothing about
    /// animation: this component listens to the agent velocity, the brain's decision and the
    /// weapon / health events and cross-fades between states of the generated controller.
    ///
    /// Looping "base" states: Locomotion (blend tree on Speed), Aim.
    /// One-shot states, played on events and then faded back to the base: Shoot, Reload, Hit, Rise.
    /// Death holds its last frame until the enemy respawns.
    /// </summary>
    [RequireComponent(typeof(EnemyAI))]
    public class EnemyAnimator : MonoBehaviour
    {
        public const string Locomotion = "Locomotion";
        public const string Aim = "Aim";
        public const string Shoot = "Shoot";
        public const string Reload = "Reload";
        public const string Hit = "Hit";
        public const string Death = "Death";
        public const string Rise = "Rise";
        public const string SpeedParameter = "Speed";

        [SerializeField] private Animator animator;
        [SerializeField] private float speedDamping = 0.1f;
        [SerializeField] private float baseFade = 0.2f;

        private static readonly int SpeedId = Animator.StringToHash(SpeedParameter);

        private readonly Dictionary<string, float> _clipLengths = new();
        private EnemyAI _ai;
        private NavMeshAgent _agent;
        private string _baseState;
        private float _oneShotUntil;
        private bool _dead;

        public Animator Animator => animator;
        public string CurrentState { get; private set; }

        public void SetAnimator(Animator target) => animator = target;

        private void Awake()
        {
            _ai = GetComponent<EnemyAI>();
            _agent = GetComponent<NavMeshAgent>();
            if (animator == null)
                animator = GetComponentInChildren<Animator>();

            if (animator != null && animator.runtimeAnimatorController != null)
            {
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                    _clipLengths[clip.name] = clip.length;
            }
        }

        private void OnEnable()
        {
            var weapon = GetComponent<Weapon>();
            var health = GetComponent<Health>();
            weapon.Fired += OnFired;
            weapon.ReloadStarted += OnReloadStarted;
            health.Damaged += OnDamaged;
            health.Died += OnDied;
            _ai.Respawned += OnRespawned;
        }

        private void OnDisable()
        {
            var weapon = GetComponent<Weapon>();
            var health = GetComponent<Health>();
            weapon.Fired -= OnFired;
            weapon.ReloadStarted -= OnReloadStarted;
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
            _ai.Respawned -= OnRespawned;
        }

        private void Update()
        {
            if (animator == null)
                return;

            var speed = _agent.enabled ? _agent.velocity.magnitude : 0f;
            animator.SetFloat(SpeedId, speed, speedDamping, Time.deltaTime);

            if (_dead || Time.time < _oneShotUntil)
                return;

            var desired = _ai.IsAiming ? Aim : Locomotion;
            if (desired != _baseState)
            {
                _baseState = desired;
                Play(desired, baseFade);
            }
        }

        private void OnFired()
        {
            if (!_dead)
                PlayOneShot(Shoot, 0.05f, maxDuration: 0.4f);
        }

        private void OnReloadStarted()
        {
            if (!_dead && !_ai.IsRising)
                PlayOneShot(Reload, 0.1f, minDuration: GetComponent<Weapon>().ReloadTime * 0.8f);
        }

        private void OnDamaged(float amount, GameObject attacker)
        {
            // Do not interrupt a reload: the hit reaction would hide it.
            if (!_dead && CurrentState != Reload)
                PlayOneShot(Hit, 0.05f, maxDuration: 0.35f);
        }

        private void OnDied()
        {
            _dead = true;
            _oneShotUntil = 0f;
            _baseState = null;
            Play(Death, 0.1f);
        }

        private void OnRespawned()
        {
            _dead = false;
            PlayOneShot(Rise, 0f);
        }

        private void PlayOneShot(string state, float fade, float minDuration = 0f, float maxDuration = float.MaxValue)
        {
            var length = _clipLengths.TryGetValue(ClipFor(state), out var clipLength) ? clipLength : 0.5f;
            _oneShotUntil = Time.time + Mathf.Clamp(length, minDuration, maxDuration);
            _baseState = null;
            Play(state, fade, restart: true);
        }

        private void Play(string state, float fade, bool restart = false)
        {
            if (animator == null)
                return;

            CurrentState = state;
            if (restart)
                animator.CrossFadeInFixedTime(state, fade, 0, 0f);
            else
                animator.CrossFadeInFixedTime(state, fade);
        }

        /// <summary>Clip used by each state; must match the controller built by the scene builder.</summary>
        public static string ClipFor(string state) => state switch
        {
            Aim => "2H_Ranged_Aiming",
            Shoot => "2H_Ranged_Shoot",
            Reload => "2H_Ranged_Reload",
            Hit => "Hit_A",
            Death => "Death_A",
            Rise => "Skeletons_Awaken_Floor",
            _ => "Idle"
        };
    }
}
