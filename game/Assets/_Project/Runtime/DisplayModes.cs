using System;
using System.Linq;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Window modes for the Windows player. Every launch starts in borderless fullscreen at the display's native
    /// resolution. Otherwise Unity would restore the window mode it last saved in the registry. Screen arguments on the
    /// command line, such as -screen-fullscreen 0, still take precedence. Windowed mode uses the largest standard 16:9
    /// window that leaves room for the title bar and taskbar. The editor ignores these calls.
    /// </summary>
    public static class DisplayModes
    {
        private static readonly string[] ScreenArguments =
            { "-screen-fullscreen", "-window-mode", "-screen-width", "-screen-height", "-popupwindow" };

        private static readonly Vector2Int[] WindowSizes =
            { new(3200, 1800), new(2560, 1440), new(1920, 1080), new(1600, 900), new(1280, 720), new(960, 540) };

        public static bool IsWindowed => Screen.fullScreenMode == FullScreenMode.Windowed;

        private static bool Active => !Application.isEditor && !Application.isBatchMode;

        /// <summary>Called once before the first scene loads.</summary>
        public static void ApplyStartupMode()
        {
            if (!Active || SetsScreenMode(Environment.GetCommandLineArgs()))
                return;
            var native = DisplaySize();
            Debug.Log($"[AIGC] Restored window: {Screen.fullScreenMode} {Screen.width}x{Screen.height}. " +
                      $"Starting borderless fullscreen at {native.x}x{native.y}.");
            SetFullscreen();
        }

        /// <summary>Borderless fullscreen at the native resolution of the display that holds the window.</summary>
        public static void SetFullscreen()
        {
            if (!Active)
                return;
            var native = DisplaySize();
            if (Screen.fullScreenMode == FullScreenMode.FullScreenWindow && Screen.width == native.x && Screen.height == native.y)
                return;
            Screen.SetResolution(native.x, native.y, FullScreenMode.FullScreenWindow);
        }

        /// <summary>A 16:9 window. The change takes effect at the end of the frame. Center it afterwards.</summary>
        public static void SetWindowed()
        {
            if (!Active)
                return;
            var native = DisplaySize();
            var size = WindowedSize(native.x, native.y);
            Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);
        }

        /// <summary>Centers a window in the work area of its display. Does nothing in fullscreen.</summary>
        public static void CenterWindow()
        {
            if (!Active || !IsWindowed)
                return;
            var display = Screen.mainWindowDisplayInfo;
            var area = display.workArea;
            var position = new Vector2Int(Mathf.Max(0, (area.width - Screen.width) / 2), Mathf.Max(0, (area.height - Screen.height) / 2));
            Screen.MoveMainWindowTo(display, position);
        }

        /// <summary>True when the command line sets the window mode or size, which then wins over the default.</summary>
        public static bool SetsScreenMode(string[] args) =>
            args != null && args.Any(arg => ScreenArguments.Any(flag => string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase)));

        /// <summary>
        /// The largest standard 16:9 size within 90% of the display width and 85% of its height. A display too small
        /// for 960 × 540 gets the largest 16:9 size within the same limits.
        /// </summary>
        public static Vector2Int WindowedSize(int displayWidth, int displayHeight)
        {
            float maxWidth = displayWidth * 0.9f;
            float maxHeight = displayHeight * 0.85f;
            foreach (var size in WindowSizes)
            {
                if (size.x <= maxWidth && size.y <= maxHeight)
                    return size;
            }
            int width = Mathf.Max(16, Mathf.FloorToInt(Mathf.Min(maxWidth, maxHeight * 16f / 9f) / 16f) * 16);
            return new Vector2Int(width, width * 9 / 16);
        }

        private static Vector2Int DisplaySize()
        {
            var display = Screen.mainWindowDisplayInfo;
            if (display.width > 0 && display.height > 0)
                return new Vector2Int(display.width, display.height);
            var current = Screen.currentResolution;
            return new Vector2Int(current.width, current.height);
        }
    }
}
