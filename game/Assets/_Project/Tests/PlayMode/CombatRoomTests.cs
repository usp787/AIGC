using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AIGC.Tests
{
    public class CombatRoomTests
    {
        private enum Button { Attack, Dodge, Jump }

        private CombatRoom room;
        private PlayerCombat player;
        private PlayerMotor motor;
        private Rigidbody2D body;
        private TargetDummy dummy;
        private Keyboard keyboard;
        private Gamepad pad;
        private bool useGamepad;
        private float oldDelta;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode oldRouting;
        private InputSettings.BackgroundBehavior oldBackground;
        private bool oldRunInBackground;
#endif

        [UnitySetUp]
        public IEnumerator LoadRoom()
        {
            oldDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            useGamepad = false;
#if UNITY_EDITOR
            // There is no focused Game view in a batch-mode test run.
            oldRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            oldBackground = InputSystem.settings.backgroundBehavior;
            oldRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            keyboard = InputSystem.AddDevice<Keyboard>();
            pad = InputSystem.AddDevice<Gamepad>();
            yield return SceneManager.LoadSceneAsync("CombatRoom");
            yield return FindRoom();
        }

        [TearDown]
        public void Cleanup()
        {
            Time.captureDeltaTime = oldDelta;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = oldRouting;
            InputSystem.settings.backgroundBehavior = oldBackground;
            Application.runInBackground = oldRunInBackground;
#endif
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(pad);
        }

        private IEnumerator FindRoom()
        {
            room = Object.FindAnyObjectByType<CombatRoom>();
            player = room.Player;
            motor = player.Motor;
            body = player.GetComponent<Rigidbody2D>();
            dummy = Object.FindAnyObjectByType<TargetDummy>();
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(motor.Grounded, $"Spawn {body.position}");
            Assert.IsNull(player.GetComponentInChildren<Collider>());
        }

        private void Send(Button? button, int direction = 0)
        {
            if (useGamepad)
            {
                var state = new GamepadState { leftStick = new Vector2(direction, 0f) };
                if (button.HasValue)
                    state = state.WithButton(button switch
                    {
                        Button.Attack => GamepadButton.West,
                        Button.Dodge => GamepadButton.East,
                        _ => GamepadButton.South
                    });
                InputSystem.QueueStateEvent(pad, state);
                return;
            }

            var keys = new List<Key>();
            if (direction != 0)
                keys.Add(direction > 0 ? Key.D : Key.A);
            if (button.HasValue)
                keys.Add(button switch { Button.Attack => Key.J, Button.Dodge => Key.K, _ => Key.Space });
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys.ToArray()));
        }

        private IEnumerator Tap(Button button, int direction = 0)
        {
            Send(button, direction);
            yield return null;
            Send(null);
            yield return null;
        }

        private static IEnumerator Until(Func<bool> condition, float timeout, string message)
        {
            float deadline = Time.time + timeout;
            while (!condition())
            {
                if (Time.time > deadline)
                    Assert.Fail(message);
                yield return null;
            }
        }

        private IEnumerator StandAt(float x, int facing)
        {
            motor.Warp(new Vector2(x, body.position.y));
            motor.Face(facing);
            yield return new WaitForSeconds(0.1f);
        }

        [UnityTest]
        public IEnumerator StartupCapsFrameRateAt60()
        {
            yield return null;
            Assert.AreEqual(60, Application.targetFrameRate);
            Assert.AreEqual(0, QualitySettings.vSyncCount);
            Assert.AreEqual(0.02f, Time.fixedDeltaTime, 0.00001f);
        }

        [UnityTest]
        public IEnumerator StrikeDamagesTargetOncePerSwing([Values(30, 144)] int fps)
        {
            Time.captureDeltaTime = 1f / fps;
            var target = dummy.Health;
            yield return StandAt(dummy.transform.position.x - 1f, 1);
            var strike = player.Strikes[0];

            // Both hurtboxes overlap the hitbox, and the active period spans several physics steps.
            var filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = LayerMask.GetMask("Hurtbox") };
            var overlaps = new List<Collider2D>();
            Physics2D.OverlapBox(player.HitboxCenter(strike), strike.HitboxSize, 0f, filter, overlaps);
            Assert.AreEqual(2, overlaps.Count(c => c.GetComponent<Hurtbox>().Owner == target));
            Assert.GreaterOrEqual(Mathf.RoundToInt(strike.Active / Time.fixedDeltaTime), 3);

            int started = player.Chain.Started;
            yield return Tap(Button.Attack);
            yield return Until(() => player.Chain.Started > started && player.Chain.Idle, 1f, "The strike did not finish");
            Assert.AreEqual(1, target.HitsTaken);
            Assert.AreEqual(target.Max - strike.Damage, target.Current);
        }

        [UnityTest]
        public IEnumerator ChainQueuesOneFollowUpAndFinisherHitsHarder([Values(30, 60, 144)] int fps, [Values] bool gamepad)
        {
            useGamepad = gamepad;
            Time.captureDeltaTime = 1f / fps;
            yield return StandAt(dummy.transform.position.x - 1f, 1);
            var started = new List<int>();
            var hits = new List<HitInfo>();
            player.StrikeStarted += started.Add;
            dummy.Health.Damaged += hits.Add;

            // Mash through the first strike's window. Only one follow-up is queued.
            yield return Tap(Button.Attack);
            yield return Until(() => started.Count == 1 && player.Chain.Phase != StrikePhase.Startup, 0.5f, "First strike");
            while (player.Chain.Index == 0)
                yield return Tap(Button.Attack);
            yield return Until(() => player.Chain.Idle, 1f, "Second strike did not finish");
            CollectionAssert.AreEqual(new[] { 0, 1 }, started);
            Assert.AreEqual(2, hits.Count);

            // After the link timeout, one press per window chains all three strikes.
            yield return new WaitForSeconds(0.4f);
            started.Clear();
            hits.Clear();
            for (int i = 0; i < 3; i++)
            {
                int count = i + 1;
                yield return Tap(Button.Attack);
                yield return Until(() => started.Count == count && player.Chain.Phase != StrikePhase.Startup, 0.6f, $"Strike {count}");
            }
            yield return Until(() => player.Chain.Idle, 1f, "Finisher did not finish");
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, started);
            CollectionAssert.AreEqual(new[] { 1, 1, 2 }, hits.Select(hit => hit.Damage));
            Assert.IsTrue(hits[2].Staggers);
            Assert.Greater(hits[2].Knockback.magnitude, 2f * hits[0].Knockback.magnitude);
            Assert.AreEqual(0, player.Chain.NextIndex, "The chain restarts after the finisher");
        }

        /// <summary>What one physics step looked like after it ran.</summary>
        private struct Step
        {
            public bool Mine, Theirs;
            public float Elapsed, X, TargetX;
            public int Index;
        }

        /// <summary>Presses attack once and records every physics step until the strike is over.</summary>
        private IEnumerator Record(List<Step> steps, Health target)
        {
            var next = new WaitForFixedUpdate();
            bool moves = target.TryGetComponent<Rigidbody2D>(out var targetBody);
            int started = player.Chain.Started;
            Send(Button.Attack);
            yield return null;
            Send(null);
            for (int i = 0; i < 90 && (player.Chain.Started == started || !player.Chain.Idle); i++)
            {
                yield return next;
                Assert.AreEqual(1f, Time.timeScale, "The stop belongs to the two fighters only");
                steps.Add(new Step
                {
                    Mine = player.Frozen, Theirs = target.Frozen, Elapsed = player.Chain.Elapsed, Index = player.Chain.Index,
                    X = body.position.x, TargetX = moves ? targetBody.position.x : target.transform.position.x
                });
            }
        }

        [UnityTest]
        public IEnumerator AStrikeThatLandsStopsBothFightersAndThenLetsGo([Values(30, 60, 144)] int fps)
        {
            Time.captureDeltaTime = 1f / fps;
            var pursuer = room.Encounters[0].Enemies[0].GetComponent<Pursuer>();
            yield return StandAt(pursuer.transform.position.x - 1.2f, 1);
            var steps = new List<Step>();
            yield return Record(steps, pursuer.Health);
            Assert.AreEqual(1, pursuer.Health.HitsTaken);

            // The target stops on the step of the hit and she stops one step later, with the blade on it. They go on together.
            int hit = steps.FindIndex(s => s.Theirs), stop = steps.FindIndex(s => s.Mine);
            Assert.AreEqual(hit + 1, stop);
            Assert.AreEqual(4, steps.Count(s => s.Theirs), "0.06 s and the step before");
            Assert.AreEqual(3, steps.Count(s => s.Mine), "0.06 s");
            Assert.AreEqual(steps.FindLastIndex(s => s.Theirs), steps.FindLastIndex(s => s.Mine));
            foreach (var step in steps.Where(s => s.Mine))
            {
                Assert.AreEqual(player.Strikes[0].Startup + StrikeSpec.Snap, step.Elapsed, 1e-4f, "The strike waits in its contact pose");
                Assert.AreEqual(steps[stop].X, step.X, 1e-3f, "She stands still");
            }
            foreach (var step in steps.Where(s => s.Theirs))
                Assert.AreEqual(steps[hit].TargetX, step.TargetX, 1e-3f, "The target stands still");
            Assert.Greater(steps[^1].TargetX, steps[hit].TargetX + 0.03f, "The knockback follows the stop");
        }

        [UnityTest]
        public IEnumerator TheFinisherStopsLongerAndAMissDoesNotStop()
        {
            var counts = new List<int>();
            yield return StandAt(dummy.transform.position.x - 1f, 1);
            for (int i = 0; i < 3; i++)
            {
                var steps = new List<Step>();
                yield return Record(steps, dummy.Health);
                Assert.AreEqual(i, steps.Max(s => s.Index));
                counts.Add(steps.Count(s => s.Mine));
            }
            CollectionAssert.AreEqual(new[] { 3, 3, 6 }, counts);

            yield return new WaitForSeconds(0.4f);
            yield return StandAt(dummy.transform.position.x - 5f, -1);
            var miss = new List<Step>();
            yield return Record(miss, dummy.Health);
            Assert.AreEqual(3, dummy.Health.HitsTaken);
            Assert.IsFalse(miss.Any(s => s.Mine || s.Theirs), "Nothing stops on a miss");
            Assert.AreEqual(player.Strikes[0].Duration, miss.Count(s => s.Index == 0) * Time.fixedDeltaTime, 0.021f, "A miss keeps its old length");
        }

        [UnityTest]
        public IEnumerator PressesCountDuringTheStopAndADodgeOrAHitEndsIt()
        {
            yield return StandAt(dummy.transform.position.x - 1f, 1);

            // An attack pressed during the stop queues the next strike.
            yield return Tap(Button.Attack);
            yield return Until(() => player.Frozen, 0.3f, "No stop");
            yield return Tap(Button.Attack);
            yield return Until(() => player.Chain.Index == 1, 0.4f, "The press during the stop was lost");
            yield return Until(() => player.Chain.Idle, 1f, "The chain did not end");
            yield return new WaitForSeconds(0.5f);

            // A dodge leaves at once, at full speed.
            yield return Tap(Button.Attack);
            yield return Until(() => player.Frozen, 0.3f, "No stop");
            float x = body.position.x;
            Send(Button.Dodge, -1);
            yield return Until(() => player.Dodge.Moving, 0.05f, "The stop held the dodge back");
            Send(null);
            Assert.IsFalse(player.Frozen);
            Assert.IsTrue(player.Chain.Idle);
            Assert.IsTrue(dummy.Health.Frozen, "The target still stands");
            yield return Until(() => !player.Dodge.Busy, 1f, "Dodge did not end");
            Assert.Less(body.position.x, x - 2.5f, "The dodge covers its distance");

            // So does being hit.
            yield return StandAt(dummy.transform.position.x - 1f, 1);
            yield return new WaitForSeconds(0.4f);
            yield return Tap(Button.Attack);
            yield return Until(() => player.Frozen, 0.3f, "No stop");
            Assert.IsTrue(player.Health.TryDamage(new HitInfo(1, new Vector2(-3f, 2f))));
            Assert.IsFalse(player.Frozen);
            Assert.AreEqual(-3f, body.linearVelocity.x, 1e-3f);
            Assert.Greater(body.gravityScale, 0f);
        }

        [UnityTest]
        public IEnumerator AStopInTheAirKeepsTheJump()
        {
            yield return StandAt(dummy.transform.position.x - 1f, 1);
            float scale = body.gravityScale;
            Send(Button.Attack);
            yield return new WaitForSeconds(0.03f);
            Send(Button.Jump);
            var next = new WaitForFixedUpdate();
            var speeds = new List<(bool held, float vy, float y)>();
            for (int i = 0; i < 16; i++)
            {
                yield return next;
                speeds.Add((player.Frozen, body.linearVelocity.y, body.position.y));
            }
            Send(null);
            int stop = speeds.FindIndex(s => s.held), last = speeds.FindLastIndex(s => s.held);
            Assert.Greater(stop, 0, "The strike did not land");
            Assert.Greater(speeds[stop - 1].vy, 5f, "She was rising");
            Assert.AreEqual(speeds[stop].y, speeds[last].y, 1e-3f, "She hangs in the air");
            Assert.AreEqual(speeds[stop - 1].vy, speeds[last + 1].vy, 1.2f, "And rises on at the same speed");
            Assert.AreEqual(scale, body.gravityScale, 1e-4f);
        }

        [UnityTest]
        public IEnumerator HeldAttackDoesNotRepeatAndInterruptionsResetChain([Values] bool gamepad)
        {
            useGamepad = gamepad;
            int start = player.Chain.Started;
            Send(Button.Attack);
            yield return new WaitForSeconds(1f);
            Send(null);
            yield return null;
            Assert.AreEqual(start + 1, player.Chain.Started, "Holding attack must not repeat");
            Assert.AreEqual(0, player.Chain.NextIndex, "The link timeout resets the chain");

            // Within the link timeout, the next press continues the chain.
            yield return Tap(Button.Attack);
            yield return Until(() => player.Chain.Started == start + 2 && player.Chain.Idle, 1f, "Strike did not finish");
            Assert.AreEqual(1, player.Chain.NextIndex);
            yield return Tap(Button.Attack);
            yield return Until(() => player.Chain.Started == start + 3, 0.5f, "Follow-up did not start");
            Assert.AreEqual(1, player.Chain.Index);

            // A dodge interrupts the strike and resets the chain.
            yield return Tap(Button.Dodge);
            yield return Until(() => player.Dodge.Moving, 0.3f, "Dodge did not start");
            Assert.IsTrue(player.Chain.Idle);
            Assert.AreEqual(0, player.Chain.NextIndex);
            yield return Until(() => !player.Dodge.Busy, 1f, "Dodge did not recover");

            // So does taking a hit.
            yield return Tap(Button.Attack);
            yield return Until(() => !player.Chain.Idle, 0.3f, "Strike did not start");
            Assert.IsTrue(player.Health.TryDamage(new HitInfo(1, new Vector2(-3f, 2f))));
            Assert.IsTrue(player.Chain.Idle);
            Assert.IsTrue(player.Stunned);
            Assert.AreEqual(0, player.Chain.NextIndex);
        }

        [UnityTest]
        public IEnumerator DodgeIsInvulnerableOnlyDuringItsWindow([Values(30, 144)] int fps, [Values] bool gamepad)
        {
            useGamepad = gamepad;
            Time.captureDeltaTime = 1f / fps;
            var health = player.Health;
            var hit = new HitInfo(1, Vector2.zero);
            yield return Tap(Button.Dodge);
            yield return Until(() => player.Dodge.Moving, 0.3f, "Dodge did not start");
            Assert.IsTrue(player.Dodge.Invulnerable);
            Assert.IsFalse(health.TryDamage(hit));
            yield return Until(() => player.Dodge.Elapsed >= 0.1f, 0.3f, "Dodge stalled");
            Assert.IsFalse(health.TryDamage(hit));
            yield return Until(() => !player.Dodge.Invulnerable, 0.3f, "Invulnerability did not end");
            Assert.That(player.Dodge.Elapsed, Is.GreaterThanOrEqualTo(player.Dodge.Spec.Invulnerable - 0.001f));
            Assert.IsTrue(health.TryDamage(hit), "Damage must land after the invulnerable window");
            Assert.AreEqual(health.Max - 1, health.Current);
        }

        [UnityTest]
        public IEnumerator DodgeCoversItsDistanceStopsAtWallsAndCannotChain()
        {
            int dodges = 0;
            player.DodgeStarted += () => dodges++;
            yield return StandAt(5f, 1);
            yield return Tap(Button.Dodge);
            yield return Until(() => player.Dodge.Moving, 0.3f, "Dodge did not start");
            yield return Until(() => !motor.Dashing, 0.5f, "Dash did not end");
            var spec = player.Dodge.Spec;
            Assert.That(body.position.x - 5f, Is.EqualTo(spec.Speed * spec.Duration).Within(0.4f));
            Assert.That(body.linearVelocity.x, Is.LessThanOrEqualTo(motor.RunSpeed + 0.01f), "Leaving a dodge keeps run speed");

            // An idle dodge follows facing and stops at the left wall. Mashing does not chain dodges.
            yield return new WaitForSeconds(0.5f);
            yield return StandAt(1.5f, -1);
            dodges = 0;
            float deadline = Time.time + 0.4f;
            while (Time.time < deadline)
                yield return Tap(Button.Dodge);
            Assert.AreEqual(1, dodges, "The cooldown must prevent chained dodges");
            yield return new WaitForSeconds(0.2f);
            Assert.That(body.position.x, Is.InRange(0.35f, 0.5f));
            Assert.Less(motor.Facing, 0);
        }

        [UnityTest]
        public IEnumerator OneAirDodgeUntilLanding()
        {
            int dodges = 0;
            player.DodgeStarted += () => dodges++;
            yield return Tap(Button.Jump);
            yield return Until(() => body.linearVelocity.y > 0f && body.linearVelocity.y < 4f, 1f, "No jump");
            yield return Tap(Button.Dodge);
            yield return Until(() => dodges == 1, 0.2f, "Air dodge did not start");
            Assert.That(body.linearVelocity.y, Is.EqualTo(0f).Within(0.01f), "A dodge suspends gravity");
            yield return Until(() => player.Dodge.Elapsed >= player.Dodge.Spec.Cooldown, 1f, "Cooldown");
            Assert.IsFalse(motor.Grounded);
            yield return Tap(Button.Dodge);
            yield return new WaitForSeconds(0.05f);
            Assert.AreEqual(1, dodges, "Only one air dodge per airborne period");
            yield return Until(() => motor.Grounded, 2f, "Did not land");
            yield return new WaitForSeconds(0.05f);
            yield return Tap(Button.Dodge);
            yield return Until(() => dodges == 2, 0.2f, "Landing must restore the dodge");
        }

        [UnityTest]
        public IEnumerator PursuerTelegraphsThenSwingsAndClearsArena()
        {
            var encounter = room.Encounters[0];
            var pursuer = encounter.Enemies[0].GetComponent<Pursuer>();
            var states = new List<(Pursuer.State state, float time)>();
            pursuer.StateChanged += state => states.Add((state, Time.fixedTime));
            Assert.AreEqual(Pursuer.State.Idle, pursuer.Current);
            Assert.IsFalse(encounter.OpenOnClear[0].IsOpen);

            yield return StandAt(20f, 1);
            Assert.IsTrue(encounter.Engaged);
            var health = player.Health;
            yield return Until(() => health.HitsTaken > 0, 6f, "The pursuer never hit");
            Assert.AreEqual(health.Max - 1, health.Current);
            int windup = states.FindIndex(s => s.state == Pursuer.State.Windup);
            Assert.GreaterOrEqual(windup, 0);
            Assert.AreEqual(Pursuer.State.Swing, states[windup + 1].state);
            Assert.That(states[windup + 1].time - states[windup].time, Is.EqualTo(pursuer.WindupSeconds).Within(0.021f));
            yield return Until(() => pursuer.Current == Pursuer.State.Recover, 1f, "No recovery");
            Assert.AreEqual(1, health.HitsTaken, "One swing damages once");

            // A staggering hit interrupts it. Defeat clears the arena and opens its barrier.
            Assert.IsTrue(pursuer.Health.TryDamage(new HitInfo(1, new Vector2(8f, 4f), true)));
            Assert.AreEqual(Pursuer.State.Stagger, pursuer.Current);
            pursuer.Health.TryDamage(new HitInfo(pursuer.Health.Max, Vector2.zero));
            yield return Until(() => encounter.Cleared, 0.5f, "Arena not cleared");
            Assert.IsTrue(encounter.OpenOnClear[0].IsOpen);
            Assert.IsFalse(encounter.OpenOnClear[0].Block.enabled);
            yield return Until(() => !pursuer.gameObject.activeSelf, 2f, "The defeated pursuer stayed");
        }

        [UnityTest]
        public IEnumerator SentryShotIsTelegraphedAndDodgeable()
        {
            var sentry = room.Encounters[1].Enemies[0].GetComponent<Sentry>();
            var shots = new List<Projectile>();
            sentry.Fired += shots.Add;
            yield return StandAt(36f, 1);
            yield return Until(() => sentry.Current == Sentry.State.Aim, 0.5f, "The sentry did not engage");
            float aimStart = Time.time - sentry.StateTime;
            yield return Until(() => shots.Count == 1, 2f, "No shot");
            Assert.GreaterOrEqual(Time.time - aimStart, sentry.AimSeconds - 0.05f, "A shot needs its telegraph");
            var shot = shots[0];
            Assert.IsTrue(shot.GetComponentInChildren<Renderer>().enabled);
            Assert.Less(shot.Velocity.x, 0f);

            // Standing still takes one hit and removes the shot.
            var health = player.Health;
            yield return Until(() => shot == null, 3f, "The shot never arrived");
            Assert.AreEqual(1, health.HitsTaken);

            // Dodge through the next shot.
            yield return Until(() => shots.Count == 2, 4f, "No second shot");
            shot = shots[1];
            yield return Until(() => shot == null || shot.transform.position.x - body.position.x < 1.3f, 3f, "Second shot stalled");
            Assert.IsTrue(shot != null, "The shot hit before the dodge");
            yield return Tap(Button.Dodge, 1);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(1, health.HitsTaken, "The dodge must avoid the shot");
            Assert.IsTrue(shot == null || shot.transform.position.x < body.position.x, "The shot passes behind");
        }

        [UnityTest]
        public IEnumerator ClearingEveryEncounterCompletesTheRoom()
        {
            Assert.AreEqual(room.TrainingHint, room.Objective);
            Assert.IsFalse(room.ExitReached.activeSelf);
            foreach (var encounter in room.Encounters)
            {
                var bounds = encounter.GetComponent<Collider2D>().bounds;
                motor.Warp(new Vector2(bounds.min.x + 1f, body.position.y));
                yield return Until(() => encounter.Engaged, 0.5f, $"{encounter.name} did not engage");
                StringAssert.StartsWith(encounter.Title, room.Objective);
                foreach (var enemy in encounter.Enemies)
                    enemy.TryDamage(new HitInfo(enemy.Max, Vector2.zero));
                yield return Until(() => encounter.Cleared, 0.5f, $"{encounter.name} did not clear");
                foreach (var barrier in encounter.OpenOnClear)
                    Assert.IsTrue(barrier.IsOpen);
            }
            Assert.IsTrue(room.Completed);
            Assert.IsTrue(room.ExitReached.activeSelf);
            Assert.IsFalse(room.ExitWaiting.activeSelf);
        }

        [UnityTest]
        public IEnumerator DefeatAndManualRetryResetTheRoom()
        {
            yield return StandAt(36f, 1);
            yield return Until(() => Object.FindAnyObjectByType<Projectile>() != null, 3f, "No projectile");
            room.Encounters[1].Enemies[0].TryDamage(new HitInfo(1, Vector2.zero));
            Send(Button.Attack);
            yield return null;
            var oldRoom = room;
            var health = player.Health;
            health.TryDamage(new HitInfo(health.Max, Vector2.zero));
            Assert.IsTrue(room.PlayerDefeated);
            StringAssert.StartsWith("Defeated", room.Objective);
            yield return Until(() => oldRoom == null, room.RetryDelay + 1f, "No automatic retry");
            Send(null);
            yield return FindRoom();
            AssertFreshRoom();

            yield return StandAt(36f, 1);
            yield return Until(() => Object.FindAnyObjectByType<Projectile>() != null, 3f, "No projectile");
            oldRoom = room;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return Until(() => oldRoom == null, 1f, "R did not retry");
            yield return FindRoom();
            AssertFreshRoom();
        }

        private void AssertFreshRoom()
        {
            Assert.AreEqual(player.Health.Max, player.Health.Current);
            Assert.IsTrue(player.Chain.Idle);
            Assert.IsFalse(motor.InputLocked);
            Assert.IsNull(Object.FindAnyObjectByType<Projectile>());
            Assert.IsFalse(room.Completed);
            foreach (var encounter in room.Encounters)
            {
                Assert.IsFalse(encounter.Engaged);
                foreach (var enemy in encounter.Enemies)
                    Assert.AreEqual(enemy.Max, enemy.Current);
            }
        }
    }
}
