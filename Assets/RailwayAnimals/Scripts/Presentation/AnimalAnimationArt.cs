using System;
using UnityEngine;

namespace RailwayAnimals
{
    public enum AnimalMotion { Idle, Walk, Chop, Mine, Build }

    // Each sheet has one pixel scale and foot anchors. Walking retains the
    // original art; the five-frame work sheets match its neutral body height.
    public static class AnimalAnimationArt
    {
        public const int WalkFrameCount = 4;
        public const int WorkFrameCount = 5;

        [Serializable]
        public sealed class Frame
        {
            public float x, y, width, height, anchorX, anchorY;
        }

        [Serializable]
        public sealed class Sheet
        {
            public float width, height, pixelsPerUnit;
            public Frame[] frames;
        }

        static readonly string[] names = { "BeaverActions-v1", "BearActions-v2", "RaccoonActions-v2" };
        static readonly string[] workNames = { "BeaverWork-v1", "BearWork-v1", "RaccoonWork-v1" };
        static readonly Sprite[][] frames = new Sprite[3][];
        static readonly Sprite[][] workFrames = new Sprite[3][];
        static readonly bool[] loaded = new bool[3];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i] != null)
                    foreach (var sprite in frames[i]) if (sprite != null) UnityEngine.Object.Destroy(sprite);
                if (workFrames[i] != null)
                    foreach (var sprite in workFrames[i]) if (sprite != null) UnityEngine.Object.Destroy(sprite);
                frames[i] = null;
                workFrames[i] = null;
                loaded[i] = false;
            }
        }

        public static Sprite Get(int animalId, AnimalMotion motion, int frame)
        {
            if (animalId < 0 || animalId >= names.Length) return null;
            if (!loaded[animalId]) Load(animalId);
            if (motion == AnimalMotion.Idle || motion == AnimalMotion.Walk)
            {
                // Keep the existing walk sequence, scale, pivot and resting pose.
                int column = motion == AnimalMotion.Idle ? 1 : Mathf.Clamp(frame, 0, WalkFrameCount - 1);
                return frames[animalId] == null ? null : frames[animalId][column];
            }
            int row = motion == AnimalMotion.Chop ? 0 : motion == AnimalMotion.Mine ? 1 : 2;
            int workColumn = Mathf.Clamp(frame, 0, WorkFrameCount - 1);
            if (workFrames[animalId] != null)
                return workFrames[animalId][row * WorkFrameCount + workColumn];
            // Missing new art can still show the old four-pose work sequence.
            // Its wind-up serves both the new wind-up and downswing phases.
            int fallbackColumn = workColumn > 1 ? workColumn - 1 : workColumn;
            return frames[animalId] == null ? null : frames[animalId][(row + 1) * WalkFrameCount + fallbackColumn];
        }

        static void Load(int animalId)
        {
            loaded[animalId] = true;
            frames[animalId] = LoadSheet(names[animalId], WalkFrameCount * 4);
            workFrames[animalId] = LoadSheet(workNames[animalId], WorkFrameCount * 3);
        }

        static Sprite[] LoadSheet(string name, int frameCount)
        {
            string path = "Art/" + name;
            var texture = Resources.Load<Texture2D>(path);
            var metadata = Resources.Load<TextAsset>(path + "-frames");
            if (texture == null || metadata == null) return null;
            var sheet = JsonUtility.FromJson<Sheet>(metadata.text);
            if (sheet == null || sheet.frames == null || sheet.frames.Length != frameCount ||
                sheet.width <= 0 || sheet.height <= 0 || sheet.pixelsPerUnit <= 0) return null;
            foreach (Frame f in sheet.frames)
                if (f == null || f.width <= 0 || f.height <= 0 || f.x < 0 || f.y < 0 ||
                    f.x + f.width > sheet.width || f.y + f.height > sheet.height ||
                    f.anchorX < f.x || f.anchorX > f.x + f.width ||
                    f.anchorY < f.y || f.anchorY > f.y + f.height) return null;
            float sx = texture.width / sheet.width, sy = texture.height / sheet.height;
            var result = new Sprite[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                Frame f = sheet.frames[i];
                Rect rect = new Rect(f.x * sx, (sheet.height - f.y - f.height) * sy, f.width * sx, f.height * sy);
                Vector2 pivot = new Vector2((f.anchorX - f.x) / f.width, (f.y + f.height - f.anchorY) / f.height);
                var sprite = Sprite.Create(texture, rect, pivot, sheet.pixelsPerUnit * sx, 0, SpriteMeshType.FullRect);
                sprite.name = name + " frame " + i;
                result[i] = sprite;
            }
            return result;
        }
    }
}
