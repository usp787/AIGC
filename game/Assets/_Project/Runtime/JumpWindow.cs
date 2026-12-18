namespace AIGC
{
    public struct JumpWindow
    {
        private float graceRemaining;
        private float bufferRemaining;

        public void Press(float bufferSeconds) => bufferRemaining = bufferSeconds;

        public bool Tick(bool grounded, float graceSeconds, float deltaTime)
        {
            if (grounded)
                graceRemaining = graceSeconds;

            // Discard floating-point residue at exact tick boundaries.
            const float tolerance = 0.000001f;
            if (bufferRemaining > tolerance && (grounded || graceRemaining > tolerance))
            {
                this = default;
                return true;
            }

            if (!grounded)
                graceRemaining -= deltaTime;

            bufferRemaining -= deltaTime;
            return false;
        }

        /// <summary>Advances both timers without jumping, e.g. while a dash or hit stun suspends control.</summary>
        public void Age(bool grounded, float graceSeconds, float deltaTime)
        {
            if (grounded)
                graceRemaining = graceSeconds;
            else
                graceRemaining -= deltaTime;
            bufferRemaining -= deltaTime;
        }
    }
}
