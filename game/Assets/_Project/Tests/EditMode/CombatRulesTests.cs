using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AIGC.Tests
{
    public class ComboChainTests
    {
        private ComboChain chain;

        [SetUp]
        public void Create() => chain = new ComboChain(PlayerCombat.DefaultStrikes(), 0.25f);

        private void Run(float seconds, float dt = 0.02f)
        {
            int steps = Mathf.RoundToInt(seconds / dt);
            for (int i = 0; i < steps; i++)
                chain.Tick(dt);
        }

        [Test]
        public void StrikePhasesFollowElapsedTime([Values(0.02f, 0.01f)] float dt)
        {
            Assert.IsTrue(chain.Press());
            Assert.AreEqual(StrikePhase.Startup, chain.Phase);
            Run(0.04f, dt);
            Assert.AreEqual(StrikePhase.Startup, chain.Phase);
            Run(0.02f, dt);
            Assert.AreEqual(StrikePhase.Active, chain.Phase);
            Run(0.08f, dt);
            Assert.AreEqual(StrikePhase.Active, chain.Phase);
            Run(0.02f, dt);
            Assert.AreEqual(StrikePhase.Recovery, chain.Phase);
            Run(0.16f, dt);
            Assert.AreEqual(StrikePhase.Recovery, chain.Phase);
            Run(0.02f, dt);
            Assert.IsTrue(chain.Idle);
        }

        [Test]
        public void TheWeaponCrossesAroundTheStartOfTheActiveTime()
        {
            foreach (var strike in PlayerCombat.DefaultStrikes())
            {
                Assert.AreEqual(0f, strike.Crossed(strike.Startup - StrikeSpec.Snap), 1e-4f, "Still wound up");
                Assert.AreEqual(1f, strike.Crossed(strike.Startup + StrikeSpec.Snap), 1e-4f, "On the target one physics step after the hit");
                Assert.AreEqual(0f, strike.RunOn(strike.Startup + StrikeSpec.Snap), 1e-4f);
                Assert.AreEqual(1f, strike.RunOn(strike.ActiveEnd), 1e-4f);
                for (float t = 0.005f; t < strike.Duration; t += 0.005f)
                {
                    Assert.GreaterOrEqual(strike.Crossed(t), strike.Crossed(t - 0.005f));
                    Assert.GreaterOrEqual(strike.RunOn(t), strike.RunOn(t - 0.005f));
                }
            }
        }

        [Test]
        public void OnePressQueuesOneFollowUp()
        {
            chain.Press();
            Run(0.08f);
            Assert.IsFalse(chain.Press());
            Assert.IsTrue(chain.Queued);
            Assert.IsFalse(chain.Press());
            Run(0.10f);
            Assert.AreEqual(0, chain.Index, "The follow-up waits for LinkAfter");
            Run(0.02f);
            Assert.AreEqual(1, chain.Index);
            Assert.AreEqual(2, chain.Started);
            Run(0.34f);
            Assert.IsTrue(chain.Idle, "Extra presses in the first window must not queue a third strike");
            Assert.AreEqual(2, chain.Started);
        }

        [Test]
        public void PressDuringStartupIsIgnored()
        {
            chain.Press();
            Run(0.02f);
            Assert.IsFalse(chain.Press());
            Assert.IsFalse(chain.Queued);
            Run(0.4f);
            Assert.AreEqual(1, chain.Started);
        }

        [Test]
        public void PressAfterLinkPointStartsImmediately()
        {
            chain.Press();
            Run(0.24f);
            Assert.IsTrue(chain.Press());
            Assert.AreEqual(1, chain.Index);
        }

        [Test]
        public void ChainContinuesOnlyWithinLinkTimeout()
        {
            chain.Press();
            Run(0.34f);
            Assert.IsTrue(chain.Idle);
            Run(0.2f);
            Assert.AreEqual(1, chain.NextIndex);
            chain.Press();
            Assert.AreEqual(1, chain.Index);

            chain.Cancel();
            chain.Press();
            Run(0.34f);
            Run(0.26f);
            Assert.AreEqual(0, chain.NextIndex);
            chain.Press();
            Assert.AreEqual(0, chain.Index);
        }

        [Test]
        public void FinisherCannotQueueAndRestartsChain()
        {
            chain.Press();
            Run(0.08f);
            chain.Press();
            Run(0.12f);
            Run(0.08f);
            chain.Press();
            Run(0.12f);
            Assert.IsTrue(chain.IsFinisher);
            Assert.IsTrue(chain.Current.Staggers);
            Run(0.12f);
            Assert.AreEqual(StrikePhase.Active, chain.Phase);
            Assert.IsFalse(chain.Press());
            Assert.IsFalse(chain.Queued);
            Run(0.4f);
            Assert.IsTrue(chain.Idle);
            Assert.AreEqual(0, chain.NextIndex);
            Assert.AreEqual(3, chain.Started);
        }

        [Test]
        public void CancelDropsQueueAndPosition()
        {
            chain.Press();
            Run(0.08f);
            chain.Press();
            chain.Cancel();
            Assert.IsTrue(chain.Idle);
            Assert.IsFalse(chain.Queued);
            Assert.AreEqual(0, chain.NextIndex);
            Run(0.3f);
            Assert.AreEqual(1, chain.Started);
        }
    }

    public class DodgeRulesTests
    {
        private DodgeRules dodge;

        [SetUp]
        public void Create() => dodge = new DodgeRules(DodgeSpec.Default);

        private void Run(float seconds, bool grounded = true)
        {
            int steps = Mathf.RoundToInt(seconds / 0.02f);
            for (int i = 0; i < steps; i++)
                dodge.Tick(0.02f, grounded);
        }

        [Test]
        public void InvulnerabilityEndsBeforeTheMotion()
        {
            Assert.IsTrue(dodge.TryStart(true));
            Assert.IsTrue(dodge.Invulnerable);
            Run(0.14f);
            Assert.IsTrue(dodge.Invulnerable && dodge.Moving);
            Run(0.02f);
            Assert.IsFalse(dodge.Invulnerable);
            Assert.IsTrue(dodge.Moving);
            Run(0.04f);
            Assert.IsFalse(dodge.Moving);
            Assert.IsTrue(dodge.Busy, "Recovery follows the motion");
            Run(0.12f);
            Assert.IsFalse(dodge.Busy);
        }

        [Test]
        public void CooldownPreventsChaining()
        {
            Assert.IsTrue(dodge.TryStart(true));
            Run(0.44f);
            Assert.IsFalse(dodge.TryStart(true));
            Run(0.02f);
            Assert.IsTrue(dodge.TryStart(true));
        }

        [Test]
        public void OneAirDodgeUntilLanding()
        {
            Assert.IsTrue(dodge.TryStart(false));
            Run(0.6f, false);
            Assert.IsFalse(dodge.Ready);
            Assert.IsFalse(dodge.TryStart(false));
            dodge.Tick(0.02f, true);
            Assert.IsTrue(dodge.TryStart(true));
        }

        [Test]
        public void StopEndsMotionButKeepsCooldown()
        {
            dodge.TryStart(true);
            Run(0.06f);
            dodge.Stop();
            Assert.IsFalse(dodge.Moving);
            Assert.IsFalse(dodge.Ready);
        }

        [TestCase(0f, -1, -1)]
        [TestCase(0f, 1, 1)]
        [TestCase(0.3f, -1, 1)]
        [TestCase(-1f, 1, -1)]
        public void DirectionDefaultsToFacing(float input, int facing, int expected) =>
            Assert.AreEqual(expected, DodgeRules.Direction(input, facing));
    }

    public class JumpWindowAgeTests
    {
        [TestCase(5, true)]
        [TestCase(6, false)]
        public void AgeKeepsTheBufferWithoutJumping(int steps, bool expected)
        {
            var window = new JumpWindow();
            window.Press(0.12f);
            for (int i = 0; i < steps; i++)
                window.Age(true, 0.1f, 0.02f);
            Assert.AreEqual(expected, window.Tick(true, 0.1f, 0.02f));
        }

        [Test]
        public void AgeCountsDownCoyoteTime()
        {
            var window = new JumpWindow();
            window.Tick(true, 0.1f, 0.02f);
            for (int i = 0; i < 4; i++)
                window.Age(false, 0.1f, 0.02f);
            window.Press(0.12f);
            Assert.IsTrue(window.Tick(false, 0.1f, 0.02f));
        }
    }

    public class InputBindingTests
    {
        private static InputActionMap Player =>
            AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions").FindActionMap("Player", true);

        private static readonly Dictionary<string, string[]> Expected = new()
        {
            ["Jump"] = new[] { "<Keyboard>/space", "<Gamepad>/buttonSouth" },
            ["Attack"] = new[] { "<Keyboard>/j", "<Keyboard>/enter", "<Mouse>/leftButton", "<Gamepad>/buttonWest" },
            ["Dodge"] = new[] { "<Keyboard>/k", "<Gamepad>/buttonEast" },
            ["Interact"] = new[] { "<Keyboard>/f", "<Gamepad>/buttonEast" },
            ["Retry"] = new[] { "<Keyboard>/r", "<Gamepad>/select" },
            ["SwitchRoom"] = new[] { "<Keyboard>/tab", "<Gamepad>/rightStickPress" },
            ["Pause"] = new[] { "<Keyboard>/escape", "<Gamepad>/start" }
        };

        [Test]
        public void CombatActionsHaveKeyboardAndGamepadBindings()
        {
            foreach (var pair in Expected)
            {
                var paths = Player.FindAction(pair.Key, true).bindings.Select(binding => binding.path).ToArray();
                foreach (string path in pair.Value)
                    CollectionAssert.Contains(paths, path, $"{pair.Key} needs {path}");
            }
        }

        [Test]
        public void InteractIsAPlainPress()
        {
            var interact = Player.FindAction("Interact", true);
            Assert.IsEmpty(interact.interactions);
            Assert.IsTrue(interact.bindings.All(binding => string.IsNullOrEmpty(binding.interactions)));
        }

        [Test]
        public void GameplayBindingsAreNotShared()
        {
            var owners = new Dictionary<string, string>();
            string[] gameplay = { "Move", "Jump", "Attack", "Dodge", "Interact", "Retry", "SwitchRoom", "Pause" };
            foreach (var action in Player.actions.OrderBy(action => System.Array.IndexOf(gameplay, action.name) < 0))
            {
                foreach (var binding in action.bindings)
                {
                    if (binding.isComposite || string.IsNullOrEmpty(binding.path))
                        continue;
                    // B is shared on purpose. Interaction decides which of the two a press means.
                    if (binding.path == "<Gamepad>/buttonEast" && action.name is "Dodge" or "Interact")
                        continue;
                    if (owners.TryGetValue(binding.path, out string owner) && owner != action.name && gameplay.Contains(owner))
                        Assert.Fail($"{binding.path} is bound to both {owner} and {action.name}.");
                    owners.TryAdd(binding.path, action.name);
                }
            }
        }
    }
}
