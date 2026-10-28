using UnityEngine;

namespace RailwayAnimals
{
    // Presentation-only source rectangle; the generated sheet is kept unchanged.
    public static class JourneyIncidentArt
    {
        const float SourceSize = 1254f;
        static readonly Rect RubbleRegion = new Rect(627, 780, 627, 410);
        static Texture2D texture;
        static Sprite rubble;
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            if (rubble != null) Object.Destroy(rubble);
            rubble = null;
            texture = null;
            loaded = false;
        }
    }
}
