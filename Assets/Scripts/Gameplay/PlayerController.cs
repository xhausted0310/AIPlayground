using System;
using UnityEngine;

namespace AIPlayground.Gameplay
{
    /// <summary>Top-down twin-stick style controller: WASD to move, mouse to aim, LMB to shoot, R to reload.</summary>
    [RequireComponent(typeof(CharacterController), typeof(Health), typeof(Weapon))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 6f;
        [SerializeField] private float respawnDelay = 3f;
        [SerializeField] private Camera viewCamera;

        public Health Health { get; private set; }
        public Weapon Weapon { get; private set; }

        /// <summary>True while the fire button is held (used by the animation layer).</summary>
        public bool IsAiming => !Health.IsDead && Input.GetMouseButton(0);

        public event Action Respawned;

        private CharacterController _controller;
        private Vector3 _spawnPoint;
        private float _respawnAt;
        private float _verticalVelocity;
        private Renderer[] _renderers;
        private bool _hasAnimator;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            Health = GetComponent<Health>();
            Weapon = GetComponent<Weapon>();
            _renderers = GetComponentsInChildren<Renderer>();
            _hasAnimator = GetComponentInChildren<Animator>() != null;
            _spawnPoint = transform.position;
            if (viewCamera == null)
                viewCamera = Camera.main;

            Health.Died += OnDied;
        }

        private void Update()
        {
            if (Health.IsDead)
            {
                if (Time.time >= _respawnAt)
                    Respawn();
                return;
            }

            Move();
            Aim();

            if (Input.GetMouseButton(0))
                Weapon.TryFire(GetAimPoint());
            if (Input.GetKeyDown(KeyCode.R))
                Weapon.StartReload();
        }

        private void Move()
        {
            var input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            input = Vector3.ClampMagnitude(input, 1f);

            _verticalVelocity = _controller.isGrounded ? -1f : _verticalVelocity + Physics.gravity.y * Time.deltaTime;
            var velocity = input * moveSpeed + Vector3.up * _verticalVelocity;
            _controller.Move(velocity * Time.deltaTime);
        }

        private void Aim()
        {
            var look = GetAimPoint() - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(look);
        }

        private Vector3 GetAimPoint()
        {
            if (viewCamera == null)
                return transform.position + transform.forward * 5f;

            var ray = viewCamera.ScreenPointToRay(Input.mousePosition);
            var aimPlane = new Plane(Vector3.up, Vector3.up * 1.3f);
            return aimPlane.Raycast(ray, out var distance) ? ray.GetPoint(distance) : transform.position + transform.forward * 5f;
        }

        private void OnDied()
        {
            _respawnAt = Time.time + respawnDelay;
            SetVisible(false);
        }

        private void Respawn()
        {
            _controller.enabled = false;
            transform.position = _spawnPoint;
            _controller.enabled = true;
            Health.ResetHealth();
            SetVisible(true);
            Respawned?.Invoke();
        }

        /// <summary>An animated model stays on screen to play its death; the placeholder just disappears.</summary>
        private void SetVisible(bool visible)
        {
            if (!_hasAnimator)
            {
                foreach (var r in _renderers)
                    r.enabled = visible;
            }

            _controller.enabled = visible;
        }
    }
}
