using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// The single startup configuration for every scene, in the editor and in the player: the frame cap, the startup
    /// window mode and the persistent session object with the retry, room-switch, pause and benchmark controls, the
    /// interact key and the way between rooms.
    /// </summary>
    public static class GameStartup
    {
        public const int TargetFrameRate = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Configure()
        {
            ApplyFrameCap();
            DisplayModes.ApplyStartupMode();
            var session = new GameObject("Session", typeof(SessionControls), typeof(FramePacingProbe), typeof(PauseMenu), typeof(RoomTravel),
                typeof(Interaction), typeof(InteractionPrompt));
            Object.DontDestroyOnLoad(session);
        }

        /// <summary>
        /// Caps rendering at 60 FPS. The Windows PC quality preset already has vSyncCount 0. Forcing it keeps the cap
        /// working on high-refresh displays, because Unity ignores targetFrameRate while vSync is on. Physics keeps
        /// its 0.02 s fixed step.
        /// </summary>
        public static void ApplyFrameCap()
        {
            int presetVSync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = TargetFrameRate;
            Debug.Log($"[AIGC] Frame cap {TargetFrameRate} FPS. Quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, " +
                      $"preset vSync {presetVSync}, fixed step {Time.fixedDeltaTime:0.###} s.");
        }
    }
}
