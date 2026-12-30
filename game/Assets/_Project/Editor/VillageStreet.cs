using System;
using System.Linq;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace AIGC.Editor
{
    /// <summary>
    /// Seeds VillageStreet.unity, the village hub: painted layers from the tavern to the forest gate behind a 3D street, at
    /// dusk. Also adds the way back to ForestHeroine and builds the player that joins both rooms.
    /// The saved scene is the editable source. <see cref="Rebuild"/> replaces it, so use that only for a reset.
    /// Outputs stay in VillageStreet.unity and Assets/_Project/Village/Generated. The shared build list is preserved.
    /// </summary>
    public static class VillageStreet
    {
        public const string ScenePath = "Assets/_Project/Scenes/VillageStreet.unity";
        public const string ForestScene = HeroineForest.ScenePath;
        public const string Root = "Assets/_Project/Village";
        public const string Output = Root + "/Generated";
        public const string CobblesPath = Root + "/StreetCobbles.png";
        public const string EarthPath = Root + "/StreetEarth.png", WearPath = Root + "/StreetWear.png";
        public const string VolumePath = Root + "/VillageVolume.asset";
        public const string BuildPath = "Builds/Phase4A-Village/AIGC.exe";
        /// <summary>The entry in the village for whoever comes out of the forest, and the one in the forest.</summary>
        public const string FromForest = "From the forest", FromVillage = "From the village";
        public const string PassageName = "Village passage";

        // The painting. A door of 2.2 m is 220 pixels tall, and the picture ends at the foot of the kerb.
        const float PixelsPerUnit = 102.4f;
        const float PaintedWidth = 8956f, PaintedHeight = 1168f, PartWidth = 2986f;

        // Its layers and the part of the painting that each covers, in pixels from the top left. The numbers come from BOXES
        // in tools/pipeline/build_village_backdrop.py.
        internal static readonly Rect Front = new(0f, 0f, PaintedWidth, PaintedHeight), Fields = new(2160f, 780f, 4540f, 332f),
            Hills = new(1700f, 620f, 5588f, 272f), Sky = new(1500f, 0f, 5400f, 820f),
            Forge = new(4376f, 320f, 960f, 792f), Fire = new(4934f, 838f, 128f, 112f), Smoke = new(4900f, 0f, 400f, 372f);
        /// <summary>Speed of a layer on the screen, as a share of the street's. Fields run from 1 at the wall to this at their
        /// far edge. Lower values lean their fence posts more.</summary>
        const float FieldSpeed = 0.94f, HillSpeed = 0.55f;
        internal const float SkySpeed = 0.32f;
        const float FieldFoot = 1100f, FieldEdge = 850f;
        /// <summary>Here the layers meet as they were painted: in the middle of the road to the fields.</summary>
        const float LayersMeetX = 36.4f;

        /// <summary>The painted forge is half as large again as its neighbours. Foot of the forge in the painting, its new
        /// place, and its size there.</summary>
        static readonly Vector2 ForgePainted = new(4856f, 1104f), ForgePlace = new(4896f, 1104f);
        const float ForgeScale = 0.67f;
        /// <summary>Left edge of the painting. The camera sees a little past both ends of the lane.</summary>
        const float PaintingLeft = -3f;
        /// <summary>Depth of the kerb. The street lies in front of it.</summary>
        public const float KerbZ = 4f;
        public const float RoomWidth = PaintedWidth / PixelsPerUnit + 2f * PaintingLeft;

        // The camera stands further back than in the forest, so the whole tavern and the church spire fit.
        public const float CameraDistance = 23.5f;
        const float ViewHeight = 2f * 5.1f * CameraDistance / ForestEncounterBuilder.CameraDistance;
        /// <summary>Where the feet stand, as a share of the picture height from below.</summary>
        const float FeetLine = 0.145f;
        static float CameraHeight => (0.5f - FeetLine) * ViewHeight + CameraDistance * Mathf.Tan(ForestEncounterBuilder.CameraPitch * Mathf.Deg2Rad);

        /// <summary>Width of one cobble tile, and how far it stretches in depth. The painting looks down on its street more
        /// steeply than the camera does, so its stones look deeper.</summary>
        const float TileWidth = 4.8f, TileStretch = 2f;
        /// <summary>The part of the street under the wear map: left, near, width and depth. Equal to AREA in
        /// tools/pipeline/build_village_wear.py, which also reads the size of the tile.</summary>
        public static readonly Vector4 WearArea = new(-8f, -6.24f, 98f, 10.24f);

        const float Body = 0.82f;
        /// <summary>How much larger the village shows its people. The painted houses tower over a figure of 1.7 m. At this
        /// size she is 2.1 m, about as tall as the leaf of the tavern door. Bodies, speeds and jumps stay.</summary>
        public const float PeopleSize = 1.25f;
        public const float SpawnX = 4.2f, EndX = 76.7f, ReturnX = 72.4f;
        /// <summary>From here on the painted arch is in front of the player. Its middle is at GateX in the painting.</summary>
        const float GateLeft = 74f, GateX = 75.98f;

        [MenuItem("Tools/AIGC/Village/Rebuild village scene")]
        static void RebuildMenu()
        {
            if (EditorUtility.DisplayDialog("Village", "Replace VillageStreet.unity and lose every edit made in it?", "Replace", "Cancel")
                && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Rebuild();
        }

        [MenuItem("Tools/AIGC/Village/Build Windows player")]
        public static void Build()
        {
            ProjectChecks.Run();
            foreach (string path in new[] { ScenePath, ForestScene })
            {
                if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
                    throw new InvalidOperationException($"{path} is missing.");
            }
            string[] skipped = { ScenePath, ForestScene, HeroineForest.SourceScene, "Assets/_Project/Scenes/ForestEncounter.unity" };
            string[] scenes = new[] { ScenePath, ForestScene }
                .Concat(EditorBuildSettings.scenes.Where(s => s.enabled && !skipped.Contains(s.path)).Select(s => s.path)).ToArray();
            WindowsBuild.BuildScenes(scenes, BuildPath);
        }

        /// <summary>Seeds the village scene and connects the forest to it.</summary>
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
            foreach (string layer in new[] { "StreetFront", "StreetFields", "StreetHills", "StreetSky", "Forge", "ForgeFire", "ForgeSmoke", "TavernDoor", "ChurchDoor" })
                ConfigureTexture($"{Root}/{layer}.png", 16384, TextureWrapMode.Clamp);
            ConfigureStreet();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var room = new GameObject("VillageStreet");
            Lighting();
            var player = Course(room.transform);
            var scenery = Child(room.transform, "Scenery");
            Backdrop(scenery);
            Blacksmith(scenery);
            Street(scenery, player);
            Doors(scenery, Lamps(scenery));
            Villagers(Child(room.transform, "Villagers (placeholders)"));

            var state = room.AddComponent<CombatRoom>();
            state.Player = player.GetComponent<PlayerCombat>();
            state.TrainingHint = $"Border village. Press {Interaction.Keys} at a door, or at the gate in the east to enter the forest.";
            room.AddComponent<CombatHud>();

            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException($"Could not save {ScenePath}.");
            Debug.Log($"[Village] Saved {ScenePath}, {RoomWidth:0.0} units wide. Other scenes and the build list preserved.");
        }

        /// <summary>Replaces only the passage back to the village in ForestHeroine.</summary>
        public static void ConnectForest()
        {
            var scene = EditorSceneManager.OpenScene(ForestScene, OpenSceneMode.Single);
            var room = Object.FindAnyObjectByType<CombatRoom>()
                ?? throw new InvalidOperationException($"{ForestScene} has no CombatRoom.");
            var previous = room.transform.Find(PassageName);
            if (previous)
                Object.DestroyImmediate(previous.gameObject);
            var passage = Child(room.transform, PassageName);
            Entry(passage, FromVillage, new Vector2(ForestEncounterBuilder.SpawnX, Body), 1);
            // Behind the big trunk at the left end of the road. No key: one step back from the arrival must not lead away again.
            Exit(passage, "To the village", 0.05f, 0.95f, "VillageStreet", FromForest, "Return to the village", new Vector3(-8f, 0f, 0f), true);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Could not save {ForestScene}.");
            Debug.Log("[Village] ForestHeroine leads back to the village. Its other objects are preserved.");
        }

        // ------------------------------------------------------------------------------------------------------------
        // Gameplay

        static GameObject Course(Transform room)
        {
            var course = Child(room, "Course");
            Box(course, "Street", new Vector2(RoomWidth / 2f, -3f), new Vector2(RoomWidth + 24f, 6f));
            Box(course, "West wall", new Vector2(-0.5f, 5f), new Vector2(1f, 20f));
            Box(course, "East wall", new Vector2(EndX + 0.5f, 5f), new Vector2(1f, 20f));
            var fall = Box(course, "Fall zone", new Vector2(RoomWidth / 2f, -9f), new Vector2(RoomWidth + 40f, 2f));
            fall.isTrigger = true;
            var spawn = Child(course, "Spawn");
            spawn.position = new Vector3(SpawnX, Body, 0f);
            Entry(course, FromForest, new Vector2(ReturnX, Body), -1);
            Exit(course, "To the forest", GateLeft, EndX, "ForestHeroine", FromVillage, "Enter the forest", new Vector3(GateX, 0f, KerbZ));

            // As tall as the view, so a jump does not lift the picture and the spire stays inside it.
            float pitch = ForestEncounterBuilder.CameraPitch;
            float height = CameraHeight;
            var bounds = Child(room, "Camera bounds").gameObject.AddComponent<BoxCollider2D>();
            bounds.transform.position = new Vector3(RoomWidth / 2f, height, 0f);
            bounds.isTrigger = true;
            bounds.size = new Vector2(RoomWidth, ViewHeight + 0.1f);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HeroineForest.PrefabPath)
                ?? throw new InvalidOperationException($"Missing {HeroineForest.PrefabPath}.");
            var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab, room);
            player.transform.position = spawn.position;
            var motor = player.GetComponent<PlayerMotor>();
            motor.Spawn = spawn;
            motor.FallZone = fall;
            PrefabUtility.RecordPrefabInstancePropertyModifications(motor);
            Enlarge(motor);
            BuildCamera(room, player.transform, bounds, new Vector3(0f, height - Body, -CameraDistance), pitch);
            return player;
        }

        /// <summary>Enlarges the visual alone. It turns about the middle of the body, so it moves up to keep the feet down.</summary>
        static void Enlarge(PlayerMotor motor)
        {
            motor.Visual.localScale = Vector3.one * PeopleSize;
            motor.Visual.localPosition = new Vector3(0f, Body * (PeopleSize - 1f), 0f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(motor.Visual);
        }

        /// <summary>Gives the heroine and the villagers in the saved scene <see cref="PeopleSize"/>. Nothing else changes.</summary>
        [MenuItem("Tools/AIGC/Village/Resize people")]
        public static void ResizePeople()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Enlarge(Object.FindAnyObjectByType<PlayerMotor>()
                ?? throw new InvalidOperationException($"{ScenePath} has no player."));
            foreach (var villager in Object.FindObjectsByType<Bystander>(FindObjectsInactive.Include))
            {
                villager.transform.localScale = Vector3.one * PeopleSize;
                EditorUtility.SetDirty(villager.transform);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Could not save {ScenePath}.");
            Debug.Log($"[Village] The people are {PeopleSize} times their size in the forest.");
        }

        static void Entry(Transform parent, string id, Vector2 position, int facing)
        {
            var entry = Child(parent, id).gameObject.AddComponent<RoomEntry>();
            entry.transform.position = position;
            entry.Id = id;
            entry.Facing = facing;
        }

        static BoxCollider2D Trigger(Transform parent, string name, float left, float right)
        {
            var box = Box(parent, name, new Vector2((left + right) / 2f, 1.5f), new Vector2(right - left, 3f));
            box.isTrigger = true;
            return box;
        }

        static void Exit(Transform parent, string name, float left, float right, string scene, string entry, string label, Vector3 toward, bool automatic = false)
        {
            var box = Trigger(parent, name, left, right);
            var exit = box.gameObject.AddComponent<RoomExit>();
            exit.Destination = scene;
            exit.EntryId = entry;
            exit.Automatic = automatic;
            exit.Label = label;
            exit.Toward = toward;
        }

        static void BuildCamera(Transform room, Transform target, Collider2D bounds, Vector3 offset, float pitch)
        {
            // The forest camera, further back and at a fixed height.
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.55f, 0.50f, 0.64f);
            camera.fieldOfView = ForestEncounterBuilder.FieldOfView;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 200f;
            cameraObject.AddComponent<AudioListener>();
            var data = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            cameraObject.AddComponent<CinemachineBrain>();

            var rig = Child(room, "Side camera").gameObject;
            rig.transform.position = target.position + offset;
            cameraObject.transform.SetPositionAndRotation(rig.transform.position, Quaternion.Euler(pitch, 0f, 0f));
            var vcam = rig.AddComponent<CinemachineCamera>();
            vcam.Target.TrackingTarget = target;
            var lens = LensSettings.Default;
            lens.FieldOfView = ForestEncounterBuilder.FieldOfView;
            lens.NearClipPlane = 0.3f;
            lens.FarClipPlane = 200f;
            lens.ModeOverride = LensSettings.OverrideModes.Perspective;
            vcam.Lens = lens;
            var follow = rig.AddComponent<CinemachineFollow>();
            follow.FollowOffset = offset;
            var tracker = follow.TrackerSettings;
            tracker.BindingMode = BindingMode.WorldSpace;
            tracker.PositionDamping = new Vector3(0.24f, 0.58f, 0f);
            follow.TrackerSettings = tracker;
            rig.AddComponent<CinemachineConfiner2D>().BoundingShape2D = bounds;
            var tilt = rig.AddComponent<CinemachineRecomposer>();
            tilt.ApplyAfter = CinemachineCore.Stage.Finalize;
            tilt.Tilt = pitch;
            tilt.ZoomScale = 1f;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Picture

        /// <summary>World position of a pixel, given as seen in one of the three source paintings from the top left.</summary>
        internal static Vector3 At(int part, float x, float y, float towardCamera = 0f) =>
            new(PaintingLeft + (part * PartWidth + x) / PixelsPerUnit, (PaintedHeight - y) / PixelsPerUnit, KerbZ - towardCamera);

        /// <summary>Where a point of the painting stands on a layer that moves at this share of the street's speed.</summary>
        internal static Vector3 Behind(Vector3 painted, float speed)
        {
            var eye = new Vector3(LayersMeetX, CameraHeight, -CameraDistance);
            return eye + (painted - eye) / speed;
        }

        /// <summary>
        /// The layers stand at different depths, so the camera itself makes the parallax. Each is larger the further away it
        /// is, and from <see cref="LayersMeetX"/> all of them together look like the painting.
        /// </summary>
        static void Backdrop(Transform scenery)
        {
            var backdrop = Child(scenery, "Painted backdrop");
            Layer(backdrop, "Sky", "StreetSky", Sky, 0, _ => SkySpeed);
            Layer(backdrop, "Hills", "StreetHills", Hills, 1, _ => HillSpeed);
            Layer(backdrop, "Fields", "StreetFields", Fields, 2,
                y => Mathf.LerpUnclamped(1f, FieldSpeed, Mathf.Max(0f, FieldFoot - y) / (FieldFoot - FieldEdge)));
            Layer(backdrop, "Street front", "StreetFront", Front, 3, _ => 1f);
        }

        static void Layer(Transform parent, string name, string texture, Rect box, int order, Func<float, float> speed)
        {
            // The fields lean back and grow wider toward their far edge. Only small cells keep the picture straight there.
            bool upright = Mathf.Approximately(speed(box.yMin), speed(box.yMax));
            int rows = upright ? 1 : 12, columns = upright ? 1 : Mathf.CeilToInt(box.width / 64f);
            var mesh = new AstraMesh();
            for (int i = 0; i <= rows; i++)
            {
                float v = i / (float)rows, y = Mathf.Lerp(box.yMax, box.yMin, v);
                for (int j = 0; j <= columns; j++)
                {
                    float u = j / (float)columns;
                    int k = mesh.Point(Behind(At(0, Mathf.Lerp(box.xMin, box.xMax, u), y), speed(y)), u, v, Color.white);
                    if (i > 0 && j > 0)
                        mesh.Quad(k - columns - 2, k - 1, k, k - columns - 1);
                }
            }
            mesh.Save(parent, name, Painted(name, texture, order), false, Output).receiveShadows = false;
        }

        /// <summary>The forge is an object of its own with its pivot at the foot, so it can be moved and scaled in the scene.</summary>
        static void Blacksmith(Transform scenery)
        {
            var forge = Child(scenery, "Forge");
            forge.position = At(0, ForgePlace.x, ForgePlace.y, 0.02f);
            forge.localScale = Vector3.one * ForgeScale;
            Vector3 Local(float x, float y) => new((x - ForgePainted.x) / PixelsPerUnit, (ForgePainted.y - y) / PixelsPerUnit, 0f);
            MeshRenderer Picture(string name, Material material, Rect box)
            {
                var mesh = new AstraMesh();
                int k = mesh.Point(Local(box.xMin, box.yMax), 0f, 0f, Color.white);
                mesh.Point(Local(box.xMin, box.yMin), 0f, 1f, Color.white);
                mesh.Point(Local(box.xMax, box.yMin), 1f, 1f, Color.white);
                mesh.Point(Local(box.xMax, box.yMax), 1f, 0f, Color.white);
                mesh.Quad(k, k + 1, k + 2, k + 3);
                var picture = mesh.Save(forge, name, material, false, Output);
                picture.receiveShadows = false;
                return picture;
            }
            var smoke = Flowing("Forge smoke", "ForgeSmoke", 4, false);
            // Puffs that travel up the painted plume and bend it. Denser than painted, to make up for the thin ones.
            smoke.SetColor("_BaseColor", new Color(1f, 1f, 1f, 1.6f));
            smoke.SetFloat("_Pin", 0f);
            smoke.SetFloat("_Full", 0.5f);
            smoke.SetVector("_Cells", new Vector4(2.2f, 4.2f));
            smoke.SetFloat("_Rise", 1.1f);
            smoke.SetVector("_Sway", new Vector4(0.075f, 0.045f));
            smoke.SetFloat("_Breakup", 0.8f);
            Keep(smoke);
            Picture("Forge smoke", smoke, Smoke);
            Picture("Forge picture", Painted("Forge picture", "Forge", 5), Forge);
            var fireMaterial = Flowing("Forge fire", "ForgeFire", 6, true);
            // The logs at the foot stay still and the tongues lick upward.
            fireMaterial.SetFloat("_Pin", 0.2f);
            fireMaterial.SetFloat("_Full", 0.62f);
            fireMaterial.SetVector("_Cells", new Vector4(4.5f, 3f));
            fireMaterial.SetFloat("_Rise", 2.6f);
            fireMaterial.SetVector("_Sway", new Vector4(0.07f, 0.16f));
            fireMaterial.SetFloat("_Echo", 0.8f);
            Keep(fireMaterial);
            var flames = Picture("Forge fire", fireMaterial, Fire);
            Sparks(forge, Local(4998f, 922f));

            var fire = Lamp(forge, "Fire", forge.TransformPoint(Local(4996f, 940f)) + Vector3.back * 1.2f, new Color(1f, 0.48f, 0.18f), 6.5f, 7.5f);
            var flicker = fire.gameObject.AddComponent<FireFlicker>();
            flicker.Intensity = 6.5f;
            flicker.Depth = 0.28f;
            flicker.Glow = new Renderer[] { flames };
        }

        /// <summary>A few sparks that rise from the logs and die before they reach the arch of the hearth.</summary>
        static void Sparks(Transform forge, Vector3 position)
        {
            var sparks = Child(forge, "Forge sparks").gameObject.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            sparks.transform.localPosition = position;
            sparks.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            sparks.useAutoRandomSeed = false;
            sparks.randomSeed = 1217;
            var main = sparks.main;
            main.maxParticles = 16;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.62f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f);
            main.startColor = new Color(1f, 0.62f, 0.2f);
            main.prewarm = true;
            var emission = sparks.emission;
            emission.rateOverTime = 5f;
            var shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.6f, 0.01f, 0.05f);
            var noise = sparks.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 1.6f;
            var fade = sparks.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.55f, 0.35f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial = Halo("Spark glow", 1.6f, 1.2f);
        }

        /// <summary>A round glow that is added to the painting.</summary>
        static Material Halo(string name, float intensity, float core)
        {
            var material = Shaded(name, "AIGC/Stage Glow");
            material.SetFloat("_Intensity", intensity);
            material.SetFloat("_Core", core);
            material.renderQueue = Queue(8);
            Keep(material);
            return material;
        }

        /// <summary>A painted picture that moves. Fire adds its light, smoke is blended.</summary>
        static Material Flowing(string name, string texture, int order, bool light)
        {
            var material = Shaded(name, "AIGC/Painted Flow");
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/{texture}.png"));
            material.SetFloat("_SrcBlend", (float)(light ? BlendMode.One : BlendMode.SrcAlpha));
            material.SetFloat("_DstBlend", (float)(light ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.renderQueue = Queue(order);
            return material;
        }

        static int Queue(int order) => (int)RenderQueue.Transparent - 20 + order;

        /// <summary>An unlit picture. The sky is solid. The others are blended over it in the given order, after everything
        /// solid and before effects, so characters stay in front of them.</summary>
        static Material Painted(string name, string texture, int order)
        {
            var material = Shaded(name, "AIGC/ForestBackdrop");
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/{texture}.png"));
            material.SetColor("_BaseColor", Color.white);
            bool solid = order == 0;
            material.SetFloat("_SrcBlend", (float)(solid ? BlendMode.One : BlendMode.SrcAlpha));
            material.SetFloat("_DstBlend", (float)(solid ? BlendMode.Zero : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_ZWrite", solid ? 1f : 0f);
            material.renderQueue = solid ? (int)RenderQueue.Geometry : Queue(order);
            Keep(material);
            return material;
        }

        static void Street(Transform scenery, GameObject player)
        {
            var random = new System.Random(1217);
            float R(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
            var mesh = new AstraMesh();
            float[] rows = { KerbZ, 3.4f, 2.4f, 1.2f, 0f, -1.2f, -2.6f, -4.2f, -6.2f, -9.5f };
            const float left = -16f, step = 1.5f;
            int columns = Mathf.CeilToInt((RoomWidth + 32f) / step) + 1;
            for (int i = 0; i < columns; i++)
            {
                for (int j = 0; j < rows.Length; j++)
                {
                    // Dim at the kerb, brightest on the lane, dark toward the lower edge of the picture. Slow patches hide
                    // the repeat of the tile.
                    float lane = rows[j] > 1f ? Mathf.Lerp(1f, 0.66f, Mathf.InverseLerp(1f, KerbZ, rows[j]))
                        : Mathf.Lerp(1f, 0.34f, RigMath.Ease(Mathf.InverseLerp(-1f, -8.5f, rows[j])));
                    float patch = 0.9f + 0.2f * Mathf.PerlinNoise(i * 0.31f + 5f, j * 0.6f) + R(-0.03f, 0.03f);
                    float v = lane * patch;
                    int k = mesh.Point(new Vector3(left + i * step, 0f, rows[j]), (left + i * step) / TileWidth,
                        rows[j] / (TileWidth * TileStretch), new Color(v, v, v));
                    if (i > 0 && j > 0)
                        mesh.Quad(k - rows.Length - 1, k - 1, k, k - rows.Length);
                }
            }
            var street = mesh.Save(scenery, "Cobbled street", StreetMaterial(), false, Output);
            var contact = street.gameObject.AddComponent<AstraGrounding>();
            contact.Bodies = new[] { player.GetComponent<Health>() };
        }

        static void ConfigureStreet()
        {
            ConfigureTexture(CobblesPath, 1024, TextureWrapMode.Repeat);
            ConfigureTexture(EarthPath, 1024, TextureWrapMode.Repeat);
            ConfigureTexture(WearPath, 8192, TextureWrapMode.Clamp, false);
        }

        /// <summary>The street in the original lights: no relief and no shine.</summary>
        static Material StreetMaterial()
        {
            var material = Shaded("Street", "AIGC/Village Street");
            // Takes the warmth of the light back out, down to the grey beige of the painted street.
            material.SetColor("_BaseColor", new Color(0.93f, 1f, 0.965f));
            material.SetFloat("_Relief", 0f);
            material.SetFloat("_Smoothness", 0.08f);
            material.SetFloat("_Earth", 0.08f);
            Cobbles(material);
            Keep(material);
            return material;
        }

        /// <summary>The painted cobbles and their wear, the same in both lights. Start tuning here: _Wear 0 is the clean street,
        /// _EarthLevel buries more or fewer stones, and _Moss is the strength of the green.</summary>
        internal static void Cobbles(Material material)
        {
            Texture2D Map(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path)
                ?? throw new InvalidOperationException($"Missing {path}.");
            material.SetTexture("_BaseMap", Map(CobblesPath));
            material.SetTexture("_ReliefMap", Map($"{VillageStage.Root}/CobblesRelief.png"));
            material.SetTexture("_EarthMap", Map(EarthPath));
            material.SetTexture("_WearMap", Map(WearPath));
            material.SetVector("_WearArea", WearArea);
            material.SetVector("_EarthTile", new Vector4(6.1f, 12.2f));
            material.SetFloat("_Wear", 1f);
            material.SetFloat("_EarthLevel", 0f);
            material.SetFloat("_Moss", 0.8f);
            material.SetColor("_MossColor", new Color(0.306f, 0.33f, 0.165f));
        }

        /// <summary>Rewrites the two street materials and nothing else. The scene keeps its references to them.</summary>
        [MenuItem("Tools/AIGC/Village/Update street surface")]
        public static void UpdateStreetSurface()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureStreet();
            StreetMaterial();
            VillageStage.StreetMaterial();
            Debug.Log("[Village] Updated the street materials.");
        }

        static void Lighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.55f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.36f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.13f, 0.13f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;

            // The last glow comes from behind the fields, so shadows fall toward the camera.
            var glow = new GameObject("Afterglow").AddComponent<Light>();
            glow.type = LightType.Directional;
            glow.color = new Color(1f, 0.86f, 0.74f);
            glow.intensity = 0.75f;
            glow.shadows = LightShadows.Soft;
            glow.shadowStrength = 0.6f;
            glow.transform.rotation = Quaternion.Euler(42f, 158f, 0f);

            var volume = new GameObject("Dusk volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Profile();
        }

        /// <summary>The doors of the tavern and the church. Both are painted open, and the leaves cover that.</summary>
        static void Doors(Transform scenery, Transform lamps)
        {
            var doors = Child(scenery, "Doors");
            Door(doors, "Tavern door", "TavernDoor", 1618f, 1096f, 211f, 64f, new Vector2(9.08f, 1.2f), lamps.Find("Tavern door"),
                new[] { new Vector2(1553f, 886f), new Vector2(1683f, 886f) }, (1553f, 130f));
            Door(doors, "Church door", "ChurchDoor", 6955f, 1047f, 241f, 70f, new Vector2(9.08f, 1.63f), lamps.Find("Church door"),
                new[] { new Vector2(6893f, 900f), new Vector2(6898f, 880f), new Vector2(6905f, 860f), new Vector2(6915f, 840f),
                    new Vector2(6930f, 822f), new Vector2(6953f, 806f), new Vector2(6976f, 820f), new Vector2(6992f, 838f),
                    new Vector2(7004f, 858f), new Vector2(7011f, 880f), new Vector2(7015f, 900f) },
                (6893f, 62f), (7017f, -62f));
        }

        /// <summary>A door whose measures are given in pixels of the painting: middle and foot of the doorway, height of the
        /// leaf's picture, upper edge of the doorway, and hinge and width of each leaf.</summary>
        static void Door(Transform parent, string name, string texture, float x, float foot, float height, float angle, Vector2 eye,
            Transform lamp, Vector2[] arch, params (float Hinge, float Width)[] leaves)
        {
            var place = At(0, x, foot, 0.01f);
            // A little wider than the doorway.
            var door = Trigger(parent, name, place.x - 1.1f, place.x + 1.1f).gameObject.AddComponent<SwingDoor>();
            door.Arch = arch.Select(p => new Vector2(p.x - x, foot - p.y) / PixelsPerUnit).ToArray();
            door.LeafHeight = height / PixelsPerUnit;
            door.OpenAngle = angle;
            door.Eye = eye;
            door.Spill = lamp.GetComponent<Light>();
            var frame = Child(door.transform, "Leaves");
            frame.position = place;
            var material = Painted(name, texture, 7);
            door.Leaves = leaves.Select((leaf, i) =>
            {
                var part = new SwingDoor.Leaf { Hinge = (leaf.Hinge - x) / PixelsPerUnit, Width = leaf.Width / PixelsPerUnit };
                string title = leaves.Length > 1 ? $"{name} leaf {i + 1}" : $"{name} leaf";
                var body = new GameObject(title, typeof(MeshFilter), typeof(MeshRenderer));
                body.transform.SetParent(frame, false);
                part.Mesh = body.GetComponent<MeshFilter>();
                part.Mesh.sharedMesh = Stored(SwingDoor.ClosedMesh(part, door.Arch, door.LeafHeight, eye), title);
                var renderer = body.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                return part;
            }).ToArray();
        }

        /// <summary>Keeps a mesh as an asset under its old GUID.</summary>
        static Mesh Stored(Mesh mesh, string name)
        {
            string path = $"{Output}/{name}.asset";
            mesh.name = name;
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!saved)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, saved);
            Object.DestroyImmediate(mesh);
            Keep(saved);
            return saved;
        }

        static Transform Lamps(Transform scenery)
        {
            var lamps = Child(scenery, "Lamps");
            var amber = new Color(1f, 0.66f, 0.32f);
            // Light on the street from the painted doors, windows and lanterns. The painting itself is unlit.
            Lamp(lamps, "Tavern door", At(0, 1617f, 1010f, 1.1f), amber, 5f, 7f);
            var west = Lamp(lamps, "Tavern windows west", At(0, 1315f, 950f, 1.1f), amber, 3f, 6f);
            var east = Lamp(lamps, "Tavern windows east", At(0, 1920f, 950f, 1.1f), amber, 3f, 6f);
            Lamp(lamps, "Church door", At(2, 983f, 960f, 1.2f), amber, 4.5f, 7f);
            var gateWest = Lamp(lamps, "Gate lantern west", At(2, 1851f, 840f, 1.0f), amber, 3.5f, 6.5f);
            var gateEast = Lamp(lamps, "Gate lantern east", At(2, 2382f, 840f, 1.0f), amber, 3.5f, 6.5f);

            // The candles in the painted lanterns: a small halo that flickers gently with the nearest light.
            var halo = new AstraMesh();
            int k = halo.Point(new Vector3(-0.5f, -0.5f), 0f, 0f, amber);
            halo.Point(new Vector3(-0.5f, 0.5f), 0f, 1f, amber);
            halo.Point(new Vector3(0.5f, 0.5f), 1f, 1f, amber);
            halo.Point(new Vector3(0.5f, -0.5f), 1f, 0f, amber);
            halo.Quad(k, k + 1, k + 2, k + 3);
            var material = Halo("Lantern glow", 0.34f, 2.2f);
            void Candle(Light light, params Vector3[] lanterns)
            {
                var flicker = light.gameObject.AddComponent<FireFlicker>();
                flicker.Intensity = light.intensity;
                flicker.Depth = 0.16f;
                flicker.Speed = 3.2f;
                flicker.Drift = 0f;
                flicker.Glow = lanterns.Select(at =>
                {
                    var glow = halo.Save(lamps, "Lantern glow", material, false, Output);
                    glow.receiveShadows = false;
                    glow.transform.position = at;
                    return (Renderer)glow;
                }).ToArray();
            }
            Candle(west, At(0, 1040f, 868f, 0.03f));
            Candle(east, At(0, 1755f, 922f, 0.03f), At(0, 2195f, 866f, 0.03f));
            Candle(gateWest, At(2, 1851f, 838f, 0.03f));
            Candle(gateEast, At(2, 2382f, 838f, 0.03f));
            return lamps;
        }

        static void Villagers(Transform parent)
        {
            // The hunters of Phase 3B stand in for people. They mark scale and places to talk to, no more.
            Villager(parent, "Traveller at the notice board", "DuelistOpus", new Vector3(5.7f, 0f, 2.7f), -1, -8f);
            Villager(parent, "Gate watch", "KnightOpus", new Vector3(71.6f, 0f, 2.6f), 1, 14f);
        }

        static void Villager(Transform parent, string name, string model, Vector3 position, int facing, float glance)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Forest/Models/{model}.fbx")
                ?? throw new InvalidOperationException($"Missing model {model}.");
            var stand = Child(parent, name);
            stand.position = position;
            stand.localScale = Vector3.one * PeopleSize;
            // The poser expects the visual to turn for the facing, as PlayerMotor does.
            stand.rotation = Quaternion.Euler(0f, facing < 0 ? 180f : 0f, 0f);
            var body = (GameObject)PrefabUtility.InstantiatePrefab(asset, stand);
            var poser = stand.gameObject.AddComponent<Bystander>();
            poser.Model = body.transform;
            poser.Facing = facing;
            poser.Glance = glance;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Helpers

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static BoxCollider2D Box(Transform parent, string name, Vector2 centre, Vector2 size)
        {
            var box = Child(parent, name).gameObject.AddComponent<BoxCollider2D>();
            box.transform.position = centre;
            box.size = size;
            return box;
        }

        static Light Lamp(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            var light = Child(parent, name).gameObject.AddComponent<Light>();
            light.transform.position = position;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            return light;
        }

        static void ConfigureTexture(string path, int size, TextureWrapMode wrap, bool colours = true)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter
                ?? throw new InvalidOperationException($"Missing {path}. Run the build_village scripts in tools/pipeline.");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = colours;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false; // The pipeline already carries the colours past the edges.
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = size;
            importer.mipmapEnabled = true;
            importer.wrapMode = wrap;
            importer.filterMode = FilterMode.Trilinear;
            // The street is seen at a low angle.
            importer.anisoLevel = wrap == TextureWrapMode.Repeat || !colours ? 8 : 1;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            // Unity keeps the layers uncompressed, also with a BC7 override, because they are no powers of two and have
            // mipmaps. They take about 100 MB of graphics memory and show no block artefacts.
            importer.ClearPlatformTextureSettings("Standalone");
            if (AssetDatabase.WriteImportSettingsIfDirty(path))
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        static Material Shaded(string name, string shader)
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
            return m;
        }

        static void Keep(Object asset)
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }

        static VolumeProfile Profile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumePath);
            }
            T Get<T>() where T : VolumeComponent
            {
                if (profile.TryGet(out T component))
                    return component;
                component = profile.Add<T>(true);
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
                return component;
            }
            // Light touches only, because the painting already has its grade. The render pipeline's own profile still adds
            // neutral tone mapping, which dims the brightest part of the sky.
            var bloom = Get<Bloom>();
            bloom.threshold.Override(0.86f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.68f);
            var vignette = Get<Vignette>();
            vignette.intensity.Override(0.26f);
            vignette.smoothness.Override(0.5f);
            Keep(profile);
            return profile;
        }
    }
}
