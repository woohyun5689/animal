using System;
using UnityEngine;

namespace RailwayAnimals
{
    public enum AnimalMotion { Idle, Walk, Chop, Mine, Build }

    // All frames share a per-animal pixel scale and a ground anchor, so tools
    // extending above or beside the body never resize the character itself.
    public static class AnimalAnimationArt
    {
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
        static readonly Sprite[][] frames = new Sprite[3][];
        static readonly bool[] loaded = new bool[3];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i] != null)
                    foreach (var sprite in frames[i]) if (sprite != null) UnityEngine.Object.Destroy(sprite);
                frames[i] = null;
                loaded[i] = false;
            }
        }

        public static Sprite Get(int animalId, AnimalMotion motion, int frame)
        {
            if (animalId < 0 || animalId >= names.Length) return null;
            if (!loaded[animalId]) Load(animalId);
            if (frames[animalId] == null) return null;
            int row = motion == AnimalMotion.Chop ? 1 : motion == AnimalMotion.Mine ? 2 : motion == AnimalMotion.Build ? 3 : 0;
            // The passing walk pose has both paws under the body and doubles as idle.
            int column = motion == AnimalMotion.Idle ? 1 : Mathf.Clamp(frame, 0, 3);
            return frames[animalId][row * 4 + column];
        }

        static void Load(int animalId)
        {
            loaded[animalId] = true;
            string path = "Art/" + names[animalId];
            var texture = Resources.Load<Texture2D>(path);
            var metadata = Resources.Load<TextAsset>(path + "-frames");
            if (texture == null || metadata == null) return;
            var sheet = JsonUtility.FromJson<Sheet>(metadata.text);
            if (sheet == null || sheet.frames == null || sheet.frames.Length != 16 ||
                sheet.width <= 0 || sheet.height <= 0 || sheet.pixelsPerUnit <= 0) return;
            float sx = texture.width / sheet.width, sy = texture.height / sheet.height;
            frames[animalId] = new Sprite[16];
            for (int i = 0; i < 16; i++)
            {
                Frame f = sheet.frames[i];
                Rect rect = new Rect(f.x * sx, (sheet.height - f.y - f.height) * sy, f.width * sx, f.height * sy);
                Vector2 pivot = new Vector2((f.anchorX - f.x) / f.width, (f.y + f.height - f.anchorY) / f.height);
                var sprite = Sprite.Create(texture, rect, pivot, sheet.pixelsPerUnit * sx, 0, SpriteMeshType.FullRect);
                sprite.name = names[animalId] + " frame " + i;
                frames[animalId][i] = sprite;
            }
        }
    }
}
