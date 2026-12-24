using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine.TestTools;
#endif

namespace AIGC.Tests
{
#if UNITY_EDITOR
    // Temporarily registers ForestHeroine in EditorBuildSettings for Play Mode retry and room-switch tests,
    // then cleanly restores the build list afterwards.
    public sealed class HeroineTestScene : IPrebuildSetup, IPostBuildCleanup
    {
        public const string Path = "Assets/_Project/Scenes/ForestHeroine.unity";
        private const string AddedKey = "AIGC.HeroineTestScene.Added";

        public void Setup()
        {
            if (EditorBuildSettings.scenes.Any(s => s.path == Path))
                return;
            SessionState.SetBool(AddedKey, true);
            EditorBuildSettings.scenes = EditorBuildSettings.scenes
                .Append(new EditorBuildSettingsScene(Path, true))
                .ToArray();
        }

        public void Cleanup()
        {
            if (!SessionState.GetBool(AddedKey, false))
                return;
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(s => s.path != Path).ToArray();
            SessionState.EraseBool(AddedKey);
        }
    }
#endif

    /// <summary>
    /// End-to-end Play Mode verification for ForestHeroine.unity: clean startup and legacy saved-look resilience,
    /// planted locomotion, a clean stop, high ponytail & dual-face mantle physics, Plate C third-hit lunge,
    /// dodge, hurt, defeat, retry, clearing both goblins, exit lantern, pause/resume and Tab room return.
    /// </summary>
#if UNITY_EDITOR
    [PrebuildSetup(typeof(HeroineTestScene)), PostBuildCleanup(typeof(HeroineTestScene))]
#endif
    public class HeroineEncounterTests
    {
        private const float LedgeTop = 1.9f;
        private Keyboard keyboard;
        private float oldDelta;
        private string oldPinned;
        private bool hadPrefs;
        private string oldPrefs;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode oldRouting;
        private InputSettings.BackgroundBehavior oldBackground;
        private bool oldRunInBackground;
#endif

        private CombatRoom room;
        private PlayerCombat player;
        private PlayerMotor motor;
        private Rigidbody2D body;
        private HunterPoser poser;
        private Pursuer blade;
        private Sentry archer;
        private Camera cam;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            oldDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            oldPinned = HunterLook.Pinned;
            HunterLook.Pinned = null;
            hadPrefs = PlayerPrefs.HasKey(HunterLook.PrefsKey);
            oldPrefs = PlayerPrefs.GetString(HunterLook.PrefsKey, string.Empty);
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
            yield return LoadHeroineScene();
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = oldDelta;
            HunterLook.Pinned = oldPinned;
            if (hadPrefs)
                PlayerPrefs.SetString(HunterLook.PrefsKey, oldPrefs);
            else
                PlayerPrefs.DeleteKey(HunterLook.PrefsKey);
            PlayerPrefs.Save();
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = oldRouting;
            InputSystem.settings.backgroundBehavior = oldBackground;
            Application.runInBackground = oldRunInBackground;
#endif
            if (keyboard != null)
                InputSystem.RemoveDevice(keyboard);
        }

        private IEnumerator LoadHeroineScene()
        {
            yield return SceneManager.LoadSceneAsync("ForestHeroine");
            yield return FindSceneObjects();
        }

        private IEnumerator FindSceneObjects(float settle = 0.25f)
        {
            Assert.AreEqual("ForestHeroine", SceneManager.GetActiveScene().name, "Must be in ForestHeroine scene");
            room = Object.FindAnyObjectByType<CombatRoom>();
            Assert.IsNotNull(room, "ForestHeroine has no CombatRoom");
            player = room.Player;
            motor = player.Motor;
            body = player.GetComponent<Rigidbody2D>();
            poser = player.GetComponentInChildren<HunterPoser>();
            blade = Object.FindAnyObjectByType<Pursuer>();
            archer = Object.FindAnyObjectByType<Sentry>();
            cam = Camera.main;
            Assert.IsNotNull(poser, "Heroine has no HunterPoser");
            Assert.IsTrue(poser.IsHeroine, "Active model must be the Phase 3D heroine");
            Assert.IsTrue(poser.Model.gameObject.activeInHierarchy, "Heroine renderer root must be active");
            yield return new WaitForSeconds(settle);
        }

