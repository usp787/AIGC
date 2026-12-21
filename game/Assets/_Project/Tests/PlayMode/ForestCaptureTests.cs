using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AIGC.Tests
{
    /// <summary>
    /// Explicit visual capture of the forest encounter at 1920x1080 and gameplay speed, for review. Writes full
    /// frames and 1:1 contact sheets to game/Recordings/Phase3A, which Git ignores. Run it by name, for example
    /// -testFilter AIGC.Tests.ForestCaptureTests. The HUD is a screen overlay, so the captures show the poses alone.
    /// </summary>
#if UNITY_EDITOR
    [PrebuildSetup(typeof(AstraTestScene)), PostBuildCleanup(typeof(AstraTestScene))]
#endif
    [Explicit("Writes review captures"), Category("Capture")]
    public class ForestCaptureTests
    {
        private const int Width = 1920, Height = 1080;
        private ForestRig rig;
        private RenderTexture target;
        private Texture2D frame;
        private string folder;

        [UnitySetUp]
        public IEnumerator LoadForest()
        {
            rig = new ForestRig();
            yield return rig.Load();
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings", ForestRig.Astra ? "Phase3C-Astra" : "Phase3A"));
            Directory.CreateDirectory(folder);
            target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            target.Create();
            frame = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            Attach();
            yield return null;
        }

        [TearDown]
        public void Cleanup()
        {
            if (rig.Camera != null)
                rig.Camera.targetTexture = null;
            rig.Unload();
            Object.Destroy(target);
            Object.Destroy(frame);
        }

        private void Attach()
        {
            rig.Camera.targetTexture = target;
            rig.Camera.aspect = (float)Width / Height;
        }

        private Texture2D Grab()
        {
            var camera = rig.Camera;
            var request = new RenderPipeline.StandardRequest { destination = target };
            if (RenderPipeline.SupportsRenderRequest(camera, request))
                RenderPipeline.SubmitRenderRequest(camera, request);
            else
                camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            frame.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            frame.Apply();
            RenderTexture.active = previous;
            return frame;
        }

        private void Save(Texture2D texture, string name) => File.WriteAllBytes(Path.Combine(folder, name + ".png"), texture.EncodeToPNG());

        private Vector2 Screen(Vector3 world)
        {
            var p = rig.Camera.WorldToScreenPoint(world);
            return new Vector2(p.x, p.y);
        }

        /// <summary>A grid of 1:1 crops, so characters keep their gameplay pixel size.</summary>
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
                int column = count % columns, row = count / columns;
                int rows = (texture.height + 4) / (cellHeight + 4);
                int destX = column * (cellWidth + 4), destY = (rows - 1 - row) * (cellHeight + 4);
                texture.SetPixels(destX, destY, cellWidth, cellHeight, source.GetPixels(x, y, cellWidth, cellHeight));
                count++;
            }

            public Texture2D Finish()
            {
                texture.Apply();
                return texture;
            }
        }

        private Vector2 HunterCenter(float up = 0.35f) => Screen(rig.Body.position + Vector2.up * up);

        [UnityTest]
        public IEnumerator Capture1Overview()
        {
            Save(Grab(), "01_spawn");
            var camera = rig.Camera;
            var top = rig.Hunter.Headwear.GetComponentInChildren<Renderer>().bounds.max;
            Debug.Log($"[AIGC] Capture camera {camera.transform.position} {camera.transform.eulerAngles} fov {camera.fieldOfView:0.00} " +
                      $"aspect {camera.aspect:0.000} ortho {camera.orthographic}. Body {rig.Body.position}, feet px " +
                      $"{Screen(rig.Body.position + Vector2.down * 0.82f)}, hat top {top} px {Screen(top)}.");
            rig.DefeatBlade();
            yield return rig.StandAt(16f, 1, 1.2f);
            Save(Grab(), "02_road_mid");
            yield return rig.StandAt(23.5f, 1, 0.3f);
            yield return ForestRig.Until(() => rig.Archer.Current == Sentry.State.Aim && rig.ArcherPose.Draw > 0.95f, 3f, "No draw");
            Save(Grab(), "03_ledge_archer_draw");
            if (ForestRig.Astra)
            {
                rig.DefeatArcher();
                yield return rig.StandOnLedge(37f, -1);
                yield return ForestRig.Until(() => rig.Room.Completed, 1f, "Lantern unlit");
                yield return new WaitForSeconds(.6f);
                Save(Grab(), "04_lantern");
                yield return rig.StandOnLedge(27.3f, -1);
                yield return new WaitForSeconds(.5f);
                Save(Grab(), "05_return");
            }
        }

        [UnityTest]
        public IEnumerator Capture2RunTurnJump()
        {
            rig.DefeatBlade();
            rig.DefeatArcher();
            var run = new Sheet(4, 2, 480, 400);
            rig.Send(null, 1);
            for (int i = 0; i < 48 && !run.Full; i++)
            {
                yield return null;
                if (i >= 18 && i % 4 == 0)
                    run.Add(Grab(), HunterCenter());
            }
            Save(run.Finish(), "10_run");

            var turn = new Sheet(4, 2, 480, 400);
            rig.Send(null, -1);
            for (int i = 0; i < 32 && !turn.Full; i++)
            {
                yield return null;
                if (i % 3 == 0)
                    turn.Add(Grab(), HunterCenter());
            }
            rig.Send(null);
            Save(turn.Finish(), "11_turn");

            yield return rig.StandAt(23.4f, 1, 0.3f);
            var jump = new Sheet(4, 3, 480, 400);
            rig.Send(null, 1);
            yield return null;
            yield return null;
            rig.Send(Press.Jump, 1);
            for (int i = 0; i < 60 && !jump.Full; i++)
            {
                yield return null;
                if (i % 4 == 0)
                    jump.Add(Grab(), HunterCenter(0.6f));
                if (i == 20)
                    rig.Send(null, 1);
                if (rig.Motor.Grounded && rig.Body.position.y > 2f && i > 30)
                    rig.Send(null);
            }
            rig.Send(null);
            Save(jump.Finish(), "12_jump_ledge");
            yield return new WaitForSeconds(0.3f);
            Save(Grab(), "13_on_ledge");
        }

        [UnityTest]
        public IEnumerator Capture3Strikes()
        {
            rig.DefeatArcher();
            // A shield would make the hunter blink, so hold the goblin still instead. Hits still flash it.
            rig.Blade.enabled = false;
            rig.Blade.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
            yield return rig.StandAt(rig.Blade.transform.position.x - 1.05f, 1, 0.05f);
            yield return StrikeSheet("20_strikes", "21_finisher_active_full");
        }

        /// <summary>The three-strike chain at its startup, active and recovery marks, on one sheet.</summary>
        private IEnumerator StrikeSheet(string name, string finisherFrame)
        {
            var sheet = new Sheet(4, 3, 480, 400);
            for (int strike = 0; strike < 3; strike++)
            {
                // Each press lands in the previous strike's recovery, inside its link window.
                yield return rig.Tap(Press.Attack);
                int index = strike;
                yield return ForestRig.Until(() => rig.Player.Chain.Index == index, 0.5f, $"Strike {strike} did not start");
                var spec = rig.Player.Chain.Current;
                var times = new List<float> { spec.Startup * 0.5f, spec.Startup + spec.Active * 0.5f, spec.ActiveEnd + 0.03f };
                if (strike == 2)
                    times.Add(spec.ActiveEnd + spec.Recovery * 0.6f);
                for (int i = 0; i < times.Count; i++)
                {
                    float t = times[i];
                    yield return ForestRig.Until(() => rig.Player.Chain.Idle || rig.Player.Chain.Elapsed >= t, 1f, "Strike stalled");
                    sheet.Add(Grab(), HunterCenter(0.4f) + Vector2.right * 60f * rig.Motor.Facing);
                    if (strike == 2 && i == 1)
                        Save(frame, finisherFrame);
                }
            }
            Save(sheet.Finish(), name);
        }

        [UnityTest]
        public IEnumerator Capture4BladeWindupAndDodge()
        {
            rig.DefeatArcher();
            var blade = rig.Blade;
            var health = rig.Player.Health;
            yield return rig.StandAt(blade.transform.position.x - 2.4f, 1, 0.05f);
            yield return ForestRig.Until(() => blade.Current == Pursuer.State.Windup, 3f, "No windup");
            var windup = new Sheet(4, 2, 480, 400);
            Vector2 Middle() => Screen((rig.Body.position + (Vector2)blade.transform.position) / 2f + Vector2.up * 0.3f);
            // Windup at 0, 20, 40, 60, 80 and 95 percent, then mid swing and the hit reaction.
            var marks = new List<(Pursuer.State state, float time)>();
            foreach (float f in new[] { 0f, 0.2f, 0.4f, 0.6f, 0.8f, 0.95f })
                marks.Add((Pursuer.State.Windup, f * blade.WindupSeconds));
            marks.Add((Pursuer.State.Swing, blade.SwingSeconds * 0.5f));
            marks.Add((Pursuer.State.Recover, 0.1f));
            int next = 0;
            for (int i = 0; i < 120 && next < marks.Count; i++)
            {
                var (state, time) = marks[next];
                if (blade.Current > state || (blade.Current == state && blade.StateTime >= time))
                {
                    windup.Add(Grab(), Middle());
                    if (next == 5)
                        Save(frame, "31_blade_raised_full");
                    next++;
                }
                yield return null;
            }
            Save(windup.Finish(), "30_blade_windup_hit");
            Assert.Greater(health.HitsTaken, 0, "This sequence shows the hit");

            // Retry, then dodge through the next swing.
            yield return rig.Tap(Press.Retry);
            yield return new WaitForSeconds(0.1f);
            yield return rig.Find(0.4f);
            Attach();
            Save(Grab(), "32_after_retry");
            rig.DefeatArcher();
            blade = rig.Blade;
            yield return rig.StandAt(blade.transform.position.x - 2.4f, 1, 0.05f);
            yield return ForestRig.Until(() => blade.Current == Pursuer.State.Windup, 3f, "No windup after retry");
            var dodge = new Sheet(4, 2, 480, 400);
            bool dodged = false;
            float until = float.MaxValue;
            while (Time.time < until)
            {
                if (!dodged && blade.StateTime >= blade.WindupSeconds - 0.14f && blade.Current == Pursuer.State.Windup)
                {
                    rig.Send(Press.Dodge, 1);
                    dodged = true;
                    until = Time.time + 0.5f;
                }
                else
                    rig.Send(null);
                if (dodged && Time.frameCount % 2 == 0)
                    dodge.Add(Grab(), Middle());
                yield return null;
            }
            Save(dodge.Finish(), "33_dodge_through");
            Assert.AreEqual(0, rig.Player.Health.HitsTaken, "The dodge avoids the swing");
        }

        [UnityTest]
        public IEnumerator Capture5ArcherDraw()
        {
            rig.DefeatBlade();
            rig.Player.Health.Shield(30f);
            var archer = rig.Archer;
            yield return rig.StandAt(23.5f, 1, 0.05f);
            yield return ForestRig.Until(() => archer.Current == Sentry.State.Aim, 1f, "No aim");
            var sheet = new Sheet(4, 3, 480, 400);
            Projectile shot = null;
            archer.Fired += p => shot = p;
            Vector2 Archer() => Screen(archer.transform.position + Vector3.up * 0.9f);
            for (int i = 0; i < 80 && !sheet.Full; i++)
            {
                if (i % 4 == 0)
                    sheet.Add(Grab(), shot != null && i > 48 ? Screen(shot.transform.position) : Archer());
                yield return null;
            }
            Save(sheet.Finish(), "40_archer_draw_release");
        }

        [UnityTest]
        public IEnumerator Capture6ArcherKnockback()
        {
            rig.DefeatBlade();
            rig.Player.Health.Shield(30f);
            var archer = rig.Archer;
            archer.Health.Immortal = true;
            yield return rig.StandOnLedge(archer.transform.position.x - 1f, 1);
            yield return ForestRig.Until(() => archer.Current == Sentry.State.Cooldown, 1.5f, "No first shot");
            yield return ForestRig.Until(() => archer.Current == Sentry.State.Aim, archer.CooldownSeconds + 0.5f, "No second draw");
            var sheet = new Sheet(4, 3, 480, 400);
            Vector2 Middle() => Screen((rig.Body.position + (Vector2)archer.transform.position) * 0.5f + Vector2.up * 0.5f);
            // The chain from ForestRig.Chain, one frame at a time: press again as each strike's active window ends.
            int presses = 0;
            bool wasActive = false, held = false;
            for (int i = 0; i < 84 && !sheet.Full; i++)
            {
                bool active = rig.Player.Chain.Phase == StrikePhase.Active;
                if (!held && presses < 3 && (presses == 0 || (wasActive && !active)))
                {
                    rig.Send(Press.Attack);
                    held = true;
                    presses++;
                }
                else if (held)
                {
                    rig.Send(null);
                    held = false;
                }
                wasActive = active;
                if (i % 7 == 0)
                    sheet.Add(Grab(), Middle());
                yield return null;
            }
            Save(sheet.Finish(), "41_archer_knockback");
        }

        /// <summary>Renders the camera at another size, such as the 1280 × 720 window that made thin arrows vanish.</summary>
        private Texture2D GrabAt(int width, int height)
        {
            var small = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            small.Create();
            var camera = rig.Camera;
            camera.targetTexture = small;
            var request = new RenderPipeline.StandardRequest { destination = small };
            if (RenderPipeline.SupportsRenderRequest(camera, request))
                RenderPipeline.SubmitRenderRequest(camera, request);
            else
                camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = small;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            Attach();
            Object.Destroy(small);
            return texture;
        }

        [UnityTest]
        public IEnumerator Capture7BoneArrowInFlight()
        {
            rig.DefeatBlade();
            rig.Player.Health.Shield(30f);
            var archer = rig.Archer;
            yield return rig.StandAt(19f, 1, 0.05f);
            Projectile shot = null;
            archer.Fired += p => shot = p;
            yield return ForestRig.Until(() => shot != null, 4f, "No shot");
            // Halfway between the ledge and the hunter, over the road and the mid-distance mist.
            float halfway = (shot.transform.position.x + rig.Body.position.x) * 0.5f;
            yield return ForestRig.Until(() => shot == null || shot.transform.position.x <= halfway, 3f, "The shot never crossed the road");
            Assert.IsNotNull(shot, "The shot vanished before mid-flight");
            Save(Grab(), "42_bone_arrow_flight");
            var windowed = GrabAt(1280, 720);
            Save(windowed, "43_bone_arrow_flight_720p");
            Object.Destroy(windowed);
        }

        [UnityTest]
        public IEnumerator Capture8DuelistLook()
        {
            rig.DefeatBlade();
            rig.DefeatArcher();
            Assert.IsTrue(HunterLook.Instance.Select("Duelist (Opus)", false));
            yield return new WaitForSeconds(0.6f);
            Save(Grab(), "50_duelist_spawn");
            var idle = new Sheet(2, 1, 480, 400);
            idle.Add(frame, HunterCenter());
            rig.Motor.Face(-1);
            yield return new WaitForSeconds(0.4f);
            idle.Add(Grab(), HunterCenter());
            Save(idle.Finish(), "51_duelist_idle");

            var run = new Sheet(4, 2, 480, 400);
            rig.Send(null, 1);
            for (int i = 0; i < 48 && !run.Full; i++)
            {
                yield return null;
                if (i >= 18 && i % 4 == 0)
                    run.Add(Grab(), HunterCenter());
            }
            rig.Send(null);
            Save(run.Finish(), "52_duelist_run");
            yield return new WaitForSeconds(0.5f);
            yield return StrikeSheet("53_duelist_strikes", "54_duelist_finisher_active_full");
        }
    }
}
