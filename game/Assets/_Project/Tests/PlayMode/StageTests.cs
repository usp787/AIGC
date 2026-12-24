using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AIGC.Tests
{
    /// <summary>
    /// Play Mode checks of the Phase 3E stage passes in ForestHeroine.unity: the lighting pass starts on, the pause
    /// menu switches it off and on again, the choice survives a retry, the strike light follows the chain without
    /// changing it, and the new edge grass never covers the feet line.
    /// </summary>
#if UNITY_EDITOR
    [PrebuildSetup(typeof(HeroineTestScene)), PostBuildCleanup(typeof(HeroineTestScene))]
#endif
    public class StageTests
    {
        private Keyboard keyboard;
        private float oldDelta;
        private string oldPinned;
        private bool oldPreferred;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode oldRouting;
        private InputSettings.BackgroundBehavior oldBackground;
        private bool oldRunInBackground;
#endif
        private CombatRoom room;
        private PlayerCombat player;
        private StageLighting stage;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            oldDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            oldPinned = HunterLook.Pinned;
            HunterLook.Pinned = null;
            oldPreferred = StageLighting.Preferred;
            StageLighting.Preferred = true;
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
            yield return SceneManager.LoadSceneAsync("ForestHeroine");
            Find();
            yield return new WaitForSeconds(0.2f);
        }

        [TearDown]
        public void TearDown()
        {
            if (PauseMenu.Instance != null)
                PauseMenu.Instance.Close();
            Time.timeScale = 1f;
            Time.captureDeltaTime = oldDelta;
            HunterLook.Pinned = oldPinned;
            StageLighting.Preferred = oldPreferred;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = oldRouting;
            InputSystem.settings.backgroundBehavior = oldBackground;
            Application.runInBackground = oldRunInBackground;
#endif
            if (keyboard != null)
                InputSystem.RemoveDevice(keyboard);
        }

        private void Find()
        {
            Assert.AreEqual("ForestHeroine", SceneManager.GetActiveScene().name);
            room = Object.FindAnyObjectByType<CombatRoom>();
            player = room.Player;
            stage = StageLighting.Instance;
            Assert.IsNotNull(stage, "Run ForestStage.InstallLighting");
        }

        private void Keys(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));

        private IEnumerator TapKey(Key key)
        {
            Keys(key);
            yield return null;
            Keys();
            yield return null;
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }

        private static Light Directional(string name) => Object.FindObjectsByType<Light>(FindObjectsSortMode.None)
            .Single(l => l.name == name && l.type == LightType.Directional);

        private void AssertPass(bool on)
        {
            Assert.AreEqual(on, stage.On);
            foreach (var added in stage.Added)
                Assert.AreEqual(on, added.activeSelf, $"{added.name} follows the pass");
            foreach (var pool in stage.Shadowed)
            {
                Assert.AreEqual(on ? LightShadows.Soft : LightShadows.None, pool.shadows, "Pool shadows follow the pass");
                Assert.AreEqual(on ? 21f * stage.ShadowedGain : 21f, pool.intensity, 0.01f, "Pool brightness follows the pass");
            }
            Assert.AreEqual(on ? 1.25f * stage.DimmedGain : 1.25f, Directional("Moonlight").intensity, 0.01f);
            Assert.AreEqual(on ? 0.55f * stage.DimmedGain : 0.55f, Directional("Rim light").intensity, 0.01f);
        }

        [UnityTest]
        public IEnumerator PassStartsOnAndThePauseMenuSwitchesItForTheSession()
        {
            AssertPass(true);
            foreach (var pool in stage.Shadowed)
                Assert.AreEqual(1, pool.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier,
                    "Pools use the medium shadow tier, so every shadowed light fits the atlas");

            // The option only shows where there is a pass, and the arrow keys reach it.
            var menu = PauseMenu.Instance;
            yield return TapKey(Key.Escape);
            Assert.IsTrue(menu.IsOpen);
            var seen = new HashSet<PauseMenu.Option>();
            for (int i = 0; i < 8; i++)
            {
                if (menu.Highlighted.HasValue)
                    seen.Add(menu.Highlighted.Value);
                yield return TapKey(Key.DownArrow);
                yield return null;
            }
            CollectionAssert.Contains(seen, PauseMenu.Option.Lighting);

            menu.Choose(PauseMenu.Option.Lighting);
            yield return Frames(2);
            Assert.IsTrue(menu.IsOpen, "Switching the pass keeps the menu open");
            AssertPass(false);
            Assert.IsFalse(StageLighting.Preferred);
            menu.Close();
            yield return Frames(3);

            // A retry reloads the room and keeps the choice.
            var old = stage;
            SessionControls.Retry();
            yield return ForestRig.Until(() => old == null && StageLighting.Instance != null, 3f, "Retry did not reload");
            Find();
            yield return Frames(2);
            AssertPass(false);

            menu = PauseMenu.Instance;
            menu.Open();
            menu.Choose(PauseMenu.Option.Lighting);
            yield return Frames(2);
            AssertPass(true);
            menu.Close();
        }

        [UnityTest]
        public IEnumerator TheRoadStaysDarkUnderTheBladeWhileTheStrikeLightIsOff()
        {
            var strike = Object.FindAnyObjectByType<StrikeLight>();
            Assert.IsFalse(strike.enabled, "Off on trial since 2026-12-23");
            var glow = strike.GetComponent<Light>();
            var blade = Object.FindAnyObjectByType<Pursuer>();
            blade.enabled = false;
            player.Motor.Warp(new Vector2(blade.transform.position.x - 1.3f, player.transform.position.y));
            player.Motor.Face(1);
            yield return new WaitForSeconds(0.2f);
            int hits = blade.Health.HitsTaken;
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                yield return TapKey(Key.J);
                yield return ForestRig.Until(() => player.Chain.Index == index, 0.5f, $"Strike {i} did not start");
                while (player.Chain.Index == index && player.Chain.Phase != StrikePhase.Recovery)
                {
                    Assert.IsFalse(glow.enabled, $"Strike {i} lights the road");
                    yield return null;
                }
            }
            Assert.AreEqual(3, blade.Health.HitsTaken - hits, "The strikes landed");
        }

        /// <summary>The light is off in the room, but it must still work for the day it is switched on again.</summary>
        [UnityTest]
        public IEnumerator StrikeLightFollowsTheChainAndPulsesOnHits()
        {
            var strike = Object.FindAnyObjectByType<StrikeLight>();
            Assert.IsNotNull(strike);
            strike.enabled = true;
            yield return null;
            var glow = strike.GetComponent<Light>();
            var blade = Object.FindAnyObjectByType<Pursuer>();
            var archer = Object.FindAnyObjectByType<Sentry>();
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            // A hit on the heroine cancels the chain, so the goblin holds still and only takes the strikes.
            blade.enabled = false;
            player.Motor.Warp(new Vector2(blade.transform.position.x - 1.3f, player.transform.position.y));
            player.Motor.Face(1);
            yield return new WaitForSeconds(0.4f);
            Assert.IsFalse(glow.enabled, "Dark while idle");
            int hp = blade.Health.Current;

            var peak = new float[3];
            var shadows = new bool[3];
            for (int i = 0; i < 3; i++)
            {
                yield return TapKey(Key.J);
                int index = i;
                yield return ForestRig.Until(() => !player.Chain.Idle && player.Chain.Index == index, 0.5f, $"Strike {i} did not start");
                var spec = player.Chain.Current;
                while (!player.Chain.Idle && player.Chain.Index == index && player.Chain.Elapsed < spec.ActiveEnd + 0.08f)
                {
                    if (glow.enabled)
                    {
                        Assert.AreEqual(index == 2, strike.Finisher);
                        Assert.AreEqual(index == 2 ? strike.FinisherColor : strike.StrikeColor, glow.color);
                        peak[i] = Mathf.Max(peak[i], glow.intensity);
                        shadows[i] |= glow.shadows != LightShadows.None;
                        // The light moved in the last LateUpdate; the body may have moved since, in a lunge.
                        var tip = player.GetComponentInChildren<HunterPoser>().SaberTip.position;
                        Assert.AreEqual(tip.x, glow.transform.position.x, 0.3f, "The light rides the blade");
                        Assert.Less(glow.transform.position.z, tip.z - 0.5f, "and stands toward the camera");
                    }
                    yield return null;
                }
            }
            Assert.Less(blade.Health.Current, hp, "The strikes landed");
            for (int i = 0; i < 3; i++)
                Assert.Greater(peak[i], 0f, $"Strike {i} lights the stage");
            Assert.IsFalse(shadows[0] || shadows[1], "Only the finisher casts shadows");
            Assert.IsTrue(shadows[2], "The finisher throws the fighters' shadows");
            Assert.Greater(peak[2], peak[0], "The finisher is the brightest");
            Assert.Greater(peak[0], strike.StrikeIntensity * 1.05f, "A landed strike pulses above the strike's own light");

            yield return ForestRig.Until(() => player.Chain.Idle, 1f, "Chain did not end");
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(glow.enabled, "Dark again after the chain");

            // With the pass off there is no strike light, and the chain still runs.
            stage.Apply(false);
            yield return new WaitForSeconds(0.6f);
            yield return TapKey(Key.J);
            yield return ForestRig.Until(() => !player.Chain.Idle, 0.5f, "No strike with the pass off");
            Assert.IsFalse(strike.isActiveAndEnabled);
            stage.Apply(true);
        }

        [Test]
        public void EdgeGrassNeverCoversTheFeetLineInTheFightingSpan()
        {
            // ForestEncounterTests runs the same check in the other forest rooms.
            const float cameraY = 0.82f + 2.9f, cameraZ = -20f, cameraMinX = 9.07f, cameraMaxX = 30.93f, ledgeTop = 1.9f;
            var grass = GameObject.Find("ForestEncounter/Scenery/Stage edge grass");
            Assert.IsNotNull(grass, "Run ForestStage.InstallEdgeGrass");
            int front = 0;
            foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (renderer.GetComponentInParent<Health>() != null)
                    continue;
                var b = renderer.bounds;
                if (b.max.z > -0.6f || b.min.z < cameraZ + 1f)
                    continue;
                if (renderer.transform.IsChildOf(grass.transform))
                    front++;
                float k = -cameraZ / (b.min.z - cameraZ);
                float projectedTop = cameraY + (b.max.y - cameraY) * k;
                float minX = cameraMaxX * (1f - k) + b.min.x * k, maxX = cameraMinX * (1f - k) + b.max.x * k;
                float surface = b.min.x > 26f ? ledgeTop : 0f;
                if (projectedTop < surface + 0.08f)
                    continue;
                Assert.That(maxX < 9.5f || minX > 40.5f,
                    $"{renderer.name} at {b.center} covers the feet line ({projectedTop:0.00}, x {minX:0.0} to {maxX:0.0})");
            }
            Assert.AreEqual(2, front, "Both lip meshes stand in front of the action plane and were checked");
        }
    }
}
