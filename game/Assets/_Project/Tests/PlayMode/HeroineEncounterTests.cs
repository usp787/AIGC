using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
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
    /// Runs after the posers. A coroutine sees the body of this frame with the pose of the last one, which is off by the
    /// distance of a frame.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class AfterPose : MonoBehaviour
    {
        public Action Do;
        private void LateUpdate() => Do?.Invoke();
    }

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
            Assert.AreEqual("Drawn face (AI)", HunterLook.Instance.Current, "The drawn face is the default heroine look");
            Assert.AreEqual("Duelist (Opus)", PlayerPrefs.GetString(HunterLook.PrefsKey), "Legacy PlayerPrefs must not be erased");

            // Both skins follow the joints the poser drives.
            var skins = poser.Model.GetComponentsInChildren<SkinnedMeshRenderer>(false);
            Assert.AreEqual(2, skins.Length, "The body, and the mantle with the ponytail");
            foreach (var skin in skins)
            {
                Assert.IsTrue(skin.enabled, $"{skin.name} renders");
                foreach (var bone in skin.bones)
                    Assert.IsTrue(bone.IsChildOf(poser.Model), $"{bone.name} belongs to the posed model");
            }
            Assert.IsNotNull(poser.MantleChain, "The mantle swings on its own chain");
            Assert.IsNotNull(poser.HairChain, "The ponytail swings on its own chain");

            // Everything shown is drawn with the illustrated shaders and has its colour map.
            var shown = poser.Model.GetComponentsInChildren<Renderer>(false)
                .Where(r => r.enabled && r.GetComponent<BladeTrail>() == null)
                .ToArray();
            Assert.AreEqual(4, shown.Length, "Body, mantle and ponytail, saber and scabbard");
            foreach (var r in shown)
            {
                Assert.AreEqual("AIGC/Heroine Illustrated", r.sharedMaterials[0].shader.name, r.name);
                foreach (var mat in r.sharedMaterials)
                    Assert.IsNotNull(mat.GetTexture("_BaseMap"), $"{r.name} _BaseMap");
            }

            // The older looks have no chains, and the poser copes with the change in both directions.
            foreach (var look in new[] { "Heroine sculpt (AI)", "Illustrated (AI)", "Princess (Phase 3D)", "Drawn face (AI)" })
            {
                Assert.IsTrue(HunterLook.Instance.Select(look, false));
                yield return new WaitForSeconds(0.1f);
                bool illustrated = look is "Illustrated (AI)" or "Drawn face (AI)";
                Assert.AreEqual(illustrated, poser.MantleChain != null, look);
                Assert.AreEqual(illustrated, poser.HairChain != null, look);
            }
        }

        /// <summary>
        /// The mantle and the ponytail stream behind her at speed, follow the third strike, fly up in a fall, never enter
        /// her back and hang still again soon after she stops, in both directions.
        /// </summary>
        [UnityTest]
        public IEnumerator MantleAndPonytailSwingWithHerAndSettle([Values(1, -1)] int facing)
        {
            blade.Health.TryDamage(new HitInfo(blade.Health.Max, Vector2.zero));
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            HunterLook.Instance.Select("Drawn face (AI)", false);
            yield return StandAt(facing > 0 ? 11f : 19f, facing, 1.2f);
            var mantle = poser.MantleChain;
            var hair = poser.HairChain;
            int end = mantle.Count - 1;
            Transform hem = poser.Model.GetComponentsInChildren<Transform>().First(t => t.name == "Mantle.5");
            Transform shoulders = poser.Model.GetComponentsInChildren<Transform>().First(t => t.name == "Mantle.1");
            float Behind() => (shoulders.position.x - hem.position.x) * facing;

            Assert.That(mantle[end], Is.InRange(-20f, 8f), "Hangs at rest");
            Assert.That(hair[end], Is.InRange(-20f, 12f), "Hangs at rest");
            float restBehind = Behind();

            Send(null, facing);
            yield return new WaitForSeconds(0.7f);
            float low = 0f, high = -180f;
            for (int f = 0; f < 40; f++)
            {
                yield return null;
                low = Mathf.Min(low, mantle[end]);
                high = Mathf.Max(high, mantle[end]);
                float back = poser.Displayed.HipBend + poser.Displayed.Spine;
                for (int i = 0; i < mantle.Count; i++)
                    Assert.LessOrEqual(mantle[i], back + 4.01f, $"Mantle link {i} enters her back");
            }
            Assert.Less(high, -40f, "The mantle streams for the whole run");
            Assert.Greater(low, -112f, "And stays below her head");
            Assert.Greater(high - low, 3f, "It flutters");
            Assert.Less(hair[end], -40f, "The ponytail streams");
            Assert.Greater(Behind(), restBehind + 0.15f, "The hem trails behind her on screen");

            Send(null);
            yield return ForestRig.Until(() => Mathf.Abs(body.linearVelocity.x) < 0.1f, 0.6f, "Did not stop");
            yield return ForestRig.Until(() => !poser.Flinging, 1.2f, "The cape fling did not end");
            yield return new WaitForSeconds(1.3f);
            Assert.That(mantle[end], Is.InRange(-20f, 8f), "The mantle hangs again");
            Assert.That(hair[end], Is.InRange(-20f, 12f), "The ponytail hangs again");
            Assert.AreEqual(restBehind, Behind(), 0.06f, "The hem is back where it was");

            // The third strike throws them back while she lunges.
            float lunge = 0f;
            for (int i = 0; i < 3; i++)
            {
                yield return Tap(Press.Attack);
                int strike = i;
                yield return ForestRig.Until(() => player.Chain.Index == strike && player.Chain.Phase == StrikePhase.Active, 0.6f, $"Strike {i} not active");
            }
            for (int f = 0; f < 14; f++)
            {
                yield return null;
                lunge = Mathf.Min(lunge, mantle[end]);
            }
            Assert.Less(lunge, -35f, "The lunge throws the mantle back");
            yield return ForestRig.Until(() => player.Chain.Idle, 1.5f, "Chain did not finish");

            // A fall lifts them.
            motor.Warp(body.position + Vector2.up * 4f);
            float lifted = 0f;
            yield return ForestRig.Until(() => !motor.Grounded, 0.2f, "Not in the air");
            while (!motor.Grounded)
            {
                yield return null;
                lifted = Mathf.Min(lifted, mantle[end]);
            }
            Assert.Less(lifted, -70f, "The fall lifts the mantle");
        }

        /// <summary>
        /// The warning must show in the picture, not only in a property: the rim light once washed the raised cleaver out
        /// to a pale pink.
        /// </summary>
        [UnityTest]
        public IEnumerator TheRaisedCleaverLooksOrangeFromBothSides([Values(1, -1)] int side)
        {
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            player.Health.Immortal = true;
            var cleaver = blade.GetComponentsInChildren<Renderer>().Single(r => r.name == "Cleaver");
            var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var frame = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var block = new MaterialPropertyBlock();
            Color32[] Shot()
            {
                RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = target });
                var active = RenderTexture.active;
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                RenderTexture.active = active;
                return frame.GetPixels32();
            }
            cam.targetTexture = target;
            cam.aspect = 16f / 9f;
            try
            {
                yield return StandAt(blade.transform.position.x - 1.9f * side, side, 0.05f);
                yield return ForestRig.Until(() => blade.Current == Pursuer.State.Windup, 5f, "No windup");
                int seen = 0;
                for (int f = 0; blade.Current == Pursuer.State.Windup; f++)
                {
                    yield return null;
                    if (f % 5 != 3 || blade.Current != Pursuer.State.Windup)
                        continue;
                    // The warning blinks between orange and half white. Only the orange is judged.
                    cleaver.GetPropertyBlock(block);
                    if (block.GetColor("_BaseColor").b > 0.3f)
                        continue;
                    // The blade is whatever changes when it is left out of the same moment.
                    var with = Shot();
                    cleaver.enabled = false;
                    var without = Shot();
                    cleaver.enabled = true;
                    int all = 0, washed = 0;
                    for (int i = 0; i < with.Length; i++)
                    {
                        Color32 c = with[i], o = without[i];
                        if (Mathf.Abs(c.r - o.r) + Mathf.Abs(c.g - o.g) + Mathf.Abs(c.b - o.b) < 40 || c.r < 120)
                            continue;
                        all++;
                        if (c.b > 0.35f * c.r)
                            washed++;
                    }
                    Assert.Greater(all, 100, $"Frame {f} of the windup shows the cleaver");
                    Assert.Less(washed, all * 0.2f, $"Frame {f} of the windup washes out {washed} of {all} pixels");
                    seen++;
                }
                Assert.Greater(seen, 3, "Looked at several moments of the windup");
            }
            finally
            {
                cam.targetTexture = null;
                cam.ResetAspect();
                Object.Destroy(target);
                Object.Destroy(frame);
            }
        }

        /// <summary>
        /// The illustrated goblins keep the warning before an attack: the weapon turns orange through the windup and the
        /// aim, and shows its own colour again afterwards. A hit flashes the whole goblin and a defeat darkens it.
        /// </summary>
        [UnityTest]
        public IEnumerator GoblinsWarnWithTheirWeaponsAndReactAsAWhole()
        {
            player.Health.Immortal = true;
            var block = new MaterialPropertyBlock();
            Color Tint(Renderer r)
            {
                r.GetPropertyBlock(block);
                return block.isEmpty ? r.sharedMaterial.GetColor("_BaseColor") : block.GetColor("_BaseColor");
            }
            static bool Orange(Color c) => c.r > 0.95f && c.g < 0.75f && c.b < 0.6f;
            Renderer Part(Component goblin, string name) =>
                goblin.GetComponentsInChildren<Renderer>(true).Single(r => r.name == name);

            var cleaver = Part(blade, "Cleaver");
            var bow = Part(archer, "Bow");
            foreach (var weapon in new[] { cleaver, bow })
            {
                Assert.IsTrue(weapon.enabled && weapon.gameObject.activeInHierarchy, $"{weapon.name} shows");
                Assert.AreEqual(1f, weapon.sharedMaterials[0].GetFloat("_TintReplaces"), $"{weapon.name} shows the warning in its own colour");
            }
            var skins = new[] { blade.GetComponentInChildren<SkinnedMeshRenderer>(), archer.GetComponentInChildren<SkinnedMeshRenderer>() };
            foreach (var skin in skins)
                Assert.AreEqual(0f, skin.sharedMaterials[0].GetFloat("_TintReplaces"), "The body keeps its paint");

            yield return StandAt(blade.transform.position.x - 2f, 1, 0.05f);
            yield return ForestRig.Until(() => blade.Current == Pursuer.State.Windup, 3f, "No windup");
            yield return null;
            yield return null;
            Assert.IsTrue(Orange(Tint(cleaver)), $"The cleaver warns, {Tint(cleaver)}");
            Assert.IsFalse(Orange(Tint(skins[0])), "The goblin itself does not turn orange");
            yield return ForestRig.Until(() => blade.Current == Pursuer.State.Recover, 2f, "No recovery");
            yield return null;
            yield return null;
            Assert.IsFalse(Orange(Tint(cleaver)), "The warning ends");

            yield return ForestRig.Until(() => archer.Current == Sentry.State.Aim && Orange(Tint(bow)), 5f, "The bow never warned");
            Projectile shot = null;
            archer.Fired += p => shot = p;
            yield return ForestRig.Until(() => shot != null, 3f, "No arrow");
            var arrow = shot.GetComponentInChildren<MeshRenderer>();
            Assert.AreEqual("AIGC/Heroine Illustrated", arrow.sharedMaterials[0].shader.name, "The flying arrow matches the nocked one");
            Assert.AreEqual(arrow.sharedMaterials[0], Part(archer, "NockedArrow").sharedMaterials[0]);

            foreach (var (goblin, skin) in new[] { (blade.Health, skins[0]), (archer.Health, skins[1]) })
            {
                goblin.TryDamage(new HitInfo(1, Vector2.zero));
                yield return null;
                Assert.AreEqual(Color.white, Tint(skin), $"{goblin.name} flashes");
                yield return new WaitForSeconds(0.3f);
                Assert.Less(Tint(skin).maxColorComponent, 0.99f, $"{goblin.name} shows its paint again");
                Assert.Greater(Tint(skin).maxColorComponent, 0.9f, $"{goblin.name} shows its paint again");
                goblin.TryDamage(new HitInfo(goblin.Max, Vector2.zero));
                yield return new WaitForSeconds(0.2f);
                Assert.Less(Tint(skin).maxColorComponent, 0.6f, $"{goblin.name} darkens on defeat");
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
            Vector3 lastR = poser.RightBall, lastL = poser.LeftBall;
            bool plantedR = false, plantedL = false;
            int steps = 0;
            const int frames = 60;
            float maxZ = 0f;

            float minShoulderR = float.PositiveInfinity, maxShoulderR = float.NegativeInfinity;
            // Unarmed run right at full speed.
            Send(null, 1);
            yield return ForestRig.Until(() => Mathf.Abs(body.linearVelocity.x) >= motor.RunSpeed - 0.01f, 0.5f, "No full speed");
            for (int f = 0; f < frames; f++)
            {
                yield return null;
                Assert.AreEqual(motor.RunSpeed, body.linearVelocity.x, 0.01f, "The run keeps its speed");
                Vector3 r = poser.RightBall, l = poser.LeftBall;
                if (f > 0 && ((!plantedR && poser.RightFootPlanted) || (!plantedL && poser.LeftFootPlanted)))
                    steps++;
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
            // Long, slow strides: about 3.5 steps a second. It was 5.3 at the same speed.
            Assert.That(steps / (frames / 60f), Is.InRange(3f, 4f), "Steps per second at full speed");
            Assert.Greater(drifts.Count, 12, "Planted frames recorded");
            Assert.Less(drifts.Max(), 0.02f, "The ball of the foot stays planted");
            Assert.Less(drifts.Average(), 0.006f, "Mean slide of the planted foot");
            Assert.Less(maxZ, 0.001f, "No depth drift");
            Assert.Less(mantleRun, mantleRest - 18f, $"Mantle billows back while running (rest {mantleRest:0.0}, run {mantleRun:0.0})");
            Assert.Less(tailRun, tailRest - 18f, $"High ponytail streams back while running (rest {tailRest:0.0}, run {tailRun:0.0})");

            Send(null);
            yield return ForestRig.Until(() => Mathf.Abs(body.linearVelocity.x) < 1.2f, 0.5f, "Heroine did not slow down");
            yield return new WaitForSeconds(0.1f);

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

        /// <summary>
        /// Stopping from a real run, she throws the mantle back with her right hand. Anything the player does ends it at
        /// once, and a short run or a look without the separate mantle does not start it.
        /// </summary>
        [UnityTest]
        public IEnumerator TheCapeFlingFollowsARealRunAndNeverHoldsHerBack([Values(1, -1)] int facing)
        {
            blade.Health.TryDamage(new HitInfo(blade.Health.Max, Vector2.zero));
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            HunterLook.Instance.Select("Drawn face (AI)", false);
            IEnumerator RunAndStop(float seconds)
            {
                yield return StandAt(facing > 0 ? 9f : 21f, facing, 0.3f);
                Send(null, facing);
                yield return new WaitForSeconds(seconds);
                Send(null);
                yield return ForestRig.Until(() => Mathf.Abs(body.linearVelocity.x) < 1.2f, 0.3f, "Did not slow down");
            }

            yield return RunAndStop(1.1f);
            yield return ForestRig.Until(() => poser.Flinging, 0.1f, "No fling after a run");
            var mantle = poser.MantleChain;
            var hand = poser.Model.GetComponentsInChildren<Transform>().First(t => t.name == "Hand.R");
            float fell = -180f, flew = 0f, front = 0f, back = 0f, elbow = 0f, x = body.position.x;
            for (float t = 0f; poser.Flinging; t += Time.deltaTime)
            {
                Assert.Less(t, 1f, "The fling does not end");
                yield return null;
                float reach = (hand.position.x - body.position.x) * facing;
                front = Mathf.Max(front, reach);
                back = Mathf.Min(back, reach);
                elbow = Mathf.Max(elbow, poser.Displayed.ElbowL);
                if (t < 0.16f)
                    fell = Mathf.Max(fell, mantle[mantle.Count - 1]);
                else
                    flew = Mathf.Min(flew, mantle[mantle.Count - 1]);
            }
            Assert.Greater(front, 0.25f, "The hand reaches in front of her for the cloth");
            Assert.Less(back, -0.3f, "And throws it behind her");
            Assert.Less(flew, fell - 25f, $"The mantle flies up again, from {fell:0} to {flew:0} deg");
            Assert.That(flew, Is.InRange(-125f, -80f), "Level with her shoulders or higher, but not over her head");
            Assert.Greater(elbow, 60f, "The left hand stays on the hilt");
            Assert.AreEqual(x, body.position.x, 0.12f, "The body does not move because of the pose");
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(poser.Flinging, "Only once");

            // Running on ends it in the same moment, and so does an attack.
            yield return RunAndStop(1.1f);
            yield return ForestRig.Until(() => poser.Flinging, 0.1f, "No fling after a run");
            yield return new WaitForSeconds(0.2f);
            Send(null, -facing);
            yield return null;
            yield return null;
            Assert.IsFalse(poser.Flinging, "Moving ends the fling");
            yield return ForestRig.Until(() => body.linearVelocity.x * -facing > motor.RunSpeed - 0.01f, 0.3f, "The fling slowed the run");
            Send(null);
            yield return new WaitForSeconds(0.3f);
            yield return RunAndStop(1.1f);
            yield return ForestRig.Until(() => poser.Flinging, 0.1f, "No fling after a run");
            yield return Tap(Press.Attack);
            yield return ForestRig.Until(() => !player.Chain.Idle, 0.05f, "The fling held the attack back");
            yield return null;
            Assert.IsFalse(poser.Flinging, "An attack ends the fling");
            yield return ForestRig.Until(() => poser.HeroineWeaponState == HunterPoser.WeaponState.Sheathed, 5f, "Did not sheathe");

            // After a few steps she just stops: her right arm settles without swinging out and back.
            yield return RunAndStop(0.35f);
            float start = poser.Displayed.ShoulderR, last = start, travel = 0f;
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                yield return null;
                Assert.IsFalse(poser.Flinging, "No fling after a few steps");
                travel += Mathf.Abs(poser.Displayed.ShoulderR - last);
                last = poser.Displayed.ShoulderR;
            }
            Assert.Less(travel - Mathf.Abs(last - start), 12f, "The arm swings back and forth");

            HunterLook.Instance.Select("Heroine sculpt (AI)", false);
            yield return RunAndStop(1.1f);
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                yield return null;
                Assert.IsFalse(poser.Flinging, "This look has no cloth to throw");
            }
        }

        /// <summary>
        /// A strike that lands holds its contact pose with the blade on the goblin, sparks once and shakes the goblin's
        /// picture. A miss does none of that.
        /// </summary>
        [UnityTest]
        public IEnumerator ALandedStrikeStandsSparksAndShakesTheGoblin([Values(1, -1)] int facing)
        {
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            player.Health.Immortal = true;
            blade.enabled = false;
            var picture = blade.GetComponent<CombatFeedback>().VisualRoot;
            var rest = picture.localPosition;
            yield return StandAt(blade.transform.position.x - 1.35f * facing, facing, 0.2f);
            for (int i = 0; i < 3; i++)
            {
                int strike = i, sparks = poser.Burst != null ? poser.Burst.Total : 0, held = 0;
                yield return Tap(Press.Attack);
                yield return ForestRig.Until(() => player.Frozen && player.Chain.Index == strike, 0.6f, $"Strike {i} did not stop");
                // The rules stop in the physics step. The picture follows at the end of the frame.
                yield return null;
                Vector3 tip = poser.SaberTip.position;
                float left = 0f, right = 0f;
                while (player.Frozen)
                {
                    held++;
                    Assert.AreEqual(tip.x, poser.SaberTip.position.x, 0.01f, $"Strike {i}: the blade stands");
                    Assert.AreEqual(tip.y, poser.SaberTip.position.y, 0.01f, $"Strike {i}: the blade stands");
                    float side = picture.localPosition.x - rest.x;
                    left = Mathf.Min(left, side);
                    right = Mathf.Max(right, side);
                    yield return null;
                }
                Assert.GreaterOrEqual(held, strike == 2 ? 5 : 2, $"Strike {i} is held for several frames");
                Assert.Greater((tip.x - blade.transform.position.x) * facing, -0.35f, $"Strike {i}: the blade has reached the goblin");
                Assert.That(right - left, Is.InRange(0.01f, 0.12f), $"Strike {i} shakes the goblin");
                Assert.AreEqual(sparks + 1, poser.Burst.Total, $"Strike {i} sparks once");
                Assert.Greater(poser.Burst.Count, 0);
                var spark = poser.Burst.GetComponent<MeshRenderer>().bounds.center;
                Assert.Less(Vector2.Distance(spark, blade.transform.position), 1.2f, "The spark is at the goblin");
                yield return ForestRig.Until(() => player.Chain.Idle || player.Chain.Phase == StrikePhase.Recovery, 0.5f, "Strike stalled");
            }
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(rest.x, picture.localPosition.x, 1e-4f, "The goblin's picture is back in place");
            Assert.AreEqual(0, poser.Burst.Count, "The sparks are gone");

            int total = poser.Burst.Total;
            yield return StandAt(blade.transform.position.x - 6f, -1, 0.5f);
            yield return Tap(Press.Attack);
            yield return ForestRig.Until(() => !player.Chain.Idle, 0.3f, "No strike");
            while (!player.Chain.Idle)
            {
                Assert.IsFalse(player.Frozen, "A miss does not stop");
                yield return null;
            }
            Assert.AreEqual(total, poser.Burst.Total, "A miss does not spark");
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
        public IEnumerator UnarmedAndArmedDodgeStepForwardWithoutBladeReversalAndSheatheInterrupts()
        {
            // The dodge is one long step: the right foot reaches ahead while the left one trails, comes down when the dash
            // ends and stays on that spot while she settles over it. She looks where she is going.
            var feet = new List<(bool moving, bool busy, Vector3 right, float body)>();
            new GameObject("After pose").AddComponent<AfterPose>().Do = () =>
                feet.Add((player.Dodge.Moving, player.Dodge.Busy, poser.RightBall - poser.Model.position.y * Vector3.up, poser.Model.position.x));
            void Planted(string name)
            {
                var landed = feet.SkipWhile(f => !f.moving).SkipWhile(f => f.moving).TakeWhile(f => f.busy).ToArray();
                Assert.GreaterOrEqual(landed.Length, 5, $"{name}: frames after the landing");
                Assert.Greater((landed[0].right.x - landed[0].body) * motor.Facing, 0.3f, $"{name}: the leading foot lands ahead of her");
                foreach (var f in landed.Take(name == "Running" ? 4 : landed.Length))
                {
                    Assert.AreEqual(landed[0].right.x, f.right.x, 0.02f, $"{name}: the leading foot slides");
                    Assert.Less(Mathf.Abs(f.right.y), 0.05f, $"{name}: the leading foot is on the ground");
                }
                Assert.Greater((landed[^1].body - landed[0].body) * motor.Facing, 0.15f, $"{name}: her weight moves over the foot");
            }
            IEnumerator Step(string name)
            {
                feet.Clear();
                yield return Tap(Press.Dodge, 1);
                Send(null);
                yield return ForestRig.Until(() => player.Dodge.Busy, 0.2f, $"{name} dodge did not start");
                yield return new WaitForSeconds(0.10f);
                Assert.That(poser.Displayed.Spine, Is.InRange(-32f, -12f), $"{name} dodge leans into the step");
                Assert.Greater(poser.Displayed.Head, -15f, $"{name} dodge keeps her eyes ahead");
                Assert.Greater((poser.RightBoot.position.x - poser.LeftBoot.position.x) * motor.Facing, 0.45f, $"{name} dodge steps with the right foot");
                Assert.Less((poser.LeftBoot.position.x - body.position.x) * motor.Facing, -0.20f, $"{name} dodge leaves the left foot behind");
                if (name == "Armed")
                {
                    float saberForward = (poser.SaberTip.position.x - poser.Saber.position.x) * motor.Facing;
                    Assert.Greater(saberForward, 0.35f, $"Armed dodge must not reverse the saber (forward delta {saberForward:0.00})");
                }
                yield return ForestRig.Until(() => !player.Dodge.Busy, 0.5f, $"{name} dodge stuck");
                yield return null;
                Planted(name);
            }

            // 1. Unarmed.
            Assert.AreEqual(HunterPoser.WeaponState.Sheathed, poser.HeroineWeaponState);
            yield return Step("Unarmed");
            Assert.AreEqual(HunterPoser.WeaponState.Sheathed, poser.HeroineWeaponState, "Unarmed dodge keeps saber sheathed");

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

            // 2. Armed, after an attack.
            yield return Tap(Press.Attack);
            yield return ForestRig.Until(() => !player.Chain.Idle, 0.25f, "Attack did not start");
            yield return ForestRig.Until(() => player.Chain.Idle, 1.0f, "Attack did not finish");
            Assert.AreEqual(HunterPoser.WeaponState.Drawn, poser.HeroineWeaponState);
            yield return Step("Armed");

            // 2b. A run goes on from the planted foot, without a stop in between.
            yield return StandAt(10f, 1, 0.2f);
            Send(null, 1);
            yield return new WaitForSeconds(0.5f);
            feet.Clear();
            Send(Press.Dodge, 1);
            yield return null;
            Send(null, 1);
            yield return ForestRig.Until(() => player.Dodge.Busy, 0.2f, "Running dodge did not start");
            yield return ForestRig.Until(() => !player.Dodge.Busy, 0.5f, "Running dodge stuck");
            Assert.AreEqual(motor.RunSpeed, body.linearVelocity.x, 0.01f, "The run goes on");
            yield return null;
            Planted("Running");
            Send(null);
            yield return new WaitForSeconds(0.3f);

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
