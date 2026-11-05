using UnityEngine;

namespace RailwayAnimals
{
    public enum JourneyMusicScreen { Title, Workshop, StageSelection, Gameplay, Result }

    // Mureka recordings are prepared offline. Only presentation reads game pressure;
    // music selection never changes simulation timing, incidents or resources.
    public sealed class JourneySoundscape : System.IDisposable
    {
        enum Score { Title, Workshop, Map, Journey, Pressure, Count }
        const float CrossfadeSeconds = 1.6f;
        readonly AudioSource[] scores = new AudioSource[(int)Score.Count];
        readonly float[] weights = new float[(int)Score.Count];
        readonly AudioSource forest, train;
        bool suspended, hasSelection, pressure;
        Score selected;
        float pressureTime, reliefTime, musicGain, musicLevel;

        public JourneySoundscape(GameObject owner)
        {
            scores[(int)Score.Title] = MusicSource(owner, "StarlightBridge");
            scores[(int)Score.Workshop] = MusicSource(owner, "LittleWorkshop");
            scores[(int)Score.Map] = MusicSource(owner, "AnimalFriends");
            scores[(int)Score.Journey] = MusicSource(owner, "ForestJourney");
            scores[(int)Score.Pressure] = MusicSource(owner, "KeepBuilding");
            forest = Source(owner, "Audio/ForestEvening", 210);
            train = Source(owner, "Audio/TrainRunning", 200);
        }

        static AudioSource MusicSource(GameObject owner, string name)
        {
            var source = Source(owner, "Audio/Mureka/" + name, 180);
            if (source.clip == null) source.clip = Resources.Load<AudioClip>("Audio/StarlightJourney");
            return source;
        }

        static AudioSource Source(GameObject owner, string path, int priority)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = true; source.spatialBlend = 0;
            source.priority = priority; source.volume = 0;
            source.clip = Resources.Load<AudioClip>(path);
            return source;
        }
        public void Update(AudioPreferences preferences, bool focused, JourneyMusicScreen screen,
            bool paused, bool travelling, bool transitioning, float intensity)
        {
            if (!focused) { Suspend(); return; }
            suspended = false;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            bool menu = screen != JourneyMusicScreen.Gameplay;
            bool activeScore = !menu && !paused && !transitioning;
            UpdatePressure(activeScore, Mathf.Clamp01(intensity), dt);

            // Keep the outgoing theme through loading, then crossfade to the visible
            // destination. Danger music must not survive a pause or hidden gameplay.
            if (!transitioning || !hasSelection || selected == Score.Pressure)
                selected = Theme(screen);
            hasSelection = true;
            if (!activeScore)
            {
                var danger = scores[(int)Score.Pressure];
                weights[(int)Score.Pressure] = 0;
                danger.volume = 0;
                danger.Pause();
            }

            float scoreVolume = preferences.Audible(SoundChannel.Music);
            // Lowering/muting applies immediately; raising/resuming fades in.
            musicGain = Mathf.Min(scoreVolume, Mathf.MoveTowards(musicGain, scoreVolume, dt * 0.6f));
            float fade = transitioning ? 0.65f : 1f;
            float targetLevel = (menu ? 0.58f : paused ? 0.25f : 0.42f) * fade;
            musicLevel = Mathf.MoveTowards(musicLevel, targetLevel, dt * 0.4f);
            for (int i = 0; i < scores.Length; i++)
            {
                weights[i] = Mathf.MoveTowards(weights[i], i == (int)selected ? 1 : 0, dt / CrossfadeSeconds);
                var source = scores[i];
                source.volume = weights[i] * musicGain * musicLevel;
                // A faded-out stream pauses at its current position. Returning to a
                // screen or leaving pressure resumes the tune instead of its intro.
                PlayOrPause(source, source.volume > 0);
            }

            float forestLevel = preferences.Audible(SoundChannel.Ambience) * (paused && !menu ? 0 : menu ? 0.20f : 0.45f);
            float trainLevel = preferences.Audible(SoundChannel.Ambience) * (travelling && !menu && !paused ? 0.48f : 0);
            Set(forest, forestLevel * fade); Set(train, trainLevel * fade);
        }

        void UpdatePressure(bool active, float intensity, float dt)
        {
            if (!active)
            {
                pressure = false;
                pressureTime = reliefTime = 0;
                return;
            }
            // Separate thresholds and dwell times prevent rapid track switching.
            // Read only current pressure, never future incident schedules.
            if (!pressure)
            {
                pressureTime = intensity >= 0.60f ? pressureTime + dt : 0;
                if (pressureTime >= 1.25f) { pressure = true; pressureTime = reliefTime = 0; }
            }
            else
            {
                reliefTime = intensity <= 0.38f ? reliefTime + dt : 0;
                if (reliefTime >= 2.5f) { pressure = false; pressureTime = reliefTime = 0; }
            }
        }

        Score Theme(JourneyMusicScreen screen)
        {
            switch (screen)
            {
                case JourneyMusicScreen.Title:
                case JourneyMusicScreen.Result: return Score.Title;
                case JourneyMusicScreen.Workshop: return Score.Workshop;
                case JourneyMusicScreen.StageSelection: return Score.Map;
                default: return pressure ? Score.Pressure : Score.Journey;
            }
        }

        static void Set(AudioSource source, float target)
        {
            if (source.clip == null) return;
            source.volume = Mathf.MoveTowards(source.volume, target, Mathf.Min(Time.unscaledDeltaTime, 0.1f) * 0.8f);
            PlayOrPause(source, source.volume > 0);
        }

        static void PlayOrPause(AudioSource source, bool playing)
        {
            if (source.clip == null) return;
            if (playing && !source.isPlaying)
            { source.UnPause(); if (!source.isPlaying) source.Play(); }
            if (!playing && source.isPlaying) source.Pause();
        }

        public void Suspend()
        {
            if (suspended) return;
            suspended = true;
            musicGain = 0;
            foreach (var source in scores) { source.volume = 0; source.Pause(); }
            forest.volume = train.volume = 0;
            forest.Pause(); train.Pause();
        }

        public void ApplyMute(bool muted)
        {
            if (!muted) return;
            musicGain = 0;
            foreach (var source in scores) { source.volume = 0; source.Pause(); }
            forest.volume = train.volume = 0;
            forest.Pause(); train.Pause();
        }

        public void Dispose()
        {
            foreach (var source in scores)
                if (source != null) { source.Stop(); Object.Destroy(source); }
            foreach (var source in new[] { forest, train })
                if (source != null) { source.Stop(); Object.Destroy(source); }
        }
    }
}
