using System.Collections.Generic;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// A hanging chain of joints, such as a mantle or a ponytail, that swings in the plane of the game. Each link
    /// heads for the direction that gravity and the apparent wind give it, on a loose spring that also follows the
    /// link above, so a change travels down the chain and overshoots before it settles. Angles are absolute limb
    /// angles as in <see cref="RigMath"/>: 0 hangs straight down and negative angles sweep back.
    /// Presentation only: nothing here reads or moves a gameplay body.
    /// </summary>
    public sealed class SwingChain
    {
        /// <summary>How a chain behaves. Speeds are metres per second, angles degrees and frequencies hertz.</summary>
        public struct Feel
        {
            /// <summary>Wind drag per metre per second, relative to the chain's weight.</summary>
            public float Drag;
            /// <summary>Spring frequency of the first and the last link.</summary>
            public float First, Last;
            /// <summary>Below 1 the chain overshoots.</summary>
            public float Damping;
            /// <summary>How far back and up the first and the last link can lift.</summary>
            public float FirstLift, LastLift;
            /// <summary>Flutter of the last link at run speed.</summary>
            public float Flutter;
        }

        private const float Substep = 1f / 240f;
        private const float FlutterSpeed = 7f;
        /// <summary>Share of a link's target that it takes from the link above.</summary>
        private const float Follow = 0.45f;
        /// <summary>Speed kept, reversed, when a link meets the body behind it.</summary>
        private const float Bounce = 0.15f;

        private readonly RigJoint[] links;
        private readonly float[] angles, velocities, shown;
        private readonly Feel feel;
        private float phase;

        public SwingChain(IReadOnlyList<RigJoint> joints, in Feel feel)
        {
            this.feel = feel;
            links = new RigJoint[joints.Count];
            for (int i = 0; i < links.Length; i++)
                links[i] = joints[i];
            angles = new float[links.Length];
            velocities = new float[links.Length];
            shown = new float[links.Length];
        }

        public int Count => links.Length;
        public Transform Root => links[0].Transform;

        /// <summary>Absolute angle of a link after the last step, with its flutter.</summary>
        public float this[int link] => shown[link];

        /// <summary>
        /// Advances the chain. The velocity is the chain's own, with X along the facing. No link passes in front of
        /// the limits, which are the back for the upper links and the back or the trailing leg for the lower ones.
        /// </summary>
        public void Step(Vector2 velocity, float upperLimit, float lowerLimit, float deltaTime)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(deltaTime / Substep));
            float dt = deltaTime / steps;
            for (int s = 0; s < steps; s++)
            {
                for (int i = 0; i < links.Length; i++)
                {
                    float t = Along(i);
                    float target = Mathf.Clamp(Downwind(velocity, feel.Drag * Mathf.Lerp(0.8f, 1.3f, t)), -Mathf.Lerp(feel.FirstLift, feel.LastLift, t), 60f);
                    if (i > 0)
                        target = Mathf.Lerp(target, angles[i - 1], Follow);
                    float omega = 2f * Mathf.PI * Mathf.Lerp(feel.First, feel.Last, t);
                    velocities[i] += (omega * omega * (target - angles[i]) - 2f * feel.Damping * omega * velocities[i]) * dt;
                    angles[i] += velocities[i] * dt;
                    float limit = Limit(i, upperLimit, lowerLimit);
                    if (angles[i] > limit)
                    {
                        angles[i] = limit;
                        velocities[i] = Mathf.Min(velocities[i], -Bounce * velocities[i]);
                    }
                }
            }

            // Ripples run down the cloth, faster and wider with speed. At rest a slow sway stays.
            float wind = Mathf.Clamp01(velocity.magnitude / FlutterSpeed);
            phase = Mathf.Repeat(phase + deltaTime * Mathf.Lerp(0.35f, 2.7f, wind), 1f);
            for (int i = 0; i < links.Length; i++)
            {
                float t = Along(i);
                float ripple = Mathf.Sin(2f * Mathf.PI * phase - 1.1f * i) * Mathf.Lerp(1.2f, feel.Flutter, wind) * Mathf.Lerp(0.3f, 1f, t);
                shown[i] = Mathf.Min(angles[i] + ripple, Limit(i, upperLimit, lowerLimit));
            }
        }

        /// <summary>Gives the links a push, in degrees per second. The free end takes the most of it.</summary>
        public void Throw(float speed)
        {
            for (int i = 0; i < links.Length; i++)
                velocities[i] += speed * Mathf.Lerp(0.7f, 1.3f, Along(i));
        }

        /// <summary>
        /// Lets the chain fall back toward the body when the character turns around. The model is mirrored in one
        /// frame, and a chain that kept its angle would jump from one side to the other at full length.
        /// </summary>
        public void Turn()
        {
            for (int i = 0; i < links.Length; i++)
            {
                angles[i] *= 0.4f;
                velocities[i] *= 0.4f;
            }
        }

        /// <summary>
        /// Applies the angles to the joints, given the absolute angle of the part the chain hangs from. A twist turns the
        /// chain about its own length, a share of it at every link, so the free end turns furthest.
        /// </summary>
        public void Pose(float parentAngle, float twist = 0f)
        {
            for (int i = 0; i < links.Length; i++)
            {
                links[i].Pose(shown[i] - parentAngle, twist / links.Length);
                parentAngle = shown[i];
            }
        }

        /// <summary>
        /// The direction in which gravity and the wind pull a link. The free end carries less weight, so it gets more
        /// drag than the first link.
        /// </summary>
        private static float Downwind(Vector2 velocity, float drag)
        {
            // A small lean back keeps the direction defined when a fall lifts the chain straight up.
            var pull = new Vector2(-velocity.x * drag - 0.03f * Mathf.Abs(velocity.y), -1f - velocity.y * drag);
            float angle = RigMath.LimbAngle(pull);
            return angle > 120f ? angle - 360f : angle;
        }

        private float Along(int link) => links.Length > 1 ? link / (links.Length - 1f) : 0f;

        private float Limit(int link, float upper, float lower) => Along(link) > 0.55f ? Mathf.Min(upper, lower) : upper;
    }
}
