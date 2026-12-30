using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace AIGC.Tests
{
    /// <summary>
    /// The room of the fallen trees: every gap can be crossed as intended, a fall costs time and no health, the low path
    /// leads back up, the hollow under the road opens for the player, and the passage to the forest road works both ways.
    /// </summary>
#if UNITY_EDITOR
    [PrebuildSetup(typeof(VillageTestScenes)), PostBuildCleanup(typeof(VillageTestScenes))]
#endif
    public class FallenTreesTests
    {
        private const float HalfHeight = 0.82f, LowPath = -2.6f, FirstTop = 0.5f, SecondTop = 1f, FarTop = 1f;
        private readonly VillageRig rig = new();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return rig.Load(VillageRig.FallenTrees);
        }

        [TearDown]
        public void TearDown() => rig.Unload();

        private float Feet => rig.Body.position.y - HalfHeight;

        private IEnumerator Stand(float x, float ground, int facing = 1)
        {
            rig.Send();
            rig.Motor.Warp(new Vector2(x, ground + HalfHeight + 0.02f));
            rig.Motor.Face(facing);
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(rig.Motor.Grounded, $"Nothing to stand on at {x}");
            Assert.AreEqual(ground, Feet, 0.05f, $"Height of the ground at {x}");
        }

        /// <summary>Runs, jumps at the lip and lands. The dodge comes at the top of the jump.</summary>
        private IEnumerator Leap(float lip, int direction, bool dodge)
        {
            rig.Send(null, direction);
            yield return VillageRig.Until(() => (lip - rig.X) * direction < 0.15f, 3f, $"Did not reach the lip at {lip}");
            yield return Jump(direction);
            if (dodge)
            {
                yield return VillageRig.Until(() => rig.Body.linearVelocity.y < 1f, 1f, "No apex");
                yield return rig.Tap(Key.K, direction);
            }
            yield return VillageRig.Until(() => rig.Motor.Grounded, 2f, "Never landed");
            rig.Send();
            yield return null;
        }

        // The body leaves the ground in the next physics step, which may be a frame or two after the key.
        private IEnumerator Jump(int direction)
        {
            yield return rig.Tap(Key.Space, direction);
            yield return VillageRig.Until(() => rig.Body.linearVelocity.y > 5f, 0.15f, $"No jump at {rig.Body.position}");
        }

        [UnityTest]
        public IEnumerator JumpsCrossTheFirstTwoGapsAndTheWidestAsksForADodge()
        {
            Assert.AreEqual(3.4f, rig.X, 0.1f);
            StringAssert.Contains("dodge", rig.Room.Objective);
            yield return Stand(6f, 0f);
            yield return Leap(9f, 1, false);
            Assert.AreEqual(FirstTop, Feet, 0.05f, "On the first trunk");
            yield return Stand(13.5f, FirstTop);
            yield return Leap(17f, 1, false);
            Assert.AreEqual(SecondTop, Feet, 0.05f, "On the second trunk");
            yield return Stand(22.3f, SecondTop);
            yield return Leap(25.5f, 1, true);
            Assert.AreEqual(FarTop, Feet, 0.05f, "On the far bank");
            Assert.Greater(rig.X, 33f - 0.4f);
            Assert.IsFalse(rig.Room.Encounters[0].Engaged, "There is room to land before the fight");

            yield return Stand(22.3f, SecondTop);
            yield return Leap(25.5f, 1, false);
            Assert.Less(Feet, FarTop - 1f, "A jump alone falls short");

            // And home again.
            yield return Stand(35f, FarTop, -1);
            yield return Leap(33f, -1, true);
            Assert.AreEqual(SecondTop, Feet, 0.05f);
            yield return Stand(23f, SecondTop, -1);
            yield return Leap(21.5f, -1, false);
            Assert.AreEqual(FirstTop, Feet, 0.05f);
            yield return Stand(14f, FirstTop, -1);
            yield return Leap(12f, -1, false);
            Assert.AreEqual(0f, Feet, 0.05f);
        }

        [UnityTest]
        public IEnumerator AFallCostsNoHealthAndTheLowPathLeadsBackUp()
        {
            int health = rig.Player.Health.Current;
            foreach (float gap in new[] { 10.5f, 18.1f, 28f })
            {
                rig.Motor.Warp(new Vector2(gap, 3f));
                yield return new WaitForSeconds(1.2f);
                Assert.AreEqual(LowPath, Feet, 0.05f, $"Falls to the low path at {gap}");
                Assert.AreEqual(gap, rig.X, 0.1f, "Nobody is sent back");
            }
            Assert.AreEqual(health, rig.Player.Health.Current);

            // Under the first trunk to the rock, and from there up to either trunk.
            yield return Stand(9.6f, LowPath);
            rig.Send(null, 1);
            yield return VillageRig.Until(() => rig.X > 18f, 2.5f, "Something blocks the way under the first trunk");
            yield return Climb(19.5f, -0.95f, "the middle rock");
            yield return Climb(22.2f, SecondTop, "the second trunk");
            yield return Stand(19.5f, -0.95f, -1);
            yield return Climb(16.4f, FirstTop, "the first trunk");

            // Under the second trunk to the rock below the far bank.
            yield return Stand(20.8f, LowPath);
            rig.Send(null, 1);
            yield return VillageRig.Until(() => rig.X > 30.4f, 2.5f, "Something blocks the way under the second trunk");
            yield return Climb(32.2f, -0.85f, "the eastern rock");
            yield return Climb(33.8f, FarTop, "the far bank");
            Assert.AreEqual(health, rig.Player.Health.Current);
        }

        /// <summary>Jumps to the side and steers down onto the place.</summary>
        private IEnumerator Climb(float x, float top, string place)
        {
            int direction = x > rig.X ? 1 : -1;
            yield return Jump(direction);
            yield return VillageRig.Until(() => (x - rig.X) * direction < 0.2f, 1f, $"Something blocks the way to {place}");
            rig.Send();
            yield return VillageRig.Until(() => rig.Motor.Grounded, 2f, $"Never landed on the way to {place}");
            Assert.AreEqual(top, Feet, 0.05f, $"Did not reach {place}, landed at {rig.X}");
        }

        [UnityTest]
        public IEnumerator HollowOpensForThePlayerAndItsLanternStaysLit()
        {
            var hollow = Object.FindAnyObjectByType<HiddenRoom>();
            var lantern = Object.FindAnyObjectByType<OldLantern>();
            var cover = hollow.Covers.Single();
            // On the road right above it nothing gives it away.
            yield return Stand(6.5f, 0f);
            Assert.AreEqual(1f, hollow.Cover);
            Assert.IsTrue(cover.enabled);
            Assert.IsNull(Interaction.Current, "The lantern is out of reach through the ceiling");

            yield return Stand(10.4f, LowPath, -1);
            Assert.AreEqual(1f, hollow.Cover);
            rig.Send(null, -1);
            yield return VillageRig.Until(() => Interaction.Current == lantern, 2f, "Did not reach the lantern");
            rig.Send();
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(0f, hollow.Cover);
            Assert.IsFalse(cover.enabled);
            StringAssert.Contains("lantern", InteractionPrompt.Instance.Shown);
            yield return rig.Tap(Key.F);
            Assert.IsTrue(lantern.Burning);
            Assert.IsTrue(lantern.Lit.activeInHierarchy);
            Assert.IsFalse(lantern.Unlit.activeSelf);
            yield return new WaitForSeconds(0.3f);
            Assert.IsNull(Interaction.Current, "It is lit once");

            rig.Send(null, 1);
            yield return VillageRig.Until(() => rig.X > 10.2f, 2f, "Did not come out");
            rig.Send();
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(1f, hollow.Cover);
            Assert.IsTrue(cover.enabled);
            Assert.IsTrue(lantern.Lit.activeInHierarchy, "It goes on burning");
        }

        [UnityTest]
        public IEnumerator GoblinKeepsToTheFarBankAndItsDefeatLightsTheExitLantern()
        {
            var goblin = Object.FindAnyObjectByType<Pursuer>();
            var fight = rig.Room.Encounters.Single();
            // Right below the lip.
            yield return Stand(30.6f, LowPath);
            yield return Stand(32.2f, -0.85f);
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(fight.Engaged, "The fight starts on the bank");
            yield return Stand(36.2f, FarTop);
            Assert.IsTrue(fight.Engaged);
            rig.Player.Health.Immortal = true;
            yield return Stand(28f, LowPath);
            yield return new WaitForSeconds(3f);
            Assert.Greater(goblin.transform.position.x, 34f, "It does not follow over the lip");
            Assert.AreEqual(FarTop + 0.7f, goblin.transform.position.y, 0.05f);

            Assert.IsFalse(rig.Room.ExitReached.activeSelf);
            yield return Stand(35.2f, FarTop);
            goblin.Health.TryDamage(new HitInfo(goblin.Health.Max, Vector2.zero));
            yield return VillageRig.Until(() => rig.Room.Completed, 0.6f, "The fight does not end");
            Assert.IsTrue(rig.Room.ExitReached.activeSelf);
            Assert.IsFalse(rig.Room.ExitWaiting.activeSelf);
        }

        [UnityTest]
        public IEnumerator PassageLeadsToTheForestRoadAndBackWithoutBouncingOrAnAmbush()
        {
            yield return rig.WalkOut(-1);
            yield return rig.Arrive(VillageRig.Forest);
            rig.Send();
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(VillageRig.Forest, rig.Scene);
            Assert.IsFalse(RoomTravel.Busy);
            Assert.AreEqual(-1, rig.Motor.Facing);
            Assert.Greater(rig.X, 33f);
            Assert.AreEqual(1.9f, Feet, 0.05f, "On the ledge");

            // From rest at the entry nobody has noticed her.
            SessionControls.Retry();
            yield return null;
            yield return null;
            yield return rig.Find(1.5f);
            Assert.AreEqual(36.6f, rig.X, 0.1f);
            Assert.IsFalse(rig.Room.Encounters.Single().Engaged, "The archer waits until she comes closer");
            Assert.AreEqual(rig.Player.Health.Max, rig.Player.Health.Current);

            yield return rig.WalkOut(1);
            yield return rig.Arrive(VillageRig.FallenTrees);
            Assert.AreEqual(1, rig.Motor.Facing);
            rig.Send();
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(VillageRig.FallenTrees, rig.Scene);
            Assert.IsFalse(RoomTravel.Busy);
        }

        [UnityTest]
        public IEnumerator WayOutLeavesRoomForAStepBackAndWaitsForTheLanding()
        {
            // One step back from the arrival.
            yield return Stand(2f, 0f, -1);
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(rig.Motor.Leaving || RoomTravel.Busy, "Left at two units from the edge");

            rig.Send(null, -1);
            yield return Jump(-1);
            yield return VillageRig.Until(() => rig.X < 0.8f, 1f, "Did not reach the edge in the air");
            Assert.IsFalse(rig.Motor.Grounded);
            Assert.IsFalse(rig.Motor.Leaving, "Left in mid-air");
            yield return VillageRig.Until(() => rig.Motor.Leaving, 1f, "Did not leave after the landing");
            Assert.IsTrue(rig.Motor.Grounded);
            yield return rig.Arrive(VillageRig.Forest);
        }

        [UnityTest]
        public IEnumerator WayOutToAMissingRoomIsAWall()
        {
            // The room has a second way out, to the east.
            Object.FindObjectsByType<RoomExit>(FindObjectsInactive.Exclude).Single(e => e.Destination == VillageRig.Forest).Destination = "NoSuchRoom";
            rig.Send(null, -1);
            yield return new WaitForSeconds(1.5f);
            Assert.IsFalse(rig.Motor.Leaving || RoomTravel.Busy);
            Assert.That(rig.X, Is.InRange(0.3f, 0.6f), "The wall stops her");
            rig.Send(null, 1);
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(rig.X, 1.5f, "She can walk back");
        }

        [UnityTest]
        public IEnumerator PictureIsFilledAtBothEndsHighAndLow([Values(16f / 10f, 16f / 9f, 21f / 9f)] float aspect)
        {
            rig.Camera.aspect = aspect;
            // The western end is looked at from inside the way out.
            foreach (var exit in Object.FindObjectsByType<RoomExit>(FindObjectsInactive.Exclude))
                exit.enabled = false;
            var layers = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
            Bounds ridges = layers.Single(r => r.name == "Far ridges").bounds, earth = layers.Single(r => r.name == "Low path face").bounds;
            foreach (var (x, ground) in new[] { (0.6f, 0f), (28f, LowPath), (45.3f, FarTop) })
            {
                yield return Stand(x, ground);
                yield return new WaitForSeconds(1.2f);
                yield return rig.Tap(Key.Space);
                for (int i = 0; i < 50; i++)
                {
                    yield return null;
                    foreach (var corner in new[] { Vector2.zero, Vector2.up, Vector2.right, Vector2.one })
                    {
                        var ray = rig.Camera.ViewportPointToRay(corner);
                        Vector3 far = ray.GetPoint((ridges.center.z - ray.origin.z) / ray.direction.z);
                        Assert.That(far.x, Is.InRange(ridges.min.x, ridges.max.x), $"Side of the sky visible at {x}");
                        Assert.Less(far.y, ridges.max.y, $"Top of the sky visible at {x}");
                        if (corner.y > 0.5f)
                            continue;
                        Vector3 near = ray.GetPoint((-1.5f - ray.origin.z) / ray.direction.z);
                        Assert.Greater(near.y, earth.min.y, $"Foot of the earth visible at {x}");
                        Assert.That(near.x, Is.InRange(earth.min.x, earth.max.x), $"Side of the ground visible at {x}");
                    }
                }
            }
            rig.Camera.ResetAspect();
        }
    }
}
