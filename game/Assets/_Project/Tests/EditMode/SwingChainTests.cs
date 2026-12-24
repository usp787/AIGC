using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AIGC.Tests
{
    /// <summary>Rules of the swinging chains behind the mantle and the ponytail, without a scene.</summary>
    public class SwingChainTests
    {
        private const float Run = 7.2f, Back = 5f, Leg = 4f;
        private static readonly SwingChain.Feel Feel = new()
            { Drag = 0.24f, First = 1.75f, Last = 1.25f, Damping = 0.5f, FirstLift = 62f, LastLift = 112f, Flutter = 7f };

        private readonly List<GameObject> made = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in made)
                Object.DestroyImmediate(go);
            made.Clear();
        }

        private SwingChain Make(out Transform[] joints, in SwingChain.Feel feel)
        {
            var root = new GameObject("Root");
            made.Add(root);
            var parent = root.transform;
            for (int i = 1; i <= 5; i++)
            {
                var link = new GameObject($"Cloth.{i}").transform;
                link.SetParent(parent, false);
                link.localPosition = new Vector3(0f, i == 1 ? 0f : -0.13f, 0f);
                parent = link;
            }
            var map = RigMath.Index(root.transform);
            joints = Enumerable.Range(1, 5).Select(i => map[$"Cloth.{i}"]).ToArray();
            return new SwingChain(Enumerable.Range(1, 5).Select(i => new RigJoint(map, $"Cloth.{i}")).ToArray(), feel);
        }

        private SwingChain Make() => Make(out _, Feel);

        private static void Advance(SwingChain chain, Vector2 velocity, float seconds, int rate = 60, float back = Back, float leg = Leg)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds * rate); i++)
                chain.Step(velocity, back, leg, 1f / rate);
        }

        [Test]
        public void RunningSweepsItBackAndStoppingLetsItHangAgain()
        {
            var chain = Make();
            Advance(chain, Vector2.zero, 0.5f);
            Assert.That(chain[4], Is.InRange(-4f, Leg), "Hangs at rest");

            Advance(chain, new Vector2(Run, 0f), 1.5f);
            Assert.That(chain[0], Is.InRange(-66f, -40f), "The first link streams behind");
            Assert.Less(chain[4], chain[0], "The free end lifts higher than the shoulders");

            // It overshoots toward the back, which stops it, and comes to rest.
            Advance(chain, Vector2.zero, 0.12f);
            Assert.Less(chain[4], -25f, "The end is still in the air just after the stop");
            Advance(chain, Vector2.zero, 1.6f);
            for (int i = 0; i < chain.Count; i++)
                Assert.That(chain[i], Is.InRange(-5f, Back), $"Link {i} hangs again");
        }

        [Test]
        public void TheEndFollowsLaterThanTheFirstLink()
        {
            var chain = Make();
            int First(int link)
            {
                for (int f = 0; f < 120; f++)
                {
                    chain.Step(new Vector2(Run, 0f), Back, Leg, 1f / 60f);
                    if (chain[link] < -30f)
                        return f;
                }
                return 120;
            }
            int first = First(0);
            chain = Make();
            int last = First(4);
            Assert.Greater(last, first, "The swing travels down the chain");
            Assert.Less(last, 40, "And still arrives soon");
        }

        [Test]
        public void AFallLiftsItAndAJumpPressesItDown()
        {
            var falling = Make();
            Advance(falling, new Vector2(0f, -12f), 0.7f);
            Assert.Less(falling[4], -85f, "A fall lifts the free end above the horizontal");
            Assert.GreaterOrEqual(falling[0], -Feel.FirstLift - Feel.Flutter * 2f, "The shoulders hold the first link");

            var rising = Make();
            Advance(rising, new Vector2(0f, 10f), 0.4f);
            Assert.That(rising[4], Is.InRange(-25f, Leg), "A jump presses it down");
        }

        [TestCase(-20f, -45f)]
        [TestCase(5f, 40f)]
        public void NothingPassesThroughTheBackOrTheTrailingLeg(float back, float leg)
        {
            // Pushed forward by the wind, as when she is knocked back.
            var chain = Make();
            for (int i = 0; i < 240; i++)
            {
                float speed = i % 60 < 30 ? -9f : 8f;
                chain.Step(new Vector2(speed, 3f * Mathf.Sin(i)), back, leg, 1f / 60f);
                for (int link = 0; link < chain.Count; link++)
                    Assert.LessOrEqual(chain[link], (link >= 3 ? Mathf.Min(back, leg) : back) + 1e-3f, $"Link {link}, frame {i}");
            }
        }

        [Test]
        public void EveryFrameRateSwingsAlike()
        {
            // Ripples run on their own clock, so compare without them.
            var calm = Feel;
            calm.Flutter = 1.2f;
            float[] At(int rate)
            {
                var chain = Make(out _, calm);
                Advance(chain, new Vector2(Run, 0f), 0.4f, rate);
                Advance(chain, Vector2.zero, 0.2f, rate);
                return Enumerable.Range(0, chain.Count).Select(i => chain[i]).ToArray();
            }
            var reference = At(240);
            foreach (int rate in new[] { 30, 60, 120 })
            {
                var other = At(rate);
                for (int i = 0; i < reference.Length; i++)
                    Assert.AreEqual(reference[i], other[i], 3f, $"Link {i} at {rate} frames per second");
            }

            var slow = Make();
            slow.Step(new Vector2(Run, -12f), Back, Leg, 0.5f);
            Assert.IsTrue(Enumerable.Range(0, slow.Count).All(i => !float.IsNaN(slow[i]) && Mathf.Abs(slow[i]) < 180f), "One long frame stays sane");
        }

        [Test]
        public void TurningAroundDropsItTowardTheBody()
        {
            var chain = Make();
            Advance(chain, new Vector2(Run, 0f), 1f);
            float before = chain[4];
            chain.Turn();
            chain.Step(Vector2.zero, Back, Leg, 1f / 240f);
            Assert.Greater(chain[4], before * 0.6f, "Much closer to the body");
            Assert.Less(chain[4], 0f, "But still behind her");
        }

        [Test]
        public void JointsShowTheAbsoluteAngles()
        {
            var chain = Make(out var joints, Feel);
            Advance(chain, new Vector2(Run, 0f), 0.6f);
            const float spine = -25f;
            joints[0].parent.localRotation = Quaternion.Euler(0f, 0f, spine);
            chain.Pose(spine);
            for (int i = 0; i < joints.Length; i++)
                Assert.AreEqual(0f, Mathf.DeltaAngle(chain[i], joints[i].eulerAngles.z), 0.05f, $"Link {i}");
            Assert.Less(joints[4].position.x, joints[0].position.x - 0.3f, "The chain streams toward -X, behind her");
        }

        [Test]
        public void AThrowLiftsItOnceAndItFallsBack()
        {
            var chain = Make();
            Advance(chain, Vector2.zero, 1f);
            float rest = chain[4];
            chain.Throw(-500f);
            float highest = 0f;
            for (int i = 0; i < 24; i++)
            {
                Advance(chain, Vector2.zero, 1f / 60f);
                highest = Mathf.Min(highest, chain[4]);
            }
            Assert.Less(highest, rest - 25f);
            Advance(chain, Vector2.zero, 3f);
            Assert.AreEqual(rest, chain[4], 3f);
        }

        [Test]
        public void ATwistGrowsTowardTheFreeEnd()
        {
            var chain = Make(out var joints, Feel);
            chain.Pose(0f, 30f);
            for (int i = 0; i < joints.Length; i++)
                Assert.AreEqual(6f * (i + 1), joints[i].eulerAngles.y, 0.05f, $"Link {i}");
            chain.Pose(0f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, joints[4].eulerAngles.y), 0.01f, "And goes away without one");
        }
    }
}
