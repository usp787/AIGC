using System;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AIGC.Editor
{
    /// <summary>
    /// What the builders of all newer rooms share: colliders, passages, the player, and the camera that can show one thing of
    /// the room. The builders save their assets one by one with <see cref="Keep"/>, because AssetDatabase.SaveAssets would also
    /// write materials that Unity upgraded in memory.
    /// </summary>
    static class RoomKit
    {
        public const string Scenes = "Assets/_Project/Scenes/";
        /// <summary>Height of the middle of the player over the ground.</summary>
        public const float Body = 0.82f;

        public static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException($"Missing {path}.");

        public static void Keep(Object asset)
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }

        public static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        public static BoxCollider2D Block(Transform parent, string name, float left, float right, float top, float bottom)
        {
            var box = Child(parent, name).gameObject.AddComponent<BoxCollider2D>();
            box.transform.position = new Vector3((left + right) / 2f, (top + bottom) / 2f, 0f);
            box.size = new Vector2(right - left, top - bottom);
            return box;
        }

        /// <summary>Where the player stands after a passage: a place on the lane and the height of the ground there.</summary>
        public static RoomEntry Entry(Transform parent, string id, float x, int facing, float ground = 0f)
        {
            var entry = Child(parent, id).gameObject.AddComponent<RoomEntry>();
            entry.transform.position = new Vector3(x, ground + Body, 0f);
            entry.Id = id;
            entry.Facing = facing;
            return entry;
        }

        public static T Exit<T>(Transform parent, string name, float left, float right, string scene, string entry, string label, Vector3 toward, float ground = 0f) where T : RoomExit
        {
            var box = Block(parent, name, left, right, ground + 3f, ground);
            box.isTrigger = true;
            var exit = box.gameObject.AddComponent<T>();
            exit.Destination = scene;
            exit.EntryId = entry;
            exit.Label = label;
            exit.Toward = toward;
            return exit;
        }

        /// <summary>Level ground, walls at both ends, the player, and nothing to fall into.</summary>
        public static GameObject Course(Transform room, float left, float right, float spawnX)
        {
            var course = Child(room, "Course");
            Block(course, "Ground", left - 12f, right + 12f, 0f, -6f);
            Block(course, "West wall", left - 1f, left, 16f, -1f);
            Block(course, "East wall", right, right + 1f, 16f, -1f);
            // Nothing leads down here. It only catches a body that the physics lost.
            var fall = Block(course, "Fall zone", left - 20f, right + 20f, -8f, -10f);
            fall.isTrigger = true;
            var spawn = Child(course, "Spawn");
            spawn.position = new Vector3(spawnX, Body, 0f);
            return Player(room, spawn, fall);
        }

        public static GameObject Player(Transform room, Transform spawn, Collider2D fall)
        {
            var player = Instance(HeroineForest.PrefabPath, room, spawn.position);
            var motor = player.GetComponent<PlayerMotor>();
            motor.Spawn = spawn;
            motor.FallZone = fall;
            PrefabUtility.RecordPrefabInstancePropertyModifications(motor);
            return player;
        }

        public static GameObject Instance(string path, Transform parent, Vector3 position)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(path), parent);
            instance.transform.position = position;
            return instance;
        }

        public static RevealCamera View(Transform room, Transform player, Color background, Action<RevealCamera> set, float far = 220f)
        {
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;
            camera.fieldOfView = ForestEncounterBuilder.FieldOfView;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = far;
            cameraObject.AddComponent<AudioListener>();
            var data = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            // The paving of the castle mirrors both.
            data.requiresColorOption = CameraOverrideOption.On;
            data.requiresDepthOption = CameraOverrideOption.On;
            cameraObject.AddComponent<CinemachineBrain>();

            var rig = Child(room, "Side camera").gameObject;
            var vcam = rig.AddComponent<CinemachineCamera>();
            vcam.Target.TrackingTarget = player;
            var lens = LensSettings.Default;
            lens.FieldOfView = camera.fieldOfView;
            lens.NearClipPlane = camera.nearClipPlane;
            lens.FarClipPlane = camera.farClipPlane;
            lens.ModeOverride = LensSettings.OverrideModes.Perspective;
            vcam.Lens = lens;
            var view = rig.AddComponent<RevealCamera>();
            set(view);
            var position = new Vector3(player.position.x, view.Usual.Height(lens.FieldOfView), -view.Usual.Distance);
            var rotation = Quaternion.Euler(view.Usual.Pitch, 0f, 0f);
            rig.transform.SetPositionAndRotation(position, rotation);
            cameraObject.transform.SetPositionAndRotation(position, rotation);
            return view;
        }

        /// <summary>The room state and HUD of a room without a fight.</summary>
        public static void State(GameObject room, GameObject player, string hint)
        {
            var state = room.AddComponent<CombatRoom>();
            state.Player = player.GetComponent<PlayerCombat>();
            state.TrainingHint = hint;
            room.AddComponent<CombatHud>();
        }

        public static Scene NewScene() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        public static void Save(Scene scene, string path)
        {
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new InvalidOperationException($"Could not save {path}.");
            Debug.Log($"[Rooms] Saved {path}. Other scenes and the build list preserved.");
        }
    }
}
