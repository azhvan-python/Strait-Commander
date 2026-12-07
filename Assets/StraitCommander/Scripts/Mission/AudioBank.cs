using System.Collections.Generic;
using UnityEngine;

namespace StraitCommander.Mission
{
    /// <summary>Loads clips from Resources/Audio by name and plays simple one-shots.</summary>
    public static class AudioBank
    {
        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        public static AudioClip Get(string name)
        {
            AudioClip clip;
            if (cache.TryGetValue(name, out clip) && clip != null) return clip;
            clip = Resources.Load<AudioClip>("Audio/" + name);
            if (clip == null && !cache.ContainsKey(name)) Debug.LogWarning("[Audio] Resources/Audio/" + name + " not found.");
            cache[name] = clip;
            return clip;
        }

        public static void Play2D(string name, float volume = 1f, float delay = 0f)
        {
            var clip = Get(name); if (clip == null) return;
            var go = new GameObject("OneShot_" + name);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.volume = volume; s.spatialBlend = 0f; s.playOnAwake = false;
            s.PlayDelayed(delay);
            Object.Destroy(go, clip.length + delay + 0.5f);
        }
    }
}
