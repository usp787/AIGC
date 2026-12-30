using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AIGC.Editor
{
    /// <summary>
    /// Seeds FallenTrees.unity, the room east of the forest road: a gully that storm-felled trunks cross, with gaps of 3, 4.5
    /// and 7.5 units, a low path below them, a hidden hollow and one goblin on the far bank. It uses the textures, materials
    /// and helpers of the forest road. Also adds the passage at the east end of ForestHeroine and builds the player.
    /// The saved scene is the editable source. <see cref="Rebuild"/> replaces it, so use that only for a reset.
    /// Outputs stay in FallenTrees.unity and Forest/FallenTrees/Generated. The shared build list is preserved.
    /// </summary>
    public sealed class FallenTrees
    {
        public const string ScenePath = "Assets/_Project/Scenes/FallenTrees.unity";
        public const string ForestScene = HeroineForest.ScenePath;
        public const string Root = "Assets/_Project/Forest/FallenTrees";
        public const string Output = Root + "/Generated";
        public const string BuildPath = "Builds/Phase4B-FallenTrees/AIGC.exe";
        /// <summary>The entry here for whoever comes from the forest road, and the one on the forest road.</summary>
        public const string FromForest = "From the forest road", FromHere = "From the fallen trees";
        public const string PassageName = "Fallen trees passage";
        /// <summary>The entry here for whoever comes back from the castle.</summary>
        public const string FromCastle = "From the castle gate";

        // Gameplay layout. The road enters at Y = 0 and leaves at Y = 1. Lower ground runs under everything.
        public const float RoomWidth = 46f, SpawnX = 3.4f;
        const float Body = 0.82f, GoblinBody = 0.7f;
        const float GoblinX = 38.4f, FightEnd = 41f;
        const float WestEnd = 9f, WestTop = 0f, EastStart = 33f, EastTop = 1f, LowPath = -2.6f;
        /// <summary>The hollow under the western road: from here to its end, and the height of its ceiling.</summary>
        const float HollowStart = 4.6f, HollowTop = -0.5f, HollowBack = 2.4f;

        /// <summary>A trunk to walk on, or a rock to climb. The top is level.</summary>
        readonly struct Step
        {
            public readonly float Left, Right, Top, Bottom;
            public Step(float left, float right, float top, float bottom) => (Left, Right, Top, Bottom) = (left, right, top, bottom);
        }

        // Gaps of 3, 4.5 and 7.5. The low path leaves 2 units of headroom under the trunks.
        static readonly Step FirstTrunk = new(12f, 17f, 0.5f, -0.6f), SecondTrunk = new(21.5f, 25.5f, 1f, -0.5f);
        // The ways up. There is room for a jump on both sides of the first, clear of the trunks.
        static readonly Step MiddleRock = new(18.7f, 20.3f, -0.95f, LowPath), EastRock = new(31.5f, EastStart, -0.85f, LowPath);

        // The lines of the rock face, down from the lip. The third is the ceiling of the hollow.
        static readonly float[] WestFace = { 0f, .22f, .5f, .8f, 1.12f, 1.5f, 1.95f, 2.45f, 2.9f },
            EastFace = { 0f, .26f, .55f, .9f, 1.3f, 1.8f, 2.4f, 3.1f, 3.9f };
        const int CeilingLine = 2;
        /// <summary>How far each line pushes the left edge of the opening to the right, so it is no ruler-straight cut.</summary>
        static readonly float[] MouthEdge = { 0f, 0f, .75f, .5f, .2f, .04f, .1f, .28f, .3f };

        readonly System.Random random = new(40127);
        readonly Dictionary<string, Material> materials = new();
        float R(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
        static Color Grey(float f) => new(f, f, f, 1f);

        // ------------------------------------------------------------------------------------------------------------
        // Entry points

        [MenuItem("Tools/AIGC/Fallen trees/Rebuild scene")]
        static void RebuildMenu()
        {
            if (EditorUtility.DisplayDialog("Fallen trees", "Replace FallenTrees.unity and lose every edit made in it?", "Replace", "Cancel")
                && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Rebuild();
        }

        [MenuItem("Tools/AIGC/Fallen trees/Build Windows player")]
        public static void Build()
        {
            ProjectChecks.Run();
            string[] path = { VillageStreet.ScenePath, ForestScene, ScenePath };
            foreach (string scene in path)
            {
                if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(scene))
                    throw new InvalidOperationException($"{scene} is missing.");
            }
            string[] skipped = path.Append(HeroineForest.SourceScene).Append(ForestEncounterBuilder.ScenePath).ToArray();
            WindowsBuild.BuildScenes(path.Concat(EditorBuildSettings.scenes.Where(s => s.enabled && !skipped.Contains(s.path))
                .Select(s => s.path)).ToArray(), BuildPath);
        }

        /// <summary>Seeds the scene and connects the forest road to it.</summary>
        public static void Install()
        {
            Rebuild();
            ConnectForest();
        }

        public static void Rebuild()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (!AssetDatabase.IsValidFolder(Output))
                AssetDatabase.CreateFolder(Root, "Generated");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ForestEncounterBuilder.ConfigureLighting();
            var room = new GameObject("FallenTrees").transform;
            var pass = new FallenTrees();
            pass.LoadMaterials();
            var player = Course(room);
            var (encounter, goblin) = FarBank(room);
            CastlePassage(room);
            var scenery = Child(room, "Scenery");
            var bodies = new[] { player.GetComponent<Health>(), goblin };
            Backdrop(scenery);
            pass.Ground(scenery, bodies);
            pass.Hollow(room, scenery);
            pass.Logs(scenery, bodies);
            pass.Trees(scenery);
            pass.Undergrowth(scenery);
            var (unlit, lit) = pass.ExitLantern(scenery);
            pass.Lights(scenery, scene.GetRootGameObjects());

            var state = room.gameObject.AddComponent<CombatRoom>();
            state.Player = player.GetComponent<PlayerCombat>();
            state.Encounters = new[] { encounter };
            state.ExitWaiting = unlit;
            state.ExitReached = lit;
            state.TrainingHint = "Cross the gully on the fallen trees. A dodge in mid-air carries further than a jump.";
            state.ClearedHint = "The way is clear. The castle gate lies ahead. Press R / View to fight again.";
            room.gameObject.AddComponent<CombatHud>();

            // The builder saves its own assets one by one. SaveAssets would also write materials that Unity upgraded in memory.
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException($"Could not save {ScenePath}.");
            Debug.Log($"[Fallen trees] Saved {ScenePath}, {RoomWidth:0} units wide. Other scenes and the build list preserved.");
        }

        /// <summary>
        /// Adds the way east to ForestHeroine: the passage object, the hint after the fight, and the end of the fight's trigger,
        /// which stops short of the arrival so nobody shoots at a player who has just come in. Nothing else changes.
        /// </summary>
        public static void ConnectForest()
        {
            var scene = EditorSceneManager.OpenScene(ForestScene, OpenSceneMode.Single);
            var room = Object.FindAnyObjectByType<CombatRoom>()
                ?? throw new InvalidOperationException($"{ForestScene} has no CombatRoom.");
            var previous = room.transform.Find(PassageName);
            if (previous)
                Object.DestroyImmediate(previous.gameObject);
            var passage = Child(room.transform, PassageName);
            Entry(passage, FromHere, new Vector2(36.6f, ForestEncounterBuilder.LedgeTop + Body), -1);
            Exit(passage, "To the fallen trees", 39.05f, 39.95f, ForestEncounterBuilder.LedgeTop, "FallenTrees", FromForest,
                "Go on to the fallen trees", new Vector3(48f, 0f, 0f));
            room.ClearedHint = "Road clear. The lantern is lit. Follow the road past it, or press R / View to fight again.";
            EditorUtility.SetDirty(room);
            var fight = room.Encounters.Single().GetComponent<BoxCollider2D>();
            const float fightStart = 10f, fightEnd = 35f;
            fight.transform.position = new Vector3((fightStart + fightEnd) / 2f, fight.transform.position.y, 0f);
            fight.size = new Vector2(fightEnd - fightStart, fight.size.y);
            EditorUtility.SetDirty(fight);
            EditorUtility.SetDirty(fight.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Could not save {ForestScene}.");
            Debug.Log("[Fallen trees] ForestHeroine leads on to the fallen trees. Its other objects are preserved.");
        }

        // ------------------------------------------------------------------------------------------------------------
        // Gameplay

        static GameObject Course(Transform room)
        {
            var course = Child(room, "Course");
            Block(course, "Low path", -12f, RoomWidth + 12f, LowPath, LowPath - 6f);
            // One box carries the whole western road, so no seam catches the feet above the hollow.
            Block(course, "Western road", -12f, WestEnd, WestTop, HollowTop);
            Block(course, "Western bank", -12f, HollowStart, HollowTop, LowPath);
            Block(course, "Eastern road", EastStart, RoomWidth + 12f, EastTop, LowPath);
            foreach (var (name, step) in new[] { ("First trunk", FirstTrunk), ("Second trunk", SecondTrunk), ("Middle rock", MiddleRock), ("Eastern rock", EastRock) })
                Block(course, name, step.Left, step.Right, step.Top, step.Bottom);
            Block(course, "Wall", -1f, 0f, 16f, -4f);
            Block(course, "Wall", RoomWidth, RoomWidth + 1f, 16f, -4f);
            // Nothing leads down here. It only catches a body that the physics lost.
            var fall = Block(course, "Fall zone", -20f, RoomWidth + 20f, -9f, -11f);
            fall.isTrigger = true;
            var spawn = Child(course, "Spawn");
            spawn.position = new Vector3(SpawnX, WestTop + Body, 0f);

            var passage = Child(room, "Forest passage");
            Entry(passage, FromForest, spawn.position, 1);
            // As in the forest, the way out is behind the big trunk at the edge of the room.
            Exit(passage, "To the forest road", 0.05f, 0.95f, WestTop, "ForestHeroine", FromHere, "Return to the forest road", new Vector3(-8f, 0f, 0f));

            var bounds = Child(room, "Camera bounds").gameObject.AddComponent<BoxCollider2D>();
            bounds.isTrigger = true;
            // The lower edge holds the camera back in the gully, so the trunks overhead stay in the picture.
            const float lowest = -3f, highest = 25f;
            bounds.transform.position = new Vector3(RoomWidth / 2f, (lowest + highest) / 2f, 0f);
            bounds.size = new Vector2(RoomWidth, highest - lowest);

            var player = Instance(HeroineForest.PrefabPath, room, spawn.position);
            var motor = player.GetComponent<PlayerMotor>();
            motor.Spawn = spawn;
            motor.FallZone = fall;
            PrefabUtility.RecordPrefabInstancePropertyModifications(motor);
            ForestEncounterBuilder.BuildCamera(room, player.transform, bounds);
            return player;
        }

        static (Encounter, Health) FarBank(Transform room)
        {
            var encounters = Child(room, "Encounters");
            var goblin = Instance(GoblinIllustrated.PrefabPath("GoblinBlade"), encounters, new Vector3(GoblinX, EastTop + GoblinBody, 0f));
            var pursuer = goblin.GetComponent<Pursuer>();
            var settings = new SerializedObject(pursuer);
            // It turns back before the lip and leaves the player room to land. In the east it keeps away from the arrival.
            settings.FindProperty("leash").vector2Value = new Vector2(EastStart + 1.4f, FightEnd - 0.4f);
            settings.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(pursuer);
            // Behind the longest landing after the widest gap, above the low path, and short of whoever comes from the castle.
            var trigger = Block(encounters, "Far bank", EastStart + 2.5f, FightEnd, EastTop + 8f, EastTop + 0.2f);
            trigger.isTrigger = true;
            var encounter = trigger.gameObject.AddComponent<Encounter>();
            encounter.Title = "Far bank";
            encounter.Hint = "The raised cleaver comes before each swing. Dodge through, then strike.";
            encounter.Enemies = new[] { goblin.GetComponent<Health>() };
            return (encounter, encounter.Enemies[0]);
        }

        /// <summary>The way on to the castle. A shrine and a broken viaduct will lie in between.</summary>
        static void CastlePassage(Transform room)
        {
            var passage = Child(room, "Castle passage");
            Entry(passage, FromCastle, new Vector2(RoomWidth - 3f, EastTop + Body), -1);
            Exit(passage, "To the castle gate", RoomWidth - 0.95f, RoomWidth - 0.05f, EastTop, "GreatGate", GreatGateRoom.FromForest,
                "Go on to the castle", new Vector3(RoomWidth + 8f, 0f, 0f));
        }

        static GameObject Instance(string path, Transform parent, Vector3 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path) ?? throw new InvalidOperationException($"Missing {path}.");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.position = position;
            return instance;
        }

        static BoxCollider2D Block(Transform parent, string name, float left, float right, float top, float bottom)
        {
            var box = Child(parent, name).gameObject.AddComponent<BoxCollider2D>();
            box.transform.position = new Vector3((left + right) / 2f, (top + bottom) / 2f, 0f);
            box.size = new Vector2(right - left, top - bottom);
            return box;
        }

        static void Entry(Transform parent, string id, Vector2 position, int facing)
        {
            var entry = Child(parent, id).gameObject.AddComponent<RoomEntry>();
            entry.transform.position = position;
            entry.Id = id;
            entry.Facing = facing;
        }

        /// <summary>A way out at the edge of the room. It needs no key.</summary>
        static void Exit(Transform parent, string name, float left, float right, float ground, string scene, string entry, string label, Vector3 toward)
        {
            var box = Block(parent, name, left, right, ground + 3f, ground);
            box.isTrigger = true;
            var exit = box.gameObject.AddComponent<RoomExit>();
            exit.Destination = scene;
            exit.EntryId = entry;
            exit.Automatic = true;
            exit.Label = label;
            exit.Toward = toward;
        }

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Materials

        void LoadMaterials()
        {
            foreach (string name in new[] { "Sprays", "Fringe", "Trunks", "Path", "Cut earth", "Escarpment", "Lichen", "Scree", "Litter", "Iron" })
                materials[name] = Load<Material>($"{AstraForest.Output}/{name}.mat");
            foreach (string name in new[] { "Tufts", "Moon shaft", "Dust glow" })
                materials[name] = Load<Material>($"{ForestStage.Output}/{name}.mat");
            foreach (string name in new[] { "LanternGlassDim", "LanternGlassLit", "MistNear", "MistMid", "MistFar", "BackdropFarNeon", "BackdropMidPinesFarNeon", "BackdropMidPinesNearNeon" })
                materials[name] = Load<Material>($"Assets/_Project/Forest/Materials/{name}.mat");

            // The bark texture runs up a standing trunk in world space. On a fallen one it has to follow the log.
            var log = Own("Fallen bark", "AIGC/Astra Surface");
            log.CopyPropertiesFromMaterial(materials["Escarpment"]);
            log.SetTexture("_BaseMap", materials["Trunks"].GetTexture("_BaseMap"));
            log.SetColor("_BaseColor", new Color(.86f, .88f, .87f));
            log.SetFloat("_Paint", .2f);
            Keep(log);
            var cover = Own("Hollow cover", "AIGC/Fading Rock");
            var rock = materials["Escarpment"];
            cover.SetTexture("_BaseMap", rock.GetTexture("_BaseMap"));
            cover.SetColor("_BaseColor", rock.GetColor("_BaseColor"));
            cover.SetFloat("_Smoothness", rock.GetFloat("_Smoothness"));
            cover.SetFloat("_Paint", rock.GetFloat("_Paint"));
            cover.SetFloat("_Fade", 1f);
            Keep(cover);
        }

        static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException($"Missing {path}.");

        Material Own(string name, string shader)
        {
            string path = $"{Output}/{name}.mat";
            var s = Shader.Find(shader) ?? throw new InvalidOperationException($"Shader {shader} not found.");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(s) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = s;
            return materials[name] = m;
        }

        static void Keep(Object asset)
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Distance

        static void Backdrop(Transform scenery)
        {
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            void Sheet(Transform parent, string name, string material, Vector3 position, float width, float height)
            {
                var sheet = Child(parent, name);
                sheet.localPosition = position;
                sheet.localScale = new Vector3(width, height, 1f);
                sheet.gameObject.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = sheet.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = Load<Material>($"Assets/_Project/Forest/Materials/{material}.mat");
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            const float middle = RoomWidth / 2f;
            var air = Child(scenery, "Atmosphere");
            Sheet(air, "Mist near", "MistNear", new Vector3(middle, 10f, 9.5f), 200f, 60f);
            Sheet(air, "Mist mid", "MistMid", new Vector3(middle, 15f, 21f), 240f, 80f);
            Sheet(air, "Mist far", "MistFar", new Vector3(middle, 20f, 40f), 300f, 100f);
            var painted = Child(scenery, "Painted backdrop");
            // Further away than on the forest road, because this room is longer. The width fits a 21:9 screen.
            Sheet(painted, "Far ridges", "BackdropFarNeon", new Vector3(middle, -10f, 180f), 274f, 127.6f);
            foreach (var (x, y) in new[] { (-10f, .4f), (22f, -.2f), (54f, .6f) })
                Sheet(painted, "Mid pines far", "BackdropMidPinesFarNeon", new Vector3(x, y, 36f + (x > 0f && x < 40f ? .2f : 0f)), 35f, 19.7f);
            // The pines thin out over the gully, where the storm went through.
            foreach (var (x, y) in new[] { (-9f, 1.2f), (13f, .2f), (37f, -.3f), (59f, 1.4f) })
                Sheet(painted, "Mid pines near", "BackdropMidPinesNearNeon", new Vector3(x, y, x is 13f or 59f ? 17.2f : 17f), x is 13f ? -24f : 24f, 13.5f);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Ground

        /// <summary>Adds a quad that faces the given way, whatever the order of its corners.</summary>
        static void Facing(AstraMesh mesh, int a, int b, int c, int d, Vector3 outward)
        {
            var normal = Vector3.Cross(mesh.Position(c) - mesh.Position(a), mesh.Position(d) - mesh.Position(b));
            if (Vector3.Dot(normal, outward) < 0f)
                mesh.Quad(a, d, c, b);
            else
                mesh.Quad(a, b, c, d);
        }

        /// <summary>Joins the ring of points that ends at <paramref name="last"/> to the ring before it.</summary>
        static void Band(AstraMesh mesh, int last, int sides, Func<float, Vector3> outward)
        {
            int first = last - sides + 1;
            for (int j = 0; j < sides; j++)
            {
                int k = first + j, next = first + (j + 1) % sides;
                Facing(mesh, k - sides, next - sides, next, k, outward((j + .5f) * 2f * Mathf.PI / sides));
            }
        }

        void Ground(Transform scenery, Health[] bodies)
        {
            var root = Child(scenery, "Ground");
            var player = new[] { bodies[0] };
            Shelf(root, "Low path", -12f, RoomWidth + 12f, LowPath, false, null, player);
            Shelf(root, "Western road", -12f, WestEnd, WestTop, true, WestFace, player);
            Shelf(root, "Eastern road", EastStart, RoomWidth + 12f, EastTop, true, EastFace, bodies);
            GullyBack(root);
            StepRock(root, "Middle rock", MiddleRock, player);
            StepRock(root, "Eastern rock", EastRock, player);
        }

        static float Front(float x, bool rock) => AstraForest.Front(x, rock);

        /// <summary>
        /// A level of ground as on the forest road: flat at Z = 0 to match the collider, with shaped shoulders and a cut
        /// face. Rock banks get moss and cliff, the low path gets dirt and earth.
        /// </summary>
        void Shelf(Transform root, string label, float start, float end, float top, bool rock, float[] lines, Health[] bodies)
        {
            var surface = new AstraMesh();
            int segments = Mathf.CeilToInt((end - start) / .29f);
            const int rows = 7;
            for (int i = 0; i <= segments; i++)
            {
                float x = Mathf.Lerp(start, end, i / (float)segments);
                float[] depths = { Front(x, rock), -.78f, -.38f, 0f, .48f, 2.8f, 4.8f };
                for (int j = 0; j < rows; j++)
                {
                    float z = depths[j];
                    float lift = j == 0 ? AstraForest.Wave(x) * .1f : j >= 5 ? AstraForest.Wave(x + z) * .34f : 0f;
                    float value = AstraForest.Shade(x + z * .58f) * (j == 6 ? .45f : j == 0 ? .82f : 1f);
                    int k = surface.Point(new Vector3(x, top + lift, z), x * .22f, z * .158f, Grey(value));
                    if (i > 0 && j > 0)
                        surface.Quad(k - rows - 1, k - rows, k, k - 1);
                }
            }
            Grounded(surface.Save(root, label + " top", materials[rock ? "Lichen" : "Path"], true, Output), top, bodies);
            if (!rock)
            {
                Earth(root, label, start, end, top);
                return;
            }
            var corner = Cliff(root, label, start, end, top, lines);
            if (start >= EastStart)
                Bluff(root, label, top, lines, corner, bodies);
        }

        static void Grounded(MeshRenderer surface, float height, Health[] bodies)
        {
            var contact = surface.gameObject.AddComponent<AstraGrounding>();
            contact.Height = height;
            contact.Bodies = bodies;
        }

        void Earth(Transform root, string label, float start, float end, float top)
        {
            float[] lines = { 0f, .18f, .37f, .6f, .86f, 1.18f, 1.52f, 1.9f, 2.5f, 3.8f, 6.8f };
            var face = new AstraMesh();
            int segments = Mathf.CeilToInt((end - start) / .29f);
            for (int i = 0; i <= segments; i++)
            {
                float x = Mathf.Lerp(start, end, i / (float)segments);
                for (int j = 0; j < lines.Length; j++)
                {
                    float push = j == 0 ? 0f : R(-.05f, .06f) + .05f * Mathf.Sin(3f * x + j);
                    float value = Mathf.Lerp(1.12f, .045f, Mathf.SmoothStep(0f, 1f, lines[j] / 2.95f));
                    int k = face.Point(new Vector3(x, top - lines[j] + (j == 0 ? AstraForest.Wave(x) * .1f : R(-.036f, .036f)), Front(x, false) + push),
                        x * .128f, 1f - lines[j] / 4.7f, Grey(value));
                    if (i > 0 && j > 0)
                        face.Quad(k - lines.Length - 1, k - 1, k, k - lines.Length);
                }
            }
            face.Save(root, label + " face", materials["Cut earth"], true, Output);
        }

        /// <summary>The painted rock under a road. Returns the front corner of the end that faces the gully, from the lip down.</summary>
        Vector3[] Cliff(Transform root, string label, float start, float end, float top, float[] lines)
        {
            bool west = end <= WestEnd;
            float height = top - LowPath, scale = (height + .6f) / 2.5f;
            int segments = Mathf.CeilToInt((end - start) / .29f), count = lines.Length;
            var face = new AstraMesh();
            var cover = new AstraMesh();
            int[,] solid = new int[segments + 1, count], hiding = new int[segments + 1, count];
            for (int i = 0; i <= segments; i++)
            {
                float x = Mathf.Lerp(start, end, i / (float)segments);
                bool lip = west ? i == segments : i == 0;
                for (int j = 0; j < count; j++)
                {
                    float down = lines[j], part = down / height;
                    float push = j == 0 ? 0f : R(-.05f, .06f) + .19f * Mathf.Sin(3f * x + j);
                    // The foot flares toward the lens and the end is chipped, so no edge is ruler-straight.
                    float flare = Mathf.SmoothStep(0f, .72f, (part * 1.9f - .9f) * .86f);
                    float notch = !lip || j == 0 ? 0f : (west ? .15f * Mathf.Sin(j * 2.7f) + .05f : -Bulge(down, -1.2f)) - .3f * flare;
                    float value = (.84f + .18f * AstraForest.Shade(x)) * Mathf.Lerp(1f, .45f, part * .95f);
                    var p = new Vector3(x + (west ? -notch : notch), top - down + (j == 0 ? AstraForest.Wave(x) * .1f : R(-.036f, .036f)),
                        Front(x, true) + push - flare);
                    if (west)
                        p += Mouth(x, j);
                    float u = Mathf.PingPong((x - EastStart) / (7.8f * scale) + .04f, 1f), v = 1f - down / (2.53f * scale);
                    solid[i, j] = face.Point(p, u, v, Grey(value));
                    hiding[i, j] = cover.Point(p, u, v, Grey(value));
                    if (i == 0 || j == 0)
                        continue;
                    bool overHollow = west && j > CeilingLine && Mathf.Lerp(start, end, (i - .5f) / segments) > HollowStart;
                    var (mesh, at) = overHollow ? (cover, hiding) : (face, solid);
                    mesh.Quad(at[i - 1, j - 1], at[i, j - 1], at[i, j], at[i - 1, j]);
                }
            }
            var corner = Enumerable.Range(0, count).Select(j => face.Position(solid[west ? segments : 0, j])).ToArray();
            // Close the end of the western road. It stays open in front of the hollow.
            for (int j = 1; west && j < count; j++)
            {
                bool open = j > CeilingLine;
                int Corner(int line, float z, float u, float shade)
                {
                    var p = corner[line];
                    return face.Point(z < 0f ? p : new Vector3(p.x, top - lines[line], z), u, 1f - lines[line] / (2.53f * scale), Grey(shade));
                }
                float near = open ? HollowBack : -1f, nearU = open ? .5f : .04f;
                Facing(face, Corner(j - 1, near, nearU, .66f), Corner(j, near, nearU, .66f), Corner(j, 4.8f, .84f, .46f), Corner(j - 1, 4.8f, .84f, .46f), Vector3.right);
            }
            face.Save(root, label + " face", materials["Escarpment"], true, Output);
            if (!west)
                return corner;
            var front = cover.Save(root, "Hollow cover", materials["Hollow cover"], false, Output);
            // The hollow stays dark while its front is out of sight.
            var shade = Object.Instantiate(front.gameObject, root).GetComponent<MeshRenderer>();
            shade.name = "Hollow shade";
            shade.sharedMaterial = materials["Escarpment"];
            shade.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            return corner;
        }

        /// <summary>How far the eastern bank leans out over the gully, below the lip. Hardly past the collider, so she never sinks in.</summary>
        static float Bulge(float down, float z)
        {
            float broad = Mathf.PerlinNoise(z * .55f + 11.3f, down * .8f + 4.1f) - .5f, fine = Mathf.PerlinNoise(z * 1.7f + 2.9f, down * 2.1f + 7.7f) - .5f;
            return Mathf.Min(.12f, .75f * broad + .3f * fine) * Mathf.SmoothStep(0f, 1f, down / .3f);
        }

        /// <summary>
        /// The end of the eastern road, in full view during the long leap: uneven stone like the rocks in front of it, with
        /// moss over the rim. It joins the painted face at <paramref name="corner"/> and the edge of the top surface.
        /// </summary>
        void Bluff(Transform root, string label, float top, float[] lines, Vector3[] corner, Health[] bodies)
        {
            // The first five and 2.8 and 4.8 are the rows of the top surface.
            float[] depths = { corner[0].z, -.78f, -.38f, 0f, .48f, .95f, 1.4f, 1.85f, 2.3f, 2.8f, 3.3f, 3.8f, 4.3f, 4.8f };
            float height = top - LowPath;
            float Lift(float z)
            {
                float At(float depth) => AstraForest.Wave(EastStart + depth) * .34f;
                return z < -.78f ? corner[0].y - top : z <= .48f ? 0f : z < 2.8f ? At(2.8f) * Mathf.InverseLerp(.48f, 2.8f, z) : Mathf.Lerp(At(2.8f), At(4.8f), (z - 2.8f) / 2f);
            }
            var stone = new AstraMesh();
            var moss = new AstraMesh();
            int rows = lines.Length;
            for (int i = 0; i < depths.Length; i++)
            {
                float z = depths[i], back = i / (depths.Length - 1f);
                for (int j = 0; j < rows; j++)
                {
                    float part = lines[j] / height, flare = Mathf.SmoothStep(0f, .72f, (part * 1.9f - .9f) * .86f);
                    // The front of the foot flares too, so the depths spread from the corner of each line.
                    var p = i == 0 ? corner[j] : new Vector3(EastStart - Bulge(lines[j], z) - .3f * flare, top - lines[j] + Lift(z) * (1f - Mathf.Clamp01(part)),
                        z + (corner[j].z - corner[0].z) * Mathf.Clamp01(1f - i / 4f));
                    int k = stone.Point(p, 0f, 0f, Grey(Mathf.Lerp(1.1f, .42f, part) * Mathf.Lerp(1f, .6f, back) * (.9f + .2f * Mathf.PerlinNoise(z * 2.3f, lines[j] * 2.9f + 5f))));
                    if (i > 0 && j > 0)
                        Facing(stone, k - rows - 1, k - 1, k, k - rows, Vector3.left);
                }
                float hang = .1f + .42f * Mathf.PerlinNoise(z * 1.9f + 6.1f, 3.3f), y = top + Lift(z);
                float value = AstraForest.Shade(EastStart + z * .58f) * Mathf.Lerp(1f, .6f, back);
                moss.Point(new Vector3(EastStart + .3f, y + .004f, z), 0f, 0f, Grey(value));
                moss.Point(new Vector3(EastStart - .03f, y + .012f, z), 0f, 0f, Grey(value));
                moss.Point(new Vector3(EastStart - .09f, y - .07f, z), 0f, 0f, Grey(value * .9f));
                int last = moss.Point(new Vector3(EastStart - .05f - Mathf.Max(0f, Bulge(hang, z)), y - hang, z), 0f, 0f, Grey(value * .65f));
                for (int j = 2; i > 0 && j >= 0; j--)
                    Facing(moss, last - j - 5, last - j - 4, last - j, last - j - 1, new Vector3(-1f, 1f, 0f));
            }
            stone.Save(root, label + " end", materials["Scree"], true, Output);
            Grounded(moss.Save(root, label + " end moss", materials["Lichen"], false, Output), top, bodies);
        }

        /// <summary>Bends the rock face around the opening of the hollow: an arch on the left and an uneven lintel.</summary>
        static Vector3 Mouth(float x, int line)
        {
            float near = 1f - Mathf.Clamp01(Mathf.Abs(x - HollowStart) / 1.3f);
            float sag = 0f;
            if (line >= CeilingLine && x > HollowStart - .3f && x < WestEnd - .1f)
            {
                float arch = Mathf.Exp(-3f * Mathf.Max(0f, x - HollowStart));
                // Never down to her head.
                sag = Mathf.Min(.36f, .3f * Mathf.PerlinNoise(x * 1.5f, 4.4f) + .3f * arch) * Mathf.Exp(-1.1f * (line - CeilingLine));
            }
            return new Vector3(MouthEdge[line] * Mathf.SmoothStep(0f, 1f, near), -sag, 0f);
        }

        /// <summary>The far side of the gully: a mossy slope that hides where the painted pines end.</summary>
        void GullyBack(Transform root)
        {
            var slope = new AstraMesh();
            Vector2[] profile = { new(2.7f, -2.66f), new(3.6f, -2.45f), new(4.4f, -1.95f), new(5.2f, -1.4f), new(6.1f, -1.05f), new(8.6f, -.95f) };
            const float start = 5f, end = 37f;
            int segments = Mathf.CeilToInt((end - start) / .4f);
            for (int i = 0; i <= segments; i++)
            {
                float x = Mathf.Lerp(start, end, i / (float)segments);
                for (int j = 0; j < profile.Length; j++)
                {
                    float rough = j == 0 ? 0f : .5f * AstraForest.Wave(x * .6f + j * 3.1f) + .22f * AstraForest.Wave(x * 1.9f + j * 7f);
                    float value = AstraForest.Shade(x + j) * Mathf.Lerp(.5f, .36f, j / 5f);
                    int k = slope.Point(new Vector3(x, profile[j].y + rough, profile[j].x + rough * .4f), 0f, 0f, Grey(value));
                    if (i > 0 && j > 0)
                        Facing(slope, k - profile.Length - 1, k - 1, k, k - profile.Length, new Vector3(0f, .7f, -.7f));
                }
            }
            slope.Save(root, "Gully back", materials["Lichen"], true, Output);
        }

        /// <summary>A squat rock with a level, mossy top as wide as its collider.</summary>
        void StepRock(Transform root, string name, Step step, Health[] bodies)
        {
            const int sides = 22;
            float middle = (step.Left + step.Right) / 2f, half = (step.Right - step.Left) / 2f, height = step.Top - step.Bottom;
            var rock = new AstraMesh();
            var moss = new AstraMesh();
            float seed = step.Left * 1.7f;
            Vector3 At(float angle, float down, float spread)
            {
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                // Between a disc and a box, so the corners carry a foot.
                float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), .7f), z = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), .7f);
                float rough = down <= 0f ? 0f : .2f * (Mathf.PerlinNoise(seed + 3f * x + down * 1.7f, 4f * z + seed) - .5f) * 2f;
                return new Vector3(middle + x * half * (spread + rough), step.Top - down, .25f + z * 1.05f * (spread + rough));
            }
            int last = 0;
            (float Down, float Spread)[] rings = { (0f, .92f), (.08f, 1.02f), (.3f, 1.1f), (.62f, 1.06f), (1.05f, 1.22f), (height + .12f, 1.38f) };
            for (int i = 0; i < rings.Length; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    float angle = j * 2f * Mathf.PI / sides;
                    last = rock.Point(At(angle, rings[i].Down, rings[i].Spread), 0f, 0f, Grey(Mathf.Lerp(1.15f, .42f, rings[i].Down / height) * R(.86f, 1.1f)));
                }
                if (i > 0)
                    Band(rock, last, sides, a => new Vector3(Mathf.Cos(a), .1f, Mathf.Sin(a)));
            }
            // The moss hangs over the rim by a different length all round.
            float[] cap = { 0f, .55f, .93f, 1.02f };
            for (int i = 0; i < cap.Length; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    float angle = j * 2f * Mathf.PI / sides;
                    float down = i < 2 ? -.012f : i == 2 ? .02f : .07f + .3f * Mathf.PerlinNoise(seed + j * .9f, 2.2f);
                    var p = At(angle, 0f, cap[i]);
                    last = moss.Point(new Vector3(p.x, step.Top - down, p.z), 0f, 0f, Grey(AstraForest.Shade(p.x + j * .2f) * (i == 3 ? .7f : 1f)));
                }
                if (i > 0)
                    Band(moss, last, sides, a => new Vector3(Mathf.Cos(a) * .4f, 1f, Mathf.Sin(a) * .4f));
            }
            rock.Save(root, name, materials["Scree"], true, Output);
            Grounded(moss.Save(root, name + " moss", materials["Lichen"], false, Output), step.Top, bodies);
        }

        // ------------------------------------------------------------------------------------------------------------
        // The hollow under the western road

        void Hollow(Transform room, Transform scenery)
        {
            var root = Child(scenery, "Hollow");
            var walls = new AstraMesh();
            void Wall(int across, int along, Func<float, float, Vector3> at, Vector3 outward, float near, float far)
            {
                for (int i = 0; i <= along; i++)
                {
                    for (int j = 0; j <= across; j++)
                    {
                        float u = i / (float)along, v = j / (float)across;
                        int k = walls.Point(at(u, v), 0f, 0f, Grey(Mathf.Lerp(near, far, v) * R(.85f, 1.12f)));
                        if (i > 0 && j > 0)
                            Facing(walls, k - across - 2, k - 1, k, k - across - 1, outward);
                    }
                }
            }
            float Rough(float a, float b) => Mathf.PerlinNoise(a * 1.6f + 3f, b * 1.6f + 8f) - .5f;
            float length = WestEnd - HollowStart, height = HollowTop - LowPath;
            Wall(6, 14, (u, v) => new Vector3(HollowStart - .5f + u * (length + .5f), LowPath - .1f + v * (height + .4f), HollowBack + .1f + .5f * Rough(u * 4f, v * 2f)), Vector3.back, .75f, .5f);
            Wall(8, 14, (u, v) => new Vector3(HollowStart - .5f + u * (length + .5f), HollowTop + .1f + .16f * Rough(u * 4f, v * 3f), Mathf.Lerp(-1.1f, HollowBack + .5f, v)), Vector3.down, .7f, .45f);
            Wall(8, 6, (u, v) => new Vector3(HollowStart - .05f + .3f * Rough(u * 2f, v * 3f), LowPath - .1f + u * (height + .4f), Mathf.Lerp(-1.3f, HollowBack + .5f, v)), Vector3.right, .6f, .45f);
            walls.Save(root, "Hollow walls", materials["Scree"], true, Output);

            // Roots of the trees above come through the ceiling, short enough to clear her head in front.
            var roots = new AstraMesh();
            for (int i = 0; i < 17; i++)
            {
                float z = R(.55f, 2.2f);
                var a = new Vector3(R(HollowStart + .3f, WestEnd - .2f), HollowTop + .12f, z);
                var b = a + new Vector3(R(-.25f, .25f), -R(.15f, .5f), R(-.12f, .12f));
                var c = b + new Vector3(R(-.22f, .22f), -R(.12f, .55f), R(-.1f, .1f));
                float radius = R(.025f, .06f);
                roots.Limb(a, b, radius, radius * .7f, 6, Grey(.6f));
                roots.Limb(b, c, radius * .7f, .006f, 6, Grey(.6f));
            }
            // A cold fire ring and a lantern: somebody waited here.
            roots.Limb(new Vector3(6.95f, LowPath + .05f, 1.05f), new Vector3(7.4f, LowPath + .17f, 1.2f), .06f, .045f, 7, Grey(.28f));
            roots.Limb(new Vector3(7.75f, LowPath + .05f, 1.0f), new Vector3(7.35f, LowPath + .19f, 1.25f), .055f, .04f, 7, Grey(.24f));
            roots.Save(root, "Hollow roots", materials["Trunks"], true, Output);
            var stones = new AstraMesh();
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI * 2f / 9f + R(-.15f, .15f);
                Boulder(stones, new Vector3(7.35f + Mathf.Cos(a) * .5f, LowPath - .02f, 1.15f + Mathf.Sin(a) * .33f), R(.1f, .15f), Color.white);
            }
            var seat = new Vector3(5.75f, LowPath, .95f);
            Boulder(stones, seat + new Vector3(0f, .02f, .06f), .42f, Color.white * .9f);
            stones.Save(root, "Hollow stones", materials["Scree"], true, Output);

            var (lantern, unlit, lit) = SmallLantern(root, seat + Vector3.up * .33f);
            var use = Block(room, "Old lantern", 5.0f, 6.7f, HollowTop, LowPath);
            use.isTrigger = true;
            var old = use.gameObject.AddComponent<OldLantern>();
            old.Unlit = unlit;
            old.Lit = lit;
            lantern.SetParent(use.transform, true);

            var trigger = Block(room, "Hollow", HollowStart, WestEnd + .1f, HollowTop, LowPath);
            trigger.isTrigger = true;
            trigger.gameObject.AddComponent<HiddenRoom>().Covers = new Renderer[] { scenery.Find("Ground/Hollow cover").GetComponent<MeshRenderer>() };
            Fireflies(root);
        }

        (Transform, GameObject, GameObject) SmallLantern(Transform parent, Vector3 position)
        {
            var lantern = Child(parent, "Lantern");
            var frame = new AstraMesh();
            const float w = .085f, h = .3f;
            var iron = Grey(.8f);
            foreach (var (x, z) in new[] { (-w, -w), (w, -w), (w, w), (-w, w) })
            {
                frame.Limb(new Vector3(x, 0f, z), new Vector3(x, h, z), .012f, .012f, 6, iron);
                frame.Limb(new Vector3(x, h, z), new Vector3(0f, h + .1f, 0f), .014f, .02f, 6, iron);
            }
            frame.Limb(new Vector3(0f, -.03f, 0f), new Vector3(0f, .02f, 0f), .14f, .13f, 10, iron);
            frame.Limb(new Vector3(0f, h, 0f), new Vector3(0f, h + .07f, 0f), .14f, .05f, 10, iron);
            Vector3 last = new(-.07f, h + .08f, 0f);
            for (int i = 1; i <= 6; i++)
            {
                float a = Mathf.PI * (1f - i / 6f);
                var next = new Vector3(.07f * Mathf.Cos(a), h + .08f + .12f * Mathf.Sin(a), 0f);
                frame.Limb(last, next, .009f, .009f, 5, iron);
                last = next;
            }
            frame.Save(lantern, "Small lantern frame", materials["Iron"], false, Output);
            var unlit = Child(lantern, "Unlit");
            Glass(unlit, new Vector3(0f, h * .5f, 0f), new Vector3(.14f, .24f, .14f), "LanternGlassDim");
            var lit = Child(lantern, "Lit");
            Glass(lit, new Vector3(0f, h * .5f, 0f), new Vector3(.14f, .24f, .14f), "LanternGlassLit");
            // Above the flame, so the stone under it does not burn out and the walls get their share.
            var light = Lamp(lit, new Vector3(.12f, .85f, -.45f), 5f, 7.5f);
            light.shadows = LightShadows.Soft;
            light.shadowStrength = .8f;
            light.shadowNearPlane = .15f;
            var flicker = light.gameObject.AddComponent<FireFlicker>();
            flicker.Intensity = 5f;
            flicker.Depth = .16f;
            flicker.Speed = 3.2f;
            flicker.Drift = .01f;
            lit.gameObject.SetActive(false);
            lantern.position = position;
            return (lantern, unlit.gameObject, lit.gameObject);
        }

        void Glass(Transform parent, Vector3 position, Vector3 scale, string material)
        {
            var glass = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(glass.GetComponent<Collider>());
            glass.name = "Glass";
            glass.transform.SetParent(parent, false);
            glass.transform.localPosition = position;
            glass.transform.localScale = scale;
            var r = glass.GetComponent<MeshRenderer>();
            r.sharedMaterial = materials[material];
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        static Light Lamp(Transform parent, Vector3 position, float intensity, float range)
        {
            var light = Child(parent, "Light").gameObject.AddComponent<Light>();
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.color = new Color(1f, .68f, .35f);
            light.intensity = intensity;
            light.range = range;
            return light;
        }

        /// <summary>They drift out of the mouth of the hollow. From the low path they are the only sign of it.</summary>
        void Fireflies(Transform root)
        {
            var flies = new GameObject("Fireflies", typeof(ParticleSystem)).GetComponent<ParticleSystem>();
            flies.transform.SetParent(root, false);
            flies.transform.position = new Vector3(8.7f, -1.45f, .3f);
            ForestStage.Particles(flies, 14, 90210);
            var main = flies.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(.05f, .085f);
            main.startColor = new Color(.72f, 1f, .38f, 1f);
            var emission = flies.emission;
            emission.rateOverTime = 2.1f;
            var shape = flies.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.4f, .9f, .9f);
            var noise = flies.noise;
            noise.enabled = true;
            noise.strength = .15f;
            noise.frequency = .55f;
            noise.scrollSpeed = .12f;
            ForestStage.Fade(flies, .3f, .6f, Color.white, Color.white);
            flies.GetComponent<ParticleSystemRenderer>().sharedMaterial = materials["Dust glow"];
        }

        // ------------------------------------------------------------------------------------------------------------
        // Fallen trees

        void Logs(Transform scenery, Health[] bodies)
        {
            var root = Child(scenery, "Fallen trunks");
            var player = new[] { bodies[0] };
            var broken = new AstraMesh();
            var wood = new AstraMesh();
            var stones = new AstraMesh();
            var crowns = new AstraMesh();
            WalkedLog(root, "First trunk", FirstTrunk, .55f, .42f, 2.7f, broken, wood, player);
            WalkedLog(root, "Second trunk", SecondTrunk, .8f, .68f, 8.4f, broken, wood, player);

            // What holds them up stands behind the low path. The first came down on a snapped tree and a heap of rock, and
            // still has some of its crown. The second kept its roots.
            var standing = new AstraMesh();
            var foot = new Vector3(13.7f, LowPath - .3f, 1.5f);
            Log(standing, foot, new Vector3(12.95f, .1f, .95f), .46f, .33f, .72f, 1.1f, broken);
            RootFlare(wood, new Vector3(foot.x, LowPath, foot.z), .4f, .72f);
            standing.Save(root, "Prop", materials["Trunks"], true, Output);
            RockHeap(stones, 16.2f, FirstTrunk.Bottom + .25f);
            RockHeap(stones, 24.7f, SecondTrunk.Bottom + .3f);
            Crown(crowns, wood, FirstTrunk, 14.6f, .42f, 15);
            Crown(crowns, wood, SecondTrunk, 24.3f, .68f, 6);
            HangingRoots(wood, stones, new Vector3(SecondTrunk.Left + .15f, SecondTrunk.Top - .8f, .05f), .8f);

            // Others lie across the slope behind, leaning on whatever stopped them.
            var lying = new AstraMesh();
            void Lean(Vector3 low, Vector3 high, float ra, float rb, float value, int branches)
            {
                Log(lying, low, high, ra, rb, value, low.x * 1.3f, broken);
                var axis = (high - low).normalized;
                RootPlate(wood, stones, low, -axis, ra, value);
                for (int i = 0; i < branches; i++)
                {
                    float t = R(.35f, .97f);
                    var at = Vector3.Lerp(low, high, t);
                    var arm = Quaternion.AngleAxis(R(0f, 360f), axis) * Vector3.Cross(axis, Vector3.forward).normalized * R(.5f, 1.6f) + axis * R(.3f, .9f);
                    wood.Limb(at, at + arm, .07f, .012f, 6, Grey(value));
                }
            }
            Lean(new Vector3(10.4f, -1.9f, 4.4f), new Vector3(18.6f, 4.3f, 6.4f), .46f, .3f, .72f, 9);
            Lean(new Vector3(30.9f, -1.7f, 4.9f), new Vector3(22.6f, 2.9f, 7.4f), .42f, .26f, .58f, 8);
            Lean(new Vector3(26.4f, -1.75f, 4f), new Vector3(31.4f, -.95f, 5.2f), .38f, .3f, .66f, 5);
            Lean(new Vector3(43.4f, 1.3f, 5.4f), new Vector3(36.4f, 5.9f, 8.2f), .4f, .24f, .56f, 8);
            lying.Save(root, "Leaning trunks", materials["Fallen bark"], true, Output);
            broken.Save(root, "Broken wood", materials["Litter"], true, Output);
            wood.Save(root, "Roots and stubs", materials["Trunks"], true, Output);
            stones.Save(root, "Rock heaps", materials["Scree"], true, Output);
            crowns.Save(root, "Fallen crowns", materials["Sprays"], true, Output);
        }

        /// <summary>Boulders stacked behind the low path, up to the underside of a trunk.</summary>
        void RockHeap(AstraMesh stones, float x, float top)
        {
            const int tiers = 4;
            float rise = (top - LowPath) / tiers;
            for (int i = 0; i < tiers; i++)
            {
                float radius = Mathf.Lerp(1f, .5f, i / (tiers - 1f));
                int count = tiers + 1 - i;
                for (int j = 0; j < count; j++)
                {
                    float across = (count > 1 ? j / (count - 1f) * 2f - 1f : 0f) * (1.25f - .3f * i);
                    var p = new Vector3(x + across + R(-.25f, .25f), LowPath + rise * Mathf.Max(0f, i + R(-.45f, .15f)), 1.25f - .12f * i + R(0f, .6f) * (1f - i * .2f));
                    Boulder(stones, p, radius * R(.55f, 1.1f), Color.white * R(.8f, 1.12f), rise * R(1.2f, 1.9f));
                }
            }
        }

        /// <summary>Boughs that are still on a fallen tree. In front they hang below the walked line, behind they stand up.</summary>
        void Crown(AstraMesh sprays, AstraMesh wood, Step step, float from, float radius, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float x = R(from, step.Right - .1f);
                bool behind = i % 4 != 0;
                var a = new Vector3(x, step.Top - radius * (behind ? R(.6f, 1.2f) : 1.5f), behind ? radius * .8f : -radius * .55f);
                var arm = behind ? new Vector3(R(.3f, 1.7f), R(-1.2f, .75f), R(.3f, 1f)) : new Vector3(R(.2f, .9f), R(-.8f, -.35f), R(-.25f, -.05f));
                wood.Limb(a, a + arm * .8f, .05f, .01f, 6, Grey(.7f));
                sprays.Bough(a, a + arm, arm.magnitude * R(.6f, .9f), random.Next(4), new Color(.86f, .95f, .82f) * R(.6f, 1.05f));
            }
        }

        /// <summary>The roots at the thick end of a trunk. They reach down to the ground behind the low path.</summary>
        void HangingRoots(AstraMesh wood, AstraMesh stones, Vector3 at, float radius)
        {
            for (int i = 0; i < 19; i++)
            {
                // From straight down, over straight back, to a little above the trunk.
                float angle = i / 18f * 2.3f + R(-.1f, .1f), reach = angle < 1.1f ? R(1.4f, 2.7f) : R(.8f, 1.6f);
                var dir = new Vector3(0f, -Mathf.Cos(angle), Mathf.Sin(angle));
                var a = at + new Vector3(R(.05f, .35f), -.1f, .42f) + dir * (radius * .3f);
                var b = a + dir * (reach * .4f) + new Vector3(R(-.45f, .1f), 0f, R(.05f, .3f));
                var c = b + dir * (reach * .35f) + new Vector3(R(-.4f, .3f), -.1f, R(-.05f, .25f));
                var d = c + dir * (reach * .3f) + new Vector3(R(-.4f, .4f), -R(0f, .25f), R(-.05f, .25f));
                c.y = Mathf.Max(c.y, LowPath + .02f);
                d.y = Mathf.Max(d.y, LowPath - .05f);
                float r = R(.1f, .2f);
                wood.Limb(a, b, r, r * .72f, 8, Grey(.78f));
                wood.Limb(b, c, r * .72f, r * .42f, 7, Grey(.74f));
                wood.Limb(c, d, r * .42f, .012f, 6, Grey(.7f));
            }
            for (int i = 0; i < 6; i++)
                Boulder(stones, at + new Vector3(R(-.25f, .3f), R(-.75f, .15f), R(.75f, 1.2f)), R(.3f, .5f), Earthen, R(.35f, .6f));
        }

        static readonly Color Earthen = new(.42f, .31f, .23f);

        /// <summary>A trunk that spans the course. It tapers downward only, so its top is as level as its collider.</summary>
        void WalkedLog(Transform root, string name, Step step, float left, float right, float seed, AstraMesh broken, AstraMesh wood, Health[] bodies)
        {
            var a = new Vector3(step.Left + .06f, step.Top - left - .015f, .05f);
            var b = new Vector3(step.Right - .06f, step.Top - right - .015f, .05f);
            var bark = new AstraMesh();
            Log(bark, a, b, left, right, 1f, seed, broken);
            Grounded(bark.Save(root, name, materials["Fallen bark"], true, Output), step.Top, bodies);
            // Snapped branches, below and behind the walked line.
            int stubs = Mathf.RoundToInt((step.Right - step.Left) * 1.6f);
            for (int i = 0; i < stubs; i++)
            {
                float t = R(.08f, .92f), radius = Mathf.Lerp(left, right, t), angle = R(-2.6f, .5f);
                var dir = new Vector3(R(-.25f, .5f), Mathf.Sin(angle) * .8f - .15f, i % 3 == 0 ? -Mathf.Abs(Mathf.Cos(angle)) : Mathf.Abs(Mathf.Cos(angle))).normalized;
                var at = Vector3.Lerp(a, b, t) + dir * (radius * .8f);
                float reach = dir.z < 0f ? R(.12f, .3f) : R(.3f, 1.1f);
                wood.Limb(at, at + dir * reach, R(.05f, .1f), R(.015f, .04f), 7, Grey(.8f));
            }

            var moss = new AstraMesh();
            const int across = 9;
            int rings = Mathf.CeilToInt((b.x - a.x) / .16f);
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings, radius = Mathf.Lerp(left, right, t);
                var centre = Vector3.Lerp(a, b, t);
                float ends = Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) * 7f);
                float front = ends * Mathf.Lerp(.25f, 1.5f, Mathf.PerlinNoise(centre.x * .95f + seed, 1.3f)), back = ends * Mathf.Lerp(.5f, 1.4f, Mathf.PerlinNoise(centre.x * .8f + seed, 7.7f));
                for (int j = 0; j <= across; j++)
                {
                    float s = j / (float)across * 2f - 1f, angle = s < 0f ? s * front : s * back;
                    // Rises out of the bark and sinks back into it at the rim.
                    float r = radius + Mathf.Lerp(.03f, -.02f, s * s * s * s) + .012f * Mathf.Sin(centre.x * 9f + j * 2f);
                    int k = moss.Point(centre + new Vector3(0f, Mathf.Cos(angle) * r, Mathf.Sin(angle) * r), 0f, 0f,
                        Grey(AstraForest.Shade(centre.x + s) * Mathf.Lerp(1.05f, .62f, s * s)));
                    if (i > 0 && j > 0)
                        Facing(moss, k - across - 2, k - 1, k, k - across - 1, new Vector3(0f, Mathf.Cos(angle), Mathf.Sin(angle)));
                }
            }
            Grounded(moss.Save(root, name + " moss", materials["Lichen"], false, Output), step.Top, bodies);
        }

        /// <summary>A round trunk between two points. UVs follow the trunk; world-projected materials ignore them.</summary>
        void Log(AstraMesh mesh, Vector3 a, Vector3 b, float ra, float rb, float value, float seed, AstraMesh broken)
        {
            const int sides = 22;
            float length = Vector3.Distance(a, b);
            var axis = (b - a) / length;
            var up = Vector3.ProjectOnPlane(Mathf.Abs(axis.y) > .9f ? Vector3.back : Vector3.up, axis).normalized;
            var side = Vector3.Cross(axis, up);
            int rings = Mathf.Max(2, Mathf.CeilToInt(length / .22f));
            Vector3[] nearRim = new Vector3[sides], farRim = new Vector3[sides];
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;
                var centre = Vector3.Lerp(a, b, t);
                for (int j = 0; j <= sides; j++)
                {
                    float angle = j * 2f * Mathf.PI / sides;
                    var dir = -up * Mathf.Cos(angle) + side * Mathf.Sin(angle);
                    float crown = Mathf.Max(0f, Vector3.Dot(dir, up));
                    float ridge = 1f + (1f - crown) * (.055f * Mathf.Sin(5f * angle + t * length * .5f + seed) + .03f * Mathf.Sin(9f * angle - t * length * 1.3f + seed));
                    float light = Mathf.Lerp(.5f, 1f, .5f + .5f * Vector3.Dot(dir, up));
                    // The bark tore off unevenly at both ends.
                    float torn = i == 0 || i == rings ? .5f * Mathf.Lerp(ra, rb, t) * (Mathf.PerlinNoise(4f + 1.4f * Mathf.Cos(angle) + seed, 4f + 1.4f * Mathf.Sin(angle) + i) - .5f) : 0f;
                    int k = mesh.Point(centre + dir * (Mathf.Lerp(ra, rb, t) * ridge) + axis * torn, j / (float)sides, (t * length + seed) * .27f, Grey(value * light));
                    if (i > 0 && j > 0)
                        Facing(mesh, k - sides - 2, k - 1, k, k - sides - 1, dir);
                    if (j < sides && i == 0)
                        nearRim[j] = mesh.Position(k);
                    if (j < sides && i == rings)
                        farRim[j] = mesh.Position(k);
                }
            }
            Break(broken, nearRim, a, -axis, ra, value);
            Break(broken, farRim, b, axis, rb, value);
        }

        static readonly Color PaleWood = new(1.05f, .62f, .31f);

        /// <summary>A snapped end: pale shards that stand out of the torn bark by different lengths, and a few long splinters.</summary>
        void Break(AstraMesh mesh, Vector3[] rim, Vector3 centre, Vector3 outward, float radius, float value)
        {
            int sides = rim.Length, last = 0;
            // From the bark inward: the foot of the shards, their tips, and the hollow heart of the trunk.
            float[] inward = { 0f, .1f, .34f, .66f, .97f }, share = { 0f, 1f, .62f, .3f, .22f }, bright = { .3f, .95f, .62f, .44f, .36f };
            float phase = R(0f, 40f);
            var tips = new float[sides];
            var grain = new float[sides];
            for (int j = 0; j < sides; j++)
            {
                float angle = j * 2f * Mathf.PI / sides, tall = Mathf.PerlinNoise(phase + 1.1f * Mathf.Cos(angle), phase + 1.1f * Mathf.Sin(angle));
                // Higher on one side, as wood splits, with a notch between any two shards.
                tips[j] = radius * (.1f + .85f * tall * tall) * (j % 2 == 0 ? R(.75f, 1.25f) : R(.15f, .5f));
                grain[j] = R(.7f, 1.1f);
            }
            for (int i = 0; i < inward.Length; i++)
            {
                for (int j = 0; j < sides; j++)
                    last = mesh.Point(Vector3.Lerp(rim[j], centre, inward[i]) + outward * (i == 0 ? -.02f : tips[j] * share[i] + .06f * radius), j * .31f, i * .27f,
                        PaleWood * (value * bright[i] * grain[j]));
                if (i > 0)
                    Band(mesh, last, sides, _ => outward);
            }
            int count = Mathf.RoundToInt(4f + radius * 9f);
            for (int i = 0; i < count; i++)
            {
                var from = Vector3.Lerp(centre, rim[random.Next(sides)], R(.2f, .85f)) - outward * .05f;
                float long1 = R(0f, 1f);
                mesh.Limb(from, from + outward * (radius * Mathf.Lerp(.3f, 1f, long1 * long1 * long1)) + new Vector3(R(-.05f, .05f), R(-.05f, .02f), R(-.05f, .05f)),
                    R(.025f, .07f), .004f, 5, PaleWood * (value * R(.45f, .95f)));
            }
        }

        /// <summary>The torn-up root disc of a fallen tree.</summary>
        void RootPlate(AstraMesh wood, AstraMesh earth, Vector3 at, Vector3 outward, float radius, float value)
        {
            var side = Vector3.Cross(outward, Vector3.up).normalized;
            var up = Vector3.Cross(side, outward);
            for (int j = 0; j < 17; j++)
            {
                float angle = j * 2.4f, reach = radius * R(2.6f, 4.6f);
                var dir = side * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                var knee = at + dir * (reach * .5f) + outward * R(.05f, .3f);
                var tip = at + dir * reach + outward * R(-.25f, .55f) + Vector3.down * R(0f, .3f);
                wood.Limb(at + dir * (radius * .3f), knee, radius * R(.26f, .42f), radius * .16f, 7, Grey(value * .8f));
                wood.Limb(knee, tip, radius * .16f, .012f, 6, Grey(value * .8f));
                wood.Limb(knee, knee + dir * R(.2f, .6f) + outward * R(-.3f, .4f) + up * R(-.3f, .3f), radius * .1f, .008f, 5, Grey(value * .7f));
            }
            for (int j = 0; j < 9; j++)
            {
                var dir = side * Mathf.Cos(j * 2.1f) + up * Mathf.Sin(j * 2.1f);
                Boulder(earth, at + dir * (radius * R(.5f, 1.7f)) + outward * R(0f, .15f), radius * R(.5f, .85f), Earthen * value);
            }
        }

        void RootFlare(AstraMesh wood, Vector3 foot, float radius, float value)
        {
            for (int j = 0; j < 7; j++)
            {
                float a = j * 2.4f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var knee = foot + dir * (radius * R(1.5f, 2.2f)) + Vector3.up * .08f;
                wood.Limb(foot + Vector3.up * R(.3f, .7f), knee, radius * .42f, radius * .26f, 7, Grey(value));
                wood.Limb(knee, knee + dir * R(.3f, .7f) + Vector3.down * .2f, radius * .26f, .015f, 6, Grey(value));
            }
        }

        // ------------------------------------------------------------------------------------------------------------
        // Standing trees

        void Trees(Transform scenery)
        {
            var root = Child(scenery, "Trees");
            // The big dark trunk at the west end stands lower than the road, so its foot stays out of the picture in the gully too.
            Fir(root, 2.1f, LowPath - .6f, -3.3f, .57f, -.75f, 12f, true, false);
            Fir(root, 6.6f, 0f, 5f, .33f, .4f, 12f, false, false);
            Fir(root, 18.9f, -1.3f, 6.7f, .34f, -.35f, 13.2f, false, false);
            Fir(root, 36.1f, 1f, 5f, .33f, -.55f, 12f, false, false);
            Fir(root, 45.6f, 1f, 4.9f, .36f, .3f, 12f, false, false);
            // The storm snapped these.
            Fir(root, -1.2f, 0f, 4.4f, .36f, .2f, 4.6f, false, true);
            Fir(root, 14.4f, -1.3f, 5.6f, .3f, .5f, 3.5f, false, true);
            Fir(root, 27.6f, -1.3f, 6.2f, .36f, -.4f, 5.4f, false, true);
            Fir(root, 40.4f, 1f, 4.4f, .32f, .5f, 2.6f, false, true);
        }

        /// <summary>A fir as on the forest road, or the splintered stump of one.</summary>
        void Fir(Transform root, float x, float ground, float z, float radius, float lean, float height, bool near, bool snapped)
        {
            var tree = Child(root, $"{(snapped ? "Snapped" : "Fir")} {x:00}");
            tree.localPosition = new Vector3(x, ground, z);
            var wood = new AstraMesh();
            float value = near ? .46f : .9f;
            float scale = height / 12f, sway = snapped ? 1f : scale;
            Vector3 Centre(float y) => new(lean * y * .12f + .06f * Mathf.Sin(1.2f * y), y, Mathf.Sin(.8f * y) * .1f);
            float Width(float y) => radius * (1f - .05f * y / sway + .72f * Mathf.Exp(-2f * Mathf.Max(0f, y)));
            var levels = new[] { -2f, 0f, .38f, .95f, 2f, 3.4f, 4.6f, 5.8f, 7f, 8.5f, 10f, 12f, 13.2f, 15f }.Where(y => y < height - .3f).Append(height).ToArray();
            const int sides = 18;
            var crown = new Vector3[sides];
            foreach (float y in levels)
            {
                int first = -1;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    int k = wood.Point(Centre(y) + dir * (Width(y) * (1f + .07f * Mathf.Sin(5f * a + y * .35f))), 0f, 0f, Grey(value));
                    if (i == 0)
                        first = k;
                    crown[i] = wood.Position(k);
                    if (y == levels[0])
                        continue;
                    int next = i == sides - 1 ? first : k + 1;
                    wood.Quad(k - sides, next - sides, next, k);
                }
            }
            for (int j = 0; j < 9; j++)
            {
                float a = j * 2.4f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var knee = Centre(.16f) + dir * R(.55f, 1f);
                wood.Limb(Centre(R(.5f, 1.3f)), knee, .2f, .125f, 7, Grey(value));
                wood.Limb(knee, knee + dir * R(.4f, 1.2f) - Vector3.up * .24f, .13f, .018f, 7, Grey(value));
            }
            if (snapped)
            {
                for (int j = 0; j < 4; j++)
                {
                    var a = Centre(R(height * .45f, height * .92f));
                    wood.Limb(a, a + new Vector3(R(-1f, 1f), R(-.3f, .25f), R(-.6f, .4f)), .06f, .012f, 6, Grey(value));
                }
                var top = new AstraMesh();
                Break(top, crown, Centre(height), (Centre(height) - Centre(height - .5f)).normalized, Width(height), value);
                top.Save(tree, "Break " + tree.name, materials["Litter"], true, Output);
                wood.Save(tree, "Bark " + tree.name, materials["Trunks"], true, Output);
                return;
            }
            // The canopy begins at the same height above the road for every tree.
            float bottom = near ? 3.2f - ground : 3.2f * scale, step = (height - 1.7f - bottom) / 32f;
            var sprays = new AstraMesh();
            for (int j = 0; j < 32; j++)
            {
                int side = j % 2 == 0 ? 1 : -1;
                float y = bottom + j * step + R(-.17f, .17f);
                bool sparse = j < 10;
                var a = Centre(y);
                float length = sparse ? R(.42f, 1.28f) : R(1.45f, 3.75f);
                var arm = new Vector3(side * length, R(-.82f, .42f), R(-1.35f, 1.25f));
                var b = a + arm * .46f - Vector3.up * .16f;
                wood.Limb(a, b, .085f, .045f, 7, Grey(value));
                wood.Limb(b, a + arm * .86f, .046f, .009f, 6, Grey(value));
                if (sparse && j % 3 != 0)
                    continue;
                float light = R(.62f, 1.26f) * (near ? .6f : 1f);
                sprays.Bough(a, a + arm, length * R(.62f, 1.03f), random.Next(4), Grey(light));
                if (!sparse)
                    sprays.Bough(b, b + arm * .68f + new Vector3(0f, R(-.65f, .2f), -.25f), length * .55f, random.Next(4), Grey(light * .84f));
            }
            wood.Save(tree, "Bark " + tree.name, materials["Trunks"], true, Output);
            sprays.Save(tree, "Canopy " + tree.name, materials["Sprays"], true, Output);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Undergrowth

        void Undergrowth(Transform scenery)
        {
            var root = Child(scenery, "Undergrowth");
            var verge = new AstraMesh();
            const float west = -12f, east = RoomWidth + 12f;
            // Front strips: along both lips, along the low path, and over the foot of both cliffs.
            Verge(verge, west, WestEnd - .02f, x => Front(x, true) - .18f, WestTop, false, .55f, .55f);
            Verge(verge, EastStart + .02f, east, x => Front(x, true) - .18f, EastTop, false, .55f, .55f);
            Verge(verge, HollowStart - .4f, EastStart + .3f, x => Front(x, false) - .18f, LowPath, false, .8f, 1f);
            Verge(verge, west, WestEnd - .3f, x => Front(x, true) - 1.12f, LowPath - .06f, false, .9f, 1.2f);
            Verge(verge, EastStart + .3f, east, x => Front(x, true) - 1.12f, LowPath - .06f, false, .9f, 1.2f);
            // Rear strips.
            Verge(verge, west, WestEnd + .1f, x => 3.45f + AstraForest.Wave(x), WestTop, true, 1.85f, 2.9f);
            Verge(verge, EastStart - .1f, east, x => 3.45f + AstraForest.Wave(x), EastTop, true, 1.85f, 2.9f);
            Verge(verge, WestEnd, EastStart, x => 3.2f + AstraForest.Wave(x), LowPath, true, 1.4f, 2.1f);
            Verge(verge, 6f, 36f, x => 5.7f + .8f * AstraForest.Wave(x), -1.2f, true, 1.7f, 2.6f);
            verge.Save(root, "Ferns", materials["Fringe"], false, Output);

            var rows = new ForestStage.Tufts(51207);
            var tufts = new AstraMesh();
            void Lip(float start, float end, float top, bool rock)
            {
                float crown = rock ? ForestStage.LedgeCrown : .3f;
                rows.Lay(tufts, new ForestStage.Tufts.Layer { Start = start, End = end, Depth = x => Front(x, rock) - R(.08f, .15f), Surface = top,
                    Width = new(.75f, 1.1f), Step = new(.34f, .5f), Cells = ForestStage.Tufts.Low, Crop = true, Band = new(.4f, .56f),
                    MaxTop = top + crown, Dip = .09f, Value = new(.86f, 1.04f), Foot = .4f, Roll = 3f });
                rows.Lay(tufts, new ForestStage.Tufts.Layer { Start = start, End = end, Depth = x => Front(x, rock) - R(.26f, .34f), Surface = top,
                    Width = new(.6f, .95f), Step = new(.55f, .9f), Cells = ForestStage.Tufts.Ivy, Crop = true, Band = new(.56f, .76f),
                    MaxTop = top + crown, Dip = .09f, Value = new(.98f, 1.18f), Foot = .36f, Roll = 4f });
            }
            Lip(-3.5f, WestEnd - .04f, WestTop, true);
            Lip(EastStart + .04f, RoomWidth + 5f, EastTop, true);
            Lip(HollowStart + .1f, EastStart + .1f, LowPath, false);
            void Rear(float start, float end, float top, float z, float light) => rows.Lay(tufts, new ForestStage.Tufts.Layer { Start = start, End = end,
                Depth = x => z + R(0f, .5f) + .2f * AstraForest.Wave(x + 3f), Surface = top, Width = new(.85f, 1.6f), Step = new(.45f, .8f),
                Cells = ForestStage.Tufts.Tall, Band = new(.3f, .5f), MaxTop = 99f, Value = new(.68f * light, .9f * light), Foot = .5f, Roll = 5f });
            Rear(-3.5f, WestEnd + .05f, WestTop, 2.6f, 1f);
            Rear(EastStart, RoomWidth + 5f, EastTop, 2.6f, 1f);
            Rear(WestEnd + .1f, EastStart - .1f, LowPath, 2.3f, .85f);
            // Clumps that grow on the trunks and the rocks, with bark and stone between them.
            void On(Step step, float z, float under) => rows.Lay(tufts, new ForestStage.Tufts.Layer { Start = step.Left + .15f, End = step.Right - .15f,
                Depth = _ => z - R(.02f, .1f), Surface = step.Top - under, Width = new(.42f, .78f), Step = new(.9f, 2.1f), Cells = ForestStage.Tufts.Ivy,
                Crop = true, Band = new(.45f, .7f), MaxTop = step.Top + .12f, Dip = .08f, Value = new(.8f, 1.05f), Foot = .4f, Roll = 7f });
            On(FirstTrunk, -.38f, .12f);
            On(SecondTrunk, -.6f, .17f);
            On(MiddleRock, -.72f, .06f);
            On(EastRock, -.72f, .06f);
            tufts.Save(root, "Tufts", materials["Tufts"], false, Output);

            var stones = new AstraMesh();
            var leaves = new AstraMesh();
            var sprays = new AstraMesh();
            for (int i = 0; i < 150; i++)
            {
                float x = R(-5f, RoomWidth + 5f);
                bool low = x > WestEnd + .2f && x < EastStart - .2f;
                float z = low ? R(2.6f, 5.6f) : R(3.2f, 4.35f);
                float ground = low ? Mathf.Lerp(LowPath, -1.2f, Mathf.InverseLerp(3.2f, 5.6f, z)) : x > EastStart ? EastTop : WestTop;
                Boulder(stones, new Vector3(x, ground - .04f, z), R(.11f, low ? .85f : .68f), Color.white);
                if (i % 3 != 0)
                    continue;
                // Torn boughs lie everywhere after the storm.
                Vector3 stem = new(x, ground + .05f, z - .5f);
                for (int j = 0; j < 5; j++)
                {
                    var arm = new Vector3(R(-1f, 1f), R(.1f, .8f), R(-.35f, .35f));
                    sprays.Bough(stem, stem + arm, R(.4f, 1f), random.Next(4), new Color(.7f, 1f, .76f) * R(.55f, 1.1f));
                }
            }
            for (int j = 0; j < 12; j++)
            {
                bool left = j % 2 == 0;
                Boulder(stones, new Vector3(left ? R(WestEnd + .25f, WestEnd + 1f) : R(EastStart - 1.6f, EastStart - .4f), LowPath - .05f, R(1.5f, 3.4f)), R(.25f, .75f), Color.white);
            }
            for (int i = 0; i < 230; i++)
            {
                float x = R(-5f, RoomWidth + 5f), z = R(0f, 1f) > .5f ? R(-1.2f, -.5f) : R(.7f, 2.7f);
                float ground = x < WestEnd - .15f && R(0f, 1f) > .3f ? WestTop : x > EastStart + .15f ? EastTop : LowPath;
                if (i % 3 == 0)
                    Boulder(stones, new Vector3(x, ground - .01f, z), R(.04f, .14f), Color.white);
                int scatter = random.Next(2, 8);
                for (int j = 0; j < scatter; j++)
                    Leaf(leaves, new Vector3(x + R(-.4f, .4f), ground + .017f, z + R(-.14f, .14f)));
            }
            // Rubble around the foot of the middle rock.
            for (int j = 0; j < 9; j++)
                Boulder(stones, new Vector3(R(MiddleRock.Left - .5f, MiddleRock.Right + .5f), LowPath - .05f, R(1.2f, 2.1f)), R(.3f, .6f), Color.white);
            stones.Save(root, "Outcrops", materials["Scree"], true, Output);
            leaves.Save(root, "Autumn leaves", materials["Litter"], false, Output);
            sprays.Save(root, "Torn boughs", materials["Sprays"], false, Output);

            // Dark sprays close to the lens. Only over the eastern road: the camera goes down into the gully elsewhere.
            var close = new AstraMesh();
            foreach (float x in new[] { 38.4f, 42.1f, 45.8f })
            {
                float z = R(-5.5f, -4.2f);
                for (int j = 0; j < 9; j++)
                {
                    var stem = new Vector3(x + R(-.56f, .56f), -.9f, z + R(-.3f, .3f));
                    var tip = stem + new Vector3(R(-2.3f, 2.3f), R(.78f, 1.6f), R(-.6f, .6f));
                    close.Bough(stem, tip, R(1.05f, 2.08f), random.Next(4), new Color(.08f, .16f, .19f) * R(.55f, 1.45f));
                }
            }
            close.Save(root, "Near sprays", materials["Sprays"], false, Output);
        }

        /// <summary>Overlapping pieces of the painted fern strip along an edge, as on the forest road.</summary>
        void Verge(AstraMesh mesh, float start, float limit, Func<float, float> depth, float top, bool rear, float low, float high)
        {
            for (float x = start; x < limit;)
            {
                float length = Mathf.Min(R(4.2f, 7.7f), limit - x);
                float scale = R(low, high);
                bool flip = R(0f, 1f) > .5f;
                float bias = R(.02f, .085f);
                for (int j = 0; j <= 22; j++)
                {
                    float t = j / 22f, tx = x + t * length;
                    float y = top + AstraForest.Wave(tx) * .085f + (rear ? .025f : -.051f);
                    float z = depth(tx) + (rear ? bias : -bias);
                    float u = flip ? 1f - t : t;
                    Color c = new Color(.84f, .99f, 1f, 1f) * AstraForest.Shade(tx) * (rear ? .74f : 1.48f);
                    int k = mesh.Point(new Vector3(tx, y - scale * .42f, z), u, .12f, c * .46f);
                    mesh.Point(new Vector3(tx, y + scale * .3f, z), u, .84f, c);
                    if (j > 0)
                        mesh.Quad(k - 2, k - 1, k + 1, k);
                }
                if (x + length >= limit - .001f)
                    break;
                x += length * R(.83f, .96f);
            }
        }

        void Boulder(AstraMesh mesh, Vector3 p, float r, Color tint, float height = 0f)
        {
            const int sides = 8;
            if (height <= 0f)
                height = r * R(.42f, 1.15f);
            for (int level = 0; level < 4; level++)
            {
                float radius = level == 3 ? 0f : r * (level == 2 ? .62f : 1f);
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * 2f * Mathf.PI / sides;
                    Vector3 offset = new(radius * Mathf.Cos(angle) * R(.79f, 1.18f), height * ((level - .6f) * .35f + R(-.095f, .095f)),
                        radius * Mathf.Sin(angle) * .75f);
                    if (level == 3)
                        offset = new Vector3(r * .21f, height * .88f, 0f);
                    int k = mesh.Point(p + offset, 0f, 0f, tint * (.42f + .24f * level));
                    int next = i == sides - 1 ? k - sides + 1 : k + 1;
                    if (level > 0)
                        mesh.Quad(k - sides, k, next, next - sides);
                }
            }
        }

        void Leaf(AstraMesh mesh, Vector3 p)
        {
            float angle = R(0f, 6.28f);
            var v = new Vector3(Mathf.Cos(angle), .09f, Mathf.Sin(angle)) * R(.035f, .115f);
            var w = new Vector3(-v.z, .025f, v.x) * .5f;
            Color c = Color.Lerp(new Color(.35f, .26f, .09f), new Color(1.6f, .61f, .14f), R(0f, 1f));
            int k = mesh.Point(p - v, 0f, 0f, c);
            mesh.Point(p + w, 0f, 1f, c * .84f);
            mesh.Point(p + v, 1f, 1f, c);
            mesh.Point(p - w, 1f, 0f, c * 1.33f);
            mesh.Quad(k, k + 1, k + 2, k + 3);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Light

        (GameObject, GameObject) ExitLantern(Transform scenery)
        {
            var post = Instance("Assets/_Project/Forest/Prefabs/Props/LanternPost.prefab", scenery, new Vector3(43.3f, EastTop - .02f, .9f)).transform;
            post.name = "Exit lantern";
            var hanger = new AstraMesh();
            hanger.Limb(new Vector3(.42f, 1.93f, 0f), new Vector3(.42f, 2.21f, 0f), .018f, .016f, 8, Grey(.55f));
            hanger.Save(post, "Lantern hanger", materials["Iron"], true, Output);
            var unlit = Child(post, "Unlit");
            Glass(unlit, new Vector3(.42f, 1.78f, 0f), new Vector3(.17f, .25f, .17f), "LanternGlassDim");
            var lit = Child(post, "Lit");
            Glass(lit, new Vector3(.42f, 1.78f, 0f), new Vector3(.17f, .25f, .17f), "LanternGlassLit");
            Lamp(lit, new Vector3(.42f, 1.7f, -.3f), 4f, 6f);
            lit.gameObject.SetActive(false);
            return (unlit.gameObject, lit.gameObject);
        }

        /// <summary>Moonlight falls where the player lands: on the banks, on the trunks and into the gaps.</summary>
        void Lights(Transform scenery, GameObject[] roots)
        {
            var root = Child(scenery, "Moon pools");
            var pools = new List<(Light Light, float Ground)>();
            foreach (var (x, ground, intensity) in new[]
                { (5.2f, WestTop, 19f), (10.6f, LowPath, 17f), (14.6f, FirstTrunk.Top, 20f), (19.6f, MiddleRock.Top, 18f), (24f, SecondTrunk.Top, 20f),
                  (29.2f, LowPath, 18f), (39f, EastTop, 21f) })
            {
                var pool = Child(root, "Canopy opening").gameObject.AddComponent<Light>();
                pool.type = LightType.Spot;
                pool.color = new Color(.76f, .9f, 1f);
                pool.range = 10f;
                pool.intensity = intensity;
                pool.spotAngle = 63f;
                pool.innerSpotAngle = 19f;
                pool.transform.localPosition = new Vector3(x - 1.6f, ground + 4.8f, -1.1f);
                pool.transform.rotation = Quaternion.LookRotation(new Vector3(1.6f, -4.8f, 1.2f));
                pools.Add((pool, ground));
            }

            // The lighting pass of the forest road, with its own shafts.
            var stage = Child(scenery, "Stage lighting");
            var pass = stage.gameObject.AddComponent<StageLighting>();
            var shafts = Child(stage, "Moon shafts");
            foreach (var (light, ground) in pools.Where(p => p.Ground != MiddleRock.Top && p.Ground != SecondTrunk.Top))
                ForestStage.Shaft(shafts, light, materials["Moon shaft"], random, ground > WestTop && ground < EastTop ? LowPath : ground, Output);
            var volume = Child(stage, "Stage volume").gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = Load<VolumeProfile>(ForestStage.VolumePath);
            pass.Added = new[] { shafts.gameObject, volume.gameObject };
            pass.Shadowed = pools.Select(p => p.Light).ToArray();
            pass.ShadowTier = 1;
            pass.ShadowedGain = 1.3f;
            pass.Dimmed = roots.SelectMany(g => g.GetComponentsInChildren<Light>(true)).Where(l => l.type == LightType.Directional).ToArray();
            pass.DimmedGain = .85f;
        }
    }
}
