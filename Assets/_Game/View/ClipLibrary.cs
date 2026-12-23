using System.Collections.Generic;
using UnityEngine;

namespace Emberveil
{
    /// <summary>All animation clips the game uses, found by name. Filled by the asset pipeline tool.</summary>
    public sealed class ClipLibrary : ScriptableObject
    {
        public AnimationClip[] clips = new AnimationClip[0];
        static Dictionary<string, AnimationClip> _byName;

        public static AnimationClip Get(string name)
        {
            if (_byName == null)
            {
                _byName = new Dictionary<string, AnimationClip>();
                foreach (var clip in Resources.Load<ClipLibrary>("Clips").clips) _byName[clip.name] = clip;
            }
            if (_byName.TryGetValue(name, out var found)) return found;
            Debug.LogError("Missing animation clip " + name);
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _byName = null;
    }
}
