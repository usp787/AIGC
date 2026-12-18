using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AIGC.Editor
{
    /// <summary>
    /// Regenerates the CombatRoom scene, its prefabs, materials and physics layers. The scene starts as a copy of
    /// FirstRoom so the courier, camera rig, lighting and tuned movement stay identical. Rebuilding overwrites
    /// manual edits to CombatRoom and the combat prefabs.
    /// </summary>
    public static class CombatRoomBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/CombatRoom.unity";
        public const string SourceScene = "Assets/_Project/Scenes/FirstRoom.unity";
        public const int PlayerLayer = 6;
        public const int EnemyLayer = 7;
        public const int HurtboxLayer = 8;
        private const string MaterialDir = "Assets/_Project/Materials";
        private const string PrefabDir = "Assets/_Project/Prefabs";
        // Floor from x = 0 to Width. Training, then three arenas separated by barriers.
        private const float Width = 70f;

        private sealed class Palette
        {
            public Material Hull, Graphite, Brace, Rim, Signal, Amber, Glow, Hostile, Telegraph, Plasma, Dummy, Vital;
            public PhysicsMaterial2D Glide;
        }

        [MenuItem("Tools/AIGC/Rebuild Combat Room")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            ConfigureLayers();
            var palette = LoadPalette();
            if (!AssetDatabase.IsValidFolder(PrefabDir))
                AssetDatabase.CreateFolder("Assets/_Project", "Prefabs");

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var projectile = SavePrefab(BuildProjectile(palette));
            var dummy = SavePrefab(BuildDummy(palette));
            var pursuer = SavePrefab(BuildPursuer(palette));
            var sentry = SavePrefab(BuildSentry(palette, projectile));
            BuildScene(palette, dummy, pursuer, sentry);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene(SourceScene, true)
            };
            AssetDatabase.SaveAssets();
            Debug.Log($"[AIGC] Rebuilt {ScenePath} and combat prefabs.");
        }

        /// <summary>Batch entry point: rebuild, then run the project checks.</summary>
        public static void BuildAndCheck()
        {
            Build();
            ProjectChecks.Run();
        }

        private static void ConfigureLayers()
        {
            var manager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = manager.FindProperty("layers");
            SetLayer(layers, PlayerLayer, "Player");
            SetLayer(layers, EnemyLayer, "Enemy");
            SetLayer(layers, HurtboxLayer, HitQuery.HurtboxLayer);
            manager.ApplyModifiedPropertiesWithoutUndo();

            // Hurtboxes are found by queries only. Bodies of the player and enemies pass through each other.
            for (int i = 0; i < 32; i++)
                Physics2D.IgnoreLayerCollision(HurtboxLayer, i, true);
            Physics2D.IgnoreLayerCollision(PlayerLayer, EnemyLayer, true);
            Physics2D.IgnoreLayerCollision(EnemyLayer, EnemyLayer, true);
            AssetDatabase.SaveAssets();
        }

        private static void SetLayer(SerializedProperty layers, int index, string name)
        {
            var layer = layers.GetArrayElementAtIndex(index);
            if (!string.IsNullOrEmpty(layer.stringValue) && layer.stringValue != name)
                throw new InvalidOperationException($"Layer {index} is already named {layer.stringValue}.");
            layer.stringValue = name;
        }

        private static Palette LoadPalette() => new()
        {
            Hull = Existing("Hull"), Graphite = Existing("Graphite"), Brace = Existing("Brace"), Rim = Existing("Rim"),
            Signal = Existing("Signal"), Amber = Existing("Amber"), Glow = Existing("Glow"),
            Hostile = Variant("Hostile", new Color(0.46f, 0.1f, 0.12f)),
            Telegraph = Variant("Telegraph", new Color(1f, 0.32f, 0.1f)),
            Plasma = Variant("Plasma", new Color(1f, 0.3f, 0.78f)),
            Dummy = Variant("Dummy", new Color(0.78f, 0.64f, 0.4f)),
            Vital = Variant("Vital", new Color(0.95f, 0.22f, 0.26f)),
            Glide = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>($"{MaterialDir}/Glide.physicsMaterial2D")
        };

        private static Material Existing(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/{name}.mat");
            return material != null ? material : throw new InvalidOperationException($"Missing material {name}.");
        }

        private static Material Variant(string name, Color color)
        {
            string path = $"{MaterialDir}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Existing("Hull"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject SavePrefab(GameObject root)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{root.name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildProjectile(Palette p)
        {
            var root = Node("Projectile", null, Vector3.zero, HurtboxLayer);
            var body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            var collider = root.AddComponent<CircleCollider2D>();
            collider.isTrigger = true;
            collider.radius = 0.22f;
            var health = root.AddComponent<Health>();
            Set(health, ("max", 1), ("team", Team.Enemy));
            root.AddComponent<Hurtbox>().Owner = health;
            root.AddComponent<Projectile>();
            var visual = Node("Visual", root.transform, Vector3.zero).transform;
            Block("Core", visual, Vector3.zero, Vector3.one * 0.44f, p.Plasma, PrimitiveType.Sphere);
            Block("Spark", visual, new Vector3(0f, 0f, -0.2f), new Vector3(0.16f, 0.16f, 0.1f), p.Glow).transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            return root;
        }

        private static GameObject BuildDummy(Palette p)
        {
            var root = Node("TargetDummy", null, Vector3.zero);
            var health = root.AddComponent<Health>();
            Set(health, ("max", 12), ("team", Team.Enemy));
            var visual = Node("Visual", root.transform, Vector3.zero).transform;
            Block("Base", visual, new Vector3(0f, 0.06f, 0f), new Vector3(0.9f, 0.12f, 0.7f), p.Brace);
            Block("Post", visual, new Vector3(0f, 0.25f, 0f), new Vector3(0.16f, 0.4f, 0.16f), p.Brace);
            Block("Body", visual, new Vector3(0f, 0.7f, 0f), new Vector3(0.75f, 0.85f, 0.6f), p.Dummy);
            Block("Band", visual, new Vector3(0f, 0.75f, 0f), new Vector3(0.78f, 0.12f, 0.63f), p.Amber);
            Block("Head", visual, new Vector3(0f, 1.38f, 0f), Vector3.one * 0.5f, p.Dummy, PrimitiveType.Sphere);
            var (bar, fill) = HealthBar(root.transform, 1.95f, 0.9f, p, p.Signal);
            AddHurtbox<BoxCollider2D>("Body hurtbox", root.transform, new Vector2(0f, 0.6f), health).size = new Vector2(0.75f, 1f);
            AddHurtbox<CircleCollider2D>("Head hurtbox", root.transform, new Vector2(0f, 1.38f), health).radius = 0.28f;
            root.AddComponent<TargetDummy>().Visual = visual;
            AddFeedback(root, visual, bar, fill);
            return root;
        }

        private static GameObject BuildPursuer(Palette p)
        {
            var root = Node("Pursuer", null, Vector3.zero, EnemyLayer);
            var body = root.AddComponent<Rigidbody2D>();
            body.gravityScale = 3f;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var capsule = root.AddComponent<CapsuleCollider2D>();
            capsule.size = new Vector2(0.9f, 1.6f);
            capsule.sharedMaterial = p.Glide;
            var health = root.AddComponent<Health>();
            Set(health, ("max", 6), ("team", Team.Enemy));
            var visual = Node("Visual", root.transform, Vector3.zero).transform;
            Block("Leg L", visual, new Vector3(-0.2f, -0.65f, 0.12f), new Vector3(0.22f, 0.3f, 0.28f), p.Graphite);
            Block("Leg R", visual, new Vector3(0.2f, -0.65f, -0.12f), new Vector3(0.22f, 0.3f, 0.28f), p.Graphite);
            Block("Body", visual, new Vector3(0f, -0.05f, 0f), new Vector3(0.9f, 0.9f, 0.8f), p.Hostile);
            Block("Head", visual, new Vector3(0.05f, 0.62f, 0f), new Vector3(0.62f, 0.48f, 0.7f), p.Hostile);
            Block("Eye", visual, new Vector3(0.36f, 0.66f, 0f), new Vector3(0.14f, 0.12f, 0.5f), p.Telegraph);
            var arm = Node("Arm", visual, new Vector3(0.12f, 0.2f, 0f)).transform;
            Block("Blade", arm, new Vector3(0f, 0.55f, 0f), new Vector3(0.14f, 1.1f, 0.14f), p.Telegraph);
            var (bar, fill) = HealthBar(root.transform, 1.25f, 1f, p, p.Vital);
            AddHurtbox<BoxCollider2D>("Body hurtbox", root.transform, new Vector2(0f, -0.1f), health).size = new Vector2(0.9f, 1.2f);
            AddHurtbox<CircleCollider2D>("Head hurtbox", root.transform, new Vector2(0.05f, 0.6f), health).radius = 0.33f;
            var pursuer = root.AddComponent<Pursuer>();
            pursuer.Visual = visual;
            pursuer.Arm = arm;
            AddFeedback(root, visual, bar, fill);
            return root;
        }

        private static GameObject BuildSentry(Palette p, GameObject projectile)
        {
            var root = Node("Sentry", null, Vector3.zero, EnemyLayer);
            var health = root.AddComponent<Health>();
            Set(health, ("max", 4), ("team", Team.Enemy));
            var visual = Node("Visual", root.transform, Vector3.zero).transform;
            Block("Base", visual, new Vector3(0f, 0.12f, 0f), new Vector3(1f, 0.24f, 0.9f), p.Brace);
            Block("Post", visual, new Vector3(0f, 0.45f, 0f), new Vector3(0.28f, 0.45f, 0.28f), p.Graphite);
            Block("Head", visual, new Vector3(0f, 0.92f, 0f), new Vector3(0.9f, 0.55f, 0.75f), p.Hostile);
            Block("Barrel", visual, new Vector3(0.62f, 0.92f, 0f), new Vector3(0.45f, 0.2f, 0.2f), p.Graphite);
            var lens = Block("Lens", visual, new Vector3(0.88f, 0.92f, 0f), new Vector3(0.12f, 0.26f, 0.26f), p.Telegraph).transform;
            var muzzle = Node("Muzzle", visual, new Vector3(1.05f, 0.92f, 0f)).transform;
            var (bar, fill) = HealthBar(root.transform, 1.55f, 0.9f, p, p.Vital);
            AddHurtbox<BoxCollider2D>("Hurtbox", root.transform, new Vector2(0f, 0.65f), health).size = new Vector2(0.95f, 1.3f);
            var sentry = root.AddComponent<Sentry>();
            sentry.Visual = visual;
            sentry.Muzzle = muzzle;
            sentry.Lens = lens;
            sentry.ProjectilePrefab = projectile.GetComponent<Projectile>();
            AddFeedback(root, visual, bar, fill);
            return root;
        }

        private static void BuildScene(Palette p, GameObject dummyPrefab, GameObject pursuerPrefab, GameObject sentryPrefab)
        {
            if (File.Exists(ScenePath))
            {
                // Keep the existing scene GUID so build settings and references stay valid.
                File.Copy(SourceScene, ScenePath, true);
                AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
            }
            else if (!AssetDatabase.CopyAsset(SourceScene, ScenePath))
                throw new InvalidOperationException($"Could not copy {SourceScene}.");

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(go => go.name == "FirstRoom");
            root.name = "CombatRoom";
            Object.DestroyImmediate(root.transform.Find("Skyline").gameObject);

            // Keep the floor collider, walls, spawn, fall zone and gate from FirstRoom. Remove its platforms.
            var course = root.transform.Find("Course");
            var floor = course.Find("Launch");
            var gate = course.Find("Signal gate");
            var spawn = course.Find("Spawn");
            var fall = course.Find("Fall zone");
            var walls = Children(course).Where(t => t.name == "Wall").OrderBy(t => t.position.x).ToArray();
            foreach (var child in Children(course))
            {
                if (child != floor && child != gate && child != spawn && child != fall && !walls.Contains(child))
                    Object.DestroyImmediate(child.gameObject);
            }

            floor.name = "Floor";
            floor.position = new Vector3(Width / 2f, 0f, 0f);
            foreach (var child in Children(floor))
                Object.DestroyImmediate(child.gameObject);
            var floorBox = floor.GetComponent<BoxCollider2D>();
            floorBox.size = new Vector2(Width + 2f, floorBox.size.y);
            var groundMaterial = floorBox.sharedMaterial;
            Block("Core", floor, new Vector3(0f, -3f, 0f), new Vector3(Width + 2f, 6f, 1.8f), p.Hull);
            Block("Footing", floor, new Vector3(0f, -0.1f, -0.95f), new Vector3(Width + 2f, 0.2f, 0.1f), p.Rim);
            Block("Recess", floor, new Vector3(0f, -0.66f, -0.96f), new Vector3(Width + 2f, 0.5f, 0.1f), p.Graphite);
            ZoneStrip(floor, 0f, 16f, p.Signal);
            ZoneStrip(floor, 16f, 32f, p.Amber);
            ZoneStrip(floor, 32f, 48f, p.Amber);
            ZoneStrip(floor, 48f, Width, p.Telegraph);

            walls[1].position = new Vector3(Width + 0.5f, walls[1].position.y, 0f);
            fall.position = new Vector3(Width / 2f, fall.position.y, 0f);
            fall.GetComponent<BoxCollider2D>().size = new Vector2(Width + 6f, 2f);
            var bounds = root.transform.Find("Camera bounds");
            bounds.position = new Vector3(Width / 2f, bounds.position.y, 0f);
            var boundsBox = bounds.GetComponent<BoxCollider2D>();
            boundsBox.size = new Vector2(Width + 2f, boundsBox.size.y);

            // The FirstRoom gate becomes the exit lamp that lights when the room is clear.
            Object.DestroyImmediate(gate.GetComponent<SignalGate>());
            Object.DestroyImmediate(gate.GetComponent<BoxCollider2D>());
            gate.name = "Exit";
            gate.position = new Vector3(Width - 1.6f, 0f, 0f);
            var waiting = gate.Find("Standby").gameObject;
            var reached = gate.Find("Arrived").gameObject;
            waiting.SetActive(true);
            reached.SetActive(false);

            var backdrop = Node("Backdrop", root.transform, Vector3.zero).transform;
            Block("Back wall", backdrop, new Vector3(Width / 2f, 5f, 6f), new Vector3(Width + 30f, 20f, 0.5f), p.Graphite);
            Block("Rail", backdrop, new Vector3(Width / 2f, 8.6f, 5.5f), new Vector3(Width + 30f, 0.14f, 0.1f), p.Signal);
            for (float x = 0f; x <= Width; x += 8f)
                Block("Pillar", backdrop, new Vector3(x, 4f, 4.5f), new Vector3(0.8f, 14f, 0.8f), p.Hull);
            Arch(backdrop, 16f, p);

            var courier = root.transform.Find("Courier");
            var combat = SetUpCourier(courier, p);

            var encounters = Node("Encounters", root.transform, Vector3.zero).transform;
            Spawn(dummyPrefab, encounters, 9f, 0f);
            var gateOne = MakeBarrier(encounters, 32f, groundMaterial, p);
            var gateTwo = MakeBarrier(encounters, 48f, groundMaterial, p);
            var first = MakeEncounter(encounters, "Arena 1 · Pursuer", "Watch for the orange windup, dodge or back off, then punish its recovery.",
                16.5f, 31.5f, new[] { SpawnPursuer(pursuerPrefab, encounters, 27f, 16.8f, 31.2f) }, gateOne);
            var second = MakeEncounter(encounters, "Arena 2 · Sentry", "Its lens glows before each shot. Jump it, dodge through it or strike it.",
                32.5f, 47.5f, new[] { Spawn(sentryPrefab, encounters, 45.5f, 0f) }, gateTwo);
            var third = MakeEncounter(encounters, "Arena 3 · Both", "Handle the pursuer while you watch the sentry's lens.",
                48.5f, Width - 0.5f, new[] { SpawnPursuer(pursuerPrefab, encounters, 56f, 48.8f, Width - 0.8f), Spawn(sentryPrefab, encounters, 65.5f, 0f) });

            var room = root.AddComponent<CombatRoom>();
            room.Player = combat;
            room.Encounters = new[] { first, second, third };
            room.ExitWaiting = waiting;
            room.ExitReached = reached;
            root.AddComponent<CombatHud>();

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Could not save {ScenePath}.");
        }

        private static PlayerCombat SetUpCourier(Transform courier, Palette p)
        {
            courier.gameObject.layer = PlayerLayer;
            var motor = courier.GetComponent<PlayerMotor>();
            var health = courier.gameObject.AddComponent<Health>();
            Set(health, ("max", 5), ("team", Team.Player), ("hitGrace", 0.6f));
            AddHurtbox<CapsuleCollider2D>("Hurtbox", courier, Vector2.zero, health).size = new Vector2(0.6f, 1.4f);
            var blade = Node("Blade", motor.Visual, new Vector3(0.12f, 0.05f, 0f)).transform;
            var edge = Block("Edge", blade, new Vector3(0f, 0.6f, 0f), new Vector3(0.09f, 1.15f, 0.09f), p.Glow);
            var combat = courier.gameObject.AddComponent<PlayerCombat>();
            combat.Blade = blade;
            combat.BladeEdge = edge;
            combat.FinisherMaterial = p.Amber;
            courier.gameObject.AddComponent<CombatFeedback>().VisualRoot = motor.Visual;
            return combat;
        }

        private static Health Spawn(GameObject prefab, Transform parent, float x, float y)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.position = new Vector3(x, y, 0f);
            return instance.GetComponent<Health>();
        }

        private static Health SpawnPursuer(GameObject prefab, Transform parent, float x, float minX, float maxX)
        {
            // Spawn with the capsule resting on the floor.
            var health = Spawn(prefab, parent, x, 0.82f);
            Set(health.GetComponent<Pursuer>(), ("leash", new Vector2(minX, maxX)));
            return health;
        }

        private static Encounter MakeEncounter(Transform parent, string title, string hint, float minX, float maxX, Health[] enemies, params Barrier[] opens)
        {
            var go = Node(title, parent, new Vector3((minX + maxX) / 2f, 0f, 0f));
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(maxX - minX, 8f);
            box.offset = new Vector2(0f, 4f);
            var encounter = go.AddComponent<Encounter>();
            encounter.Title = title;
            encounter.Hint = hint;
            encounter.Enemies = enemies;
            encounter.OpenOnClear = opens;
            return encounter;
        }

        private static Barrier MakeBarrier(Transform parent, float x, PhysicsMaterial2D ground, Palette p)
        {
            var go = Node($"Barrier {x:0}", parent, new Vector3(x, 0f, 0f));
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.6f, 12f);
            box.offset = new Vector2(0f, 6f);
            box.sharedMaterial = ground;
            var closed = Node("Closed", go.transform, Vector3.zero);
            Block("Door", closed.transform, new Vector3(0f, 2.5f, 0f), new Vector3(0.5f, 5f, 1.4f), p.Hull);
            Block("Light", closed.transform, new Vector3(0f, 2.5f, -0.75f), new Vector3(0.14f, 4.4f, 0.08f), p.Telegraph);
            var opened = Node("Open", go.transform, Vector3.zero);
            Block("Lintel", opened.transform, new Vector3(0f, 4.9f, 0f), new Vector3(0.5f, 0.2f, 1.4f), p.Hull);
            Block("Light", opened.transform, new Vector3(0f, 0.05f, -0.75f), new Vector3(1.2f, 0.1f, 0.08f), p.Signal);
            opened.SetActive(false);
            var barrier = go.AddComponent<Barrier>();
            barrier.Block = box;
            barrier.Closed = closed;
            barrier.Opened = opened;
            return barrier;
        }

        private static void ZoneStrip(Transform floor, float from, float to, Material material)
        {
            float center = (from + to) / 2f - Width / 2f;
            Block("Zone", floor, new Vector3(center, -0.24f, -0.97f), new Vector3(to - from - 0.3f, 0.08f, 0.1f), material);
        }

        private static void Arch(Transform parent, float x, Palette p)
        {
            Block("Arch post", parent, new Vector3(x - 1.1f, 2.4f, 1.2f), new Vector3(0.3f, 4.8f, 0.3f), p.Brace);
            Block("Arch post", parent, new Vector3(x + 1.1f, 2.4f, 1.2f), new Vector3(0.3f, 4.8f, 0.3f), p.Brace);
            Block("Arch lamp", parent, new Vector3(x, 4.8f, 1.1f), new Vector3(2.5f, 0.16f, 0.1f), p.Amber);
        }

        private static (GameObject bar, Transform fill) HealthBar(Transform parent, float height, float width, Palette p, Material level)
        {
            // Outside the visual root, so the bar neither flips with facing nor flashes on hits.
            var bar = Node("Health bar", parent, new Vector3(0f, height, -0.5f));
            Block("Back", bar.transform, Vector3.zero, new Vector3(width + 0.08f, 0.16f, 0.04f), p.Graphite);
            var fill = Node("Fill", bar.transform, new Vector3(-width / 2f, 0f, -0.03f)).transform;
            Block("Level", fill, new Vector3(width / 2f, 0f, 0f), new Vector3(width, 0.1f, 0.04f), level);
            return (bar, fill);
        }

        private static void AddFeedback(GameObject root, Transform visual, GameObject bar, Transform fill)
        {
            var feedback = root.AddComponent<CombatFeedback>();
            feedback.VisualRoot = visual;
            feedback.HealthBar = bar;
            feedback.HealthFill = fill;
        }

        private static T AddHurtbox<T>(string name, Transform parent, Vector2 offset, Health owner) where T : Collider2D
        {
            var go = Node(name, parent, Vector3.zero, HurtboxLayer);
            var collider = go.AddComponent<T>();
            collider.isTrigger = true;
            collider.offset = offset;
            go.AddComponent<Hurtbox>().Owner = owner;
            return collider;
        }

        private static GameObject Node(string name, Transform parent, Vector3 position, int layer = 0)
        {
            var go = new GameObject(name) { layer = layer };
            if (parent != null)
                go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            return go;
        }

        private static MeshRenderer Block(string name, Transform parent, Vector3 position, Vector3 scale, Material material,
            PrimitiveType shape = PrimitiveType.Cube)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = name;
            // Gameplay collision is 2D only.
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        private static Transform[] Children(Transform parent) => parent.Cast<Transform>().ToArray();

        private static void Set(Object target, params (string name, object value)[] values)
        {
            var serialized = new SerializedObject(target);
            foreach (var (name, value) in values)
            {
                var property = serialized.FindProperty(name) ??
                               throw new InvalidOperationException($"{target.GetType().Name} has no serialized field {name}.");
                switch (value)
                {
                    case Enum e: property.enumValueIndex = Convert.ToInt32(e); break;
                    case int i: property.intValue = i; break;
                    case float f: property.floatValue = f; break;
                    case bool b: property.boolValue = b; break;
                    case Vector2 v: property.vector2Value = v; break;
                    default: throw new ArgumentException($"Unsupported value for {name}.");
                }
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
