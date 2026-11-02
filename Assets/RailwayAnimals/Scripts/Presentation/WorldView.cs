using System.Collections.Generic;
using UnityEngine;

namespace RailwayAnimals
{
    public sealed class WorldView : MonoBehaviour
    {
        public Camera WorldCamera { get; private set; }
        Camera backgroundCamera;
        RailwaySimulation game;
        Transform world, trackRoot, gridRoot, train;
        LandscapeArtView landscape;
        readonly List<Transform> animals = new List<Transform>();
        readonly List<SpriteRenderer> animalBodies = new List<SpriteRenderer>();
        readonly List<AnimalSpriteAnimator> animalAnimators = new List<AnimalSpriteAnimator>();
        readonly List<SpriteRenderer> selections = new List<SpriteRenderer>();
        readonly List<Transform> cargos = new List<Transform>();
        readonly List<Transform> progressBars = new List<Transform>();
        readonly List<Transform> stunMarkers = new List<Transform>();
        readonly List<Transform> resources = new List<Transform>();
        readonly List<SpriteRenderer> resourceRings = new List<SpriteRenderer>();
        readonly List<Transform> resourceBars = new List<Transform>();
        Sprite square, circle, diamond;
        readonly List<Texture2D> textures = new List<Texture2D>();
        SpriteRenderer ghost;
        Transform endpoint;
        Transform incidentWorkTrack, incidentWorkFill;
        JourneyIncidentEffects incidentEffects;
        bool CanRespondToIncident => game != null && !game.Finished &&
            game.Incidents.Current != null && game.Incidents.Current.CanRespond;
        int previousRailCount = -1, previousComplete = -1;
        float zoomScale = 1f;
        bool atMaximumZoom;
        static readonly Color Ground = new Color(0.22f, 0.34f, 0.26f);
        static readonly Color Ink = new Color(0.10f, 0.16f, 0.17f);
        static readonly Color Gold = new Color(1f, 0.77f, 0.36f);
        static readonly Color Blueprint = new Color(0.39f, 0.91f, 0.90f, 0.65f);

        public void Initialize(RailwaySimulation simulation)
        {
            game = simulation;
            zoomScale = 1f; atMaximumZoom = false;
            if (world != null) { world.gameObject.SetActive(false); Destroy(world.gameObject); }
            animals.Clear(); selections.Clear(); cargos.Clear(); progressBars.Clear(); resources.Clear(); resourceRings.Clear(); resourceBars.Clear();
            animalAnimators.Clear();
            animalBodies.Clear();
            stunMarkers.Clear();
            previousRailCount = previousComplete = -1;
            if (square == null) { square = MakeSprite(0); circle = MakeSprite(1); diamond = MakeSprite(2); }
            world = new GameObject("Generated forest world").transform;
            world.SetParent(transform, false);
            WorldCamera = Camera.main;
            if (WorldCamera == null)
            {
                var cameraObject = new GameObject("Main Camera", typeof(Camera));
                cameraObject.tag = "MainCamera";
                WorldCamera = cameraObject.GetComponent<Camera>();
            }
            WorldCamera.orthographic = true;
            WorldCamera.orthographicSize = game.Config.cameraSize;
            WorldCamera.backgroundColor = Ground;
            WorldCamera.clearFlags = CameraClearFlags.SolidColor;
            WorldCamera.nearClipPlane = 0.1f;
            WorldCamera.farClipPlane = 100f;
            ConfigureScreenBackground();
            DrawMap();
            foreach (var node in game.Map.Nodes) DrawResource(node);
            foreach (var animal in game.Animals) DrawAnimal(animal);
            DrawStation(); DrawTrain();
            DrawIncidentProgress();
            incidentEffects = new JourneyIncidentEffects(world, train, circle, diamond);
            ghost = Shape(world, "Plan cursor", square, Vector2.zero, Vector2.one * 0.88f, Blueprint, 2);
            ghost.gameObject.SetActive(false);
            endpoint = Shape(world, "Path tip", diamond, Vector2.zero, Vector2.one * 0.32f, Gold, 8).transform;
            FocusTrain();
            Render(new HashSet<int>(), false, 1f, 0);
        }

