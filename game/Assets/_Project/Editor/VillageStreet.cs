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
        static readonly Rect Front = new(0f, 0f, PaintedWidth, PaintedHeight), Fields = new(2160f, 780f, 4540f, 332f),
            Hills = new(1700f, 620f, 5588f, 272f), Sky = new(1500f, 0f, 5400f, 820f),
            Forge = new(4376f, 320f, 960f, 792f), Smoke = new(4900f, 0f, 400f, 372f);
        /// <summary>Speed of a layer on the screen, as a share of the street's. Fields run from 1 at the wall to this at their
        /// far edge. Lower values lean their fence posts more.</summary>
        const float FieldSpeed = 0.94f, HillSpeed = 0.55f, SkySpeed = 0.32f;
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

        const float Body = 0.82f;
        public const float SpawnX = 4.2f, ArchX = 75.1f, EndX = 76.7f, ReturnX = 72.4f;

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
            foreach (string layer in new[] { "StreetFront", "StreetFields", "StreetHills", "StreetSky", "Forge", "ForgeSmoke" })
                ConfigureTexture($"{Root}/{layer}.png", 16384, TextureWrapMode.Clamp);
            ConfigureTexture(CobblesPath, 1024, TextureWrapMode.Repeat);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var room = new GameObject("VillageStreet");
            Lighting();
            var player = Course(room.transform);
            var scenery = Child(room.transform, "Scenery");
            Backdrop(scenery);
            Blacksmith(scenery);
            Street(scenery, player);
            Lamps(scenery);
            Villagers(Child(room.transform, "Villagers (placeholders)"));

            var state = room.AddComponent<CombatRoom>();
            state.Player = player.GetComponent<PlayerCombat>();
            state.TrainingHint = "Border village. The gate at the east end leads to the forest.";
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
            // Behind the big trunk at the left end of the road, so the hunter leaves behind it.
            Exit(passage, "To the village", 0.05f, 0.85f, "VillageStreet", FromForest, Vector3.left);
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
            // From here the way into the picture meets the middle of the painted arch.
            Exit(course, "To the forest", ArchX - 0.1f, EndX, "ForestHeroine", FromVillage, new Vector3(0.2f, 0f, 1f));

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
            BuildCamera(room, player.transform, bounds, new Vector3(0f, height - Body, -CameraDistance), pitch);
            return player;
        }

        static void Entry(Transform parent, string id, Vector2 position, int facing)
        {
            var entry = Child(parent, id).gameObject.AddComponent<RoomEntry>();
            entry.transform.position = position;
            entry.Id = id;
            entry.Facing = facing;
        }

        static void Exit(Transform parent, string name, float left, float right, string scene, string entry, Vector3 way)
        {
            var box = Box(parent, name, new Vector2((left + right) / 2f, 1.5f), new Vector2(right - left, 3f));
            box.isTrigger = true;
            var exit = box.gameObject.AddComponent<RoomExit>();
            exit.Destination = scene;
            exit.EntryId = entry;
            exit.Way = way;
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
        static Vector3 At(int part, float x, float y, float towardCamera = 0f) =>
            new(PaintingLeft + (part * PartWidth + x) / PixelsPerUnit, (PaintedHeight - y) / PixelsPerUnit, KerbZ - towardCamera);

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
            var eye = new Vector3(LayersMeetX, CameraHeight, -CameraDistance);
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
                    int k = mesh.Point(eye + (At(0, Mathf.Lerp(box.xMin, box.xMax, u), y) - eye) / speed(y), u, v, Color.white);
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
            void Picture(string name, string texture, Rect box, int order)
            {
                var mesh = new AstraMesh();
                int k = mesh.Point(Local(box.xMin, box.yMax), 0f, 0f, Color.white);
                mesh.Point(Local(box.xMin, box.yMin), 0f, 1f, Color.white);
                mesh.Point(Local(box.xMax, box.yMin), 1f, 1f, Color.white);
                mesh.Point(Local(box.xMax, box.yMax), 1f, 0f, Color.white);
                mesh.Quad(k, k + 1, k + 2, k + 3);
                mesh.Save(forge, name, Painted(name, texture, order), false, Output).receiveShadows = false;
            }
            Picture("Forge smoke", "ForgeSmoke", Smoke, 4);
            Picture("Forge picture", "Forge", Forge, 5);

            var fire = Lamp(forge, "Fire", forge.TransformPoint(Local(4996f, 940f)) + Vector3.back * 1.2f, new Color(1f, 0.48f, 0.18f), 6.5f, 7.5f);
            var flicker = fire.gameObject.AddComponent<FireFlicker>();
            flicker.Intensity = 6.5f;
            flicker.Depth = 0.28f;
        }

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
            material.renderQueue = solid ? (int)RenderQueue.Geometry : (int)RenderQueue.Transparent - 20 + order;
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
            var material = Shaded("Street", "AIGC/Astra Surface");
            foreach (string keyword in new[] { "_BARK", "_ACTOR", "_CUTOUT" })
                material.DisableKeyword(keyword);
            material.SetFloat("_Bark", 0f);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CobblesPath));
            material.SetTexture("_BumpMap", null);
            // Takes the warmth of the light back out, down to the grey beige of the painted street.
            material.SetColor("_BaseColor", new Color(0.93f, 1f, 0.965f));
            material.SetFloat("_Smoothness", 0.08f);
            material.SetFloat("_Paint", 0f);
            Keep(material);
            var street = mesh.Save(scenery, "Cobbled street", material, false, Output);
            var contact = street.gameObject.AddComponent<AstraGrounding>();
            contact.Bodies = new[] { player.GetComponent<Health>() };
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

        static void Lamps(Transform scenery)
        {
            var lamps = Child(scenery, "Lamps");
            var amber = new Color(1f, 0.66f, 0.32f);
            // Light on the street from the painted doors, windows and lanterns. The painting itself is unlit.
            Lamp(lamps, "Tavern door", At(0, 1617f, 1010f, 1.1f), amber, 5f, 7f);
            Lamp(lamps, "Tavern windows west", At(0, 1315f, 950f, 1.1f), amber, 3f, 6f);
            Lamp(lamps, "Tavern windows east", At(0, 1920f, 950f, 1.1f), amber, 3f, 6f);
            Lamp(lamps, "Church door", At(2, 983f, 960f, 1.2f), amber, 4.5f, 7f);
            Lamp(lamps, "Gate lantern west", At(2, 1851f, 840f, 1.0f), amber, 3.5f, 6.5f);
            Lamp(lamps, "Gate lantern east", At(2, 2382f, 840f, 1.0f), amber, 3.5f, 6.5f);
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

        static void ConfigureTexture(string path, int size, TextureWrapMode wrap)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter
                ?? throw new InvalidOperationException($"Missing {path}. Run tools/pipeline/build_village_backdrop.py.");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false; // The pipeline already carries the colours past the edges.
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = size;
            importer.mipmapEnabled = true;
            importer.wrapMode = wrap;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = wrap == TextureWrapMode.Repeat ? 8 : 1;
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
