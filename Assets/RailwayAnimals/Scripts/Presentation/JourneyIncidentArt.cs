using UnityEngine;

namespace RailwayAnimals
{
    // Presentation-only sprites; the illustrated source sheet stays unchanged.
    public static class JourneyIncidentArt
    {
        const float SourceSize = 1254f;
        static readonly Rect RubbleRegion = new Rect(627, 780, 627, 410);
        static Texture2D texture, cloudTexture;
        static Sprite rubble, cloud;
        static bool loaded;

        public static Sprite RockfallRubble
        {
            get
            {
                if (loaded) return rubble;
                loaded = true;
                texture = Resources.Load<Texture2D>("Art/Journey-Incidents-v1");
                if (texture == null) return null;
                float sx = texture.width / SourceSize, sy = texture.height / SourceSize;
                var rect = new Rect(RubbleRegion.x * sx, (SourceSize - RubbleRegion.yMax) * sy,
                    RubbleRegion.width * sx, RubbleRegion.height * sy);
                rubble = Sprite.Create(texture, rect, Vector2.one * 0.5f,
                    Mathf.Max(rect.width, rect.height), 0, SpriteMeshType.FullRect);
                rubble.name = "Landed rockfall rubble";
                return rubble;
            }
        }

        // A shared soft, lobed particle for smoke and impact dust. Built once,
        // then tinted and moved by the view without a particle-system clock.
        public static Sprite Cloud
        {
            get
            {
                if (cloud != null) return cloud;
                const int size = 96;
                cloudTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Incident smoke and dust",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var point = new Vector2((x + 0.5f) / size * 2 - 1, (y + 0.5f) / size * 2 - 1);
                        float density = Lobe(point, new Vector2(0, 0.04f), 0.66f);
                        density = Mathf.Max(density, Lobe(point, new Vector2(-0.35f, 0.12f), 0.43f));
                        density = Mathf.Max(density, Lobe(point, new Vector2(0.34f, -0.06f), 0.44f));
                        density = Mathf.Max(density, Lobe(point, new Vector2(-0.14f, -0.31f), 0.42f));
                        density = Mathf.Max(density, Lobe(point, new Vector2(0.18f, 0.37f), 0.40f));
                        float grain = Mathf.PerlinNoise(x * 0.13f + 7.1f, y * 0.13f + 3.7f);
                        float shade = 0.84f + grain * 0.16f;
                        pixels[y * size + x] = new Color(shade, shade, shade, density * (0.88f + grain * 0.12f));
                    }
                cloudTexture.SetPixels(pixels);
                cloudTexture.Apply(false, true);
                cloud = Sprite.Create(cloudTexture, new Rect(0, 0, size, size), Vector2.one * 0.5f,
                    size, 0, SpriteMeshType.FullRect);
                cloud.name = "Soft incident cloud";
                return cloud;
            }
        }

        static float Lobe(Vector2 point, Vector2 center, float radius)
        {
            float inside = Mathf.Clamp01((1 - Vector2.Distance(point, center) / radius) * 2.8f);
            return Mathf.SmoothStep(0, 1, inside);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            if (rubble != null) Object.Destroy(rubble);
            if (cloud != null) Object.Destroy(cloud);
            if (cloudTexture != null) Object.Destroy(cloudTexture);
            rubble = null;
            cloud = null;
            cloudTexture = null;
            texture = null;
            loaded = false;
        }
    }
}
