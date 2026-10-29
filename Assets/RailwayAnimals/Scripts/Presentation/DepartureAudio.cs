using UnityEngine;

namespace RailwayAnimals
{
    // Original synthesized UI sounds, independent of simulation and world distance.
    public sealed class DepartureAudio : System.IDisposable
    {
        const int SampleRate = 44100;
        const float Tau = Mathf.PI * 2;
        readonly AudioSource source;
        readonly AudioListener ownedListener;
        readonly AudioClip[] clips = new AudioClip[4];
        int lastBeat = -1;

        public DepartureAudio(GameObject owner, Camera camera)
        {
            // Runtime-created cameras in this project do not include a listener.
            bool hasListener = false;
            foreach (var listener in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (listener.isActiveAndEnabled) { hasListener = true; break; }
            if (!hasListener) ownedListener = camera.gameObject.AddComponent<AudioListener>();

            // Keep audio on the host so hiding the countdown does not cut off the whistle.
            source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0;
            source.volume = 0.65f;
            source.priority = 64;
            clips[0] = Bell("Countdown 3", 659.25f);
            clips[1] = Bell("Countdown 2", 783.99f);
            clips[2] = Bell("Countdown 1", 987.77f);
            clips[3] = SteamWhistle();
        }

        public void Begin() { Stop(); PlayBeat(0); }
        public void SetVolume(float level) { source.volume = 0.65f * Mathf.Clamp01(level); }

        public void PlayBeat(int beat)
        {
            beat = Mathf.Clamp(beat, 0, 3);
            if (beat == lastBeat) return;
            lastBeat = beat;
            source.PlayOneShot(clips[beat]);
        }

        public void Stop()
        {
            source.Stop();
            lastBeat = -1;
        }

        static AudioClip Bell(string name, float frequency)
        {
            const float duration = 0.30f;
            var samples = new float[Mathf.CeilToInt(SampleRate * duration)];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / SampleRate;
                float envelope = Mathf.Min(1, t / 0.006f) * Mathf.Exp(-t * 15) *
                    Mathf.Clamp01((duration - t) / 0.03f);
                samples[i] = envelope * (0.47f * Mathf.Sin(Tau * frequency * t) +
                    0.12f * Mathf.Sin(Tau * frequency * 2.01f * t));
            }
            return Clip(name, samples);
        }

        static AudioClip SteamWhistle()
        {
            const float duration = 2f;
            var samples = new float[Mathf.CeilToInt(SampleRate * duration)];
            var random = new System.Random(31021);
            float air = 0;
            double phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / SampleRate;
                // One sustained, rounded steam whistle: a soft pressure rise,
                // airy held note, then a long release. No chuff or wheel sounds.
                float envelope = Mathf.SmoothStep(0, 1, t / 0.14f) *
                    Mathf.SmoothStep(0, 1, (duration - t) / 0.65f);
                float frequency = Mathf.Lerp(455, 510, Mathf.SmoothStep(0, 1, t / 0.22f)) -
                    25 * Mathf.SmoothStep(0, 1, (t - 1.35f) / 0.65f) +
                    2.5f * Mathf.Sin(Tau * 4.2f * t);
                phase += Tau * frequency / SampleRate;
                air = Mathf.Lerp(air, (float)random.NextDouble() * 2 - 1, 0.18f);
                float tone = 0.43f * (float)System.Math.Sin(phase) +
                    0.10f * (float)System.Math.Sin(phase * 2) +
                    0.025f * (float)System.Math.Sin(phase * 3);
                samples[i] = envelope * (tone + air * 0.065f);
            }
            return Clip("Steam locomotive long whistle", samples);
        }

        static AudioClip Clip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public void Dispose()
        {
            if (source != null) { source.Stop(); Object.Destroy(source); }
            foreach (var clip in clips) Object.Destroy(clip);
            if (ownedListener != null) Object.Destroy(ownedListener);
        }
    }
}
