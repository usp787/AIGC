using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AIGC.Tests
{
    /// <summary>
    /// Phase 3A forest encounter: the Phase 2 rules with the hunter and goblin blockouts. Checks the layout,
    /// the poses that must read before damage, and retry.
    /// </summary>
#if UNITY_EDITOR
    [PrebuildSetup(typeof(AstraTestScene)), PostBuildCleanup(typeof(AstraTestScene))]
#endif
    public class ForestEncounterTests
    {
        private const float LedgeTop = 1.9f;
        private const float ViewHeight = 10.2f;
        private ForestRig rig;

        [UnitySetUp]
        public IEnumerator LoadForest()
        {
            rig = new ForestRig();
            yield return rig.Load();
        }

        [TearDown]
        public void Cleanup() => rig.Unload();

        [UnityTest]
        public IEnumerator SpawnsGroundedOnTheGameplayPlaneWithPhase2Framing()
        {
            Assert.IsTrue(rig.Motor.Grounded, $"Spawn {rig.Body.position}");
            Assert.AreEqual(3f, rig.Body.position.x, 0.05f);
            Assert.AreEqual(0.82f, rig.Body.position.y, 0.05f);
            Assert.IsEmpty(Object.FindObjectsByType<Collider>(FindObjectsInactive.Include), "Gameplay collision is 2D only");

            // The perspective camera keeps the Phase 2 view: 10.2 units tall on the gameplay plane.
            var camera = rig.Camera;
            Assert.IsFalse(camera.orthographic);
            float distance = -camera.transform.position.z / camera.transform.forward.z;
            float height = 2f * distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Assert.AreEqual(ViewHeight, height, 0.1f);
            Vector3 feet = camera.WorldToViewportPoint(rig.Body.position + Vector2.down * 0.82f);
            Vector3 head = camera.WorldToViewportPoint(rig.Body.position + Vector2.up * 0.82f);
            Assert.AreEqual(1.64f / ViewHeight, head.y - feet.y, 0.01f, "Collider height in the view");
            Assert.That(feet.y, Is.InRange(0.15f, 0.45f), "The hunter stands in the lower half of the frame");

            yield return null;
            Assert.AreEqual(0f, rig.Hunter.Model.position.z, 0.001f);
        }

        [UnityTest]
        public IEnumerator RunningKeepsTheStanceFootPlantedAndTheModelOnThePlane()
        {
            rig.DefeatBlade();
            var drifts = new List<float>();
            Vector3 lastR = rig.Hunter.RightBoot.position, lastL = rig.Hunter.LeftBoot.position;
            bool plantedR = false, plantedL = false;
            float maxZ = 0f, speed = 0f;
            rig.Send(null, 1);
            yield return ForestRig.Until(() => Mathf.Abs(rig.Body.linearVelocity.x) >= rig.Motor.RunSpeed - 0.01f, 0.5f, "No full speed");
            for (int frame = 0; frame < 60; frame++)
            {
                yield return null;
                Vector3 r = rig.Hunter.RightBoot.position, l = rig.Hunter.LeftBoot.position;
                if (plantedR && rig.Hunter.RightFootPlanted)
                    drifts.Add(Mathf.Abs(r.x - lastR.x));
                if (plantedL && rig.Hunter.LeftFootPlanted)
                    drifts.Add(Mathf.Abs(l.x - lastL.x));
                plantedR = rig.Hunter.RightFootPlanted;
                plantedL = rig.Hunter.LeftFootPlanted;
                lastR = r;
                lastL = l;
                maxZ = Mathf.Max(maxZ, Mathf.Abs(rig.Hunter.Model.position.z));
                speed = Mathf.Abs(rig.Body.linearVelocity.x);
            }
            rig.Send(null);
            Assert.Greater(speed, 7f, "Full run speed");
            Assert.Greater(drifts.Count, 20, "The run should include planted frames");
            // The body covers 0.12 units per frame at full speed. A planted boot should barely move.
            Assert.Less(drifts.Max(), 0.02f, $"Stance foot slide, mean {drifts.Average():0.0000}");
            Assert.Less(drifts.Average(), 0.006f, "Mean stance foot slide");
            Assert.Less(maxZ, 0.001f, "Depth drift");

            // Turning keeps the weapon side toward the camera.
            rig.Send(null, -1);
            yield return new WaitForSeconds(0.4f);
            rig.Send(null);
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(-1, rig.Motor.Facing);
            Assert.Less(rig.Hunter.SaberTip.position.z, rig.Hunter.Model.position.z + 0.05f, "Saber on the camera side");
        }

        [UnityTest]
        public IEnumerator CrestLiftsWhileRunningAndSettlesAtRest()
        {
            rig.DefeatBlade();
            Assert.IsTrue(RigMath.Index(rig.Hunter.Model).TryGetValue("Crest", out var crest), "The knight's helmet has a crest");
            Assert.AreEqual(rig.Hunter.Headwear, crest.parent, "The crest rides on the helmet");
            float Bend() => Mathf.DeltaAngle(0f, crest.localEulerAngles.z);
            yield return new WaitForSeconds(0.6f);
            float rest = Bend();
            rig.Send(null, 1);
            yield return new WaitForSeconds(0.7f);
            float running = Bend();
            rig.Send(null);
            yield return new WaitForSeconds(1.5f);
            // Negative bends lift the plume's tail.
            Assert.Less(running, rest - 8f, $"Running should lift the plume: rest {rest:0.0}, running {running:0.0}");
            Assert.AreEqual(rest, Bend(), 3f, "The plume settles after stopping");
        }

        [UnityTest]
        public IEnumerator DuelistLookRunsAndStrikesLikeTheKnightAndSwitchesBack()
        {
            rig.DefeatBlade();
            rig.DefeatArcher();
            var looks = HunterLook.Instance;
            Assert.IsNotNull(looks, "The forest hunter offers looks");
            Assert.AreEqual(ForestRig.DefaultLook, looks.Current);
            var knight = rig.Hunter.Model;
            yield return new WaitForSeconds(0.3f);
            float knightBoot = rig.Hunter.RightBoot.position.y;

            Assert.IsTrue(looks.Select("Duelist (Opus)"));
            yield return new WaitForSeconds(0.3f);
            var duelist = rig.Hunter.Model;
            Assert.AreNotSame(knight, duelist);
            Assert.IsFalse(knight.gameObject.activeInHierarchy, "Only one look shows");
            Assert.IsTrue(duelist.gameObject.activeInHierarchy);
            Assert.IsTrue(rig.Hunter.RightBoot.IsChildOf(duelist) && rig.Hunter.SaberTip.IsChildOf(duelist), "The poser drives the duelist");
            Assert.IsTrue(rig.Hunter.Trail.transform.IsChildOf(duelist), "The duelist has her own blade trail");
            Assert.AreEqual(knightBoot, rig.Hunter.RightBoot.position.y, 0.01f, "Both looks stand on the same ground line");
            var joints = RigMath.Index(duelist);
            Quaternion featherRest = joints["Feather"].localRotation, tailRest = joints["Ponytail"].localRotation;

            // Running keeps the stance boot planted and swings the feather and ponytail.
            var drifts = new List<float>();
            Vector3 last = rig.Hunter.RightBoot.position;
            bool planted = false;
            rig.Send(null, 1);
            yield return ForestRig.Until(() => Mathf.Abs(rig.Body.linearVelocity.x) >= rig.Motor.RunSpeed - 0.01f, 0.5f, "No full speed");
            for (int frame = 0; frame < 45; frame++)
            {
                yield return null;
                var boot = rig.Hunter.RightBoot.position;
                if (planted && rig.Hunter.RightFootPlanted)
                    drifts.Add(Mathf.Abs(boot.x - last.x));
                planted = rig.Hunter.RightFootPlanted;
                last = boot;
            }
            Assert.Greater(Quaternion.Angle(featherRest, joints["Feather"].localRotation), 5f, "The feather sweeps back");
            Assert.Greater(Quaternion.Angle(tailRest, joints["Ponytail"].localRotation), 10f, "The ponytail swings back");
            rig.Send(null);
            Assert.Greater(drifts.Count, 8, "The run should include planted frames");
            Assert.Less(drifts.Max(), 0.02f, "Stance boot slide");
            yield return new WaitForSeconds(0.4f);

            // The first strike sweeps the saber through the front, as the knight's does.
            yield return rig.Tap(Press.Attack);
            yield return ForestRig.Until(() => rig.Player.Chain.Phase == StrikePhase.Active, 0.4f, "Strike not active");
            float reach = float.NegativeInfinity;
            for (int frames = 0; frames < 2 || rig.Player.Chain.Phase == StrikePhase.Active; frames++)
            {
                yield return null;
                reach = Mathf.Max(reach, (rig.Hunter.SaberTip.position.x - rig.Body.position.x) * rig.Motor.Facing);
            }
            Assert.Greater(reach, 0.6f, "The saber sweeps through the front during the active window");
            yield return ForestRig.Until(() => rig.Player.Chain.Idle, 1.5f, "Strike did not finish");

            looks.Cycle();
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(ForestRig.DefaultLook, looks.Current);
            Assert.AreSame(knight, rig.Hunter.Model);
            Assert.IsFalse(duelist.gameObject.activeInHierarchy);
            Assert.AreEqual(knightBoot, rig.Hunter.RightBoot.position.y, 0.01f, "The knight stands as before");
        }

        [UnityTest]
        public IEnumerator PauseMenuSwitchesTheHunterLookAndStaysOpen()
        {
            var menu = PauseMenu.Instance;
            Assert.IsNotNull(menu);
            var looks = HunterLook.Instance;
            var knight = rig.Hunter.Model;
            menu.Open();
            try
            {
                menu.Choose(PauseMenu.Option.Hunter);
                yield return null;
                yield return null;
                Assert.IsTrue(menu.IsOpen, "Switching looks keeps the menu open");
                Assert.AreEqual("Duelist (Opus)", looks.Current);
                Assert.AreNotSame(knight, rig.Hunter.Model);
                Assert.IsTrue(rig.Hunter.Model.gameObject.activeInHierarchy, "The duelist shows behind the paused menu");
                menu.Choose(PauseMenu.Option.Hunter);
                yield return null;
                yield return null;
                Assert.AreEqual(ForestRig.DefaultLook, looks.Current);
                Assert.AreSame(knight, rig.Hunter.Model);
            }
            finally
            {
                menu.Close();
            }
        }

        [UnityTest]
        public IEnumerator LedgeIsReachableWithOneJump()
        {
            rig.DefeatBlade();
            rig.DefeatArcher();
            yield return rig.StandAt(24.2f, 1, 0.2f);
            rig.Send(Press.Jump, 1);
            yield return ForestRig.Until(() => !rig.Motor.Grounded, 0.3f, "No take-off");
            float landed = -1f;
            yield return ForestRig.Until(() => rig.Motor.Grounded && rig.Body.position.y > LedgeTop, 1.5f,
                $"Did not land on the ledge, at {rig.Body.position}");
            landed = rig.Body.position.x;
            rig.Send(null);
            Assert.AreEqual(LedgeTop + 0.82f, rig.Body.position.y, 0.05f);
            Assert.Greater(landed, 26.5f);
            Assert.Less(Mathf.Abs(rig.Hunter.Model.position.z), 0.001f);
        }

        [UnityTest]
        public IEnumerator ThreeStrikesHitTheMeleeGoblinWithTheSaberInFront()
        {
            rig.DefeatArcher();
            rig.Player.Health.Shield(30f);
            var blade = rig.Blade;
            yield return rig.StandAt(blade.transform.position.x - 1.05f, 1, 0.05f);
            var strikes = new List<int>();
            var saberAhead = new List<float>();
            rig.Player.StrikeStarted += strikes.Add;
            int hitsBefore = blade.Health.HitsTaken;
            for (int i = 0; i < 3; i++)
            {
                yield return rig.Tap(Press.Attack);
                yield return ForestRig.Until(() => rig.Player.Chain.Phase == StrikePhase.Active, 0.4f, $"Strike {i} not active");
                // The poses run a frame behind the chain, so sample through the active window and one frame after.
                float reach = float.NegativeInfinity;
                for (int frames = 0; frames < 2 || rig.Player.Chain.Phase == StrikePhase.Active; frames++)
                {
                    yield return null;
                    reach = Mathf.Max(reach, (rig.Hunter.SaberTip.position.x - rig.Body.position.x) * rig.Motor.Facing);
                }
                saberAhead.Add(reach);
            }
            yield return ForestRig.Until(() => rig.Player.Chain.Idle, 1.5f, "Chain did not finish");
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, strikes);
            Assert.AreEqual(3, blade.Health.HitsTaken - hitsBefore, "Each strike hits once");
            Assert.AreEqual(blade.Health.Max - 4, blade.Health.Current, "Damage 1 + 1 + 2");
            foreach (float ahead in saberAhead)
                Assert.Greater(ahead, 0.6f, "The saber sweeps through the front during the active window");
        }

        [UnityTest]
        public IEnumerator CleaverRisesBeforeTheSwingAndADodgeAvoidsIt()
        {
            rig.DefeatArcher();
            var blade = rig.Blade;
            var pose = rig.BladePose;
            yield return rig.StandAt(blade.transform.position.x - 2.4f, 1, 0.05f);
            yield return ForestRig.Until(() => blade.Current == Pursuer.State.Windup, 3f, "No windup");
            float startRaise = pose.Raise;
            float raised = 0f;
            bool cleaverAboveHead = false;
            bool dodged = false;
            var health = rig.Player.Health;
            while (blade.Current == Pursuer.State.Windup)
            {
                raised = pose.Raise;
                cleaverAboveHead = pose.CleaverTip.position.y > pose.HeadJoint.position.y;
                if (!dodged && blade.StateTime >= blade.WindupSeconds - 0.14f)
                {
                    rig.Send(Press.Dodge, 1);
                    dodged = true;
                }
                yield return null;
                rig.Send(null);
            }
            Assert.Less(startRaise, 0.5f, "The lift starts low");
            Assert.Greater(raised, 0.9f, "The cleaver is fully raised before the swing");
            Assert.IsTrue(cleaverAboveHead, "The raised cleaver clears the head");
            yield return ForestRig.Until(() => blade.Current != Pursuer.State.Swing, 0.5f, "Swing stuck");
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(0, health.HitsTaken, "The dodge passes through the swing");
            Assert.Greater(rig.Body.position.x, blade.transform.position.x, "The hunter ends behind the goblin");
        }

        [UnityTest]
        public IEnumerator UndodgedSwingHitsOnceAndPlaysTheHurtPose()
        {
            rig.DefeatArcher();
            var blade = rig.Blade;
            yield return rig.StandAt(blade.transform.position.x - 1.4f, 1, 0.05f);
            var health = rig.Player.Health;
            yield return ForestRig.Until(() => health.HitsTaken > 0, 3f, "The swing never hit");
            Assert.AreEqual(health.Max - 1, health.Current);
            yield return null;
            Assert.IsTrue(rig.Player.Stunned);
            Assert.Less(Mathf.Abs(rig.Hunter.Model.position.z), 0.001f);
        }

        [UnityTest]
        public IEnumerator ArcherDrawsFullyBeforeReleaseAndAimsAtTheHunter()
        {
            rig.DefeatBlade();
            rig.Player.Health.Shield(30f);
            var archer = rig.Archer;
            var pose = rig.ArcherPose;
            var shots = new List<Projectile>();
            float drawAtRelease = -1f;
            bool nockedAtRelease = false;
            archer.Fired += shot =>
            {
                shots.Add(shot);
                drawAtRelease = pose.Draw;
                nockedAtRelease = pose.ArrowNocked;
            };
            yield return rig.StandAt(23.5f, 1, 0.05f);
            yield return ForestRig.Until(() => archer.Current == Sentry.State.Aim, 1f, "The archer did not engage");
            float firstDraw = pose.Draw;
            yield return ForestRig.Until(() => archer.Current == Sentry.State.Aim && archer.StateTime > archer.AimSeconds * 0.6f, 1f, "Aim");
            Assert.IsTrue(pose.ArrowNocked, "An arrow is nocked while drawing");
            yield return ForestRig.Until(() => shots.Count == 1, 2f, "No release");
            Assert.Less(firstDraw, 0.2f, "The draw starts slack");
            Assert.Greater(drawAtRelease, 0.9f, "The string is fully drawn at release");
            Assert.IsTrue(nockedAtRelease);
            yield return null;
            Assert.IsFalse(pose.ArrowNocked, "The nocked arrow leaves the string on release");
            var velocity = shots[0].Velocity;
            Assert.Less(velocity.x, 0f);
            Assert.Less(velocity.y, 0f, "Aimed down from the ledge");
            Vector2 toHunter = (rig.Body.position - (Vector2)shots[0].transform.position).normalized;
            Assert.Greater(Vector2.Dot(velocity.normalized, toHunter), 0.97f, "Aimed at the hunter");
        }

        [UnityTest]
        public IEnumerator ArrowsAreSlowerAndRarerThanThePhase2Sentry()
        {
            rig.DefeatBlade();
            rig.Player.Health.Shield(30f);
            var releases = new List<float>();
            var shots = new List<Projectile>();
            rig.Archer.Fired += shot =>
            {
                releases.Add(Time.fixedTime);
                shots.Add(shot);
            };
            yield return rig.StandAt(23.5f, 1, 0.05f);
            yield return ForestRig.Until(() => releases.Count == 2, 5f, "Fewer than two shots");
            // The Phase 2 sentry fires at 7 units/s every 2 s.
            Assert.AreEqual(4.5f, shots[0].Velocity.magnitude, 0.01f, "Arrow speed");
            Assert.GreaterOrEqual(releases[1] - releases[0], 3.2f, "Draw 0.75 s plus 2.5 s between shots");
        }

        [UnityTest]
        public IEnumerator FinisherKnocksTheArcherBackAndCancelsItsDraw()
        {
            rig.DefeatBlade();
            rig.Player.Health.Shield(30f);
            var archer = rig.Archer;
            // The full chain deals 4, the archer's whole health. Keep it standing to see the stagger.
            archer.Health.Immortal = true;
            int shots = 0;
            archer.Fired += _ => shots++;
            yield return rig.StandOnLedge(archer.transform.position.x - 1f, 1);
            // Start the chain as a fresh draw begins, so the finisher lands before the release.
            yield return ForestRig.Until(() => archer.Current == Sentry.State.Cooldown, 1.5f, "No first shot");
            yield return ForestRig.Until(() => archer.Current == Sentry.State.Aim, archer.CooldownSeconds + 0.5f, "No second draw");
            int shotsBefore = shots;
            float startX = archer.transform.position.x;
            yield return rig.Chain();
            yield return ForestRig.Until(() => archer.Current == Sentry.State.Stagger, 0.3f, "The finisher did not stagger the archer");
            float lift = 0f, farthest = startX;
            bool arrowHeld = false;
            while (archer.Current == Sentry.State.Stagger)
            {
                lift = Mathf.Max(lift, archer.Lift);
                farthest = Mathf.Max(farthest, archer.transform.position.x);
                arrowHeld |= rig.ArcherPose.ArrowNocked;
                yield return null;
            }
            Assert.AreEqual(shotsBefore, shots, "The draw in progress is cancelled and no shot fires during the stagger");
            Assert.Greater(farthest - startX, 1.5f, "Knocked back along the ledge");
            Assert.LessOrEqual(farthest, archer.Leash.y + 0.001f, "Stays on the ledge");
            Assert.Greater(lift, 0.1f, "Knocked into a hop");
            Assert.IsFalse(arrowHeld, "The nocked arrow is lost while staggered");
            Assert.AreEqual(-1, archer.Facing, "Faces the hunter");
            yield return ForestRig.Until(() => archer.Current == Sentry.State.Aim, 0.1f, "Draws again after the stagger");
            Assert.AreEqual(1.9f, archer.transform.position.y, 0.01f, "Back on the ledge");
        }

        [UnityTest]
        public IEnumerator LethalFinisherLaunchesTheArcher()
        {
            rig.DefeatBlade();
            rig.Player.Health.Shield(30f);
            var archer = rig.Archer;
            yield return rig.StandOnLedge(archer.transform.position.x - 1f, 1);
            float startX = archer.transform.position.x;
            yield return rig.Chain();
            yield return ForestRig.Until(() => archer.Current == Sentry.State.Defeated, 0.3f, "The chain did not defeat the archer");
            float lift = 0f;
            for (float t = 0f; t < 0.6f && archer.gameObject.activeSelf; t += Time.deltaTime)
            {
                lift = Mathf.Max(lift, archer.Lift);
                yield return null;
            }
            Assert.Greater(archer.transform.position.x - startX, 1.5f, "The killing finisher still knocks it back");
            Assert.Greater(lift, 0.1f);
        }

        [UnityTest]
        public IEnumerator DefeatAndRetryResetSpawnCameraAndEnemies()
        {
            Vector3 bladeStart = rig.Blade.transform.position, archerStart = rig.Archer.transform.position;
            Vector3 cameraStart = rig.Camera.transform.position;
            yield return rig.StandAt(18f, 1, 0.6f);
            Assert.IsTrue(rig.Encounter.Engaged);
            rig.Archer.Health.TryDamage(new HitInfo(1, Vector2.zero));
            var oldRoom = rig.Room;
            rig.Player.Health.TryDamage(new HitInfo(rig.Player.Health.Max, Vector2.zero));
            Assert.IsTrue(rig.Room.PlayerDefeated);
            yield return ForestRig.Until(() => oldRoom == null, oldRoom.RetryDelay + 1f, "No automatic retry");
            yield return rig.Find();
            AssertFresh(bladeStart, archerStart, cameraStart);

            yield return rig.StandAt(22f, 1, 0.6f);
            oldRoom = rig.Room;
            yield return rig.Tap(Press.Retry);
            yield return ForestRig.Until(() => oldRoom == null, 1f, "R did not retry");
            yield return rig.Find();
            AssertFresh(bladeStart, archerStart, cameraStart);
        }

        [UnityTest]
        public IEnumerator ClearingTheRoadLightsTheExitLantern()
        {
            Assert.AreEqual(rig.Room.TrainingHint, rig.Room.Objective);
            Assert.IsTrue(rig.Room.ExitWaiting.activeSelf);
            Assert.IsFalse(rig.Room.ExitReached.activeSelf);
            yield return rig.StandAt(12f, 1, 0.2f);
            Assert.IsTrue(rig.Encounter.Engaged);
            StringAssert.StartsWith(rig.Encounter.Title, rig.Room.Objective);
            rig.DefeatBlade();
            rig.DefeatArcher();
            yield return ForestRig.Until(() => rig.Room.Completed, 0.5f, "The road did not clear");
            Assert.IsTrue(rig.Room.ExitReached.activeSelf);
            Assert.IsFalse(rig.Room.ExitWaiting.activeSelf);
            Assert.AreEqual(rig.Room.ClearedHint, rig.Room.Objective);
        }

        private void AssertFresh(Vector3 bladeStart, Vector3 archerStart, Vector3 cameraStart)
        {
            Assert.IsTrue(rig.Motor.Grounded);
            Assert.AreEqual(3f, rig.Body.position.x, 0.05f, "Spawn");
            Assert.AreEqual(rig.Player.Health.Max, rig.Player.Health.Current);
            Assert.IsFalse(rig.Encounter.Engaged);
            Assert.IsNull(Object.FindAnyObjectByType<Projectile>());
            Assert.AreEqual(rig.Blade.Health.Max, rig.Blade.Health.Current);
            Assert.AreEqual(rig.Archer.Health.Max, rig.Archer.Health.Current);
            Assert.Less(Vector2.Distance(bladeStart, rig.Blade.transform.position), 0.05f);
            Assert.Less(Vector2.Distance(archerStart, rig.Archer.transform.position), 0.05f);
            Assert.Less(Vector3.Distance(cameraStart, rig.Camera.transform.position), 0.1f, "Camera back at the spawn framing");
            Assert.AreEqual(Pursuer.State.Idle, rig.Blade.Current);
            Assert.AreEqual(Sentry.State.Idle, rig.Archer.Current);
        }

        [Test]
        public void ForegroundNeverCoversTheFeetLineInTheFightingSpan()
        {
            // Lowest camera: the hunter on the road. The confiner keeps the camera between these X values at 16:9.
            // Anything in front of the plane that projects above the feet line inside the fighting span hides
            // landings and footwork.
            const float cameraY = 0.82f + 2.9f, cameraZ = -20f, cameraMinX = 9.07f, cameraMaxX = 30.93f;
            foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (renderer.GetComponentInParent<Health>() != null)
                    continue;
                var b = renderer.bounds;
                if (b.max.z > -0.6f || b.min.z < cameraZ + 1f)
                    continue;
                float k = -cameraZ / (b.min.z - cameraZ);
                float projectedTop = cameraY + (b.max.y - cameraY) * k;
                float minX = cameraMaxX * (1f - k) + b.min.x * k, maxX = cameraMinX * (1f - k) + b.max.x * k;
                float surface = b.min.x > 26f ? LedgeTop : 0f;
                if (projectedTop < surface + 0.08f)
                    continue;
                // Tall foreground trunks are allowed outside the fighting span only.
                Assert.That(maxX < 9.5f || minX > 40.5f,
                    $"{renderer.name} at {b.center} covers the feet line ({projectedTop:0.00}, x {minX:0.0} to {maxX:0.0})");
            }
        }
    }
}
