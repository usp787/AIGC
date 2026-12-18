using NUnit.Framework;

namespace AIGC.Tests
{
    public class JumpWindowTests
    {
        private JumpWindow window;
        private bool Step(bool grounded = false) => window.Tick(grounded, 0.1f, 0.02f);

        [SetUp]
        public void Reset() => window = default;

        [Test]
        public void LateJumpConsumesGraceOnce()
        {
            Step(true);
            for (int i = 0; i < 4; i++) Step();
            window.Press(0.12f);
            Assert.IsTrue(Step());
            window.Press(0.12f);
            Assert.IsFalse(Step());
        }

        [Test]
        public void NoJumpAfterGraceExpires()
        {
            Step(true);
            for (int i = 0; i < 5; i++) Step();
            window.Press(0.12f);
            Assert.IsFalse(Step());
        }

        [TestCase(5, true)]
        [TestCase(6, false)]
        public void EarlyPressOnlyWorksUntilBufferExpires(int steps, bool expected)
        {
            window.Press(0.12f);
            for (int i = 0; i < steps; i++) Assert.IsFalse(Step());
            Assert.AreEqual(expected, Step(true));
            Assert.IsFalse(Step(true));
        }
    }
}
