using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace AIPlayground.Gameplay
{
    /// <summary>Simple hitscan gun with magazine, reload and distance based spread.</summary>
    public class Weapon : MonoBehaviour
    {
        [SerializeField] private float damage = 12f;
        [SerializeField] private float fireInterval = 0.35f;
        [SerializeField] private int magazineSize = 8;
        [SerializeField] private float reloadTime = 2f;
        [SerializeField] private float range = 40f;
        [SerializeField, Tooltip("Spread in degrees")] private float spread = 3f;
        [SerializeField] private float noiseRadius = 25f;
        [SerializeField] private Color tracerColor = Color.yellow;
        [SerializeField] private Transform muzzle;

        public int Ammo { get; private set; }
        public int MagazineSize => magazineSize;
        public float AmmoNormalized => (float)Ammo / magazineSize;
        public bool IsReloading => _reloadEnd > 0f;
        public float Range => range;
        public float ReloadTime => reloadTime;

        public event Action Fired;
        public event Action ReloadStarted;

        private float _nextShot;
        private float _reloadEnd;

        private void Awake() => Ammo = magazineSize;

        private void Update()
        {
            if (IsReloading && Time.time >= _reloadEnd)
            {
                Ammo = magazineSize;
                _reloadEnd = 0f;
            }
        }

        public void StartReload()
        {
            if (IsReloading || Ammo == magazineSize)
                return;
            _reloadEnd = Time.time + reloadTime;
            ReloadStarted?.Invoke();
        }

        public void SetSpread(float degrees) => spread = degrees;

        public void SetMuzzle(Transform point) => muzzle = point;

        /// <returns>True if a shot was fired this call.</returns>
        public bool TryFire(Vector3 targetPoint)
        {
            if (IsReloading || Time.time < _nextShot)
                return false;

            if (Ammo <= 0)
            {
                StartReload();
                return false;
            }

            _nextShot = Time.time + fireInterval;
            Ammo--;

            var origin = muzzle != null ? muzzle.position : transform.position + Vector3.up * 1.3f;
            var direction = (targetPoint - origin).normalized;
            direction = Quaternion.Euler(Random.Range(-spread, spread) * 0.3f, Random.Range(-spread, spread), 0f) * direction;

            var end = origin + direction * range;
            if (Physics.Raycast(origin, direction, out var hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                var health = hit.collider.GetComponentInParent<Health>();
                if (health != null && health.gameObject != gameObject)
                    health.TakeDamage(damage, gameObject);
            }

            Tracer.Spawn(origin, end, tracerColor);
            Fired?.Invoke();
            NoiseSystem.Emit(origin, noiseRadius, gameObject);

            if (Ammo == 0)
                StartReload();

            return true;
        }
    }
}
