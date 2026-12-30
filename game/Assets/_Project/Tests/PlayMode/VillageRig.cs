using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine.TestTools;
#endif

namespace AIGC.Tests
{
#if UNITY_EDITOR
    /// <summary>
    /// Registers the rooms from the village to the castle in the build list for one test run, because a retry needs a build
    /// index. The saved list stays as it is.
    /// </summary>
    public sealed class VillageTestScenes : IPrebuildSetup, IPostBuildCleanup
    {
        private static readonly string[] Paths =
        {
            "Assets/_Project/Scenes/VillageStreet.unity", "Assets/_Project/Scenes/ForestHeroine.unity", "Assets/_Project/Scenes/FallenTrees.unity",
            "Assets/_Project/Scenes/WaysideShrine.unity", "Assets/_Project/Scenes/CastleOverlook.unity", "Assets/_Project/Scenes/GreatGate.unity",
            "Assets/_Project/Scenes/GrandHall.unity", "Assets/_Project/Scenes/LongGallery.unity", "Assets/_Project/Scenes/CastleChapel.unity"
        };
        private const string AddedKey = "AIGC.VillageTestScenes.Added";

        public void Setup()
        {
            var missing = Paths.Where(p => EditorBuildSettings.scenes.All(s => s.path != p)).ToArray();
            if (missing.Length == 0)
                return;
            SessionState.SetString(AddedKey, string.Join(";", missing));
            EditorBuildSettings.scenes = EditorBuildSettings.scenes
                .Concat(missing.Select(p => new EditorBuildSettingsScene(p, true))).ToArray();
        }

        public void Cleanup()
        {
            var added = SessionState.GetString(AddedKey, "").Split(';');
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(s => !added.Contains(s.path)).ToArray();
            SessionState.EraseString(AddedKey);
        }
    }
#endif

    /// <summary>Loads the village at a fixed 60 FPS capture rate and drives the heroine with a simulated keyboard, or with a
    /// gamepad after <see cref="AddPad"/>.</summary>
    public sealed class VillageRig
    {
        public const string Village = "VillageStreet", Forest = "ForestHeroine", FallenTrees = "FallenTrees",
            Shrine = "WaysideShrine", Overlook = "CastleOverlook", Gate = "GreatGate", Hall = "GrandHall",
            Gallery = "LongGallery", Chapel = "CastleChapel";

        public CombatRoom Room;
        public PlayerCombat Player;
        public PlayerMotor Motor;
        public Rigidbody2D Body;
        public Camera Camera;

        private Keyboard keyboard;
        private Gamepad pad;
        private float oldDelta;
        private string oldPinned;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode oldRouting;
        private InputSettings.BackgroundBehavior oldBackground;
        private bool oldRunInBackground;
#endif

        public string Scene => SceneManager.GetActiveScene().name;
        public float X => Body.position.x;

        public IEnumerator Load(string scene = Village)
        {
            oldDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            oldPinned = HunterLook.Pinned;
            // The default look, whatever the player saved.
            HunterLook.Pinned = "";
#if UNITY_EDITOR
            oldRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            oldBackground = InputSystem.settings.backgroundBehavior;
            oldRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            keyboard = InputSystem.AddDevice<Keyboard>();
            RoomTravel.Forget();
            yield return SceneManager.LoadSceneAsync(scene);
            yield return Find();
        }

        public void Unload()
        {
            RoomTravel.Forget();
            Time.captureDeltaTime = oldDelta;
            HunterLook.Pinned = oldPinned;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = oldRouting;
            InputSystem.settings.backgroundBehavior = oldBackground;
            Application.runInBackground = oldRunInBackground;
#endif
            if (keyboard != null)
                InputSystem.RemoveDevice(keyboard);
            if (pad != null)
                InputSystem.RemoveDevice(pad);
            pad = null;
        }

        public void AddPad() => pad = InputSystem.AddDevice<Gamepad>();

        /// <summary>Presses B on the gamepad for one frame.</summary>
        public IEnumerator TapB()
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East));
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
        }

        /// <summary>Finds the objects of the loaded room and lets the heroine settle.</summary>
        public IEnumerator Find(float settle = 0.3f)
        {
            Room = Object.FindAnyObjectByType<CombatRoom>();
            Assert.IsNotNull(Room, $"{Scene} has no CombatRoom");
            Player = Room.Player;
            Motor = Player.Motor;
            Body = Player.GetComponent<Rigidbody2D>();
            Camera = Camera.main;
            if (settle > 0f)
                yield return new WaitForSeconds(settle);
        }

        /// <summary>Runs to an exit without a key. The direction stays down, as a player would hold it.</summary>
        public IEnumerator WalkOut(int direction)
        {
            string scene = Scene;
            Send(null, direction);
            for (float left = 3f; left > 0f && !Motor.Leaving; left -= Time.deltaTime)
            {
                Assert.IsNull(Interaction.Current, "The way out asks for the key");
                Assert.IsEmpty(InteractionPrompt.Instance.Shown);
                yield return null;
            }
            Assert.IsTrue(Motor.Leaving && RoomTravel.Busy, $"No way out of {scene} at {X}");
            Assert.AreEqual(scene, Scene);
        }

        public void Send(Key? press = null, int direction = 0)
        {
            var keys = new List<Key>();
            if (direction != 0)
                keys.Add(direction > 0 ? Key.D : Key.A);
            if (press.HasValue)
                keys.Add(press.Value);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys.ToArray()));
        }

        public IEnumerator Tap(Key press, int direction = 0)
        {
            Send(press, direction);
            yield return null;
            Send(null, direction);
            yield return null;
        }

        public IEnumerator StandAt(float x, int facing = 1, float settle = 0.1f)
        {
            Motor.Warp(new Vector2(x, Body.position.y));
            Motor.Face(facing);
            yield return new WaitForSeconds(settle);
        }

        public static IEnumerator Until(Func<bool> condition, float timeout, string message)
        {
            float deadline = Time.time + timeout;
            while (!condition())
            {
                if (Time.time > deadline)
                    Assert.Fail(message);
                yield return null;
            }
        }

        /// <summary>Waits until the heroine has come into the other room and the picture is clear again.</summary>
        public IEnumerator Arrive(string scene)
        {
            yield return Until(() => Scene == scene && !RoomTravel.Busy, 6f, $"Did not arrive in {scene}");
            yield return Find(0f);
            yield return Until(() => RoomTravel.Instance.Cover <= 0f, 2f, "The picture stays covered");
        }
    }
}
