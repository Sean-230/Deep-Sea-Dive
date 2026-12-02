using System;
using System.Collections.Generic;
using DeepSeaDive.UI;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // Sounds by file name (GDD 21.4): one-shots, loops, one music track and one ambience. Volumes follow Settings.
    public class AudioManager : MonoBehaviour
    {
        public AudioClip[] clips;                   // filled by GameBuild with everything in Assets/Audio
        public event Action<string> Started;        // a one-shot, or a loop that begins

        readonly Dictionary<string, AudioClip> named = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, AudioSource> loops = new Dictionary<string, AudioSource>();
        AudioSource effects, ui, music, ambience;
        string musicName, ambienceName;

        public string MusicName => musicName;
        public string AmbienceName => ambienceName;
        public bool Looping(string name) => loops.TryGetValue(name, out var s) && s.isPlaying;
        public float MusicVolume => PlayerPrefs.GetFloat(SettingsView.Keys[0], SettingsView.Defaults[0]);
        public float EffectsVolume => PlayerPrefs.GetFloat(SettingsView.Keys[1], SettingsView.Defaults[1]);
        public AudioSource MusicSource => music;
        public AudioSource EffectsSource => effects;

        void Awake()
        {
            foreach (var c in clips) named[c.name] = c;
            effects = Source();
            ui = Source();
            ui.ignoreListenerPause = true;          // menus still click while the game is paused
            music = Source();
            music.loop = true;
            ambience = Source();
            ambience.loop = true;
        }

        AudioSource Source()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0;
            return s;
        }

        AudioClip Clip(string name)
        {
            if (named.TryGetValue(name, out var c)) return c;
            Debug.LogError("AudioManager: no clip named " + name);
            return null;
        }

        public void Play(string name, float volume = 1) => Shot(effects, name, volume);
        public void PlayUI(string name) => Shot(ui, name, 1);

        void Shot(AudioSource source, string name, float volume)
        {
            var clip = Clip(name);
            if (!clip) return;
            source.PlayOneShot(clip, volume);
            Started?.Invoke(name);
        }

        public void Loop(string name, bool on, float volume = 1)
        {
            if (!loops.TryGetValue(name, out var s))
            {
                if (!on) return;
                s = Source();
                s.clip = Clip(name);
                s.loop = true;
                loops[name] = s;
            }
            s.volume = volume * EffectsVolume;
            if (on && !s.isPlaying) { s.Play(); Started?.Invoke(name); }
            else if (!on && s.isPlaying) s.Stop();
        }

        public void Music(string name) => Track(music, ref musicName, name);
        public void Ambience(string name) => Track(ambience, ref ambienceName, name);

        void Track(AudioSource source, ref string current, string name)
        {
            if (current == name) return;
            current = name;
            source.Stop();
            if (name == null) return;
            source.clip = Clip(name);
            source.Play();
            Started?.Invoke(name);
        }

        public void StopAll()
        {
            foreach (var s in loops.Values) s.Stop();
            effects.Stop();
            Music(null);
            Ambience(null);
        }

        void Update()
        {
            effects.volume = ui.volume = ambience.volume = EffectsVolume;
            music.volume = MusicVolume;
        }
    }
}
