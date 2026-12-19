using NUnit.Framework;
using UnityEngine;

namespace AIGC.Tests
{
    public class DisplayModeTests
    {
        [TestCase(1920, 1080, 1600, 900)]
        [TestCase(2560, 1440, 1920, 1080)]
        [TestCase(2560, 1600, 1920, 1080)]
        [TestCase(3840, 2160, 3200, 1800)]
        [TestCase(1366, 768, 960, 540)]
        [TestCase(800, 600, 720, 405)]
        public void WindowIsTheLargest16By9SizeThatFits(int displayWidth, int displayHeight, int width, int height)
        {
            var size = DisplayModes.WindowedSize(displayWidth, displayHeight);
            Assert.AreEqual(new Vector2Int(width, height), size);
            Assert.LessOrEqual(size.x, displayWidth * 0.9f);
            Assert.LessOrEqual(size.y, displayHeight * 0.85f);
            Assert.AreEqual(16f / 9f, (float)size.x / size.y, 0.001f);
        }

        [Test]
        public void CommandLineScreenArgumentsWinOverTheFullscreenDefault()
        {
            Assert.IsFalse(DisplayModes.SetsScreenMode(new[] { "AIGC.exe" }));
            Assert.IsFalse(DisplayModes.SetsScreenMode(new[] { "AIGC.exe", "-benchmark", "-benchmark-out", "report.txt" }));
            Assert.IsTrue(DisplayModes.SetsScreenMode(new[] { "AIGC.exe", "-screen-fullscreen", "0" }));
            Assert.IsTrue(DisplayModes.SetsScreenMode(new[] { "AIGC.exe", "-Screen-Width", "1280" }));
            Assert.IsTrue(DisplayModes.SetsScreenMode(new[] { "AIGC.exe", "-window-mode", "borderless" }));
        }
    }
}
