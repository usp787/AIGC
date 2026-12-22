using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
    }
}
