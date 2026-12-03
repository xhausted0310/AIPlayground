using UnityEngine;

namespace AIPlayground.Gameplay
{
    internal static class SoundUtility
    {
        /// <summary>A 3D source for one-shot effects attached to a character.</summary>
        public static AudioSource CreateSource(GameObject owner, string name, float minDistance, float maxDistance,
            AudioRolloffMode rolloff)
        {
            var go = new GameObject(name);
            go.transform.SetParent(owner.transform, false);
            go.transform.localPosition = Vector3.up;
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = rolloff;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            return source;
        }

        /// <summary>Picks a random clip, never the same one twice in a row.</summary>
        public static AudioClip Pick(AudioClip[] clips, ref int last)
        {
            if (clips == null || clips.Length == 0)
                return null;
            var index = Random.Range(0, clips.Length);
            if (clips.Length > 1 && index == last)
                index = (index + 1) % clips.Length;
            last = index;
            return clips[index];
        }
    }
}
