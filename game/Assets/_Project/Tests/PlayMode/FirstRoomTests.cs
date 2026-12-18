using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AIGC.Tests
{
    public class FirstRoomTests
    {
        private PlayerMotor player;
        private Rigidbody2D body;
        private Keyboard keyboard;
        private Gamepad pad;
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
            Time.captureDeltaTime = Time.fixedDeltaTime;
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
            yield return SceneManager.LoadSceneAsync("FirstRoom");
            player = Object.FindAnyObjectByType<PlayerMotor>();
            Assert.IsTrue(InputSystem.actions["Player/Move"].enabled);
            body = player.GetComponent<Rigidbody2D>();
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(player.Grounded, $"Spawn {body.position}");
            Assert.IsNull(player.GetComponentInChildren<Collider>());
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

        private IEnumerator RunTo(float x, int direction)
        {
            float deadline = Time.time + 2f;
            while ((x - body.position.x) * direction > 0)
            {
                if (Time.time > deadline)
                    Assert.Fail($"Could not reach {x} from {body.position}, keyboard={keyboard.enabled}, " +
                        $"key={keyboard.anyKey.isPressed}, move={InputSystem.actions["Player/Move"].ReadValue<Vector2>()}");
                Assert.That(player.transform.position.z, Is.EqualTo(0).Within(0.001f));
                yield return null;
            }
        }

        private IEnumerator Cross(int direction)
        {
            bool forward = direction > 0;
            void Input(bool jump)
            {
                if (forward)
                    InputSystem.QueueStateEvent(keyboard, jump ? new KeyboardState(Key.D, Key.Space) : new KeyboardState(Key.D));
                else
                    InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.left }.WithButton(GamepadButton.South, jump));
            }

            Input(false);
            // The downhill jump from the summit stays airborne longer.
            foreach (float launch in new[] { 6f, 12f, 18f, 25.4f })
            {
                yield return RunTo(forward ? launch : 36f - launch, direction);
                Assert.IsTrue(player.Grounded, $"Launch {body.position}");
                Input(true);
                yield return null;
                Input(false);
                yield return new WaitForSeconds(0.15f);
                Assert.Greater(body.linearVelocity.y, 0);
                yield return new WaitForSeconds(0.58f);
                Assert.That(Camera.main.WorldToViewportPoint(player.transform.position).x, Is.InRange(0f, 1f));
            }
            yield return RunTo(forward ? 33.4f : 0.6f, direction);
            yield return new WaitForSeconds(0.3f);
            Assert.That(body.position.x, Is.EqualTo(forward ? 33.6f : 0.4f).Within(0.06f));
            Assert.IsTrue(player.Grounded);
            var camera = Camera.main;
            float extent = camera.orthographicSize * camera.aspect;
            Assert.That(camera.transform.position.x, Is.EqualTo(forward ? 35f - extent : extent - 1f).Within(0.1f));
        }

        [UnityTest]
        public IEnumerator KeyboardOutAndGamepadBack()
        {
            Time.captureDeltaTime = 1f / 30f;
            yield return Cross(1);
            Assert.IsTrue(Object.FindAnyObjectByType<SignalGate>().Reached.activeSelf);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Time.captureDeltaTime = 1f / 120f;
            yield return Cross(-1);
            Assert.Less(player.Visual.right.x, 0);
        }

        [UnityTest]
        public IEnumerator FarFallReturnsCameraToSpawn()
        {
            var camera = Camera.main;
            float start = camera.transform.position.x;
            body.position = new Vector2(29f, 0.86f);
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(camera.transform.position.x, start + 4f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A));
            yield return RunTo(27.4f, -1);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return RunTo(4f, -1);
            yield return null;
            Assert.That(camera.transform.position.x, Is.EqualTo(start).Within(0.15f));
            Assert.That(body.position.x, Is.EqualTo(player.Spawn.position.x).Within(0.05f));
        }

        [UnityTest]
        public IEnumerator LateJumpAndBufferedLanding()
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
            yield return RunTo(8.25f, 1);
            Assert.IsFalse(player.Grounded);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D, Key.Space));
            yield return new WaitForSeconds(0.16f);
            Assert.Greater(body.linearVelocity.y, 0f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
            yield return RunTo(11.6f, 1);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            for (int i = 0; i < 20 && body.position.y > 2.68f; i++)
                yield return null;
            Assert.Less(body.linearVelocity.y, 0f);
            Assert.IsFalse(player.Grounded);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return new WaitForSeconds(0.15f);
            Assert.Greater(body.linearVelocity.y, 0f);
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(player.Grounded, "Holding jump must not auto-repeat");
        }

        [UnityTest]
        public IEnumerator FallThenJumpAndTurn()
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow));
            yield return RunTo(8.7f, 1);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(1f);
            Assert.That(body.position.x, Is.EqualTo(player.Spawn.position.x).Within(0.05f));
            Assert.IsTrue(player.Grounded);
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
            yield return new WaitForSeconds(0.18f);
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadLeft));
            yield return new WaitForSeconds(0.17f);
            Assert.Less(player.Visual.right.x, 0);
            Assert.Greater(body.position.y, 2f);
            Assert.Less(body.linearVelocity.x, 0);
        }
    }
}
