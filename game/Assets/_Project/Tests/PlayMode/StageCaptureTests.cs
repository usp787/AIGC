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
    /// Explicit Phase 3E review captures of the stage passes in ForestHeroine.unity. Each view is written with the
    /// original look, with the edge grass only and with the full stage pass, plus a strike sheet and close-ups of the
    /// lips. Writes PNGs to game/Recordings/Phase3E-Stage/. Run via -testFilter AIGC.Tests.StageCaptureTests.
    /// </summary>
#if UNITY_EDITOR
    [PrebuildSetup(typeof(HeroineTestScene)), PostBuildCleanup(typeof(HeroineTestScene))]
#endif
    [Explicit("Writes Phase 3E stage captures"), Category("Capture")]
    public class StageCaptureTests
    {
        private const int Width = 1920, Height = 1080;
        private const float LedgeTop = 1.9f;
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
        private PlayerMotor motor;
        private Rigidbody2D body;
        private Pursuer blade;
        private Sentry archer;
        private StageLighting stage;
        private GameObject grass;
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
            room = Object.FindAnyObjectByType<CombatRoom>();
            player = room.Player;
            motor = player.Motor;
            body = player.GetComponent<Rigidbody2D>();
            blade = Object.FindAnyObjectByType<Pursuer>();
            archer = Object.FindAnyObjectByType<Sentry>();
            stage = StageLighting.Instance;
            grass = GameObject.Find("ForestEncounter/Scenery/Stage edge grass");
            Assert.IsNotNull(stage, "Run ForestStage.Install first");
            Assert.IsNotNull(grass, "Run ForestStage.Install first");
            cam = Camera.main;

            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings", "Phase3E-Stage"));
            Directory.CreateDirectory(folder);
            target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            target.Create();
            frame = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            cam.targetTexture = target;
            cam.aspect = (float)Width / Height;
            yield return new WaitForSeconds(0.35f);
        }

        [TearDown]
        public void TearDown()
        {
            if (cam != null)
                cam.targetTexture = null;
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
            Object.Destroy(target);
            Object.Destroy(frame);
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

        private void Save(Texture2D tex, string name) =>
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());

        private enum Look { Original, Grass, Stage }

        private void Show(Look look)
        {
            grass.SetActive(look != Look.Original);
            stage.Apply(look == Look.Stage);
        }

        /// <summary>Writes the current view in each look, after the particles and lights settle.</summary>
        private IEnumerator Compare(string name, params Look[] looks)
        {
            foreach (var look in looks)
            {
                Show(look);
                yield return new WaitForSeconds(0.25f);
                Save(Grab(), $"{name}_{look.ToString().ToLowerInvariant()}");
            }
            Show(Look.Stage);
        }

        private IEnumerator StandAt(float x, float y, int facing, float settle = 0.9f)
        {
            motor.Warp(new Vector2(x, y));
            motor.Face(facing);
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

        private Vector2 ScreenPoint(Vector3 world)
        {
            var p = cam.WorldToScreenPoint(world);
            return new Vector2(p.x, p.y);
        }

        private IEnumerator CloseUp(string name, Vector3 look, Vector3 offset, float fov)
        {
            var go = new GameObject("StageCloseCam");
            var close = go.AddComponent<Camera>();
            close.CopyFrom(cam);
            close.fieldOfView = fov;
            go.transform.position = look + offset;
            go.transform.LookAt(look);
            close.targetTexture = target;
            close.aspect = (float)Width / Height;
            yield return null;
            Save(Grab(close), name);
            Object.Destroy(go);
        }

        private sealed class Sheet
        {
            private readonly Texture2D texture;
            private readonly int columns, rows, cellWidth, cellHeight;
            private int count;

            public Sheet(int columns, int rows, int cellWidth, int cellHeight)
            {
                this.columns = columns;
                this.rows = rows;
                this.cellWidth = cellWidth;
                this.cellHeight = cellHeight;
                texture = new Texture2D(columns * cellWidth + (columns - 1) * 4, rows * cellHeight + (rows - 1) * 4, TextureFormat.RGB24, false);
                var fill = new Color32[texture.width * texture.height];
                Array.Fill(fill, new Color32(16, 16, 16, 255));
                texture.SetPixels32(fill);
            }

            public bool Full => count >= columns * rows;

            public void Add(Texture2D source, Vector2 center)
            {
                if (Full)
                    return;
                int x = Mathf.Clamp(Mathf.RoundToInt(center.x - cellWidth / 2f), 0, source.width - cellWidth);
                int y = Mathf.Clamp(Mathf.RoundToInt(center.y - cellHeight / 2f), 0, source.height - cellHeight);
                int col = count % columns, row = count / columns;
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
        public IEnumerator Capture1ViewsInEachLook()
        {
            // The opening view: campfire, the first pool and the road lip.
            yield return Compare("01_spawn", Look.Original, Look.Grass, Look.Stage);

            player.Health.Immortal = true;
            blade.Health.TryDamage(new HitInfo(blade.Health.Max, Vector2.zero));
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));

            // Mid road under the second pool, where the heroine's shadow should fall on the road.
            yield return StandAt(13.1f, body.position.y, 1);
            yield return Compare("02_pool", Look.Original, Look.Stage);

            // The ledge lip and cliff face, with the last pools and the lit lantern.
            yield return StandAt(31f, LedgeTop + 0.82f, 1, 1.2f);
            yield return Compare("03_ledge", Look.Original, Look.Grass, Look.Stage);

            // Close-ups of both lips, at the edge the camera sees most.
            yield return CloseUp("05_closeup_road_lip", new Vector3(16f, 0.1f, -1.6f), new Vector3(0.6f, 0.9f, -5.2f), 30f);
            yield return CloseUp("05b_closeup_ledge_lip", new Vector3(29.5f, 1.9f, -1.3f), new Vector3(0.6f, 0.7f, -5f), 30f);
            yield return CloseUp("05c_closeup_campfire", new Vector3(6.2f, 0.5f, 2.3f), new Vector3(0.4f, 0.8f, -6.5f), 28f);
        }

        [UnityTest]
        public IEnumerator Capture2StrikeLight()
        {
            player.Health.Immortal = true;
            archer.Health.TryDamage(new HitInfo(archer.Health.Max, Vector2.zero));
            var strike = Object.FindAnyObjectByType<StrikeLight>();
            Assert.IsNotNull(strike);
            strike.enabled = true;

            // Three strikes into the blade goblin, so the landed hits pulse too. A hit on the heroine would cancel the
            // chain even when she is immortal, so the goblin holds still.
            blade.enabled = false;
            yield return StandAt(blade.transform.position.x - 1.3f, body.position.y, 1, 0.5f);
            var sheet = new Sheet(4, 3, 480, 400);
            for (int i = 0; i < 3; i++)
            {
                yield return Tap(Press.Attack);
                int index = i;
                yield return ForestRig.Until(() => player.Chain.Index == index, 0.5f, $"Strike {i} stalled");
                var spec = player.Chain.Current;
                var times = new[] { spec.Startup * 0.6f, spec.Startup + spec.Active * 0.5f, spec.ActiveEnd + 0.03f, spec.ActiveEnd + 0.09f };
                for (int k = 0; k < times.Length; k++)
                {
                    float t = times[k];
                    yield return ForestRig.Until(() => player.Chain.Idle || player.Chain.Elapsed >= t, 1f, "Strike stalled");
                    var g = Grab();
                    sheet.Add(g, ScreenPoint(body.position + Vector2.up * 0.4f) + Vector2.right * 80f * motor.Facing);
                    if (i == 2 && k == 1)
                        Save(g, "04b_finisher_1080p");
                }
            }
            Save(sheet.Finish(), "04_strike_sheet");
        }
    }
}
