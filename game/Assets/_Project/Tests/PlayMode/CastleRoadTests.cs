using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace AIGC.Tests
{
    /// <summary>
    /// The wayside shrine and the overlook: the way from the fallen trees to the great gate and back, the climb down from the
    /// broken bridge and up again, the hanging stones to the castle, a camera that follows on both levels, the candles of the
    /// shrine, a distance that does not move in itself, and the look at the whole castle.
    /// </summary>
#if UNITY_EDITOR
    [PrebuildSetup(typeof(VillageTestScenes)), PostBuildCleanup(typeof(VillageTestScenes))]
#endif
    public class CastleRoadTests
    {
        private const float Body = 0.82f, LowPath = -4.4f, Bridge = 1.9f, Cut = 24f, ShrineX = 14.6f;
        private readonly VillageRig rig = new();

        [TearDown]
        public void TearDown() => rig.Unload();

        private static RevealCamera View => Object.FindAnyObjectByType<RevealCamera>();
        private static CandleRow Candles => Object.FindAnyObjectByType<CandleRow>();
        private static CombatHud Hud => Object.FindAnyObjectByType<CombatHud>();
        private static string Prompt => Interaction.Current != null ? Interaction.Current.Prompt : null;
        private static Bounds Picture(string name) => Object.FindObjectsByType<MeshRenderer>().Single(r => r.name == name).bounds;
        private static Bounds Solid(string name) => Object.FindObjectsByType<BoxCollider2D>().Single(b => b.name == name).bounds;
        private float Feet => rig.Body.position.y - Body;

        private IEnumerator Put(float x, float ground, int facing, float settle = 0.3f)
        {
            rig.Motor.Warp(new Vector2(x, ground + Body + 0.02f));
            rig.Motor.Face(facing);
            yield return new WaitForSeconds(settle);
        }

        private IEnumerator Cross(int direction, string to, float x, float ground)
        {
            yield return rig.WalkOut(direction);
            rig.Send();
            yield return rig.Arrive(to);
            Assert.AreEqual(x, rig.X, 0.1f, to);
            Assert.AreEqual(ground, Feet, 0.1f, to);
            Assert.AreEqual(direction, rig.Motor.Facing, to);
            AssertVisible($"Arriving in {to}");
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(to, rig.Scene, "No bounce back");
        }

        private void AssertVisible(string message)
        {
            Vector3 feet = rig.Camera.WorldToViewportPoint(new Vector3(rig.X, Feet)), head = rig.Camera.WorldToViewportPoint(new Vector3(rig.X, Feet + 1.7f));
            Assert.That(feet.x, Is.InRange(0.03f, 0.97f), message);
            Assert.Greater(feet.y, 0f, message);
            Assert.Less(head.y, 1f, message);
        }

        [UnityTest]
        public IEnumerator TheRoadLeadsFromTheFallenTreesToTheGateAndBackWithoutAKey()
        {
            yield return rig.Load(VillageRig.FallenTrees);
            yield return Put(44f, 1f, 1);
            yield return Cross(1, VillageRig.Shrine, 3.4f, 0f);
            yield return Put(28f, 0f, 1);
            yield return Cross(1, VillageRig.Overlook, 3.4f, 0f);
            yield return Put(48f, Bridge, 1);
            yield return Cross(1, VillageRig.Gate, 3.4f, 0f);
            yield return Put(1.8f, 0f, -1);
            yield return Cross(-1, VillageRig.Overlook, 46.6f, Bridge);
            yield return Put(1.8f, 0f, -1);
            yield return Cross(-1, VillageRig.Shrine, 26.6f, 0f);
            yield return Put(1.8f, 0f, -1);
            yield return Cross(-1, VillageRig.FallenTrees, 43f, 1f);
            Assert.IsFalse(rig.Room.Encounters.Any(e => e.Engaged), "Nobody waits for her there");
        }

        [UnityTest]
        public IEnumerator RunningOnFromTheBridgeLeadsDownToThePathAndTheCameraComesAlong()
        {
            yield return rig.Load(VillageRig.Overlook);
            rig.Camera.aspect = 16f / 9f;
            Assert.AreEqual(0f, View.Level, 0.01f);
            rig.Send(null, 1);
            // On foot from end to end, without a jump.
            for (float left = 12f; rig.X < 42f; left -= Time.deltaTime)
            {
                Assert.Greater(left, 0f, $"She is stuck at {rig.Body.position}");
                yield return null;
                Assert.AreEqual(0f, View.Share, $"The camera draws back by itself at {rig.X}");
                AssertVisible($"At {rig.Body.position}");
            }
            rig.Send();
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(LowPath, Feet, 0.05f);
            Assert.AreEqual(LowPath, View.Level, 0.05f, "The picture stands on the path");
            Assert.AreEqual(rig.Player.Health.Max, rig.Player.Health.Current, "The fall costs nothing");
        }

        /// <summary>One jump onto a step, as a player steers it: the direction goes up when she is over it.</summary>
        private IEnumerator Hop(float x, float top)
        {
            int direction = x > rig.X ? 1 : -1;
            rig.Send(Key.Space, direction);
            yield return null;
            rig.Send(null, direction);
            yield return VillageRig.Until(() => (rig.X - x) * direction > -0.25f, 1.5f, $"She cannot get to {x}, {top} from {rig.Body.position}");
            rig.Send();
            yield return VillageRig.Until(() => rig.Motor.Grounded, 1.5f, "She never lands");
            yield return new WaitForSeconds(0.15f);
            Assert.AreEqual(top, Feet, 0.05f, $"The step at {x}");
        }

        [UnityTest]
        public IEnumerator SheCanClimbBackUpFromThePathAndFromTheGapBetweenThePieces()
        {
            yield return rig.Load(VillageRig.Overlook);
            Bounds stump = Solid("Stump"), fallen = Solid("Fallen piece");
            yield return Put(stump.max.x + 1.1f, LowPath, -1);
            yield return Hop(stump.center.x, stump.max.y);
            yield return Hop(fallen.max.x - 0.8f, fallen.max.y);
            yield return Hop(Cut - 1f, 0f);
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(0f, View.Level, 0.05f, "The picture is back on the road");

            // Whoever falls between them gets out on the side of the path.
            yield return Put((fallen.max.x + stump.min.x) / 2f, LowPath, 1);
            Assert.AreEqual(LowPath, Feet, 0.05f);
            yield return Hop(stump.center.x, stump.max.y);
        }

        /// <summary>Runs to the edge of what she stands on and jumps to the middle of the next piece.</summary>
        private IEnumerator Leap(Bounds from, Bounds to)
        {
            int direction = to.center.x > from.center.x ? 1 : -1;
            float edge = direction > 0 ? from.max.x : from.min.x;
            rig.Send(null, direction);
            yield return VillageRig.Until(() => (edge - rig.X) * direction < 0.3f, 5f, $"She does not get to the edge at {edge}");
            yield return Hop(direction > 0 ? Mathf.Min(to.center.x, to.min.x + 0.9f) : Mathf.Max(to.center.x, to.max.x - 0.9f), to.max.y);
            AssertVisible($"On the piece at {to.center.x}");
        }

        [UnityTest]
        public IEnumerator TheHangingStonesLeadToTheCastleAndBack()
        {
            yield return rig.Load(VillageRig.Overlook);
            rig.Camera.aspect = 16f / 9f;
            Bounds road = Solid("Road"), fallen = Solid("Fallen piece"), bridge = Solid("Hanging bridge");
            var way = new[] { fallen, Solid("Hanging stone 1"), Solid("Hanging stone 2"), Solid("Hanging stone 3"), bridge };
            yield return Put(fallen.center.x, fallen.max.y, 1);
            // The jumps alone are enough, without a dodge.
            for (int i = 1; i < way.Length; i++)
            {
                yield return Leap(way[i - 1], way[i]);
                if (i > 1)
                    Assert.AreEqual(0f, View.Level, 0.25f, "The picture does not hop along");
            }
            yield return Cross(1, VillageRig.Gate, 3.4f, 0f);
            yield return Put(1.8f, 0f, -1);
            yield return Cross(-1, VillageRig.Overlook, 46.6f, bridge.max.y);
            for (int i = way.Length - 1; i > 0; i--)
                yield return Leap(way[i], way[i - 1]);
            yield return Hop(Cut - 1f, road.max.y);
            Assert.AreEqual(rig.Player.Health.Max, rig.Player.Health.Current);
        }

        [UnityTest]
        public IEnumerator WhoeverFallsLandsOnThePathWhichLeadsNowhere()
        {
            yield return rig.Load(VillageRig.Overlook);
            Bounds stump = Solid("Stump"), barrier = Solid("Barrier");
            Bounds[] stones = { Solid("Hanging stone 1"), Solid("Hanging stone 2"), Solid("Hanging stone 3"), Solid("Hanging bridge") };
            for (int i = 1; i < stones.Length; i++)
            {
                // From as high as a jump gets her.
                yield return Put((stones[i - 1].max.x + stones[i].min.x) / 2f, stones[i].max.y + 2.4f, 1, 0f);
                for (float left = 1.8f; left > 0f; left -= Time.deltaTime)
                {
                    yield return null;
                    AssertVisible($"Falling at {rig.Body.position}");
                }
                Assert.AreEqual(LowPath, Feet, 0.05f, "She lands on the path");
                Assert.AreEqual(LowPath, View.Level, 0.1f);
            }
            Assert.AreEqual(rig.Player.Health.Max, rig.Player.Health.Current, "The fall costs nothing");
            // To the east there is no way on, and no way up. Nor is there one onto a stone from below.
            rig.Send(null, 1);
            for (int i = 0; i < 4; i++)
            {
                rig.Send(Key.Space, 1);
                yield return null;
                rig.Send(null, 1);
                for (float left = 1.1f; left > 0f; left -= Time.deltaTime)
                {
                    yield return null;
                    Assert.Less(Feet, barrier.max.y - 0.2f);
                    Assert.Less(rig.X, barrier.min.x);
                    Assert.IsFalse(rig.Motor.Leaving || RoomTravel.Busy, "The castle is not reached from the path");
                }
            }
            // Back to the stump on foot, and up again.
            rig.Send(null, -1);
            yield return VillageRig.Until(() => rig.X < stump.max.x + 1.2f, 6f, "The path is blocked");
            yield return Hop(stump.center.x, stump.max.y);
        }

        [UnityTest]
        public IEnumerator RetryOnThePathStartsAgainOnTheRoad()
        {
            yield return rig.Load(VillageRig.Overlook);
            yield return Put(36f, LowPath, 1);
            yield return rig.Tap(Key.R);
            yield return new WaitForSeconds(0.3f);
            yield return rig.Find();
            Assert.AreEqual(VillageRig.Overlook, rig.Scene);
            Assert.AreEqual(3.4f, rig.X, 0.1f);
            Assert.AreEqual(0f, View.Level, 0.02f);
            AssertVisible("After the retry");
        }

        [UnityTest]
        public IEnumerator TheKeyAtTheEndOfTheBridgeShowsTheWholeCastle()
        {
            yield return rig.Load(VillageRig.Overlook);
            rig.Camera.aspect = 16f / 9f;
            yield return Put(Cut - 1.2f, 0f, 1, 0.8f);
            Assert.AreEqual("Look at the castle", Prompt);
            Bounds castle = Picture("Overlook castle");
            Assert.Greater(rig.Camera.WorldToViewportPoint(castle.max).y, 1f, "On foot, its spire is out of the picture");
            yield return rig.Tap(Key.F);
            yield return VillageRig.Until(() => View.Arrived && View.Share >= 1f, 5f, "The camera never arrives");
            Vector3 low = rig.Camera.WorldToViewportPoint(castle.min), high = rig.Camera.WorldToViewportPoint(castle.max);
            Assert.That(low.x, Is.InRange(0.02f, 0.98f), "The viaduct begins in the picture");
            Assert.That(high.x, Is.InRange(0.02f, 0.98f));
            Assert.That(high.y, Is.InRange(0.6f, 0.98f), "Up to the tip of the spire");
            AssertVisible("She is in it, too");
            Assert.Less(rig.Camera.WorldToViewportPoint(new Vector3(rig.X, 1.7f)).y - rig.Camera.WorldToViewportPoint(new Vector3(rig.X, 0f)).y, 0.1f, "And small");
            Assert.AreEqual(0f, Hud.Alpha);
            yield return rig.Tap(Key.F);
            yield return VillageRig.Until(() => View.Share <= 0f, 2f, "The camera does not come back");
            Assert.IsFalse(rig.Motor.InputLocked);
            rig.Camera.ResetAspect();
        }

        [UnityTest]
        public IEnumerator TheCastleStaysBetweenTheTreesWhenSheStops()
        {
            yield return rig.Load(VillageRig.Shrine);
            rig.Camera.aspect = 16f / 9f;
            var far = Object.FindObjectsByType<MeshRenderer>().Where(r => r.transform.parent != null && r.transform.parent.name == "Painted backdrop").ToArray();
            var castle = far.Single(r => r.name == "Distant castle");
            // Where the picture shows a layer, in pixels of a full HD picture. All at the height of the castle.
            float At(Vector3 p) => rig.Camera.WorldToViewportPoint(new Vector3(p.x, castle.bounds.center.y, p.z)).x * 1920f;
            foreach (int direction in new[] { 1, -1 })
            {
                yield return Put(direction > 0 ? 9f : 21f, 0f, direction, 0.8f);
                rig.Send(null, direction);
                yield return new WaitForSeconds(0.7f);
                rig.Send();
                yield return VillageRig.Until(() => Mathf.Abs(rig.Body.linearVelocity.x) < 0.01f, 0.5f, "She does not stop");
                float[] before = far.Select(r => At(r.bounds.center)).ToArray();
                float road = At(new Vector3(15f, 0f, 0f)), camera = rig.Camera.transform.position.x, largest = 0f;
                for (float left = 1f; left > 0f; left -= Time.deltaTime)
                {
                    yield return null;
                    float now = rig.Camera.transform.position.x;
                    Assert.GreaterOrEqual((now - camera) * direction, -0.001f, "The camera swings back");
                    camera = now;
                    float moved = At(castle.bounds.center) - before[System.Array.IndexOf(far, castle)];
                    for (int i = 0; i < far.Length; i++)
                        largest = Mathf.Max(largest, Mathf.Abs(At(far[i].bounds.center) - before[i] - moved));
                }
                float slid = Mathf.Abs(At(new Vector3(15f, 0f, 0f)) - road), castleSlid = Mathf.Abs(At(castle.bounds.center) - before[System.Array.IndexOf(far, castle)]);
                Debug.Log($"[Shrine] After the stop the road moves {slid:0} px, the castle {castleSlid:0} px, and the layers of the distance at most {largest:0.0} px against it.");
                Assert.Greater(slid, 60f, "The camera catches up");
                Assert.Less(largest, 4f, "The castle moves against the trees around it");
            }
            rig.Camera.ResetAspect();
        }

        [UnityTest]
        public IEnumerator TheFirstLookLightsTheCandlesOneAfterTheOther()
        {
            yield return rig.Load(VillageRig.Shrine);
            rig.Camera.aspect = 16f / 9f;
            // Passing by does nothing.
            rig.Send(null, 1);
            while (rig.X < ShrineX - 1f)
            {
                yield return null;
                Assert.AreEqual(0f, View.Share);
                AssertVisible($"At {rig.X}");
            }
            rig.Send();
            yield return new WaitForSeconds(0.5f);
            var row = Candles;
            Assert.IsTrue(row.Flames.All(f => !f.activeInHierarchy));
            Assert.AreEqual("Light the candles", Prompt);
            yield return rig.Tap(Key.F);
            int seen = 0;
            for (float left = 5f; row.Lit < 3 || !View.Arrived; left -= Time.deltaTime)
            {
                Assert.Greater(left, 0f, "They do not all burn");
                yield return null;
                Assert.That(row.Lit - seen, Is.InRange(0, 1), "One after the other");
                seen = row.Lit;
                Assert.AreEqual(seen, row.Flames.Count(f => f.activeInHierarchy));
            }
            foreach (var flame in row.Flames)
            {
                Vector3 at = rig.Camera.WorldToViewportPoint(flame.GetComponentInChildren<Light>().transform.position);
                Assert.That(at.x, Is.InRange(0.3f, 0.7f), flame.name);
                Assert.That(at.y, Is.InRange(0.25f, 0.75f), flame.name);
                // She stands before the shrine, and its flames burn over her head.
                Assert.Greater(at.y, rig.Camera.WorldToViewportPoint(new Vector3(rig.X, Feet + 1.7f)).y);
            }
            yield return rig.Tap(Key.F);
            yield return VillageRig.Until(() => View.Share <= 0f, 2f, "The camera does not come back");
            Assert.AreEqual("Look at the shrine", Prompt, "They burn already");
            Assert.AreEqual(3, row.Flames.Count(f => f.activeInHierarchy));
            rig.Camera.ResetAspect();

            // Another visit finds them out again.
            yield return rig.Tap(Key.R);
            yield return new WaitForSeconds(0.3f);
            yield return rig.Find();
            Assert.AreEqual(0, Candles.Lit);
        }

        [UnityTest]
        public IEnumerator WhoeverLeavesAtOnceStillFindsTheCandlesBurning()
        {
            yield return rig.Load(VillageRig.Shrine);
            rig.AddPad();
            yield return Put(ShrineX + 1f, 0f, -1);
            yield return rig.TapB();
            Assert.IsTrue(View.Reveal);
            yield return new WaitForSeconds(0.3f);
            yield return rig.TapB();
            Assert.IsFalse(View.Reveal);
            Assert.IsFalse(rig.Motor.Dashing);
            yield return VillageRig.Until(() => Candles.Lit == 3, 3f, "They do not burn");
            Assert.IsFalse(rig.Motor.InputLocked);
        }
    }
}
