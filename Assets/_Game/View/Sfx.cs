using System.Collections.Generic;
using UnityEngine;

namespace Emberveil
{
    /// <summary>Plays short sounds from a fixed set of voices, plus one music track that crossfades.</summary>
    public sealed class Sfx : MonoBehaviour
    {
        const int Voices = 20;
        static Sfx _instance;

        public static float EffectsVolume = 0.9f, MusicVolume = 0.6f;
        /// <summary>Sounds get quieter with distance from this point.</summary>
        public static Vector3 Listener;

        readonly AudioSource[] _voices = new AudioSource[Voices];
        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> _lastPlayed = new Dictionary<string, float>();
        readonly Dictionary<string, (AudioSource Source, float Goal)> _places = new Dictionary<string, (AudioSource, float)>();
        readonly List<string> _placeNames = new List<string>();
        AudioSource _music, _oldMusic;
        string _track;
        int _next;

        void Awake()
        {
            _instance = this;
            for (int i = 0; i < Voices; i++) _voices[i] = NewSource();
            _music = NewSource();
            _oldMusic = NewSource();
            _music.loop = _oldMusic.loop = true;
            foreach (var clip in Resources.LoadAll<AudioClip>("Audio")) _clips[clip.name] = clip;
        }

        AudioSource NewSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        /// <summary>A sound in the world, faded and panned by where it happens.</summary>
        public static void At(string name, Vector3 position, float volume = 1f)
        {
            float distance = Vector3.Distance(position, Listener), near = Mathf.InverseLerp(30f, 9f, distance);
            if (near > 0.02f && _instance != null) _instance.Play(name, volume * near, Mathf.Clamp((position.x - Listener.x) / 22f, -0.7f, 0.7f), 0.06f, 0.05f);
        }

        public static void Ui(string name, float volume = 1f) { if (_instance != null) _instance.Play(name, volume, 0f, 0f, 0.03f); }

        /// <summary>Sets how loud the endless sound of a place should be. It fades there slowly, and stops when nobody hears it.</summary>
        public static void Place(string name, float volume)
        {
            if (_instance == null) return;
            var places = _instance._places;
            if (!places.TryGetValue(name, out var place))
            {
                if (volume <= 0f || !_instance._clips.TryGetValue(name, out var clip)) return;
                place.Source = _instance.NewSource();
                place.Source.loop = true;
                place.Source.volume = 0f;
                place.Source.clip = clip;
                _instance._placeNames.Add(name);
            }
            place.Goal = volume;
            places[name] = place;
        }

        /// <summary>A single sound at a place, softer than fights and anywhere from left to right.</summary>
        public static void Far(string name, float volume, float pan) { if (_instance != null) _instance.Play(name, volume, pan, 0.08f, 1f); }

        public static void Music(string track)
        {
            if (_instance == null || _instance._track == track) return;
            _instance._track = track;
            (_instance._music, _instance._oldMusic) = (_instance._oldMusic, _instance._music);
            _instance._clips.TryGetValue(track ?? "", out var clip);
            _instance._music.clip = clip;
            _instance._music.volume = 0f;
            if (clip != null) _instance._music.Play();
        }

        void Play(string name, float volume, float pan, float wobble, float spacing)
        {
            if (!_clips.TryGetValue(name, out var clip)) return;
            // The same sound several times in one frame only gets louder and harsher.
            if (_lastPlayed.TryGetValue(name, out float last) && Time.unscaledTime - last < spacing) return;
            _lastPlayed[name] = Time.unscaledTime;
            AudioSource voice = _voices[_next];
            _next = (_next + 1) % Voices;
            voice.Stop();
            voice.clip = clip;
            voice.volume = volume * EffectsVolume;
            voice.panStereo = pan;
            voice.pitch = 1f + Random.Range(-wobble, wobble);
            voice.Play();
        }

        void Update()
        {
            float step = Time.unscaledDeltaTime * 0.7f;
            _music.volume = Mathf.MoveTowards(_music.volume, MusicVolume * 0.55f, step);
            _oldMusic.volume = Mathf.MoveTowards(_oldMusic.volume, 0f, step);
            if (_oldMusic.volume <= 0f && _oldMusic.isPlaying) _oldMusic.Stop();
            foreach (string name in _placeNames)
            {
                var (source, goal) = _places[name];
                source.volume = Mathf.MoveTowards(source.volume, goal * EffectsVolume, Time.unscaledDeltaTime * 0.35f);
                if (source.volume > 0.004f) { if (!source.isPlaying) { source.time = Random.value * source.clip.length * 0.9f; source.Play(); } }
                else if (source.isPlaying && goal <= 0f) source.Stop();
            }
        }
    }
}
