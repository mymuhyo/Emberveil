using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Emberveil
{
    /// <summary>Plays one clip at a time on an Animator with a short crossfade, without an Animator Controller.</summary>
    public sealed class ClipPlayer
    {
        PlayableGraph _graph;
        AnimationMixerPlayable _mixer;
        AnimationClipPlayable _current;
        AnimationClip _clip;
        int _slot;
        float _fade, _fadeTime;

        public ClipPlayer(Animator animator)
        {
            _graph = PlayableGraph.Create("Unit");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            AnimationPlayableOutput.Create(_graph, "Animation", animator).SetSourcePlayable(_mixer);
            _graph.Play();
        }

        public AnimationClip Clip => _clip;

        /// <summary>True once a non-looping clip has reached its end.</summary>
        public bool Finished => _clip == null || (!_clip.isLooping && _current.GetTime() >= _clip.length);

        public void Play(AnimationClip clip, float speed = 1f, float fade = 0.12f, bool restart = false, float from = 0f)
        {
            if (clip == null) return;
            if (clip == _clip && !restart) { _current.SetSpeed(speed); return; }

            int next = 1 - _slot;
            var old = _mixer.GetInput(next);
            if (old.IsValid()) { _graph.Disconnect(_mixer, next); old.Destroy(); }
            _current = AnimationClipPlayable.Create(_graph, clip);
            _current.SetApplyFootIK(false);
            _current.SetSpeed(speed);
            _current.SetTime(from);
            _graph.Connect(_current, 0, _mixer, next);
            bool first = _clip == null;
            _slot = next;
            _clip = clip;
            _fadeTime = first ? 0f : fade;
            _fade = 0f;
            Tick(0f);
        }

        public void Tick(float dt)
        {
            if (_clip == null) return;
            _fade += dt;
            float weight = _fadeTime <= 0f ? 1f : Mathf.Clamp01(_fade / _fadeTime);
            _mixer.SetInputWeight(_slot, weight);
            _mixer.SetInputWeight(1 - _slot, 1f - weight);
        }

        public void Destroy() { if (_graph.IsValid()) _graph.Destroy(); }
    }
}
