using UnityEngine;

namespace AIPlayground.Gameplay
{
    /// <summary>
    /// Pain and death sounds driven by <see cref="Health"/>. Rapid hits are throttled so a burst
    /// of bolts gives one or two grunts instead of a stutter; the killing hit plays only the death sound.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class HealthAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip[] hurtClips;
        [SerializeField] private AudioClip deathClip;
        [SerializeField, Range(0f, 1f)] private float hurtVolume = 0.7f;
        [SerializeField, Range(0f, 1f)] private float deathVolume = 0.9f;
        [SerializeField] private Vector2 pitchRange = new(0.95f, 1.05f);
        [SerializeField, Tooltip("Minimum time between two hurt sounds")] private float hurtCooldown = 0.35f;
        [SerializeField] private float minDistance = 5f;
        [SerializeField] private float maxDistance = 50f;

        private Health _health;
        private AudioSource _source;
        private float _nextHurt;
        private int _lastHurt = -1;

        public int HurtSoundsPlayed { get; private set; }
        public int DeathSoundsPlayed { get; private set; }

        public void SetClips(AudioClip[] hurt, AudioClip death)
        {
            hurtClips = hurt;
            deathClip = death;
        }

        private void Awake()
        {
            _health = GetComponent<Health>();
            _source = SoundUtility.CreateSource(gameObject, "Voice Audio", minDistance, maxDistance, AudioRolloffMode.Logarithmic);
            _source.priority = 96;
        }

        private void OnEnable()
        {
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
        }

        private void OnDisable()
        {
            _health.Damaged -= OnDamaged;
            _health.Died -= OnDied;
        }

        private void OnDamaged(float amount, GameObject attacker)
        {
            if (_health.IsDead || Time.time < _nextHurt)
                return;

            var clip = SoundUtility.Pick(hurtClips, ref _lastHurt);
            if (clip == null)
                return;

            _nextHurt = Time.time + hurtCooldown;
            _source.pitch = Random.Range(pitchRange.x, pitchRange.y);
            _source.PlayOneShot(clip, hurtVolume);
            HurtSoundsPlayed++;
        }

        private void OnDied()
        {
            if (deathClip == null)
                return;

            // Cut a grunt that may still be playing: the death sound takes over.
            _source.Stop();
            _source.pitch = Random.Range(pitchRange.x, pitchRange.y);
            _source.PlayOneShot(deathClip, deathVolume);
            DeathSoundsPlayed++;
        }
    }
}