        void ConfigureScreenBackground()
        {
            if (backgroundCamera == null)
            {
                var cameraObject = new GameObject("Screen background camera", typeof(Camera));
                cameraObject.transform.SetParent(transform, false);
                backgroundCamera = cameraObject.GetComponent<Camera>();
            }
            // The world camera clears only its viewport. Clear the whole screen
            // first so HUD gaps and safe-area margins cannot retain an old menu
            // or pixels from a previously larger world viewport.
            backgroundCamera.rect = new Rect(0, 0, 1, 1);
            backgroundCamera.depth = WorldCamera.depth - 1f;
            backgroundCamera.targetDisplay = WorldCamera.targetDisplay;
            backgroundCamera.clearFlags = CameraClearFlags.SolidColor;
            backgroundCamera.backgroundColor = NightHudTheme.Backdrop;
            backgroundCamera.cullingMask = 0;
            backgroundCamera.orthographic = true;
            backgroundCamera.useOcclusionCulling = false;
            backgroundCamera.allowHDR = false;
            backgroundCamera.allowMSAA = false;
        }

        Sprite MakeSprite(int shape)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, name = "Procedural shape" };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - size / 2f) / (size / 2f), dy = (y + 0.5f - size / 2f) / (size / 2f);
                    float edge = shape == 1 ? Mathf.Sqrt(dx * dx + dy * dy) : Mathf.Abs(dx) + Mathf.Abs(dy);
                    float alpha = shape == 0 ? 1 : Mathf.Clamp01((1 - edge) * 32);
                    pixels[y * size + x] = new Color(1, 1, 1, alpha);
                }
            texture.SetPixels(pixels); texture.Apply(); textures.Add(texture);
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
        }

        SpriteRenderer Shape(Transform parent, string name, Sprite sprite, Vector2 position, Vector2 scale, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = new Vector3(scale.x, scale.y, 1);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite; renderer.color = color; renderer.sortingOrder = order;
            return renderer;
        }

        Transform Group(Transform parent, string name, Vector2 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false); go.transform.localPosition = position;
            return go.transform;
        }

        bool DrawArt(Transform parent, Sprite sprite, Vector2 position, Vector2 bounds, int order)
        {
            if (sprite == null) return false;
            Shape(parent, sprite.name, sprite, position, GameArt.Fit(sprite, bounds), Color.white, order);
            return true;
        }

        void Line(Transform parent, Vector2 a, Vector2 b, float width, Color color, int order)
        {
            var line = Shape(parent, "Segment", square, (a + b) * 0.5f, new Vector2(Vector2.Distance(a, b), width), color, order);
            Vector2 d = b - a; line.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        void DrawMap()
        {
            landscape = world.gameObject.AddComponent<LandscapeArtView>();
            if (!landscape.Initialize(game))
            {
                Shape(world, "Meadow", square, new Vector2((game.Map.Width - 1) / 2f, (game.Map.Height - 1) / 2f), new Vector2(game.Map.Width, game.Map.Height), Ground, -20);
                var random = new System.Random(7001);
                for (int i = 0; i < 520; i++)
                {
                    Vector2 p = new Vector2((float)random.NextDouble() * game.Map.Width - 0.5f, (float)random.NextDouble() * game.Map.Height - 0.5f);
                    var c = i % 3 == 0 ? new Color(0.64f, 0.68f, 0.39f, 0.25f) : new Color(0.12f, 0.28f, 0.20f, 0.22f);
                    Shape(world, "Grass", diamond, p, new Vector2(0.10f, 0.22f), c, -15);
                }
            }
            // One continuous painted mass follows each connected obstacle outline.
            var rockMasses = world.gameObject.AddComponent<RockMassView>();
            var largeRockCells = rockMasses.Initialize(game.Map.Rocks);
            Sprite boulderArt = GameArt.Get(GameSprite.Boulder);
            foreach (var rock in game.Map.Rocks)
            {
                if (largeRockCells.Contains(rock)) continue;
                var parent = Group(world, "Boulder", rock);
                Vector2 position = Vector2.zero;
                Shape(parent, "Shadow", circle, new Vector2(0.08f, -0.15f), new Vector2(0.98f, 0.63f), new Color(0, 0, 0, 0.22f), 1);
                if (DrawArt(parent, boulderArt, position, new Vector2(1.02f, 0.94f), 4)) continue;
                Shape(parent, "Stone", diamond, position, new Vector2(1.12f, 0.98f), new Color(0.41f, 0.48f, 0.43f), 3);
                Shape(parent, "Stone highlight", diamond, position + new Vector2(-0.13f, 0.16f), new Vector2(0.55f, 0.44f), new Color(0.63f, 0.68f, 0.57f), 4);
            }
            gridRoot = Group(world, "Planning grid", Vector2.zero);
            Color gridColor = new Color(0.76f, 0.96f, 0.83f, 0.15f);
            for (int x = 0; x <= game.Map.Width; x++) Line(gridRoot, new Vector2(x - 0.5f, -0.5f), new Vector2(x - 0.5f, game.Map.Height - 0.5f), 0.015f, gridColor, -8);
            for (int y = 0; y <= game.Map.Height; y++) Line(gridRoot, new Vector2(-0.5f, y - 0.5f), new Vector2(game.Map.Width - 0.5f, y - 0.5f), 0.015f, gridColor, -8);
        }

        void DrawResource(ResourceNode node)
        {
            var root = Group(world, node.kind + " region " + node.region, node.cell);
            resources.Add(root);
            var ring = Shape(root, "Work region", square, Vector2.zero, Vector2.one * 0.98f, new Color(1, 0.82f, 0.4f, 0.22f), 0);
            resourceRings.Add(ring);
            Shape(root, "Shadow", circle, new Vector2(0.08f, -0.23f), new Vector2(0.95f, 0.48f), new Color(0, 0, 0, 0.24f), 1);
            bool hasArt = DrawArt(root, GameArt.Get(node.kind == Item.Wood ? GameSprite.Tree : GameSprite.Ore),
                new Vector2(0, 0.10f), new Vector2(0.96f, 1.04f), 6);
            if (!hasArt && node.kind == Item.Wood)
            {
                Shape(root, "Trunk", square, new Vector2(0, -0.12f), new Vector2(0.22f, 0.68f), new Color(0.40f, 0.26f, 0.17f), 3);
                Shape(root, "Crown", circle, new Vector2(0, 0.18f), new Vector2(0.93f, 0.91f), new Color(0.13f, 0.37f, 0.24f), 4);
                Shape(root, "Leaves", circle, new Vector2(-0.13f, 0.32f), Vector2.one * 0.58f, new Color(0.29f, 0.54f, 0.30f), 5);
                Shape(root, "Light", circle, new Vector2(-0.22f, 0.44f), Vector2.one * 0.22f, new Color(0.48f, 0.64f, 0.34f), 6);
            }
            else if (!hasArt)
            {
                Shape(root, "Ore base", diamond, Vector2.zero, new Vector2(1.03f, 0.8f), new Color(0.29f, 0.39f, 0.46f), 3);
                Shape(root, "Crystal", diamond, new Vector2(-0.12f, 0.12f), new Vector2(0.48f, 0.74f), new Color(0.56f, 0.76f, 0.78f), 4);
                Shape(root, "Crystal 2", diamond, new Vector2(0.23f, 0.03f), new Vector2(0.35f, 0.52f), new Color(0.79f, 0.89f, 0.82f), 5);
            }
            Shape(root, "Quantity background", square, new Vector2(0, -0.48f), new Vector2(0.7f, 0.055f), Ink, 7);
            var bar = Shape(root, "Quantity", square, new Vector2(0, -0.48f), new Vector2(0.7f, 0.055f), Gold, 8);
            resourceBars.Add(bar.transform);
        }

        void DrawIncidentProgress()
        {
            incidentWorkTrack = Group(world, "Incident response progress", Vector2.zero);
            Shape(incidentWorkTrack, "Response track", square, Vector2.zero, new Vector2(0.9f, 0.08f), Ink, 44);
            incidentWorkFill = Shape(incidentWorkTrack, "Response progress", square, Vector2.zero,
                new Vector2(0, 0.06f), NightHudTheme.Mint, 45).transform;
            incidentWorkTrack.gameObject.SetActive(false);
        }

        void RenderIncident()
        {
            // Also render after a repair so already emitted smoke can disperse.
            incidentEffects.Render(game);
            var incident = game.Incidents.Current;
            // Smoke and rubble identify the incident. Only show work progress
            // after the player has assigned an animal; never add a warning badge.
            bool showProgress = CanRespondToIncident && incident.ResponderId >= 0;
            incidentWorkTrack.gameObject.SetActive(showProgress);
            if (!showProgress) return;
            incidentWorkTrack.position = incident.Target(game) + Vector2.up * (incident.IsRockfall ? -0.5f : 0.75f);
            incidentWorkFill.localScale = new Vector3(0.9f * incident.Progress, 0.06f, 1);
        }

        void DrawAnimal(AnimalAgent animal)
        {
            var root = Group(world, animal.Definition.displayName, animal.Position); animals.Add(root);
            var ring = Shape(root, "Selection", circle, new Vector2(0, -0.12f), new Vector2(1.02f, 0.67f), Gold, 10); selections.Add(ring);
            var shadow = Shape(root, "Shadow", circle, new Vector2(0.03f, -0.15f), new Vector2(0.8f, 0.45f), new Color(0, 0, 0, 0.35f), 11);
            Sprite animatedBody = AnimalAnimationArt.Get(animal.Id, AnimalMotion.Idle, 0);
            SpriteRenderer body = null;
            if (animatedBody != null)
            {
                body = Shape(root, "Animated animal", animatedBody, new Vector2(0, -0.40f), Vector2.one, Color.white, 18);
            }
            Sprite stillBody = animatedBody == null ? GameArt.Animal(animal.Id) : null;
            if (stillBody != null)
                body = Shape(root, stillBody.name, stillBody, new Vector2(0, 0.09f), GameArt.Fit(stillBody, new Vector2(0.94f, 1.02f)), Color.white, 18);
            animalBodies.Add(body);
            if (body == null)
            {
                Color coat = animal.Definition.color;
                if (animal.Id == 0)
                {
                    var tail = Shape(root, "Beaver tail", diamond, new Vector2(-0.34f, -0.15f), new Vector2(0.42f, 0.63f), new Color(0.39f, 0.24f, 0.15f), 12);
                    tail.transform.localRotation = Quaternion.Euler(0, 0, -35);
                }
                Shape(root, "Body", circle, Vector2.zero, new Vector2(0.66f, 0.77f), coat, 13);
                Shape(root, "Left ear", circle, new Vector2(-0.25f, 0.35f), Vector2.one * 0.25f, coat, 14);
                Shape(root, "Right ear", circle, new Vector2(0.25f, 0.35f), Vector2.one * 0.25f, coat, 14);
                Shape(root, "Head", circle, new Vector2(0, 0.19f), new Vector2(0.71f, 0.60f), coat * 1.06f, 15);
                if (animal.Id == 2) Shape(root, "Raccoon mask", circle, new Vector2(0, 0.22f), new Vector2(0.62f, 0.25f), Ink, 16);
                Shape(root, "Muzzle", circle, new Vector2(0, 0.04f), new Vector2(0.34f, 0.25f), new Color(0.94f, 0.85f, 0.65f), 17);
                Shape(root, "Left eye", circle, new Vector2(-0.15f, 0.23f), Vector2.one * 0.075f, Color.black, 18);
                Shape(root, "Right eye", circle, new Vector2(0.15f, 0.23f), Vector2.one * 0.075f, Color.black, 18);
                Shape(root, "Nose", circle, new Vector2(0, 0.10f), new Vector2(0.12f, 0.08f), Ink, 18);
                if (animal.Id == 0) Shape(root, "Teeth", square, new Vector2(0, -0.04f), new Vector2(0.13f, 0.12f), Color.white, 18);
            }
            var cargo = Shape(root, "Cargo", square, new Vector2(0.40f, -0.03f), new Vector2(0.27f, 0.28f), Gold, 20); cargos.Add(cargo.transform);
            animalAnimators.Add(animatedBody != null ? new AnimalSpriteAnimator(body, shadow, cargo,
                new AnimalMotionEffects(world, circle, diamond, animal.Definition.displayName), animal, game) : null);
            Shape(root, "Work background", square, new Vector2(0, 0.94f), new Vector2(0.70f, 0.06f), Ink, 21);
            var progress = Shape(root, "Work progress", square, new Vector2(0, 0.94f), new Vector2(0, 0.06f), Gold, 22); progressBars.Add(progress.transform);
            var stun = Group(root, "Stun stars", new Vector2(0, 1.18f));
            for (int i = 0; i < 3; i++)
                Shape(stun, "Stun spark", diamond, Vector2.zero, Vector2.one * 0.17f, Gold, 35);
            stun.gameObject.SetActive(false);
            stunMarkers.Add(stun);
        }

        void DrawStation()
        {
            // Planning hints only; the player still supplies and builds these rails.
            var approach = Group(gridRoot, "Station entry direction", Vector2.zero);
            for (int i = 0; i <= 2; i++)
            {
                Vector2 cell = game.Config.StationEntry + Vector2Int.right * i;
                Shape(approach, "Station approach tile", square, cell, Vector2.one * 0.88f,
                    new Color(1f, 0.77f, 0.36f, 0.16f), -7);
                if (i == 2) continue;
                Vector2 tip = cell + Vector2.right * 0.24f;
                Line(approach, cell + Vector2.left * 0.24f, tip, 0.06f, Gold, 1);
                Line(approach, tip + new Vector2(-0.16f, 0.15f), tip, 0.06f, Gold, 1);
                Line(approach, tip + new Vector2(-0.16f, -0.15f), tip, 0.06f, Gold, 1);
            }
            var station = Group(world, "Destination station", game.Config.destination + new Vector2(0, 2));
            var platformArt = GameplayArt.Get(GameplaySprite.Platform);
            if (platformArt != null)
            {
                var platform = Shape(world, "Illustrated platform", platformArt, game.Config.PlatformCenter,
                    Vector2.one, Color.white, 0);
                platform.drawMode = SpriteDrawMode.Sliced;
                platform.size = new Vector2(game.Config.PlatformWidth, 0.85f);
            }
            else Shape(world, "Platform", square, game.Config.PlatformCenter, new Vector2(game.Config.PlatformWidth, 0.55f), new Color(0.71f, 0.63f, 0.45f), 0);
            Shape(world, "Destination marker", circle, game.Config.destination, new Vector2(0.7f, 0.7f), new Color(1, 0.8f, 0.4f, 0.65f), 1);
            Color chapterAccent = JourneyChapterArt.Accent(game.Config.campaignStage);
            for (int i = 0; i < 3; i++)
            {
                float x = -0.8f + i * 0.8f;
                Shape(station, "Chapter pennant pole", square, new Vector2(x, 1.45f), new Vector2(0.035f, 0.55f), Gold, 7);
                Shape(station, "Chapter pennant", diamond, new Vector2(x + 0.12f, 1.62f), new Vector2(0.32f, 0.28f), chapterAccent, 8);
            }
            for (int i = -1; i <= 1; i += 2)
                Shape(station, "Chapter lantern", circle, new Vector2(i * 1.45f, -0.35f), new Vector2(0.22f, 0.30f), chapterAccent, 8);
            if (DrawArt(station, GameArt.Get(GameSprite.Station), Vector2.zero, new Vector2(3.2f, 2.3f), 5)) return;
            Shape(station, "House", square, Vector2.zero, new Vector2(2.4f, 1.5f), new Color(0.88f, 0.79f, 0.58f), 3);
            Shape(station, "Roof", diamond, new Vector2(0, 0.75f), new Vector2(3.2f, 1.5f), new Color(0.62f, 0.29f, 0.21f), 4);
            Shape(station, "Door", square, new Vector2(0, -0.3f), new Vector2(0.5f, 0.9f), Ink, 5);
            Shape(station, "Window", square, new Vector2(-0.75f, 0.1f), new Vector2(0.5f, 0.48f), Gold, 5);
            Shape(station, "Window", square, new Vector2(0.75f, 0.1f), new Vector2(0.5f, 0.48f), Gold, 5);
        }

        void DrawTrain()
        {
            train = Group(world, "Supply locomotive", game.TrainPosition);
            Shape(train, "Shadow", circle, new Vector2(0, -0.12f), new Vector2(1.8f, 0.95f), new Color(0, 0, 0, 0.3f), 24);
            if (DrawArt(train, GameArt.Get(GameSprite.Locomotive), Vector2.zero, new Vector2(1.95f, 0.96f), 29)) return;
            foreach (float x in new[] { -0.48f, 0.37f })
                foreach (float y in new[] { -0.4f, 0.4f }) Shape(train, "Wheel", circle, new Vector2(x, y), new Vector2(0.4f, 0.25f), Ink, 25);
            Shape(train, "Engine", square, new Vector2(0.05f, 0), new Vector2(1.45f, 0.72f), new Color(0.15f, 0.47f, 0.47f), 26);
            Shape(train, "Boiler", circle, new Vector2(0.4f, 0), new Vector2(0.86f, 0.69f), new Color(0.24f, 0.65f, 0.60f), 27);
            Shape(train, "Cab", square, new Vector2(-0.46f, 0), new Vector2(0.59f, 0.91f), new Color(0.91f, 0.65f, 0.27f), 28);
            Shape(train, "Cab roof", square, new Vector2(-0.46f, 0), new Vector2(0.44f, 0.65f), new Color(0.33f, 0.39f, 0.33f), 29);
            Shape(train, "Chimney", circle, new Vector2(0.53f, 0), Vector2.one * 0.29f, Ink, 29);
            Shape(train, "Headlamp", circle, new Vector2(0.83f, 0), Vector2.one * 0.21f, new Color(1, 0.90f, 0.60f), 28);
        }

        void RebuildRails()
        {
            if (trackRoot != null) { trackRoot.gameObject.SetActive(false); Destroy(trackRoot.gameObject); }
            trackRoot = Group(world, "Track and blueprints", Vector2.zero);
            bool illustrated = landscape != null && landscape.Ready;
            if (illustrated) landscape.RebuildRails(game.Rails);
            for (int i = 0; i < game.Rails.Count; i++)
            {
                var rail = game.Rails[i];
                if (rail.complete && illustrated) continue;
                var root = Group(trackRoot, rail.complete ? "Built track" : "Blueprint", rail.cell);
                Vector2 previous = i > 0 ? (Vector2)(game.Rails[i - 1].cell - rail.cell) : Vector2.left;
                Vector2 next = i + 1 < game.Rails.Count ? (Vector2)(game.Rails[i + 1].cell - rail.cell) : -previous;
                if (!rail.complete)
                {
                    Shape(root, "Plan tile", square, Vector2.zero, Vector2.one * 0.89f, new Color(0.27f, 0.78f, 0.78f, 0.15f), -3);
                    Line(root, previous * 0.5f, Vector2.zero, 0.16f, Blueprint, -1);
                    Line(root, Vector2.zero, next * 0.5f, 0.16f, Blueprint, -1);
                    Shape(root, "Plan node", diamond, Vector2.zero, Vector2.one * 0.27f, Blueprint, 0);
                    continue;
                }
                Shape(root, "Ballast", circle, Vector2.zero, Vector2.one * 0.98f, new Color(0.29f, 0.31f, 0.27f), -6);
                foreach (var direction in new[] { previous, next })
                {
                    Vector2 normal = new Vector2(-direction.y, direction.x);
                    foreach (float offset in new[] { 0.12f, 0.38f })
                        Line(root, direction * offset - normal * 0.37f, direction * offset + normal * 0.37f, 0.12f, new Color(0.54f, 0.37f, 0.23f), -4);
                    foreach (float side in new[] { -0.22f, 0.22f })
                        Line(root, normal * side, direction * 0.53f + normal * side, 0.075f, new Color(0.76f, 0.81f, 0.74f), -2);
                }
            }
            previousRailCount = game.Rails.Count; previousComplete = game.CompletedCount;
        }

        public void Render(HashSet<int> selected, bool planning, float interpolation, float simulationStep)
        {
            if (game == null) return;
            if (game.Rails.Count != previousRailCount || game.CompletedCount != previousComplete) RebuildRails();
            planning = planning && game.CanEditRailPlan;
            gridRoot.gameObject.SetActive(planning);
            endpoint.position = (Vector2)game.Rails[game.Rails.Count - 1].cell;
            endpoint.localScale = Vector3.one * (0.3f + 0.05f * Mathf.Sin(Time.unscaledTime * 4));
            train.position = game.TrainPosition;
            Vector2 facing = game.TrainDirection;
            train.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg);
            RenderIncident();
            float animationLag = Mathf.Min(game.Elapsed, simulationStep * (1 - Mathf.Clamp01(interpolation)));
            float animationTime = game.Elapsed - animationLag;
            for (int i = 0; i < game.Animals.Count; i++)
            {
                var animal = game.Animals[i];
                // Smooth the 30 Hz simulation on every display frame. Only the
                // visual root moves; collision, work and ownership use simulation state.
                animals[i].position = Vector2.Lerp(animal.PreviousPosition, animal.Position, interpolation);
                selections[i].enabled = selected.Contains(i);
                cargos[i].gameObject.SetActive(animal.CargoCount > 0);
                var cargoRenderer = cargos[i].GetComponent<SpriteRenderer>();
                Sprite cargoArt = animal.CargoKind == Item.Wood ? GameArt.Get(GameSprite.Logs) :
                    animal.CargoKind == Item.Ore ? GameArt.Get(GameSprite.Ore) :
                    animal.CargoKind == Item.Rail ? GameplayArt.Get(GameplaySprite.RailBundle) : null;
                cargoRenderer.sprite = cargoArt != null ? cargoArt : square;
                cargoRenderer.color = cargoArt != null ? Color.white : Gold;
                if (animalAnimators[i] != null) animalAnimators[i].Render(animal, game, animationTime, animationLag);
                else
                {
                    Vector2 cargoScale = GameArt.Fit(cargoRenderer.sprite, new Vector2(0.34f, 0.30f));
                    cargos[i].localScale = new Vector3(cargoScale.x, cargoScale.y, 1);
                }
                progressBars[i].localScale = new Vector3(0.7f * (animal.IsStunned ? animal.StunFraction : Mathf.Clamp01(animal.Progress)), 0.06f, 1);
                var stun = stunMarkers[i];
                stun.gameObject.SetActive(animal.IsStunned);
                if (animal.IsStunned)
                    for (int spark = 0; spark < stun.childCount; spark++)
                    {
                        float angle = animationTime * 4f + spark * Mathf.PI * 2 / stun.childCount;
                        stun.GetChild(spark).localPosition = new Vector3(Mathf.Cos(angle) * 0.32f, Mathf.Sin(angle) * 0.12f, 0);
                    }
            }
            for (int i = 0; i < game.Map.Nodes.Count; i++)
            {
                var node = game.Map.Nodes[i]; resources[i].gameObject.SetActive(node.amount > 0);
                bool highlight = false;
                foreach (int id in selected) if (game.Animals[id].Order == OrderKind.Gather && game.Animals[id].Region == node.region) highlight = true;
                resourceRings[i].enabled = highlight;
                resourceBars[i].localScale = new Vector3(0.7f * node.amount / Mathf.Max(1, node.initialAmount), 0.055f, 1);
            }
            if (!planning || IsWholeMapVisible) ghost.gameObject.SetActive(false);
        }

        public void ShowPlanCursor(Vector2Int cell)
        {
            if (!game.CanEditRailPlan || IsWholeMapVisible) { HidePlanCursor(); return; }
            ghost.gameObject.SetActive(game.Map.Inside(cell)); ghost.transform.position = (Vector2)cell;
            bool valid = game.CanAppend(cell, out _);
            ghost.color = valid ? new Color(0.4f, 0.95f, 0.78f, 0.35f) : new Color(1, 0.35f, 0.29f, 0.35f);
        }
        public void HidePlanCursor() { if (ghost != null) ghost.gameObject.SetActive(false); }
        public Vector2 ScreenToWorld(Vector2 screen) => WorldCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10));
        public float ScreenDistanceToWorld(float pixels) => pixels * WorldCamera.orthographicSize * 2f / Mathf.Max(1, WorldCamera.pixelHeight);

        // Hit the displayed sprite, including its foot pivot and interpolated
        // position. Simulation coordinates remain untouched by input assistance.
        public int PickAnimal(Vector2 point, float padding)
        {
            int chosen = -1;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < animals.Count; i++)
            {
                Bounds bounds = animalBodies[i] != null ? animalBodies[i].bounds :
                    new Bounds(animals[i].position + Vector3.up * 0.1f, new Vector3(1f, 1.1f, 0));
                Vector2 delta = point - (Vector2)bounds.center;
                if (Mathf.Abs(delta.x) > bounds.extents.x + padding || Mathf.Abs(delta.y) > bounds.extents.y + padding) continue;
                float distance = delta.sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance; chosen = game.Animals[i].Id;
            }
            return chosen;
        }

        public bool ContainsIncident(Vector2 point, float padding)
        {
            if (!CanRespondToIncident) return false;
            var incident = game.Incidents.Current;
            // Hit rubble or the smoke source directly. Other parts of the
            // train remain available for the existing deposit command.
            return incident.IsRockfall ? Vector2.Distance(point, incident.Cell) <= 0.6f + padding :
                Vector2.Distance(point, incidentEffects.MachinePosition) <= 0.5f + padding;
        }

        public bool ContainsTrain(Vector2 point, float padding)
        {
            Vector3 local = train.InverseTransformPoint(new Vector3(point.x, point.y, train.position.z));
            return Mathf.Abs(local.x) <= 0.975f + padding && Mathf.Abs(local.y) <= 0.48f + padding;
        }
        float CameraAspect => Mathf.Max(0.01f, WorldCamera.pixelWidth / (float)Mathf.Max(1, WorldCamera.pixelHeight));
        // A matching viewport aspect can still show the whole map. Keep that
        // overview read-only, even though portrait zoom normally shows a slice.
        public bool IsWholeMapVisible => WorldCamera != null && game != null &&
            WorldCamera.orthographicSize * 2 >= game.Map.Height - 0.001f &&
            WorldCamera.orthographicSize * 2 * CameraAspect >= game.Map.Width - 0.001f;
        float DefaultZoomSize => Mathf.Max(8, game.Config.portraitVisibleColumns) * 0.5f / CameraAspect;
        float MinimumZoomSize => Mathf.Min(3f / CameraAspect, MaximumZoomSize); // Up to six visible columns for close work.
        // Keep the camera rectangle inside the terrain on both axes. A wide
        // stage is explored by panning rather than shrinking into a thin strip.
        float MaximumZoomSize => Mathf.Max(0.1f,
            Mathf.Min(game.Map.Width * 0.5f / CameraAspect, game.Map.Height * 0.5f));

        void ApplyZoomSize()
        {
            WorldCamera.orthographicSize = Mathf.Clamp(atMaximumZoom ? MaximumZoomSize : DefaultZoomSize * zoomScale,
                MinimumZoomSize, MaximumZoomSize);
            // A viewport change may temporarily clamp the requested zoom. Keep
            // that request, so showing/hiding HUD panels does not accumulate drift.
        }
        void ResetZoom()
        {
            zoomScale = 1f; atMaximumZoom = false;
            ApplyZoomSize();
        }
        public void FocusTrain()
        {
            if (game == null || !game.CanAcceptPlayerCommands) return;
            ResetZoom();
            WorldCamera.transform.position = new Vector3(game.TrainPosition.x + 1.5f, game.TrainPosition.y - 0.4f, -10);
            ClampCamera();
        }
        public void FocusPoint(Vector2 point)
        {
            if (game == null || !game.CanAcceptPlayerCommands) return;
            ResetZoom();
            WorldCamera.transform.position = new Vector3(point.x, point.y, -10);
            ClampCamera();
        }
        public bool ContainsScreenPoint(Vector2 screen)
        {
            return WorldCamera != null && WorldCamera.pixelRect.Contains(screen);
        }
        public void ZoomAt(float sizeFactor, Vector2 previousScreenAnchor, Vector2 screenAnchor)
        {
            if (game == null || !game.CanAcceptPlayerCommands || WorldCamera == null ||
                float.IsNaN(sizeFactor) || float.IsInfinity(sizeFactor) || sizeFactor <= 0) return;
            Vector2 anchor = ScreenToWorld(previousScreenAnchor);
            float size = Mathf.Clamp(WorldCamera.orthographicSize * sizeFactor, MinimumZoomSize, MaximumZoomSize);
            WorldCamera.orthographicSize = size;
            zoomScale = size / DefaultZoomSize;
            atMaximumZoom = Mathf.Approximately(size, MaximumZoomSize);
            // Keep the world under the mouse or moving pinch midpoint anchored.
            Vector2 correction = anchor - ScreenToWorld(screenAnchor);
            WorldCamera.transform.position += new Vector3(correction.x, correction.y, 0);
            ClampCamera();
        }
        public void SetViewport(Rect viewport)
        {
            if (WorldCamera == null || viewport.width <= 0 || viewport.height <= 0) return;
            WorldCamera.rect = viewport;
            // HUD layout runs every frame; retain the requested zoom and keep
            // the maximum terrain-filling view when the safe area changes.
            ApplyZoomSize();
            ClampCamera();
        }
        public void Pan(Vector2 screenDelta)
        {
            if (game == null || !game.CanAcceptPlayerCommands || WorldCamera == null) return;
            float units = WorldCamera.orthographicSize * 2 / Mathf.Max(1, WorldCamera.pixelHeight);
            WorldCamera.transform.position -= new Vector3(screenDelta.x * units, screenDelta.y * units, 0);
            ClampCamera();
        }
        public void ClampCamera()
        {
            float halfY = WorldCamera.orthographicSize, halfX = halfY * CameraAspect;
            Vector3 p = WorldCamera.transform.position;
            p.x = halfX * 2 >= game.Map.Width ? (game.Map.Width - 1) * 0.5f : Mathf.Clamp(p.x, halfX - 0.5f, game.Map.Width - 0.5f - halfX);
            p.y = halfY * 2 >= game.Map.Height ? (game.Map.Height - 1) * 0.5f : Mathf.Clamp(p.y, halfY - 0.5f, game.Map.Height - 0.5f - halfY);
            p.z = -10; WorldCamera.transform.position = p;
        }
        void OnDestroy()
        {
            if (backgroundCamera != null) Destroy(backgroundCamera.gameObject);
            if (square != null) Destroy(square);
            if (circle != null) Destroy(circle);
            if (diamond != null) Destroy(diamond);
            foreach (var texture in textures) if (texture != null) Destroy(texture);
        }
    }
}
