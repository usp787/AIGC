using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace AIGC
{
    /// <summary>
    /// Persistent retry and room-switch controls, available in every room. Quitting goes through the
    /// <see cref="PauseMenu"/>, which disables these actions while it is open.
    /// </summary>
    public sealed class SessionControls : MonoBehaviour
    {
        private static int loadFrame = -1;
        private InputAction retry;
        private InputAction switchRoom;

        private void Update()
        {
            // Look actions up lazily: project-wide actions may not exist yet when this object is created.
            retry ??= InputSystem.actions?.FindAction("Player/Retry");
            switchRoom ??= InputSystem.actions?.FindAction("Player/SwitchRoom");
            if (retry != null && retry.WasPressedThisFrame())
                Retry();
            else if (switchRoom != null && switchRoom.WasPressedThisFrame())
                SwitchRoom();
        }

        /// <summary>
        /// Reloads the active room. Everything in it returns to its authored state, and the player starts at the entry
        /// they last came in by.
        /// </summary>
        public static void Retry() => Load(SceneManager.GetActiveScene().buildIndex);

        /// <summary>Loads the next scene in the build list.</summary>
        public static void SwitchRoom()
        {
            int count = SceneManager.sceneCountInBuildSettings;
            if (count <= 1 || RoomTravel.Busy)
                return;
            RoomTravel.Forget();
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
            if (buildIndex < 0 || Time.frameCount == loadFrame || RoomTravel.Busy)
                return;
            loadFrame = Time.frameCount;
            SceneManager.LoadScene(buildIndex);
        }
    }
}
