using AIPlayground.Gameplay;
using UnityEngine;

namespace AIPlayground.AI.Perception
{
    /// <summary>
    /// Vision cone + line of sight + hearing. Keeps a short memory of the target:
    /// where it was last seen and how long ago.
    /// </summary>
    public class Sensor : MonoBehaviour
    {
        [SerializeField] private float viewDistance = 22f;
        [SerializeField, Range(10f, 360f)] private float viewAngle = 110f;
        [SerializeField, Tooltip("Target closer than this is noticed even behind the back")] private float proximityRadius = 3f;
        [SerializeField] private float eyeHeight = 1.6f;
        [SerializeField] private float memoryDuration = 15f;
        [SerializeField] private LayerMask occluders = Physics.DefaultRaycastLayers;

        public Team Target { get; set; }
        public bool TargetVisible { get; private set; }
        public bool HasLastKnownPosition { get; private set; }
        public Vector3 LastKnownPosition { get; private set; }
        public float LastSeenTime { get; private set; } = float.NegativeInfinity;
        public float LastStimulusTime { get; private set; } = float.NegativeInfinity;

        public float ViewDistance => viewDistance;
        public float ViewAngle => viewAngle;
        public Vector3 Eye => transform.position + Vector3.up * eyeHeight;

        /// <summary>1 right after the last stimulus (sight, sound, damage), fading to 0 over the memory duration.</summary>
        public float Awareness => Mathf.Clamp01(1f - (Time.time - LastStimulusTime) / memoryDuration);

        private Health _targetHealth;

        private void OnEnable() => NoiseSystem.NoiseMade += OnNoise;
        private void OnDisable() => NoiseSystem.NoiseMade -= OnNoise;

        private void Update()
        {
            if (Target != null && _targetHealth == null)
                _targetHealth = Target.GetComponent<Health>();

            TargetVisible = Target != null && (_targetHealth == null || !_targetHealth.IsDead) && CanSee(Target);

            if (TargetVisible)
            {
                LastSeenTime = Time.time;
                Remember(Target.transform.position);
            }
            else if (_targetHealth != null && _targetHealth.IsDead)
            {
                Forget();
            }
        }

        public bool CanSee(Team target)
        {
            var toTarget = target.AimPoint - Eye;
            var distance = toTarget.magnitude;
            if (distance > viewDistance)
                return false;

            var flat = new Vector3(toTarget.x, 0f, toTarget.z);
            if (distance > proximityRadius && Vector3.Angle(transform.forward, flat) > viewAngle * 0.5f)
                return false;

            return HasLineOfSight(Eye, target);
        }

        public bool HasLineOfSight(Vector3 from, Team target)
        {
            var to = target.AimPoint;
            if (!Physics.Linecast(from, to, out var hit, occluders, QueryTriggerInteraction.Ignore))
                return true;
            return hit.transform.IsChildOf(target.transform);
        }

        /// <summary>External information: an ally's report, a noise, or getting shot.</summary>
        public void Remember(Vector3 position)
        {
            LastKnownPosition = position;
            HasLastKnownPosition = true;
            LastStimulusTime = Time.time;
        }

        public void Forget() => HasLastKnownPosition = false;

        private void OnNoise(Vector3 position, float radius, GameObject source)
        {
            if (Target == null || source != Target.gameObject)
                return;
            if ((position - transform.position).sqrMagnitude <= radius * radius)
                Remember(position);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = TargetVisible ? Color.red : new Color(1f, 0.9f, 0.2f);
            var left = Quaternion.Euler(0f, -viewAngle * 0.5f, 0f) * transform.forward;
            var right = Quaternion.Euler(0f, viewAngle * 0.5f, 0f) * transform.forward;
            Gizmos.DrawLine(Eye, Eye + left * viewDistance);
            Gizmos.DrawLine(Eye, Eye + right * viewDistance);
            Gizmos.DrawWireSphere(transform.position, proximityRadius);

            if (HasLastKnownPosition)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawWireCube(LastKnownPosition + Vector3.up, Vector3.one * 0.5f);
            }
        }
    }
}
