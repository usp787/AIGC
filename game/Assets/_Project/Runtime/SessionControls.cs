using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace AIGC
{
    /// <summary>Persistent retry, room-switch and quit controls, available in every room.</summary>
    public sealed class SessionControls : MonoBehaviour
    {
        private static int loadFrame = -1;
        private InputAction retry;
        private InputAction switchRoom;
        private InputAction quit;

        private void Update()
        {
            // Look actions up lazily: project-wide actions may not exist yet when this object is created.
            retry ??= InputSystem.actions?.FindAction("Player/Retry");
            switchRoom ??= InputSystem.actions?.FindAction("Player/SwitchRoom");
            quit ??= InputSystem.actions?.FindAction("Player/Quit");
            if (quit != null && quit.WasPressedThisFrame())
                Quit();
            else if (retry != null && retry.WasPressedThisFrame())
                Retry();
            else if (switchRoom != null && switchRoom.WasPressedThisFrame())
                SwitchRoom();
        }

        /// <summary>Reloads the active room. Everything in it returns to its authored state.</summary>
        public static void Retry() => Load(SceneManager.GetActiveScene().buildIndex);

        /// <summary>Loads the next scene in the build list.</summary>
        public static void SwitchRoom()
        {
            int count = SceneManager.sceneCountInBuildSettings;
            if (count > 1)
                Load((SceneManager.GetActiveScene().buildIndex + 1) % count);
        }

        /// <summary>Closes the player. In the editor it leaves Play Mode instead.</summary>
        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static void Load(int buildIndex)
        {
            if (buildIndex < 0 || Time.frameCount == loadFrame)
                return;
            loadFrame = Time.frameCount;
            SceneManager.LoadScene(buildIndex);
        }
    }
}
