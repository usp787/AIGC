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
using UnityEditor;
using UnityEngine.TestTools;
using System.Linq;
#endif

namespace AIGC.Tests
{
    public enum Press { Attack, Dodge, Jump, Retry }

#if UNITY_EDITOR
    // Play Mode snapshots the scene list on entry. Register Astra before that snapshot so retry has a build index.
    public sealed class AstraTestScene : IPrebuildSetup, IPostBuildCleanup
    {
        const string Path = "Assets/_Project/Scenes/ForestAstra.unity";
        const string Added = "AIGC.AstraTestScene.Added";
        public void Setup()
        {
            if (!ForestRig.Astra || EditorBuildSettings.scenes.Any(s => s.path == Path)) return;
            SessionState.SetBool(Added, true);
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(Path,true)).ToArray();
        }
        public void Cleanup()
        {
            if (!SessionState.GetBool(Added,false)) return;
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(s => s.path != Path).ToArray();
            SessionState.EraseBool(Added);
        }
    }
#endif

    /// <summary>
    /// Loads ForestEncounter at a fixed 60 FPS capture rate and drives the hunter with a simulated keyboard.
    /// Shared by the encounter tests and the explicit capture run.
    /// </summary>
    public sealed class ForestRig
    {
        public const string Scene = "ForestEncounter";
        public static bool Astra => Array.IndexOf(Environment.GetCommandLineArgs(), "-astra") >= 0;

        public CombatRoom Room;
        public PlayerCombat Player;
        public PlayerMotor Motor;
        public Rigidbody2D Body;
        public HunterPoser Hunter;
        public Encounter Encounter;
        public Pursuer Blade;
        public GoblinBladePoser BladePose;
        public Sentry Archer;
        public GoblinArcherPoser ArcherPose;
        public Camera Camera;

        // Tests measure the default knight unless they switch looks themselves; a player's saved look must not change that.
        public const string DefaultLook = "Knight (Opus)";

        private Keyboard keyboard;
        private float oldDelta;
        private string oldPinned;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode oldRouting;
        private InputSettings.BackgroundBehavior oldBackground;
        private bool oldRunInBackground;
#endif

        public IEnumerator Load()
        {
            oldDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            oldPinned = HunterLook.Pinned;
            HunterLook.Pinned = DefaultLook;
#if UNITY_EDITOR
            // There is no focused Game view in a batch-mode test run.
            oldRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            oldBackground = InputSystem.settings.backgroundBehavior;
            oldRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync(Astra ? "ForestAstra" : Scene);
            yield return Find();
        }

        public void Unload()
        {
            Time.captureDeltaTime = oldDelta;
            HunterLook.Pinned = oldPinned;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = oldRouting;
            InputSystem.settings.backgroundBehavior = oldBackground;
            Application.runInBackground = oldRunInBackground;
#endif
            if (keyboard != null)
                InputSystem.RemoveDevice(keyboard);
        }

        /// <summary>Finds the room objects, after the first load or a retry, and lets the hunter settle.</summary>
        public IEnumerator Find(float settle = 0.3f)
        {
            Room = Object.FindAnyObjectByType<CombatRoom>();
            Assert.IsNotNull(Room, "ForestEncounter has no CombatRoom");
            Player = Room.Player;
            Motor = Player.Motor;
            Body = Player.GetComponent<Rigidbody2D>();
            Hunter = Player.GetComponentInChildren<HunterPoser>();
            Encounter = Room.Encounters[0];
            Blade = Object.FindAnyObjectByType<Pursuer>();
            BladePose = Blade.GetComponentInChildren<GoblinBladePoser>();
            Archer = Object.FindAnyObjectByType<Sentry>();
            ArcherPose = Archer.GetComponentInChildren<GoblinArcherPoser>();
            Camera = Camera.main;
            yield return new WaitForSeconds(settle);
        }

        public void Send(Press? press, int direction = 0)
        {
            var keys = new List<Key>();
            if (direction != 0)
                keys.Add(direction > 0 ? Key.D : Key.A);
            if (press.HasValue)
                keys.Add(press switch { Press.Attack => Key.J, Press.Dodge => Key.K, Press.Retry => Key.R, _ => Key.Space });
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys.ToArray()));
        }

        public IEnumerator Tap(Press press, int direction = 0)
        {
            Send(press, direction);
            yield return null;
            Send(null, direction);
            yield return null;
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

        public IEnumerator StandAt(float x, int facing, float settle = 0.1f)
        {
            Motor.Warp(new Vector2(x, Body.position.y));
            Motor.Face(facing);
            yield return new WaitForSeconds(settle);
        }

        /// <summary>Puts the hunter on the archer's ledge, which has its top at Y = 1.9, and waits for the landing.</summary>
        public IEnumerator StandOnLedge(float x, int facing)
        {
            Motor.Warp(new Vector2(x, 1.9f + 0.82f));
            Motor.Face(facing);
            yield return Until(() => Motor.Grounded, 0.5f, "Not standing on the ledge");
        }

        /// <summary>Plays the three-strike chain: each press lands in the previous strike's recovery.</summary>
        public IEnumerator Chain()
        {
            for (int i = 0; i < 3; i++)
            {
                yield return Tap(Press.Attack);
                yield return Until(() => Player.Chain.Phase == StrikePhase.Active, 0.4f, $"Strike {i} not active");
                yield return Until(() => Player.Chain.Phase != StrikePhase.Active, 0.4f, $"Strike {i} stuck");
            }
        }

        /// <summary>Removes the melee goblin, for checks that need a quiet road.</summary>
        public void DefeatBlade() => Blade.Health.TryDamage(new HitInfo(Blade.Health.Max, Vector2.zero));

        public void DefeatArcher() => Archer.Health.TryDamage(new HitInfo(Archer.Health.Max, Vector2.zero));
    }
}
