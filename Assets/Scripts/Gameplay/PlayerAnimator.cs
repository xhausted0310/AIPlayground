using System.Collections.Generic;
using UnityEngine;

namespace AIPlayground.Gameplay
{
    /// <summary>
    /// Animates the player's KayKit model. Twin-stick controls mean the legs and the torso
    /// do different things, so the controller has two layers:
    ///
    ///   Base layer   — Locomotion: 2D blend of idle / run / backpedal / strafes on the
    ///                  velocity in local space (MoveX, MoveZ); Death.
    ///   UpperBody    — masked from the spine up: Empty, Aim, Shoot, Reload, Hit.
    ///                  Its weight fades in while the player aims, shoots, reloads or gets hit.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerAnimator : MonoBehaviour
    {
        public const string Locomotion = "Locomotion";
        public const string Death = "Death";
        public const string Empty = "Empty";
        public const string Aim = "Aim";
        public const string Shoot = "Shoot";
        public const string Reload = "Reload";
        public const string Hit = "Hit";
        public const string MoveXParameter = "MoveX";
        public const string MoveZParameter = "MoveZ";
        public const int UpperBodyLayer = 1;

        [SerializeField] private Animator animator;
        [SerializeField, Tooltip("How long the crossbow stays raised after the last shot")] private float aimHold = 0.6f;
        [SerializeField] private float upperBodyBlendSpeed = 8f;
        [SerializeField] private float moveDamping = 0.08f;

        private static readonly int MoveXId = Animator.StringToHash(MoveXParameter);
        private static readonly int MoveZId = Animator.StringToHash(MoveZParameter);

        private readonly Dictionary<string, float> _clipLengths = new();
        private PlayerController _player;
        private CharacterController _controller;
        private string _upperState;
        private float _oneShotUntil;
        private float _aimUntil;
        private bool _dead;

        public Animator Animator => animator;
        public string BaseState { get; private set; } = Locomotion;
        public string UpperState => _upperState;
        public float UpperBodyWeight => animator != null ? animator.GetLayerWeight(UpperBodyLayer) : 0f;

        public void SetAnimator(Animator target) => animator = target;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            _controller = GetComponent<CharacterController>();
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
            _player.Respawned += OnRespawned;
        }

        private void OnDisable()
        {
            var weapon = GetComponent<Weapon>();
            var health = GetComponent<Health>();
            weapon.Fired -= OnFired;
            weapon.ReloadStarted -= OnReloadStarted;
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
            _player.Respawned -= OnRespawned;
        }

        private void Update()
        {
            if (animator == null)
                return;

            var velocity = _controller.enabled ? _controller.velocity : Vector3.zero;
            velocity.y = 0f;
            var local = transform.InverseTransformDirection(velocity);
            animator.SetFloat(MoveXId, local.x, moveDamping, Time.deltaTime);
            animator.SetFloat(MoveZId, local.z, moveDamping, Time.deltaTime);

            if (_dead)
            {
                animator.SetLayerWeight(UpperBodyLayer, 0f);
                return;
            }

            UpdateUpperBody();
        }

        private void UpdateUpperBody()
        {
            var busy = Time.time < _oneShotUntil;
            var wantsAim = _player.IsAiming || Time.time < _aimUntil || _player.Weapon.IsReloading;

            if (!busy)
            {
                var desired = wantsAim ? Aim : Empty;
                if (desired != _upperState)
                    PlayUpper(desired, 0.15f);
            }

            var targetWeight = busy || wantsAim ? 1f : 0f;
            var weight = Mathf.MoveTowards(animator.GetLayerWeight(UpperBodyLayer), targetWeight, upperBodyBlendSpeed * Time.deltaTime);
            animator.SetLayerWeight(UpperBodyLayer, weight);
        }

        private void OnFired()
        {
            _aimUntil = Time.time + aimHold;
            PlayUpperOneShot(Shoot, 0.05f, maxDuration: 0.3f);
        }

        private void OnReloadStarted()
        {
            if (!_dead)
                PlayUpperOneShot(Reload, 0.1f, minDuration: _player.Weapon.ReloadTime * 0.8f);
        }

        private void OnDamaged(float amount, GameObject attacker)
        {
            if (!_dead && _upperState != Reload)
                PlayUpperOneShot(Hit, 0.05f, maxDuration: 0.3f);
        }

        private void OnDied()
        {
            _dead = true;
            _oneShotUntil = 0f;
            _upperState = null;
            PlayBase(Death, 0.1f);
        }

        private void OnRespawned()
        {
            _dead = false;
            PlayBase(Locomotion, 0f);
            PlayUpper(Empty, 0f);
        }

        private void PlayUpperOneShot(string state, float fade, float minDuration = 0f, float maxDuration = float.MaxValue)
        {
            var length = _clipLengths.TryGetValue(ClipFor(state), out var clipLength) ? clipLength : 0.5f;
            _oneShotUntil = Time.time + Mathf.Clamp(length, minDuration, maxDuration);
            PlayUpper(state, fade, restart: true);
        }

        private void PlayUpper(string state, float fade, bool restart = false)
        {
            _upperState = state;
            if (animator == null)
                return;
            if (restart)
                animator.CrossFadeInFixedTime(state, fade, UpperBodyLayer, 0f);
            else
                animator.CrossFadeInFixedTime(state, fade, UpperBodyLayer);
        }

        private void PlayBase(string state, float fade)
        {
            BaseState = state;
            if (animator != null)
                animator.CrossFadeInFixedTime(state, fade, 0);
        }

        /// <summary>Clip used by each state; must match the controller built by the scene builder.</summary>
        public static string ClipFor(string state) => state switch
        {
            Aim => "2H_Ranged_Aiming",
            Shoot => "2H_Ranged_Shoot",
            Reload => "2H_Ranged_Reload",
            Hit => "Hit_A",
            Death => "Death_A",
            _ => "Idle"
        };
    }
}
