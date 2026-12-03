using UnityEngine;

namespace AIPlayground.Gameplay
{
    /// <summary>
    /// Footstep sounds driven by the distance actually travelled, so they work the same for the
    /// CharacterController player and NavMeshAgent enemies. The stride grows with speed, which keeps
    /// the cadence close to the walk and run animations.
    /// </summary>
    public class Footsteps : MonoBehaviour
    {
        [SerializeField] private AudioClip[] clips;
        [SerializeField, Range(0f, 1f)] private float volume = 0.5f;
        [SerializeField] private Vector2 pitchRange = new(0.9f, 1.1f);
        [SerializeField, Tooltip("Pitch multiplier, e.g. lighter feet for skeletons")] private float basePitch = 1f;

        [Header("Cadence")]
        [SerializeField] private float walkSpeed = 2.2f;
        [SerializeField] private float walkStride = 1.1f;
        [SerializeField] private float runSpeed = 6f;
        [SerializeField] private float runStride = 1.75f;
        [SerializeField, Tooltip("Slower than this the character is standing")] private float minSpeed = 0.4f;
        [SerializeField, Tooltip("Larger jumps per frame are teleports, not steps")] private float teleportDistance = 2f;

        [Header("Attenuation")]
        [SerializeField] private float minDistance = 2f;
        [SerializeField] private float maxDistance = 25f;

        private AudioSource _source;
        private Health _health;
        private Vector3 _lastPosition;
        private float _distance;
        private int _lastClip = -1;

        public int StepCount { get; private set; }

        public void Configure(AudioClip[] stepClips, float pitch, float stepVolume)
        {
            clips = stepClips;
            basePitch = pitch;
            volume = stepVolume;
        }

        public void SetCadence(float walk, float walkStrideLength, float run, float runStrideLength)
        {
            walkSpeed = walk;
            walkStride = walkStrideLength;
            runSpeed = run;
            runStride = runStrideLength;
        }

        private void Awake()
        {
            _health = GetComponent<Health>();
            _source = SoundUtility.CreateSource(gameObject, "Footstep Audio", minDistance, maxDistance, AudioRolloffMode.Linear);
            _source.transform.localPosition = Vector3.zero;
        }

        private void OnEnable() => ResetTracking();

        private void ResetTracking()
        {
            _lastPosition = transform.position;
            // Half a stride, so the first step lands soon after starting to move.
            _distance = walkStride * 0.5f;
        }

        private void Update()
        {
            var delta = transform.position - _lastPosition;
            delta.y = 0f;
            _lastPosition = transform.position;

            var travelled = delta.magnitude;
            var speed = Time.deltaTime > 0f ? travelled / Time.deltaTime : 0f;

            if (travelled > teleportDistance || (_health != null && _health.IsDead) || speed < minSpeed)
            {
                if (speed < minSpeed || travelled > teleportDistance)
                    _distance = walkStride * 0.5f;
                return;
            }

            _distance += travelled;
            var run = Mathf.InverseLerp(walkSpeed, runSpeed, speed);
            var stride = Mathf.Lerp(walkStride, runStride, run);
            if (_distance < stride)
                return;

            _distance -= stride;
            Step(Mathf.Lerp(0.75f, 1f, run));
        }

        private void Step(float loudness)
        {
            StepCount++;
            var clip = SoundUtility.Pick(clips, ref _lastClip);
            if (clip == null)
                return;

            _source.pitch = basePitch * Random.Range(pitchRange.x, pitchRange.y);
            _source.PlayOneShot(clip, volume * loudness);
        }
    }
}
