using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AIGC.Tests
{
    /// <summary>
    /// Explicit Phase 3D visual review captures in ForestHeroine.unity at 1080p and 720p plus a close-up
    /// textured inspection frame. Writes PNGs to game/Recordings/Phase3D-Heroine/.
    /// Run via -testFilter AIGC.Tests.HeroineCaptureTests.
    /// </summary>
#if UNITY_EDITOR
    [PrebuildSetup(typeof(HeroineTestScene)), PostBuildCleanup(typeof(HeroineTestScene))]
#endif
    [Explicit("Writes Phase 3D heroine captures"), Category("Capture")]
    public class HeroineCaptureTests
    {
        private const int Width = 1920, Height = 1080;
        private Keyboard keyboard;
        private float oldDelta;
        private string oldPinned;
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
        private RenderTexture target;
        private Texture2D frame;
        private string folder;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            oldDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            oldPinned = HunterLook.Pinned;
            HunterLook.Pinned = null;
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
            Assert.AreEqual("ForestHeroine", SceneManager.GetActiveScene().name);
            room = Object.FindAnyObjectByType<CombatRoom>();
            player = room.Player;
            motor = player.Motor;
            body = player.GetComponent<Rigidbody2D>();
            poser = player.GetComponentInChildren<HunterPoser>();
            blade = Object.FindAnyObjectByType<Pursuer>();
            archer = Object.FindAnyObjectByType<Sentry>();
            cam = Camera.main;
            Assert.IsTrue(poser != null && poser.IsHeroine, "Expected active Phase 3D heroine");

            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings", "Phase3D-Heroine"));
            Directory.CreateDirectory(folder);
            target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            target.Create();
            frame = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            Attach(cam, target, Width, Height);
            yield return new WaitForSeconds(0.35f);
        }

        [TearDown]
        public void TearDown()
        {
            if (cam != null)
                cam.targetTexture = null;
            Time.captureDeltaTime = oldDelta;
            HunterLook.Pinned = oldPinned;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = oldRouting;
            InputSystem.settings.backgroundBehavior = oldBackground;
            Application.runInBackground = oldRunInBackground;
#endif
            if (keyboard != null)
                InputSystem.RemoveDevice(keyboard);
            Object.Destroy(target);
            Object.Destroy(frame);
        }

        private static void Attach(Camera camera, RenderTexture rt, int w, int h)
        {
            camera.targetTexture = rt;
            camera.aspect = (float)w / h;
        }

        private Texture2D Grab(Camera camera = null)
        {
            camera ??= cam;
            var request = new RenderPipeline.StandardRequest { destination = target };
            if (RenderPipeline.SupportsRenderRequest(camera, request))
                RenderPipeline.SubmitRenderRequest(camera, request);
            else
                camera.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = target;
            frame.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            frame.Apply();
            RenderTexture.active = prev;
            return frame;
        }

        private Texture2D GrabAt(int w, int h)
        {
            var small = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            small.Create();
            cam.targetTexture = small;
            cam.aspect = (float)w / h;
            var request = new RenderPipeline.StandardRequest { destination = small };
            if (RenderPipeline.SupportsRenderRequest(cam, request))
                RenderPipeline.SubmitRenderRequest(cam, request);
            else
                cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = small;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            Attach(cam, target, Width, Height);
            Object.Destroy(small);
            return tex;
        }

        private void Save(Texture2D tex, string name) =>
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());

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

        private Vector2 ScreenPoint(Vector3 world)
        {
            var p = cam.WorldToScreenPoint(world);
            return new Vector2(p.x, p.y);
        }

        private Vector2 HeroineCenter(float up = 0.35f) => ScreenPoint(body.position + Vector2.up * up);

        private sealed class Sheet
        {
            private readonly Texture2D texture;
            private readonly int columns, cellWidth, cellHeight;
            private int count;

            public Sheet(int columns, int rows, int cellWidth, int cellHeight)
            {
                this.columns = columns;
                this.cellWidth = cellWidth;
                this.cellHeight = cellHeight;
                texture = new Texture2D(columns * cellWidth + (columns - 1) * 4, rows * cellHeight + (rows - 1) * 4, TextureFormat.RGB24, false);
                var fill = new Color32[texture.width * texture.height];
                Array.Fill(fill, new Color32(16, 16, 16, 255));
                texture.SetPixels32(fill);
            }

            public bool Full => count >= columns * (texture.height + 4) / (cellHeight + 4);

            public void Add(Texture2D source, Vector2 center)
            {
                if (Full)
                    return;
                int x = Mathf.Clamp(Mathf.RoundToInt(center.x - cellWidth / 2f), 0, source.width - cellWidth);
                int y = Mathf.Clamp(Mathf.RoundToInt(center.y - cellHeight / 2f), 0, source.height - cellHeight);
                int col = count % columns, row = count / columns;
                int rows = (texture.height + 4) / (cellHeight + 4);
                int destX = col * (cellWidth + 4), destY = (rows - 1 - row) * (cellHeight + 4);
                texture.SetPixels(destX, destY, cellWidth, cellHeight, source.GetPixels(x, y, cellWidth, cellHeight));
                count++;
            }

            public Texture2D Finish()
            {
                texture.Apply();
                return texture;
            }
        }

        [UnityTest]
        public IEnumerator Capture1OverviewCloseupGuardAndStop()
        {
            // Spawn 1080p & 720p against dark trees and mist.
            Save(Grab(), "01_spawn_1080p");
            var small = GrabAt(1280, 720);
            Save(small, "01b_spawn_720p");
            Object.Destroy(small);

            // Move to lit moonlight clearing on the road for a close-up textured inspection render.
            blade.Health.TryDamage(new HitInfo(blade.Health.Max, Vector2.zero));
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            motor.Warp(new Vector2(13.5f, body.position.y));
            motor.Face(1);
            yield return new WaitForSeconds(0.65f);
            Save(Grab(), "02_unarmed_idle_bloodstained_1080p");

            // Dedicated close-up camera verifying clean blank face, hair, Bloodstained unarmed stance,
            // left-waist scabbard with left hand resting on hilt, ivory diamond quilt & russet/striped mantle.
            var closeGo = new GameObject("HeroineCloseCam");
            var closeCam = closeGo.AddComponent<Camera>();
            closeCam.CopyFrom(cam);
            closeCam.fieldOfView = 24f;
            Vector3 targetPos = new(body.position.x + 0.02f, body.position.y + 0.28f, 0f);
            closeGo.transform.position = targetPos + new Vector3(0.65f, 0.14f, -3.25f);
            closeGo.transform.LookAt(targetPos);
            Attach(closeCam, target, Width, Height);
            Save(Grab(closeCam), "00_closeup_textures");
            Object.Destroy(closeGo);
            Attach(cam, target, Width, Height);

            // Unarmed natural run sheet, then the stop settling straight into idle.
            var runSheet = new Sheet(4, 2, 480, 400);
            Send(null, 1);
            for (int i = 0; i < 46 && !runSheet.Full; i++)
            {
                yield return null;
                if (i >= 16 && i % 4 == 0)
                    runSheet.Add(Grab(), HeroineCenter());
            }
            Save(runSheet.Finish(), "03_run_sheet");

            Send(null);
            yield return ForestRig.Until(() => Mathf.Abs(body.linearVelocity.x) < 1.2f, 0.5f, "Heroine did not slow down");
            var stopSheet = new Sheet(4, 1, 480, 400);
            for (int i = 0; i < 30 && !stopSheet.Full; i++)
            {
                if (i == 2 || i == 9 || i == 17 || i == 25)
                    stopSheet.Add(Grab(), HeroineCenter());
                yield return null;
            }
            Save(stopSheet.Finish(), "02b_stop_settle_sheet");
            yield return new WaitForSeconds(0.25f);

            // Unarmed jump sheet: elbow-bend cock -> dual-arm downward drive -> airborne balance.
            motor.Warp(new Vector2(14.0f, body.position.y));
            motor.Face(1);
            yield return new WaitForSeconds(0.25f);
            var jumpSheet = new Sheet(4, 2, 480, 400);
            Send(Press.Jump, 1);
            yield return ForestRig.Until(() => !motor.Grounded, 0.25f, "Jump takeoff");
            Send(null, 1);
            for (int i = 0; i < 32 && !jumpSheet.Full; i++)
            {
                if (i == 1 || i == 3 || i == 5 || i == 8 || i == 11 || i == 15 || i == 20 || i == 26)
                    jumpSheet.Add(Grab(), HeroineCenter(0.45f));
                yield return null;
            }
            Send(null);
            Save(jumpSheet.Finish(), "03c_unarmed_jump_sheet");
            yield return ForestRig.Until(() => motor.Grounded, 1.2f, "Jump landing");

            // Dodge comparison sheet: top row = unarmed forward-leaning dash, bottom row = armed forward-leaning dash (no blade flip).
            var dodgeSheet = new Sheet(4, 2, 480, 400);
            motor.Warp(new Vector2(11.0f, body.position.y));
            motor.Face(1);
            yield return new WaitForSeconds(0.35f);
            yield return Tap(Press.Dodge, 1);
            for (int i = 0; i < 16; i++)
            {
                yield return null;
                if (i == 2 || i == 5 || i == 8 || i == 12)
                    dodgeSheet.Add(Grab(), HeroineCenter());
            }
            yield return ForestRig.Until(() => !player.Dodge.Busy, 0.8f, "Unarmed dodge finish");

            // Draw via attack, capture armed run sheet, then armed dodge, then flourish & sheathe sheet!
            motor.Warp(new Vector2(10.0f, body.position.y));
            motor.Face(1);
            yield return Tap(Press.Attack);
            yield return ForestRig.Until(() => player.Chain.Idle, 1.0f, "Draw strike");

            var armedRun = new Sheet(4, 2, 480, 400);
            Send(null, 1);
            for (int i = 0; i < 44 && !armedRun.Full; i++)
            {
                yield return null;
                if (i >= 14 && i % 4 == 0)
                    armedRun.Add(Grab(), HeroineCenter());
            }
            Send(null);
            Save(armedRun.Finish(), "03b_armed_run_sheet");

            motor.Warp(new Vector2(11.5f, body.position.y));
            motor.Face(1);
            yield return Tap(Press.Attack);
            yield return ForestRig.Until(() => player.Chain.Idle, 1.0f, "Re-draw before armed dodge");
            yield return Tap(Press.Dodge, 1);
            for (int i = 0; i < 16; i++)
            {
                yield return null;
                if (i == 2 || i == 5 || i == 8 || i == 12)
                    dodgeSheet.Add(Grab(), HeroineCenter());
            }
            Save(dodgeSheet.Finish(), "05b_dodge_unarmed_armed_sheet");
            yield return ForestRig.Until(() => !player.Dodge.Busy, 0.8f, "Armed dodge finish");

            // Capture flourish & sheathe sequence (360-deg spin -> sweep to left waist -> slide into scabbard -> unarmed idle).
            motor.Warp(new Vector2(14.0f, body.position.y));
            motor.Face(1);
            yield return Tap(Press.Attack);
            yield return ForestRig.Until(() => player.Chain.Idle, 1.0f, "Attack before flourish");
            yield return ForestRig.Until(() => poser.IsSheathing, 2.6f, "Flourish did not start");
            var sheatheSheet = new Sheet(4, 2, 480, 400);
            for (int i = 0; i < 64 && !sheatheSheet.Full; i++)
            {
                if (i % 7 == 0)
                    sheatheSheet.Add(Grab(), HeroineCenter());
                yield return null;
            }
            Save(sheatheSheet.Finish(), "05_flourish_sheathe_sheet");
        }

        [UnityTest]
        public IEnumerator Capture2PlateCLungeStrikesAndBoneArrow()
        {
            blade.Health.TryDamage(new HitInfo(blade.Health.Max, Vector2.zero));
            // Use Immortal instead of Shield so CombatFeedback never blinks the heroine out during captures.
            player.Health.Immortal = true;

            // Open-road three-hit chain showing Plate C third-hit lunge extension (1080p + 720p + sheet).
            motor.Warp(new Vector2(14.5f, body.position.y));
            motor.Face(1);
            yield return new WaitForSeconds(0.45f);

            var sheet = new Sheet(4, 3, 480, 400);
            for (int strike = 0; strike < 3; strike++)
            {
                yield return Tap(Press.Attack);
                int idx = strike;
                yield return ForestRig.Until(() => player.Chain.Index == idx, 0.5f, $"Strike {strike} stalled");
                var spec = player.Chain.Current;
                var times = new List<float> { spec.Startup * 0.5f, spec.Startup + spec.Active * 0.65f, spec.ActiveEnd + 0.03f };
                if (strike == 2)
                    times.Add(spec.ActiveEnd + spec.Recovery * 0.55f);
                for (int i = 0; i < times.Count; i++)
                {
                    float t = times[i];
                    yield return ForestRig.Until(() => player.Chain.Idle || player.Chain.Elapsed >= t, 1f, "Strike stalled");
                    var g = Grab();
                    sheet.Add(g, HeroineCenter(0.35f) + Vector2.right * 70f * motor.Facing);
                    if (strike == 2 && i == 1)
                    {
                        Save(g, "04_lunge_third_hit_1080p");
                        var l720 = GrabAt(1280, 720);
                        Save(l720, "04b_lunge_third_hit_720p");
                        Object.Destroy(l720);
                    }
                }
            }
            Save(sheet.Finish(), "04c_strikes_sheet");

            // Bone arrow in flight against mist and ivory jacket at 1080p & 720p.
            motor.Warp(new Vector2(19.5f, body.position.y));
            motor.Face(1);
            Projectile shot = null;
            archer.Fired += p => shot = p;
            yield return ForestRig.Until(() => shot != null, 4f, "No arrow fired");
            float mid = (shot.transform.position.x + body.position.x) * 0.5f;
            yield return ForestRig.Until(() => shot == null || shot.transform.position.x <= mid, 3f, "Arrow never crossed");
            Assert.IsNotNull(shot);
            Save(Grab(), "06_bone_arrow_flight_1080p");
            var a720 = GrabAt(1280, 720);
            Save(a720, "06b_bone_arrow_flight_720p");
            Object.Destroy(a720);

            // Clear both enemies and capture lit exit lantern on the ledge.
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            motor.Warp(new Vector2(36.8f, 1.9f + 0.82f));
            motor.Face(-1);
            yield return ForestRig.Until(() => room.Completed && motor.Grounded, 1.5f, "Lantern unlit");
            yield return new WaitForSeconds(0.45f);
            Save(Grab(), "07_lantern_cleared");
        }

        /// <summary>
        /// The same moments in the sculpt look and in the illustrated look, for a fair comparison in the game. Frames
        /// ending in _empty have her hidden, so a script can tell her pixels from the forest behind them.
        /// Writes to game/Recordings/Phase3F-Illustrated/.
        /// </summary>
        [UnityTest]
        public IEnumerator Capture3SculptAndIllustratedLooks()
        {
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings", "Phase3F-Illustrated"));
            Directory.CreateDirectory(folder);
            blade.Health.TryDamage(new HitInfo(blade.Health.Max, Vector2.zero));
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            player.Health.Immortal = true;
            yield return new WaitForSeconds(0.6f);

            foreach (var (look, tag) in new[] { ("Heroine sculpt (AI)", "sculpt"), ("Illustrated (AI)", "illustrated") })
            {
                Assert.IsTrue(HunterLook.Instance.Select(look, false), look);
                yield return Stand(13.5f, 1);
                Save(Grab(), $"01_idle_{tag}");
                SaveEmpty($"01_idle_{tag}_empty");
                SaveClose($"02_close_{tag}", 1);
                yield return Stand(13.5f, -1);
                Save(Grab(), $"03_idle_left_{tag}");
                SaveClose($"04_close_left_{tag}", -1);
                yield return Stand(6.9f, 1);
                Save(Grab(), $"05_campfire_{tag}");
                SaveEmpty($"05_campfire_{tag}_empty");

                yield return Stand(11f, 1);
                var run = new Sheet(4, 2, 480, 400);
                Send(null, 1);
                for (int i = 0; i < 60 && !run.Full; i++)
                {
                    yield return null;
                    if (i >= 16 && i % 4 == 0)
                        run.Add(Grab(), HeroineCenter());
                }
                Send(null);
                Save(run.Finish(), $"06_run_{tag}");

                yield return Stand(14.5f, 1);
                var strikes = new Sheet(3, 2, 640, 400);
                for (int strike = 0; strike < 3; strike++)
                {
                    yield return Tap(Press.Attack);
                    int index = strike;
                    yield return ForestRig.Until(() => player.Chain.Index == index, 0.5f, $"Strike {strike} stalled");
                    var spec = player.Chain.Current;
                    foreach (float time in new[] { spec.Startup * 0.5f, spec.Startup + spec.Active * 0.65f })
                    {
                        yield return ForestRig.Until(() => player.Chain.Idle || player.Chain.Elapsed >= time, 1f, "Strike stalled");
                        strikes.Add(Grab(), HeroineCenter() + Vector2.right * 70f);
                    }
                    if (strike == 2)
                    {
                        Save(Grab(), $"08_lunge_{tag}");
                        SaveEmpty($"08_lunge_{tag}_empty");
                    }
                }
                Save(strikes.Finish(), $"07_strikes_{tag}");
                yield return ForestRig.Until(() => player.Chain.Idle, 1f, "Finisher stalled");

                // Hit flash, dodge tint and the usual colours after both.
                yield return Stand(14.5f, 1);
                var feedback = new Sheet(3, 1, 480, 400);
                player.Health.Immortal = false;
                player.Health.TryDamage(new HitInfo(1, Vector2.zero));
                player.Health.Immortal = true;
                // The blink hides her every other moment, so wait for a frame that shows the flash.
                var skin = poser.Model.GetComponentInChildren<SkinnedMeshRenderer>();
                yield return null;
                yield return ForestRig.Until(() => skin.enabled, 0.2f, "She stays hidden");
                feedback.Add(Grab(), HeroineCenter());
                yield return new WaitForSeconds(1.2f);
                yield return Tap(Press.Dodge, 1);
                yield return new WaitForSeconds(0.08f);
                feedback.Add(Grab(), HeroineCenter());
                Send(null);
                yield return new WaitForSeconds(0.8f);
                feedback.Add(Grab(), HeroineCenter());
                Save(feedback.Finish(), $"09_flash_dodge_{tag}");
            }
        }

        /// <summary>
        /// The separate mantle and ponytail in every kind of move and in both directions, then both illustrated goblins
        /// through an attack, a hit and a defeat. Writes to game/Recordings/Phase3F-Illustrated/.
        /// </summary>
        [UnityTest]
        public IEnumerator Capture4MantlePonytailAndGoblins()
        {
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings", "Phase3F-Illustrated"));
            Directory.CreateDirectory(folder);
            Assert.IsTrue(HunterLook.Instance.Select("Illustrated (AI)", false));
            player.Health.Immortal = true;

            // The goblins first, while they are alive. She stands to the left and then to the right of the first one.
            foreach (int side in new[] { 1, -1 })
            {
                string tag = side > 0 ? "" : "_mirrored";
                yield return Stand(blade.transform.position.x - 1.9f * side, side);
                yield return ForestRig.Until(() => blade.Current == Pursuer.State.Windup, 6f, "No windup");
                var attack = new Sheet(4, 2, 480, 400);
                for (int i = 0; i < 90 && !attack.Full; i++)
                {
                    if (i % 6 == 2)
                        attack.Add(Grab(), ScreenPoint(blade.transform.position + Vector3.up * 0.3f));
                    if (i == 26)
                        SaveClose($"20_blade_windup{tag}", -side, blade.transform.position + Vector3.up * 0.2f);
                    yield return null;
                }
                Save(attack.Finish(), $"21_blade_attack{tag}");
            }
            yield return Stand(blade.transform.position.x - 3.2f, 1);
            SaveClose("22_blade_guard", -1, blade.transform.position + Vector3.up * 0.1f);
            Save(Grab(), "23_blade_room");
            var hurt = new Sheet(4, 1, 480, 400);
            blade.Health.TryDamage(new HitInfo(1, new Vector2(3f, 2f)));
            yield return null;
            hurt.Add(Grab(), ScreenPoint(blade.transform.position + Vector3.up * 0.3f));
            yield return new WaitForSeconds(0.2f);
            hurt.Add(Grab(), ScreenPoint(blade.transform.position + Vector3.up * 0.3f));
            blade.Health.TryDamage(new HitInfo(blade.Health.Max, Vector2.zero));
            yield return new WaitForSeconds(0.14f);
            hurt.Add(Grab(), ScreenPoint(blade.transform.position + Vector3.up * 0.3f));
            yield return new WaitForSeconds(0.2f);
            hurt.Add(Grab(), ScreenPoint(blade.transform.position + Vector3.up * 0.3f));
            Save(hurt.Finish(), "24_blade_hit_defeat");

            yield return Stand(archer.transform.position.x - 6.5f, 1);
            SaveClose("30_archer_rest", -1, archer.transform.position + Vector3.up * 0.75f);
            yield return ForestRig.Until(() => archer.Current == Sentry.State.Aim, 6f, "No aim");
            var aim = new Sheet(4, 2, 480, 400);
            bool closeTaken = false;
            for (int i = 0; i < 120 && !aim.Full; i++)
            {
                if (i % 9 == 3)
                    aim.Add(Grab(), ScreenPoint(archer.transform.position + Vector3.up * 0.8f));
                if (!closeTaken && archer.Current == Sentry.State.Aim && archer.StateTime > archer.AimSeconds * 0.8f)
                {
                    SaveClose("31_archer_aim", -1, archer.transform.position + Vector3.up * 0.75f);
                    closeTaken = true;
                }
                yield return null;
            }
            Save(aim.Finish(), "32_archer_attack");
            Projectile shot = null;
            archer.Fired += p => shot = p;
            yield return ForestRig.Until(() => shot != null, 5f, "No arrow fired");
            yield return new WaitForSeconds(0.25f);
            Save(Grab(), "33_archer_arrow_room");
            var fallen = new Sheet(3, 1, 480, 400);
            archer.Health.TryDamage(new HitInfo(1, new Vector2(3f, 2f)));
            yield return new WaitForSeconds(0.15f);
            fallen.Add(Grab(), ScreenPoint(archer.transform.position + Vector3.up * 0.8f));
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            yield return new WaitForSeconds(0.14f);
            fallen.Add(Grab(), ScreenPoint(archer.transform.position + Vector3.up * 0.8f));
            yield return new WaitForSeconds(0.2f);
            fallen.Add(Grab(), ScreenPoint(archer.transform.position + Vector3.up * 0.8f));
            Save(fallen.Finish(), "34_archer_hit_defeat");
            yield return new WaitForSeconds(1.2f);

            foreach (int facing in new[] { 1, -1 })
            {
                string tag = facing > 0 ? "" : "_left";
                yield return Stand(14f, facing);
                yield return new WaitForSeconds(0.5f);
                Save(Grab(), $"10_idle{tag}");
                SaveClose($"11_close{tag}", facing);

                yield return Stand(facing > 0 ? 10f : 20f, facing);
                var run = new Sheet(4, 3, 480, 400);
                Send(null, facing);
                for (int i = 0; i < 48; i++)
                {
                    yield return null;
                    if (i % 6 == 4)
                        run.Add(Grab(), HeroineCenter());
                    if (i == 40)
                        SaveClose($"13_run_close{tag}", facing);
                }
                // The last row shows the stop.
                Send(null);
                for (int i = 0; i < 40; i++)
                {
                    yield return null;
                    if (i % 9 == 8)
                        run.Add(Grab(), HeroineCenter());
                }
                Save(run.Finish(), $"12_run_stop{tag}");
            }

            // Turning around at full speed.
            yield return Stand(11f, 1);
            Send(null, 1);
            yield return new WaitForSeconds(0.6f);
            Send(null, -1);
            var turn = new Sheet(4, 2, 480, 400);
            for (int i = 0; i < 32; i++)
            {
                yield return null;
                if (i % 4 == 0)
                    turn.Add(Grab(), HeroineCenter());
            }
            Send(null);
            Save(turn.Finish(), "14_turn");

            yield return Stand(14f, 1);
            var strikes = new Sheet(4, 3, 480, 400);
            for (int strike = 0; strike < 3; strike++)
            {
                yield return Tap(Press.Attack);
                int index = strike;
                yield return ForestRig.Until(() => player.Chain.Index == index, 0.5f, $"Strike {strike} stalled");
                var spec = player.Chain.Current;
                foreach (float time in new[] { spec.Startup * 0.5f, spec.Startup + spec.Active * 0.65f, spec.ActiveEnd + 0.05f, spec.ActiveEnd + 0.12f })
                {
                    yield return ForestRig.Until(() => player.Chain.Idle || player.Chain.Elapsed >= time, 1f, "Strike stalled");
                    strikes.Add(Grab(), HeroineCenter() + Vector2.right * 60f);
                    if (strike == 2 && time > spec.ActiveEnd && time < spec.ActiveEnd + 0.1f)
                        SaveClose("16_lunge_close", 1);
                }
            }
            Save(strikes.Finish(), "15_strikes");
            yield return ForestRig.Until(() => player.Chain.Idle, 1f, "Finisher stalled");

            yield return Stand(12f, 1);
            var air = new Sheet(4, 3, 480, 400);
            yield return Tap(Press.Dodge, 1);
            for (int i = 0; i < 24; i++)
            {
                yield return null;
                if (i % 6 == 2)
                    air.Add(Grab(), HeroineCenter());
            }
            Send(null);
            yield return Stand(14f, 1);
            Send(Press.Jump, 0);
            yield return ForestRig.Until(() => !motor.Grounded, 0.25f, "Jump takeoff");
            for (int i = 0; i < 48; i++)
            {
                if (i % 6 == 1)
                    air.Add(Grab(), HeroineCenter());
                if (i == 31)
                    SaveClose("18_fall_close", 1);
                yield return null;
            }
            Send(null);
            Save(air.Finish(), "17_dodge_jump");
        }

        /// <summary>
        /// The motion pass, frame by frame: the run, the cape fling, the dodge step from a stand and into a run, and the
        /// three strikes on the goblin. Writes to game/Recordings/Phase3G-Motion/.
        /// </summary>
        [UnityTest]
        public IEnumerator Capture5RunFlingDodgeAndHits([Values(1, -1)] int facing)
        {
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings", "Phase3G-Motion"));
            Directory.CreateDirectory(folder);
            string tag = facing > 0 ? "" : "_left";
            Assert.IsTrue(HunterLook.Instance.Select("Illustrated (AI)", false));
            player.Health.Immortal = true;
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));

            // The strikes first, while the goblin lives. It holds still, so that all three land.
            blade.enabled = false;
            yield return Stand(blade.transform.position.x - 1.35f * facing, facing);
            for (int strike = 0; strike < 3; strike++)
            {
                var hits = new Sheet(6, 3, 420, 380);
                Send(Press.Attack);
                for (int i = 0; !hits.Full; i++)
                {
                    yield return null;
                    if (i == 0)
                        Send(null);
                    if (i > 0)
                        hits.Add(Grab(), HeroineCenter() + Vector2.right * 60f * facing);
                    if (player.Frozen && !hits.Full && i > 0 && player.Chain.Index == strike)
                        SaveClose($"4{strike}_contact{tag}", facing, body.position + new Vector2(0.5f * facing, 0.15f));
                    // The next strike is asked for by hand, so each sheet shows one whole strike.
                }
                Save(hits.Finish(), $"4{strike}_strike{tag}");
                yield return ForestRig.Until(() => player.Chain.Idle || player.Chain.Phase == StrikePhase.Recovery, 1f, "Strike stalled");
            }
            blade.Health.TryDamage(new HitInfo(blade.Health.Max, Vector2.zero));
            yield return ForestRig.Until(() => poser.HeroineWeaponState == HunterPoser.WeaponState.Sheathed, 6f, "Did not sheathe");

            yield return Stand(facing > 0 ? 9f : 21f, facing);
            Send(null, facing);
            var run = new Sheet(6, 4, 420, 380);
            for (int i = 0; i < 62; i++)
            {
                yield return null;
                if (i >= 38)
                    run.Add(Grab(), HeroineCenter());
                if (i is 44 or 49 or 54)
                    SaveClose($"0{i - 40}_run_close{tag}", facing);
            }
            Save(run.Finish(), $"01_run{tag}");
            Send(null);
            var fling = new Sheet(6, 4, 420, 380);
            for (int i = 0; i < 72; i++)
            {
                yield return null;
                if (i % 3 == 0)
                    fling.Add(Grab(), HeroineCenter());
                if (i is 16 or 21 or 27 or 34)
                    SaveClose($"1{i / 6}_fling_close{tag}", facing);
            }
            Save(fling.Finish(), $"10_fling{tag}");

            yield return Stand(facing > 0 ? 9f : 21f, facing);
            foreach (bool on in new[] { false, true })
            {
                if (on)
                {
                    yield return Stand(facing > 0 ? 7f : 23f, facing);
                    Send(null, facing);
                    yield return new WaitForSeconds(0.6f);
                }
                Send(Press.Dodge, facing);
                var dodge = new Sheet(6, 5, 520, 380);
                for (int i = 0; i < 30; i++)
                {
                    yield return null;
                    if (i == 0)
                        Send(null, on ? facing : 0);
                    dodge.Add(Grab(), HeroineCenter());
                    if (i is 6 or 13 or 16)
                        SaveClose($"{(on ? 3 : 2)}{i / 3}_dodge_close{tag}", facing);
                }
                Save(dodge.Finish(), $"{(on ? "30_dodge_run" : "20_dodge")}{tag}");
                Send(null);
            }
        }

        /// <summary>
        /// The painted face and the drawn one at the size of the game and close up, from the side and from the front quarter,
        /// in both directions, then the drawn one in the campfire's light, in a run, in three strikes, in a hit flash and in a
        /// dodge. Writes to game/Recordings/Phase4D-DrawnFace/.
        /// </summary>
        [UnityTest]
        public IEnumerator Capture6PaintedAndDrawnFace()
        {
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings", "Phase4D-DrawnFace"));
            Directory.CreateDirectory(folder);
            blade.Health.TryDamage(new HitInfo(blade.Health.Max, Vector2.zero));
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            player.Health.Immortal = true;
            yield return new WaitForSeconds(0.6f);

            foreach (var (look, tag) in new[] { ("Illustrated (AI)", "painted"), ("Drawn face (AI)", "drawn") })
            {
                Assert.IsTrue(HunterLook.Instance.Select(look, false), look);
                foreach (int facing in new[] { 1, -1 })
                {
                    string side = facing > 0 ? "right" : "left";
                    yield return Stand(13.5f, facing);
                    Save(Grab(), $"01_game_{side}_{tag}");
                    SaveClose($"02_close_{side}_{tag}", facing);
                    SaveFace($"03_face_{side}_{tag}", facing, 0f);
                    SaveFace($"04_quarter_{side}_{tag}", facing, 42f);
                }
                yield return Stand(6.9f, 1);
                Save(Grab(), $"05_campfire_{tag}");
                SaveFace($"06_campfire_face_{tag}", 1, 0f);
            }

            yield return Stand(11f, 1);
            var moves = new Sheet(4, 3, 480, 400);
            Send(null, 1);
            for (int i = 0; i < 48; i++)
            {
                yield return null;
                if (i >= 24 && i % 6 == 0)
                    moves.Add(Grab(), HeroineCenter());
            }
            Send(null);
            yield return Stand(14.5f, 1);
            for (int strike = 0; strike < 3; strike++)
            {
                yield return Tap(Press.Attack);
                int index = strike;
                yield return ForestRig.Until(() => player.Chain.Index == index, 0.5f, $"Strike {strike} stalled");
                yield return ForestRig.Until(() => player.Chain.Idle || player.Chain.Elapsed >= player.Chain.Current.Startup, 1f, "Strike stalled");
                moves.Add(Grab(), HeroineCenter());
            }
            yield return ForestRig.Until(() => player.Chain.Idle, 1f, "Finisher stalled");
            yield return Stand(14.5f, 1);
            player.Health.Immortal = false;
            player.Health.TryDamage(new HitInfo(1, Vector2.zero));
            player.Health.Immortal = true;
            var skin = poser.Model.GetComponentInChildren<SkinnedMeshRenderer>();
            yield return null;
            yield return ForestRig.Until(() => skin.enabled, 0.2f, "She stays hidden");
            moves.Add(Grab(), HeroineCenter());
            yield return new WaitForSeconds(1.2f);
            yield return Tap(Press.Dodge, 1);
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForSeconds(0.08f);
                moves.Add(Grab(), HeroineCenter());
            }
            Send(null);
            Save(moves.Finish(), "07_moves_drawn");
        }

        /// <summary>Her head, large. around turns the camera from the view of the game toward her front, in degrees.</summary>
        private void SaveFace(string name, int facing, float around)
        {
            var head = poser.Model.GetComponentsInChildren<Transform>().First(t => t.name == "Head").position + Vector3.up * 0.07f;
            var close = new GameObject("HeroineFaceCam").AddComponent<Camera>();
            close.CopyFrom(cam);
            close.fieldOfView = 9f;
            float turn = around * Mathf.Deg2Rad;
            close.transform.position = head + new Vector3(Mathf.Sin(turn) * facing, 0.03f, -Mathf.Cos(turn)) * 3.2f;
            close.transform.LookAt(head);
            Attach(close, target, Width, Height);
            Save(Grab(close), name);
            Object.Destroy(close.gameObject);
            Attach(cam, target, Width, Height);
        }

        private IEnumerator Stand(float x, int facing)
        {
            motor.Warp(new Vector2(x, body.position.y));
            motor.Face(facing);
            yield return new WaitForSeconds(0.65f);
        }

        /// <summary>The current frame without the heroine.</summary>
        private void SaveEmpty(string name)
        {
            var shown = player.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            foreach (var r in shown)
                r.enabled = false;
            Save(Grab(), name);
            foreach (var r in shown)
                r.enabled = true;
        }

        private void SaveClose(string name, int facing) =>
            SaveClose(name, facing, new Vector3(body.position.x, body.position.y + 0.05f, 0f));

        private void SaveClose(string name, int facing, Vector3 at)
        {
            var close = new GameObject("HeroineCloseCam").AddComponent<Camera>();
            close.CopyFrom(cam);
            close.fieldOfView = 24f;
            at.z = 0f;
            close.transform.position = at + new Vector3(0.65f * facing, 0.14f, -4.4f);
            close.transform.LookAt(at);
            Attach(close, target, Width, Height);
            Save(Grab(close), name);
            Object.Destroy(close.gameObject);
            Attach(cam, target, Width, Height);
        }
    }
}
