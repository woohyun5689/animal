using UnityEngine;

namespace RailwayAnimals
{
    public enum GameSound { Click, Select, Plan, Undo, Confirm, Reject, Deposit, Craft, Build, Win, Lose, Upgrade, Gift, Warning }

    // Observe completed simulation transactions; never change gameplay to make sound.
    public sealed class GameAudio : System.IDisposable
    {
        const int SampleRate = 44100;
        readonly AudioSource uiSource, worldSource;
        readonly AudioClip[] clips = new AudioClip[14];
        readonly float[] nextSound = new float[14];
        RailwaySimulation observed;
        int delivered, crafted, built, actionFrame = -1;
        int incidentSerial, resolvedIncidents;
        bool incidentActive;
        GamePhase phase;
        bool stopped;
        float nextWorkSound;

        public GameAudio(GameObject owner)
        {
            uiSource = Source(owner, 0.48f);
            worldSource = Source(owner, 0.38f);
            clips[(int)GameSound.Click] = Notes("Button click", 0.09f, 0.05f, 920);
            clips[(int)GameSound.Select] = Notes("Animal selected", 0.16f, 0.07f, 660, 880);
            clips[(int)GameSound.Plan] = Notes("Rail planned", 0.12f, 0.06f, 1050);
            clips[(int)GameSound.Undo] = Notes("Plan removed", 0.18f, 0.07f, 780, 590);
            clips[(int)GameSound.Confirm] = Notes("Order accepted", 0.20f, 0.08f, 523, 784);
            clips[(int)GameSound.Reject] = Notes("Action unavailable", 0.20f, 0.08f, 260, 220);
            clips[(int)GameSound.Deposit] = Notes("Supplies delivered", 0.22f, 0.08f, 520, 650);
            clips[(int)GameSound.Craft] = Notes("Rail crafted", 0.26f, 0.09f, 880, 1320);
            clips[(int)GameSound.Build] = Notes("Rail installed", 0.21f, 0.08f, 360, 720);
            clips[(int)GameSound.Win] = Notes("Stage cleared", 1.20f, 0.19f, 523, 659, 784, 1047);
            clips[(int)GameSound.Lose] = Notes("Journey ended", 0.85f, 0.18f, 440, 349, 262);
            clips[(int)GameSound.Upgrade] = Notes("Animal upgraded", 0.50f, 0.11f, 659, 880, 1318);
            clips[(int)GameSound.Gift] = Notes("Gift received", 0.50f, 0.09f, 784, 988, 1175, 1568);
            clips[(int)GameSound.Warning] = Notes("Train stopped", 0.38f, 0.17f, 620, 620);
        }

        static AudioSource Source(GameObject owner, float volume)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = false;
            source.spatialBlend = 0; source.volume = volume;
            return source;
        }

        public void Click()
        {
            // Buttons whose action has its own cue should not sound twice.
            if (actionFrame != Time.frameCount) Play(GameSound.Click);
        }

        public void SetVolume(float level)
        { uiSource.volume = 0.48f * Mathf.Clamp01(level); worldSource.volume = 0.38f * Mathf.Clamp01(level); }

        public void Play(GameSound sound)
        {
            actionFrame = Time.frameCount;
            if (!Allow(sound, 0.08f)) return;
            uiSource.Stop();
            uiSource.PlayOneShot(clips[(int)sound]);
        }

        bool Allow(GameSound sound, float interval)
        {
            int index = (int)sound;
            if (Time.unscaledTime < nextSound[index]) return false;
            nextSound[index] = Time.unscaledTime + interval;
            return true;
        }

        public void Reset(RailwaySimulation game)
        {
            StopWorld();
            observed = game;
            Snapshot(game);
            nextWorkSound = 0;
            System.Array.Clear(nextSound, 0, nextSound.Length);
        }

        public void Observe(RailwaySimulation game)
        {
            if (observed != game) { Reset(game); return; }
            if (game.Phase != phase && game.Finished)
            {
                StopWorld();
                worldSource.PlayOneShot(clips[(int)(game.Phase == GamePhase.Won ? GameSound.Win : GameSound.Lose)]);
            }
            else if (game.Phase == GamePhase.Running)
            {
                var incident = game.Incidents.Current;
                // No advance rockfall cue: the existing event sound is allowed
                // only at impact. Crafting machines retain their own warning.
                bool incidentWarning = incident != null &&
                    ((!incident.IsRockfall && game.Incidents.StartedCount > incidentSerial) ||
                    (incident.Active && !incidentActive));
                if ((incidentWarning || (!game.Config.IsTutorial && game.TrainStopped && !stopped && !game.RouteComplete)) && Allow(GameSound.Warning, 5f))
                {
                    worldSource.Stop();
                    worldSource.PlayOneShot(clips[(int)GameSound.Warning]);
                    nextWorkSound = Time.unscaledTime + 0.45f;
                }
                else if (Time.unscaledTime >= nextWorkSound)
                {
                    // Coalesce simultaneous completions into one quiet cue.
                    GameSound? sound = game.Incidents.HandledCount > resolvedIncidents ? GameSound.Confirm :
                        game.NewRailsBuilt > built ? GameSound.Build :
                        game.CraftedRailCount > crafted ? GameSound.Craft :
                        game.DeliveredWood + game.DeliveredOre > delivered ? GameSound.Deposit : (GameSound?)null;
                    if (sound.HasValue)
                    {
                        worldSource.Stop();
                        worldSource.PlayOneShot(clips[(int)sound.Value]);
                        nextWorkSound = Time.unscaledTime + 0.35f;
                    }
                }
            }
            Snapshot(game);
        }

        void Snapshot(RailwaySimulation game)
        {
            delivered = game.DeliveredWood + game.DeliveredOre;
            crafted = game.CraftedRailCount; built = game.NewRailsBuilt;
            phase = game.Phase; stopped = game.TrainStopped;
            incidentSerial = game.Incidents.StartedCount;
            incidentActive = game.Incidents.Current != null && game.Incidents.Current.Active;
            resolvedIncidents = game.Incidents.HandledCount;
        }

        public void StopWorld() { worldSource.Stop(); }
        public void Stop() { uiSource.Stop(); StopWorld(); }

        static AudioClip Notes(string name, float duration, float spacing, params float[] frequencies)
        {
            var samples = new float[Mathf.CeilToInt(SampleRate * duration)];
            for (int i = 0; i < samples.Length; i++)
            {
                float time = (float)i / SampleRate, value = 0;
                for (int note = 0; note < frequencies.Length; note++)
                {
                    float t = time - note * spacing;
                    if (t < 0) continue;
                    float envelope = Mathf.Min(1, t / 0.004f) * Mathf.Exp(-t * 14);
                    float angle = 2 * Mathf.PI * frequencies[note] * t;
                    value += envelope * (0.46f * Mathf.Sin(angle) + 0.09f * Mathf.Sin(angle * 2.03f));
                }
                samples[i] = Mathf.Clamp(value, -0.85f, 0.85f) * Mathf.Clamp01((duration - time) / 0.035f);
            }
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public void Dispose()
        {
            if (uiSource != null) { uiSource.Stop(); Object.Destroy(uiSource); }
            if (worldSource != null) { worldSource.Stop(); Object.Destroy(worldSource); }
            foreach (var clip in clips) Object.Destroy(clip);
        }
    }
}
