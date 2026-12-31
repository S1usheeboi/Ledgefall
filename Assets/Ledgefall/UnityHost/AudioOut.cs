using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ledgefall.Client;
using UnityEngine;

namespace Ledgefall.UnityHost
{
    /// <summary>Plays generated sounds, or recorded ones found in Resources/Audio under the same names.</summary>
    public sealed class AudioOut
    {
        private readonly AudioClip[] _clips = new AudioClip[(int)Sfx.Total];
        private readonly AudioSource[] _voices = new AudioSource[14];
        private readonly float[] _lastPlayed = new float[(int)Sfx.Total];
        private readonly AudioSource _music;
        private readonly Dictionary<Music, AudioClip> _songs = new Dictionary<Music, AudioClip>();
        private readonly Dictionary<Music, Task<float[]>> _rendering = new Dictionary<Music, Task<float[]>>();
        private Music? _wanted;
        private int _next;

        public AudioOut(GameObject owner)
        {
            for (int i = 0; i < _clips.Length; i++)
            {
                string name = ((Sfx)i).ToString();
                _clips[i] = Resources.Load<AudioClip>("Audio/" + name) ?? Clip(name, Synth.Render((Sfx)i));
                _lastPlayed[i] = -1;
            }
            for (int i = 0; i < _voices.Length; i++) { _voices[i] = owner.AddComponent<AudioSource>(); _voices[i].playOnAwake = false; }
            _music = owner.AddComponent<AudioSource>();
            _music.loop = true;
            _music.playOnAwake = false;
            foreach (Music m in Enum.GetValues(typeof(Music)))
            {
                var recorded = Resources.Load<AudioClip>("Audio/Music" + m);
                if (recorded != null) _songs[m] = recorded;
                else _rendering[m] = Task.Run(() => Synth.Render(m)); // Takes a moment, so it must not delay start-up.
            }
        }

        private static AudioClip Clip(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, Synth.Rate, false);
            c.SetData(data, 0);
            return c;
        }

        public void Play(Sfx s, float volume, float pitch)
        {
            // The same sound twice within a few milliseconds only gets louder, never better.
            if (volume <= 0.001f || Time.unscaledTime - _lastPlayed[(int)s] < 0.03f) return;
            _lastPlayed[(int)s] = Time.unscaledTime;
            var v = _voices[_next++ % _voices.Length];
            v.clip = _clips[(int)s];
            v.volume = volume;
            v.pitch = pitch;
            v.Play();
        }

        public void PlayMusic(Music m, float volume)
        {
            _music.volume = volume * 0.7f;
            _wanted = m;
        }

        public void Update()
        {
            foreach (Music m in new List<Music>(_rendering.Keys))
            {
                var task = _rendering[m];
                if (!task.IsCompleted) continue;
                _rendering.Remove(m);
                if (task.Status == TaskStatus.RanToCompletion) _songs[m] = Clip("Music" + m, task.Result);
            }
            if (_wanted == null || !_songs.TryGetValue(_wanted.Value, out var clip) || _music.clip == clip) return;
            _music.clip = clip;
            _music.Play();
        }
    }
}
