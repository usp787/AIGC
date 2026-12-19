using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AIGC.Tests
{
    /// <summary>
    /// The Esc / Start menu: it stops time and gameplay input, starts on the current window mode and gives control
    /// back without leaking the confirming or cancelling press into an attack or dodge. Never confirms Quit, which
    /// would leave Play Mode.
    /// </summary>
    public class PauseMenuTests
    {
        private static readonly string[] GameplayActions = { "Move", "Jump", "Attack", "Dodge", "Retry", "SwitchRoom" };

        private PauseMenu menu;
        private PlayerCombat player;
        private Rigidbody2D body;
        private Keyboard keyboard;
        private Gamepad pad;
        private int strikes;
        private int dodges;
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
            player = Object.FindAnyObjectByType<CombatRoom>().Player;
            body = player.GetComponent<Rigidbody2D>();
            strikes = dodges = 0;
            player.StrikeStarted += _ => strikes++;
            player.DodgeStarted += () => dodges++;
            menu = PauseMenu.Instance;
            Assert.IsNotNull(menu, "GameStartup creates the pause menu on the session object");
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(menu.IsOpen);
        }

        [TearDown]
        public void Cleanup()
        {
            if (menu != null)
                menu.Close();
            Time.timeScale = 1f;
            Time.captureDeltaTime = oldDelta;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = oldRouting;
            InputSystem.settings.backgroundBehavior = oldBackground;
            Application.runInBackground = oldRunInBackground;
#endif
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(pad);
        }

        private void Keys(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));

        private IEnumerator TapKey(Key key)
        {
            Keys(key);
            yield return null;
            Keys();
            yield return null;
        }

        private IEnumerator TapPad(GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }

        private void AssertPaused()
        {
            Assert.IsTrue(menu.IsOpen, "Menu open");
            Assert.AreEqual(0f, Time.timeScale, "Time stops");
            foreach (string action in GameplayActions)
                Assert.IsFalse(InputSystem.actions[$"Player/{action}"].enabled, $"{action} is disabled while paused");
            Assert.IsTrue(InputSystem.actions[PauseMenu.PauseAction].enabled, "Pause still resumes");
        }

        private void AssertResumed()
        {
            Assert.IsFalse(menu.IsOpen, "Menu closed");
            Assert.AreEqual(1f, Time.timeScale, "Time runs again");
            foreach (string action in GameplayActions)
                Assert.IsTrue(InputSystem.actions[$"Player/{action}"].enabled, $"{action} is enabled again");
        }

        [UnityTest]
        public IEnumerator EscPausesAndFreezesTheRoomUntilEscAgain()
        {
            yield return TapKey(Key.Escape);
            AssertPaused();
            Assert.IsTrue(menu.Highlighted.HasValue, "An option is highlighted for the keyboard and gamepad");
            Assert.AreNotEqual(PauseMenu.Option.Quit, menu.Highlighted, "The menu starts on the current window mode, not Quit");

            // Running and attacking while paused does nothing.
            var start = body.position;
            Keys(Key.D, Key.J);
            yield return Frames(20);
            Keys();
            yield return null;
            Assert.AreEqual(start.x, body.position.x, 0.001f, "The hunter stays put while paused");
            Assert.AreEqual(0, strikes, "No strike while paused");

            yield return TapKey(Key.Escape);
            AssertResumed();
            yield return Frames(5);
            Assert.AreEqual(0, strikes, "Nothing queued during the pause plays afterwards");
            Assert.IsTrue(player.Chain.Idle);
        }

        [UnityTest]
        public IEnumerator ArrowKeysMoveTheHighlight()
        {
            yield return TapKey(Key.Escape);
            var first = menu.Highlighted;
            yield return TapKey(Key.DownArrow);
            yield return null;
            Assert.AreNotEqual(first, menu.Highlighted, "Down moves to another option");
            yield return TapKey(Key.UpArrow);
            yield return null;
            Assert.AreEqual(first, menu.Highlighted, "Up returns to the first option");
            Assert.IsTrue(menu.IsOpen, "Navigation keeps the menu open");
        }

        [UnityTest]
        public IEnumerator ConfirmingWithEnterClosesTheMenuWithoutAttacking()
        {
            yield return TapKey(Key.Escape);
            AssertPaused();
            // Enter is also an attack key. It confirms the highlighted window mode, which the editor ignores.
            Keys(Key.Enter);
            yield return Frames(2);
            Keys();
            yield return Frames(10);
            AssertResumed();
            Assert.AreEqual(0, strikes, "The confirming Enter press must not attack");
            Assert.IsTrue(player.Chain.Idle);
        }

        [UnityTest]
        public IEnumerator GamepadStartPausesAndBResumesWithoutDodging()
        {
            yield return TapPad(GamepadButton.Start);
            AssertPaused();
            // B is also the dodge button.
            yield return TapPad(GamepadButton.East);
            yield return Frames(10);
            AssertResumed();
            Assert.AreEqual(0, dodges, "The cancelling B press must not dodge");
            Assert.IsFalse(player.Dodge.Busy);
        }

        [UnityTest]
        public IEnumerator ControlReturnsAfterResuming()
        {
            yield return TapKey(Key.Escape);
            yield return TapKey(Key.Escape);
            AssertResumed();
            yield return TapKey(Key.J);
            yield return Frames(3);
            Assert.AreEqual(1, strikes, "A fresh attack press works after the pause");
        }
    }
}
