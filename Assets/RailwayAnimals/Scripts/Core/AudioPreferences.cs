using UnityEngine;

namespace RailwayAnimals
{
    public enum SoundChannel { Music, Effects, Ambience }

    // Audio preferences have their own keys and never alter campaign or inventory saves.
    public sealed class AudioPreferences
    {
        const string Prefix = "RailwayAnimals.Audio.v1.";
        public float Music { get; private set; }
        public float Effects { get; private set; }
        public float Ambience { get; private set; }
        public bool Muted { get; private set; }
        public AudioPreferences()
        {
            Music = Read("Music", 0.45f); Effects = Read("Effects", 0.75f); Ambience = Read("Ambience", 0.50f);
            Muted = PlayerPrefs.GetInt(Prefix + "Muted", 0) != 0;
        }
        static float Read(string key, float fallback)
        {
            float value = PlayerPrefs.GetFloat(Prefix + key, fallback);
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp01(value);
        }
        public float Level(SoundChannel channel) => channel == SoundChannel.Music ? Music : channel == SoundChannel.Effects ? Effects : Ambience;
        public float Audible(SoundChannel channel) => Muted ? 0 : Level(channel);
        public void Set(SoundChannel channel, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return;
            value = Mathf.Clamp01(value);
            if (channel == SoundChannel.Music) Music = value;
            else if (channel == SoundChannel.Effects) Effects = value;
            else Ambience = value;
            PlayerPrefs.SetFloat(Prefix + channel, value); PlayerPrefs.Save();
        }
        public void ToggleMute()
        { Muted = !Muted; PlayerPrefs.SetInt(Prefix + "Muted", Muted ? 1 : 0); PlayerPrefs.Save(); }
    }
}
