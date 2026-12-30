using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace AIGC.Tests
{
    /// <summary>
    /// The long gallery and the chapel: the way from the hall to the altar and back, a camera that stays close until the key
    /// asks for more, the window that comes into the picture as a whole, and its light, which swells for the look and rests
    /// again afterwards.
    /// </summary>
#if UNITY_EDITOR
    [PrebuildSetup(typeof(VillageTestScenes)), PostBuildCleanup(typeof(VillageTestScenes))]
#endif
    public class CastleInteriorTests
    {
        private const float Altar = 13f, FirstStep = 2.6f, GalleryEnd = 50.4f, HallEnd = 33.4f;
        private readonly VillageRig rig = new();

        [TearDown]
        public void TearDown() => rig.Unload();

        private static RevealCamera View => Object.FindAnyObjectByType<RevealCamera>();
        private static WindowGlow Glow => Object.FindAnyObjectByType<WindowGlow>();
        private static CombatHud Hud => Object.FindAnyObjectByType<CombatHud>();
        private static string Prompt => Interaction.Current != null ? Interaction.Current.Prompt : null;
        private static Bounds Window => Object.FindObjectsByType<MeshRenderer>().Single(r => r.name == "Rose window").bounds;

        private IEnumerator Cross(int direction, string to, float x)
        {
            yield return rig.WalkOut(direction);
            rig.Send();
            yield return rig.Arrive(to);
            Assert.AreEqual(x, rig.X, 0.1f, to);
            Assert.AreEqual(direction, rig.Motor.Facing, to);
            AssertVisible($"Arriving in {to}");
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(to, rig.Scene, "No bounce back");
            Assert.IsTrue(rig.Motor.Grounded);
        }

        private void AssertVisible(string message)
        {
            Vector3 feet = rig.Body.position + Vector2.down * 0.82f;
            Vector3 low = rig.Camera.WorldToViewportPoint(feet), high = rig.Camera.WorldToViewportPoint(feet + Vector3.up * 1.7f);
            Assert.That(low.x, Is.InRange(0.03f, 0.97f), message);
            Assert.Greater(low.y, 0f, message);
            Assert.Less(high.y, 1f, message);
        }

        [UnityTest]
        public IEnumerator TheWayLeadsFromTheHallThroughTheGalleryIntoTheChapelAndBackWithoutAKey()
        {
            yield return rig.Load(VillageRig.Hall);
            yield return rig.StandAt(34.4f);
            yield return Cross(1, VillageRig.Gallery, FirstStep);
            yield return rig.StandAt(51.4f);
            yield return Cross(1, VillageRig.Chapel, FirstStep);
            yield return rig.StandAt(1.6f, -1);
            yield return Cross(-1, VillageRig.Gallery, GalleryEnd);
            yield return rig.StandAt(1.6f, -1);
            yield return Cross(-1, VillageRig.Hall, HallEnd);
        }

        [UnityTest]
        public IEnumerator TheCameraFollowsHerThroughTheWholeGalleryAsUsual()
        {
            yield return rig.Load(VillageRig.Gallery);
            foreach (float aspect in new[] { 16f / 9f, 21f / 9f })
            {
                rig.Camera.aspect = aspect;
                yield return rig.StandAt(FirstStep, 1, 0.3f);
                float height = View.transform.position.y;
                rig.Send(null, 1);
                for (float left = 12f; rig.X < GalleryEnd; left -= Time.deltaTime)
                {
                    Assert.Greater(left, 0f, $"Something holds her at {rig.X}");
                    yield return null;
                    Assert.IsNull(Interaction.Current, $"Something asks for the key at {rig.X}");
                    Assert.AreEqual(0f, View.Share);
                    Assert.AreEqual(height, View.transform.position.y, 1e-3f);
                    AssertVisible($"At {rig.X}");
                }
                rig.Send();
            }
            rig.Camera.ResetAspect();
        }

        [UnityTest]
        public IEnumerator TheKeyLetsTheCameraRiseToTheWindowAndTheLightSwells()
        {
            yield return rig.Load(VillageRig.Chapel);
            rig.Camera.aspect = 16f / 9f;
            rig.Send(null, 1);
            while (rig.X < Altar - 1f)
            {
                yield return null;
                Assert.AreEqual(0f, View.Share, $"The camera moves by itself at {rig.X}");
            }
            rig.Send();
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual("Look at the window", Prompt);
            var glow = Glow;
            float most = glow.Rest * (1f + glow.Breath), lamp = glow.Lamps[0].intensity / glow.Strength;
            Assert.That(glow.Strength, Is.InRange(glow.Rest * (1f - glow.Breath), most + 1e-3f));

            yield return rig.Tap(Key.F, 1);
            float stood = rig.X;
            yield return VillageRig.Until(() => View.Arrived, View.RevealTime + 1f, "The camera never arrives");
            rig.Send();
            Assert.AreEqual(stood, rig.X, 0.02f, "She stands still");
            yield return null;
            Bounds window = Window;
            Vector3 low = rig.Camera.WorldToViewportPoint(window.min), high = rig.Camera.WorldToViewportPoint(window.max);
            Assert.That(low.x, Is.InRange(0f, 1f));
            Assert.That(high.x, Is.InRange(0f, 1f));
            Assert.Greater(low.y, 0.1f, "Over her head");
            Assert.Less(high.y, 1f, "The whole window");
            Assert.Greater(high.y - low.y, 0.55f, "It fills the picture");
            Assert.AreEqual(0.5f, rig.Camera.WorldToViewportPoint(window.center).x, 0.01f, "In the middle");
            AssertVisible("And the heroine below");
            Assert.AreEqual(0f, Hud.Alpha, "The hint would cover the glass");
            Assert.Greater(glow.Strength, most, "Its light swells");
            Assert.AreEqual(lamp * glow.Strength, glow.Lamps[0].intensity, 0.01f, "And the lamps with it");

            yield return rig.Tap(Key.F);
            yield return VillageRig.Until(() => View.Share <= 0f, 2f, "The camera does not come back");
            Assert.AreEqual("Look at the window", Prompt);
            Assert.IsFalse(rig.Motor.InputLocked);
            yield return null;
            Assert.LessOrEqual(glow.Strength, most + 1e-3f, "And rests again");
            rig.Camera.ResetAspect();
        }

        [UnityTest]
        public IEnumerator TheWindowIsInThePictureFromTheAltarWithoutTheKey()
        {
            yield return rig.Load(VillageRig.Chapel);
            rig.Camera.aspect = 16f / 9f;
            yield return rig.StandAt(Altar, 1, 0.5f);
            Bounds window = Window;
            Vector3 low = rig.Camera.WorldToViewportPoint(window.min), high = rig.Camera.WorldToViewportPoint(window.max);
            // At most a bit of its stone frame is cut off.
            Assert.Less(high.y - (high.y - low.y) * 0.04f, 1f);
            Assert.Greater(low.y, 0.3f, "She does not cover it");
            rig.Camera.ResetAspect();
        }

        [UnityTest]
        public IEnumerator ARetryBringsHerBackToTheLeftEndAndTheChapelEndsAtItsWall()
        {
            foreach (var (scene, x) in new[] { (VillageRig.Gallery, 30f), (VillageRig.Chapel, 20f) })
            {
                yield return rig.Load(scene);
                yield return rig.StandAt(x, 1, 0.2f);
                yield return rig.Tap(Key.R);
                yield return new WaitForSeconds(0.3f);
                yield return rig.Find();
                Assert.AreEqual(scene, rig.Scene);
                Assert.AreEqual(FirstStep, rig.X, 0.05f, scene);
                rig.Unload();
            }
            yield return rig.Load(VillageRig.Chapel);
            yield return rig.StandAt(25f);
            rig.Send(null, 1);
            yield return new WaitForSeconds(0.8f);
            Assert.That(rig.X, Is.InRange(26.4f, 27.2f));
            Assert.AreEqual(VillageRig.Chapel, rig.Scene);
            rig.Send();
        }
    }
}