        private void Send(Press? press, int dir = 0)
        {
            var keys = new List<Key>();
            if (dir != 0)
                keys.Add(dir > 0 ? Key.D : Key.A);
            if (press.HasValue)
                keys.Add(press switch { Press.Attack => Key.J, Press.Dodge => Key.K, Press.Retry => Key.R, _ => Key.Space });
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys.ToArray()));
        }

        private IEnumerator Tap(Press press, int dir = 0)
        {
            Send(press, dir);
            yield return null;
            Send(null, dir);
            yield return null;
        }

        private IEnumerator StandAt(float x, int facing, float settle = 0.1f)
        {
            motor.Warp(new Vector2(x, body.position.y));
            motor.Face(facing);
            yield return new WaitForSeconds(settle);
        }

        [UnityTest]
        public IEnumerator StartsWithHeroineWithLegacySavedLookWithoutErasingPrefs()
        {
            // Simulate a player who previously picked Duelist (Opus) in ForestEncounter / ForestAstra.
            PlayerPrefs.SetString(HunterLook.PrefsKey, "Duelist (Opus)");
            PlayerPrefs.Save();
            yield return LoadHeroineScene();

            Assert.AreEqual("ForestHeroine", SceneManager.GetActiveScene().name);
            Assert.IsTrue(poser.IsHeroine, "Heroine remains active despite legacy PlayerPrefs");
            Assert.AreEqual("Heroine sculpt (AI)", HunterLook.Instance.Current, "The sculpt is the default heroine look");
            Assert.AreEqual("Duelist (Opus)", PlayerPrefs.GetString(HunterLook.PrefsKey), "Legacy PlayerPrefs must not be erased");

            // The sculpt skin follows the joints the poser drives.
            var skin = poser.Model.GetComponentInChildren<SkinnedMeshRenderer>(false);
            Assert.IsNotNull(skin, "The sculpt look shows its skinned mesh");
            Assert.IsTrue(skin.enabled, "The sculpt skin renders");
            foreach (var bone in skin.bones)
                Assert.IsTrue(bone.IsChildOf(poser.Model), $"{bone.name} belongs to the posed model");

            // Confirm every shown renderer on the heroine uses our dedicated UV-color shader & textures.
            var meshRenderers = poser.Model.GetComponentsInChildren<Renderer>(false)
                .Where(r => r.enabled && r.GetComponent<BladeTrail>() == null)
                .ToArray();
            Assert.GreaterOrEqual(meshRenderers.Length, 3, "Sculpt, saber and scabbard");
            foreach (var r in meshRenderers)
            {
                foreach (var mat in r.sharedMaterials)
                {
                    Assert.AreEqual("AIGC/Heroine Surface", mat.shader.name, r.name);
                    Assert.IsNotNull(mat.GetTexture("_BaseMap"), $"{r.name} _BaseMap");
                }
            }
        }

        /// <summary>
        /// Being hit blinks the heroine. Afterwards each look must show exactly the parts it showed before: the sculpted
        /// looks keep the original model's body hidden under their skin, and the blink used to bring it back for good.
        /// </summary>
        [UnityTest]
        public IEnumerator EveryLookShowsTheSamePartsAfterAHit()
        {
            blade.Health.TryDamage(new HitInfo(blade.Health.Max, Vector2.zero));
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            CollectionAssert.Contains(HunterLook.Instance.Looks.Select(l => l.Name), "Illustrated (AI)");
            foreach (var look in HunterLook.Instance.Looks)
            {
                Assert.IsTrue(HunterLook.Instance.Select(look.Name, false), look.Name);
                yield return StandAt(14f, 1, 0.3f);
                string[] Shown() => player.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.GetComponent<BladeTrail>() == null)
                    .Select(r => r.name).OrderBy(n => n).ToArray();
                var before = Shown();
                Assert.Greater(before.Length, 0, look.Name);

                Assert.IsTrue(player.Health.TryDamage(new HitInfo(1, Vector2.zero)), look.Name);
                yield return ForestRig.Until(() => Shown().Length == 0, 0.6f, $"{look.Name} never blinked");
                yield return ForestRig.Until(() => !player.Health.Invulnerable, 1.5f, "Still invulnerable");
                yield return null;
                yield return null;
                CollectionAssert.AreEqual(before, Shown(), $"{look.Name} after the blink");
            }
        }

        [UnityTest]
        public IEnumerator MovementBothDirectionsPlantedFeetCleanStopAndHairMantlePhysics()
        {
            blade.Health.TryDamage(new HitInfo(blade.Health.Max, Vector2.zero));
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));

            // Starts unarmed with saber seated cleanly in the left-waist scabbard.
            Assert.AreEqual(HunterPoser.WeaponState.Sheathed, poser.HeroineWeaponState, "Heroine starts unarmed with saber sheathed");
            Assert.IsFalse(poser.IsWeaponDrawn);

            float mantleRest = Mathf.DeltaAngle(0f, poser.MantleBack.localEulerAngles.z);
            float tailRest = Mathf.DeltaAngle(0f, poser.Ponytail.localEulerAngles.z);

            var drifts = new List<float>();
            Vector3 lastR = poser.RightBoot.position, lastL = poser.LeftBoot.position;
            bool plantedR = false, plantedL = false;
            float maxZ = 0f;

            float minShoulderR = float.PositiveInfinity, maxShoulderR = float.NegativeInfinity;
            // Unarmed run right at full speed.
            Send(null, 1);
            yield return ForestRig.Until(() => Mathf.Abs(body.linearVelocity.x) >= motor.RunSpeed - 0.01f, 0.5f, "No full speed");
            for (int f = 0; f < 50; f++)
            {
                yield return null;
                Vector3 r = poser.RightBoot.position, l = poser.LeftBoot.position;
                if (plantedR && poser.RightFootPlanted)
                    drifts.Add(Mathf.Abs(r.x - lastR.x));
                if (plantedL && poser.LeftFootPlanted)
                    drifts.Add(Mathf.Abs(l.x - lastL.x));
                plantedR = poser.RightFootPlanted;
                plantedL = poser.LeftFootPlanted;
                lastR = r;
                lastL = l;
                maxZ = Mathf.Max(maxZ, Mathf.Abs(poser.Model.position.z));
                minShoulderR = Mathf.Min(minShoulderR, poser.Displayed.ShoulderR);
                maxShoulderR = Mathf.Max(maxShoulderR, poser.Displayed.ShoulderR);
            }
            float mantleRun = Mathf.DeltaAngle(0f, poser.MantleBack.localEulerAngles.z);
            float tailRun = Mathf.DeltaAngle(0f, poser.Ponytail.localEulerAngles.z);

            Assert.AreEqual(HunterPoser.WeaponState.Sheathed, poser.HeroineWeaponState, "Unarmed run keeps saber sheathed");
            Assert.Greater(maxShoulderR - minShoulderR, 40f, "Unarmed run pumps right arm through a full running swing");
            Assert.Greater(poser.Displayed.ElbowL, 70f, "Unarmed run keeps left hand on left-waist hilt");
            Assert.Greater(drifts.Count, 12, "Planted frames recorded");
            Assert.Less(drifts.Max(), 0.02f, "Stance boot stays planted");
            Assert.Less(drifts.Average(), 0.006f, "Mean stance boot slide");
            Assert.Less(maxZ, 0.001f, "No depth drift");
            Assert.Less(mantleRun, mantleRest - 18f, $"Mantle billows back while running (rest {mantleRest:0.0}, run {mantleRun:0.0})");
            Assert.Less(tailRun, tailRest - 18f, $"High ponytail streams back while running (rest {tailRest:0.0}, run {tailRun:0.0})");

            // Stop suddenly: she settles straight into the unarmed idle. The right arm moves one way only, with no
            // flick out and back (the stop flick was removed at the user's request).
            Send(null);
            yield return ForestRig.Until(() => Mathf.Abs(body.linearVelocity.x) < 1.2f, 0.5f, "Heroine did not slow down");
            float shoulderStart = poser.Displayed.ShoulderR, shoulderLast = shoulderStart, shoulderTravel = 0f;
            for (float waited = 0f; waited < 0.5f; waited += Time.deltaTime)
            {
                yield return null;
                shoulderTravel += Mathf.Abs(poser.Displayed.ShoulderR - shoulderLast);
                shoulderLast = poser.Displayed.ShoulderR;
            }
            float backAndForth = shoulderTravel - Mathf.Abs(shoulderLast - shoulderStart);
            Assert.Less(backAndForth, 8f, $"Right arm swings back and forth by {backAndForth:0.0} deg after stopping");

            // Attack straight from the stop snaps the saber into her right hand.
            yield return Tap(Press.Attack);
            yield return ForestRig.Until(() => !player.Chain.Idle, 0.25f, "Attack did not start");
            yield return null;
            Assert.AreEqual(HunterPoser.WeaponState.Drawn, poser.HeroineWeaponState, "Attack immediately draws saber into right hand");
            yield return ForestRig.Until(() => player.Chain.Idle, 1.0f, "Whiff attack finishes cleanly");
            float attackEndTime = Time.time;

            // Armed run left: saber remains drawn on camera side and points forward (never reversed behind legs).
            Send(null, -1);
            yield return new WaitForSeconds(0.45f);
            Assert.AreEqual(HunterPoser.WeaponState.Drawn, poser.HeroineWeaponState, "Saber stays drawn during armed run");
            Assert.Greater((poser.SaberTip.position.x - poser.Saber.position.x) * motor.Facing, 0.25f, "Armed run keeps saber angled forward-low");
            Send(null);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(-1, motor.Facing);
            Assert.Less(poser.SaberTip.position.z, poser.Model.position.z + 0.05f, "Drawn saber stays on camera side");

            // Within 3 seconds after the attack ends, she flourishes and sheathes back to the left waist.
            bool sawSheathing = false;
            while (Time.time - attackEndTime < 3.0f && poser.HeroineWeaponState != HunterPoser.WeaponState.Sheathed)
            {
                if (poser.IsSheathing)
                    sawSheathing = true;
                yield return null;
            }
            Assert.IsTrue(sawSheathing, "Heroine performs flourish and sheathe sequence after attack");
            Assert.AreEqual(HunterPoser.WeaponState.Sheathed, poser.HeroineWeaponState, "Saber finishes sheathing within 3 seconds of attack end");

            yield return new WaitForSeconds(0.6f);
            float mantleSettled = Mathf.DeltaAngle(0f, poser.MantleBack.localEulerAngles.z);
            float tailSettled = Mathf.DeltaAngle(0f, poser.Ponytail.localEulerAngles.z);
            Assert.AreEqual(mantleRest, mantleSettled, 6f, "Mantle settles after stopping");
            Assert.AreEqual(tailRest, tailSettled, 8f, "Ponytail settles after stopping");
        }

        [UnityTest]
        public IEnumerator LedgeJumpThreeHitPlateCLungeAndMiss()
        {
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            player.Health.Shield(30f);

            // Three chained strikes on melee goblin with saber contact & Plate C lunge extension.
            yield return StandAt(blade.transform.position.x - 1.05f, 1, 0.05f);
            int hitsBefore = blade.Health.HitsTaken;
            float lungeReach = 0f;
            float lungeMantle = 0f;
            bool trailEmitted = false;
            for (int i = 0; i < 3; i++)
            {
                yield return Tap(Press.Attack);
                yield return ForestRig.Until(() => player.Chain.Phase == StrikePhase.Active, 0.4f, $"Strike {i} not active");
                for (int frames = 0; frames < 2 || player.Chain.Phase == StrikePhase.Active; frames++)
                {
                    yield return null;
                    float reach = (poser.SaberTip.position.x - body.position.x) * motor.Facing;
                    if (i == 2)
                    {
                        lungeReach = Mathf.Max(lungeReach, reach);
                        lungeMantle = Mathf.Min(lungeMantle, Mathf.DeltaAngle(0f, poser.MantleBack.localEulerAngles.z));
                    }
                    if (poser.Trail != null && poser.Trail.Emitting)
                        trailEmitted = true;
                }
            }
            yield return ForestRig.Until(() => player.Chain.Idle, 1.5f, "Chain did not finish");
            Assert.AreEqual(3, blade.Health.HitsTaken - hitsBefore, "Three hits land once each");
            Assert.Greater(lungeReach, 0.75f, "Third-hit Plate C lunge extends level saber point");
            Assert.Less(lungeMantle, -22f, "Third-hit lunge billows mantle behind heroine");
            Assert.IsTrue(trailEmitted, "BladeTrail emits during active strike");

            // Jump onto the ledge cleanly in one jump.
            blade.Health.TryDamage(new HitInfo(blade.Health.Max, Vector2.zero));
            yield return StandAt(24.2f, 1, 0.2f);
            Send(Press.Jump, 1);
            yield return ForestRig.Until(() => !motor.Grounded, 0.3f, "No jump take-off");
            yield return ForestRig.Until(() => motor.Grounded && body.position.y > LedgeTop, 1.5f, "Did not land on ledge");
            Send(null);
            Assert.AreEqual(LedgeTop + 0.82f, body.position.y, 0.05f);
        }

        [UnityTest]
        public IEnumerator UnarmedAndArmedDodgeLeanForwardWithoutBladeReversalAndSheatheInterrupts()
        {
            blade.Health.TryDamage(new HitInfo(blade.Health.Max, Vector2.zero));
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            yield return StandAt(10f, 1, 0.25f);

            // 1. Unarmed dodge: torso and head pitch downward together, left foot steps forward, right foot kicks back.
            Assert.AreEqual(HunterPoser.WeaponState.Sheathed, poser.HeroineWeaponState);
            yield return Tap(Press.Dodge, 1);
            yield return ForestRig.Until(() => player.Dodge.Busy, 0.2f, "Unarmed dodge did not start");
            yield return new WaitForSeconds(0.10f);
            Assert.Less(poser.Displayed.Spine, -20f, "Unarmed dodge leans torso forward");
            Assert.Less(poser.Displayed.Head, -30f, "Unarmed dodge tilts head downward with upper body");
            Assert.AreEqual(HunterPoser.WeaponState.Sheathed, poser.HeroineWeaponState, "Unarmed dodge keeps saber sheathed");
            Assert.Greater((poser.LeftBoot.position.x - poser.RightBoot.position.x) * motor.Facing, 0.45f, "Unarmed dodge steps left foot forward ahead of right foot");
            Assert.Less((poser.RightBoot.position.x - body.position.x) * motor.Facing, -0.20f, "Unarmed dodge kicks right foot backward");
            yield return ForestRig.Until(() => !player.Dodge.Busy, 0.8f, "Unarmed dodge stuck");

            // 1b. Unarmed jump takeoff: both elbows bend up first, then drive downward.
            yield return StandAt(14f, 1, 0.2f);
            Assert.AreEqual(HunterPoser.WeaponState.Sheathed, poser.HeroineWeaponState);
            bool sawBentElbows = false, sawDownDrive = false;
            Send(Press.Jump, 0);
            yield return ForestRig.Until(() => !motor.Grounded, 0.25f, "Unarmed jump did not leave ground");
            Send(null);
            for (int f = 0; f < 22; f++)
            {
                yield return null;
                var d = poser.Displayed;
                if (d.ElbowR > 85f && d.ElbowL > 85f)
                    sawBentElbows = true;
                if (sawBentElbows && d.ShoulderR < -15f && d.ShoulderL < -15f && d.ElbowR < 35f && d.ElbowL < 35f)
                    sawDownDrive = true;
            }
            Assert.IsTrue(sawBentElbows, "Unarmed jump bends both elbows on takeoff");
            Assert.IsTrue(sawDownDrive, "Unarmed jump drives both arms downward after bending elbows");
            yield return ForestRig.Until(() => motor.Grounded, 1.2f, "Unarmed jump did not land");

            // 2. Draw via attack, then perform armed dodge: torso & head pitch down, left foot forward / right foot back, no blade reversal.
            yield return Tap(Press.Attack);
            yield return ForestRig.Until(() => player.Chain.Idle, 1.0f, "Attack did not finish");
            Assert.AreEqual(HunterPoser.WeaponState.Drawn, poser.HeroineWeaponState);
            yield return Tap(Press.Dodge, 1);
            yield return ForestRig.Until(() => player.Dodge.Busy, 0.2f, "Armed dodge did not start");
            yield return new WaitForSeconds(0.10f);
            Assert.Less(poser.Displayed.Spine, -20f, "Armed dodge leans torso forward");
            Assert.Less(poser.Displayed.Head, -30f, "Armed dodge tilts head downward with upper body");
            Assert.Greater((poser.LeftBoot.position.x - poser.RightBoot.position.x) * motor.Facing, 0.45f, "Armed dodge steps left foot forward ahead of right foot");
            Assert.Less((poser.RightBoot.position.x - body.position.x) * motor.Facing, -0.20f, "Armed dodge kicks right foot backward");
            float saberForward = (poser.SaberTip.position.x - poser.Saber.position.x) * motor.Facing;
            Assert.Greater(saberForward, 0.35f, $"Armed dodge must not reverse the saber (forward delta {saberForward:0.00})");
            yield return ForestRig.Until(() => !player.Dodge.Busy, 0.8f, "Armed dodge stuck");

            // 3. Wait for flourish/sheathe to start, then verify attack interrupts it immediately.
            yield return ForestRig.Until(() => poser.IsSheathing, 2.8f, "Flourish/sheathe did not begin within 3 seconds");
            yield return Tap(Press.Attack);
            yield return ForestRig.Until(() => !player.Chain.Idle, 0.25f, "Interrupting strike did not start");
            yield return null;
            Assert.AreEqual(HunterPoser.WeaponState.Drawn, poser.HeroineWeaponState, "Attack interrupts sheathing immediately");
            yield return ForestRig.Until(() => player.Chain.Idle, 1.0f, "Interrupting strike finished cleanly");
        }

        [UnityTest]
        public IEnumerator DodgeHurtDefeatRetryClearLanternPauseAndRoomCycle()
        {
            // 1. Dodge through cleaver swing.
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            yield return StandAt(blade.transform.position.x - 2.4f, 1, 0.05f);
            yield return ForestRig.Until(() => blade.Current == Pursuer.State.Windup, 3f, "No windup");
            bool dodged = false;
            while (blade.Current == Pursuer.State.Windup)
            {
                if (!dodged && blade.StateTime >= blade.WindupSeconds - 0.14f)
                {
                    Send(Press.Dodge, 1);
                    dodged = true;
                }
                yield return null;
                Send(null);
            }
            yield return ForestRig.Until(() => blade.Current != Pursuer.State.Swing, 0.5f, "Swing stuck");
            yield return new WaitForSeconds(0.15f);
            Assert.AreEqual(0, player.Health.HitsTaken, "Dodge avoids cleaver");

            // 2. Pause and resume.
            var menu = PauseMenu.Instance;
            Assert.IsNotNull(menu);
            menu.Open();
            Assert.IsTrue(menu.IsOpen);
            Assert.AreEqual(0f, Time.timeScale);
            menu.Close();
            Assert.IsFalse(menu.IsOpen);
            Assert.AreEqual(1f, Time.timeScale);

            // 3. Undodged hit -> hurt/stun, then wait for post-hit invulnerability to expire, then defeat -> automatic retry.
            yield return StandAt(blade.transform.position.x - 1.4f, 1, 0.05f);
            yield return ForestRig.Until(() => player.Health.HitsTaken > 0, 3f, "Undodged swing did not hit");
            Assert.IsTrue(player.Stunned, "Hit triggers hurt stun");
            yield return ForestRig.Until(() => !player.Health.Invulnerable, 1.5f, "Post-hit invulnerability did not expire");

            var oldRoom = room;
            player.Health.TryDamage(new HitInfo(player.Health.Max, Vector2.zero));
            Assert.IsTrue(room.PlayerDefeated);
            yield return ForestRig.Until(() => oldRoom == null, oldRoom.RetryDelay + 1f, "Defeat did not retry");
            yield return FindSceneObjects();
            Assert.AreEqual(3f, body.position.x, 0.05f, "Retry returns to spawn");

            // 4. Engage encounter and clear both goblins -> exit lantern lights up.
            yield return StandAt(12f, 1, 0.2f);
            blade.Health.TryDamage(new HitInfo(blade.Health.Max, Vector2.zero));
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            yield return ForestRig.Until(() => room.Completed, 0.6f, "Clearing both goblins lights lantern");
            Assert.IsTrue(room.ExitReached.activeSelf);

            // 5. Tab room switch returns through build scenes back to ForestHeroine.
            int total = SceneManager.sceneCountInBuildSettings;
            Assert.GreaterOrEqual(total, 3);
            for (int step = 0; step < total; step++)
            {
                string before = SceneManager.GetActiveScene().name;
                SessionControls.SwitchRoom();
                yield return ForestRig.Until(() => SceneManager.GetActiveScene().name != before, 2f, "Room switch stalled");
                yield return null;
            }
            Assert.AreEqual("ForestHeroine", SceneManager.GetActiveScene().name, "Tab cycle returned cleanly to ForestHeroine");
        }
    }
}
