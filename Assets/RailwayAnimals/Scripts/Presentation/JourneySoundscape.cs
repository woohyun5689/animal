using UnityEngine;

namespace RailwayAnimals
{
    // Original loop assets are prepared offline; no synthesis work in gameplay frames.
    public sealed class JourneySoundscape : System.IDisposable
    {
        readonly AudioSource music, forest, train, pulse, urgency;
        bool suspended;
        public JourneySoundscape(GameObject owner)
        {
            music = Source(owner, "Audio/StarlightJourney", 180);
            forest = Source(owner, "Audio/ForestEvening", 210);
            train = Source(owner, "Audio/TrainRunning", 200);
            pulse = Source(owner, "Audio/JourneyPulse", 185);
            urgency = Source(owner, "Audio/JourneyUrgency", 186);
        }
        static AudioSource Source(GameObject owner, string path, int priority)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = true; source.spatialBlend = 0;
            source.priority = priority; source.volume = 0;
            source.clip = Resources.Load<AudioClip>(path);
            return source;
        }
        public void Update(AudioPreferences preferences, bool focused, bool menu, bool paused, bool travelling, bool transitioning,
            float intensity)
        {
            if (!focused) { Suspend(); return; }
            if (suspended)
            {
                suspended = false;
                music.UnPause(); forest.UnPause(); train.UnPause();
            }
            // The existing score keeps its tempo; percussion layers follow current
            // rail pressure. Stopping the train still leaves the urgent score active.
            bool activeScore = !menu && !paused && !transitioning;
            intensity = activeScore ? Mathf.Clamp01(intensity) : 0;
            float scoreVolume = preferences.Audible(SoundChannel.Music);
            float musicLevel = scoreVolume * (menu ? 0.58f : paused ? 0.25f : Mathf.Lerp(0.40f, 0.29f, intensity));
            float forestLevel = preferences.Audible(SoundChannel.Ambience) * (paused && !menu ? 0 : menu ? 0.20f : 0.45f);
            float trainLevel = preferences.Audible(SoundChannel.Ambience) * (travelling && !menu && !paused ? 0.48f : 0);
            float fade = transitioning ? 0.65f : 1f;
            Set(music, musicLevel * fade); Set(forest, forestLevel * fade); Set(train, trainLevel * fade);
            // Quiet, suspended or hidden gameplay must not retain a danger rhythm.
            bool rhythmRunning = activeScore && scoreVolume > 0;
            SetRhythm(pulse, scoreVolume * 0.48f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.08f, 0.7f, intensity)), rhythmRunning);
            SetRhythm(urgency, scoreVolume * 0.42f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.55f, 1f, intensity)), rhythmRunning);
        }
        void SetRhythm(AudioSource source, float target, bool running)
        {
            if (source.clip == null) return;
            if (!running)
            {
                source.volume = 0;
                if (source.isPlaying) source.Pause();
                return;
            }
            if (!source.isPlaying)
            {
                // Both six-second stems divide the 48-second/80-bpm music loop.
                // Rejoin its sample position after menus, pause, mute or focus loss.
                source.timeSamples = music.clip != null && music.isPlaying ?
                    (int)((long)music.timeSamples * source.clip.frequency / music.clip.frequency % source.clip.samples) : 0;
                source.Play();
            }
            source.volume = Mathf.MoveTowards(source.volume, target, Mathf.Min(Time.unscaledDeltaTime, 0.1f) * 0.6f);
        }
        static void Set(AudioSource source, float target)
        {
            if (source.clip == null) return;
            source.volume = Mathf.MoveTowards(source.volume, target, Mathf.Min(Time.unscaledDeltaTime, 0.1f) * 0.8f);
            if (target > 0 && !source.isPlaying)
            { source.UnPause(); if (!source.isPlaying) source.Play(); }
            if (target <= 0 && source.volume <= 0 && source.isPlaying) source.Pause();
        }
        public void Suspend()
        {
            if (suspended) return;
            suspended = true; music.Pause(); forest.Pause(); train.Pause(); pulse.Pause(); urgency.Pause();
        }
        public void ApplyMute(bool muted)
        { if (muted) music.volume = forest.volume = train.volume = pulse.volume = urgency.volume = 0; }
        public void Dispose()
        {
            foreach (var source in new[] { music, forest, train, pulse, urgency })
                if (source != null) { source.Stop(); Object.Destroy(source); }
        }
    }
}
