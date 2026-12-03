using UnityEngine;

namespace AIPlayground.Gameplay
{
    /// <summary>
    /// Weapon sounds: the shot, the impact where the bolt lands (a body hit on characters, a knock
    /// on walls and the floor) and the two halves of the reload (cranking, then the latch).
    /// </summary>
    [RequireComponent(typeof(Weapon))]
    public class WeaponAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip[] shotClips;
        [SerializeField] private AudioClip[] bodyHitClips;
        [SerializeField] private AudioClip[] surfaceHitClips;
        [SerializeField] private AudioClip reloadStartClip;
        [SerializeField] private AudioClip reloadEndClip;

        [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float bodyHitVolume = 0.9f;
        [SerializeField, Range(0f, 1f)] private float surfaceHitVolume = 0.5f;
        [SerializeField, Range(0f, 1f)] private float reloadVolume = 0.6f;
        [SerializeField] private Vector2 pitchRange = new(0.94f, 1.06f);
        [SerializeField] private float minDistance = 6f;
        [SerializeField] private float maxDistance = 60f;

        private Weapon _weapon;
        private AudioSource _source;
        private int _lastShot = -1;
        private int _lastBodyHit = -1;
        private int _lastSurfaceHit = -1;

        public int ShotsPlayed { get; private set; }
        public int ReloadSoundsPlayed { get; private set; }
        public int ImpactsPlayed { get; private set; }
        public AudioClip LastClip { get; private set; }

        public void SetClips(AudioClip[] shots, AudioClip[] bodyHits, AudioClip[] surfaceHits, AudioClip reloadStart,
            AudioClip reloadEnd)
        {
            shotClips = shots;
            bodyHitClips = bodyHits;
            surfaceHitClips = surfaceHits;
            reloadStartClip = reloadStart;
            reloadEndClip = reloadEnd;
        }

        private void Awake()
        {
            _weapon = GetComponent<Weapon>();
            _source = SoundUtility.CreateSource(gameObject, "Weapon Audio", minDistance, maxDistance, AudioRolloffMode.Logarithmic);
            _source.priority = 64;
        }

        private void OnEnable()
        {
            _weapon.Fired += OnFired;
            _weapon.Hit += OnHit;
            _weapon.ReloadStarted += OnReloadStarted;
            _weapon.Reloaded += OnReloaded;
        }

        private void OnDisable()
        {
            _weapon.Fired -= OnFired;
            _weapon.Hit -= OnHit;
            _weapon.ReloadStarted -= OnReloadStarted;
            _weapon.Reloaded -= OnReloaded;
        }

        private float RandomPitch => Random.Range(pitchRange.x, pitchRange.y);

        private void OnFired()
        {
            if (Play(SoundUtility.Pick(shotClips, ref _lastShot), volume))
                ShotsPlayed++;
        }

        private void OnHit(Vector3 point, Health target)
        {
            var clip = target != null
                ? SoundUtility.Pick(bodyHitClips, ref _lastBodyHit)
                : SoundUtility.Pick(surfaceHitClips, ref _lastSurfaceHit);
            if (clip == null)
                return;

            SoundUtility.PlayAt(clip, point, target != null ? bodyHitVolume : surfaceHitVolume, RandomPitch, 4f, maxDistance);
            LastClip = clip;
            ImpactsPlayed++;
        }

        private void OnReloadStarted()
        {
            if (Play(reloadStartClip, reloadVolume))
                ReloadSoundsPlayed++;
        }

        private void OnReloaded()
        {
            if (Play(reloadEndClip, reloadVolume))
                ReloadSoundsPlayed++;
        }

        private bool Play(AudioClip clip, float clipVolume)
        {
            if (clip == null)
                return false;

            _source.pitch = RandomPitch;
            _source.PlayOneShot(clip, clipVolume);
            LastClip = clip;
            return true;
        }
    }
}
