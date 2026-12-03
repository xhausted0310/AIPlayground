using UnityEngine;

namespace AIPlayground.Gameplay
{
    /// <summary>Plays a randomised shot sound every time the weapon fires.</summary>
    [RequireComponent(typeof(Weapon))]
    public class WeaponAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip[] shotClips;
        [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
        [SerializeField] private Vector2 pitchRange = new(0.94f, 1.06f);
        [SerializeField] private float minDistance = 6f;
        [SerializeField] private float maxDistance = 60f;

        private Weapon _weapon;
        private AudioSource _source;
        private int _lastClip = -1;

        public int ShotsPlayed { get; private set; }
        public AudioClip LastClip { get; private set; }

        public void SetClips(AudioClip[] clips) => shotClips = clips;

        private void Awake()
        {
            _weapon = GetComponent<Weapon>();
            _source = SoundUtility.CreateSource(gameObject, "Weapon Audio", minDistance, maxDistance, AudioRolloffMode.Logarithmic);
            _source.priority = 64;
        }

        private void OnEnable() => _weapon.Fired += OnFired;
        private void OnDisable() => _weapon.Fired -= OnFired;

        private void OnFired()
        {
            var clip = SoundUtility.Pick(shotClips, ref _lastClip);
            if (clip == null)
                return;

            _source.pitch = Random.Range(pitchRange.x, pitchRange.y);
            _source.PlayOneShot(clip, volume);
            LastClip = clip;
            ShotsPlayed++;
        }
    }
}
