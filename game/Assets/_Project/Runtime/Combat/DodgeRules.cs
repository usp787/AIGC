using System;
using UnityEngine;

namespace AIGC
{
    [Serializable]
    public struct DodgeSpec
    {
        [Min(0)] public float Speed;
        [Tooltip("Seconds of fixed-speed motion with gravity suspended.")]
        [Min(0.02f)] public float Duration;
        [Tooltip("Seconds of invulnerability from the start of the dodge.")]
        [Min(0)] public float Invulnerable;
        [Tooltip("Seconds after the motion when attack and dodge stay locked. Running and jumping are allowed.")]
        [Min(0)] public float Recovery;
        [Tooltip("Seconds from one dodge start to the next.")]
        [Min(0)] public float Cooldown;

        public static DodgeSpec Default => new()
        {
            Speed = 14f, Duration = 0.2f, Invulnerable = 0.16f, Recovery = 0.12f, Cooldown = 0.45f
        };
    }

    /// <summary>
    /// Dodge timing advanced by elapsed time. A dodge needs its cooldown to have passed since the previous start
    /// and allows one start per airborne period. Landing restores the air dodge.
    /// </summary>
    public sealed class DodgeRules
    {
        private const float Tolerance = 0.0001f;
        private bool airSpent;

        public DodgeRules(DodgeSpec spec) => Spec = spec;

        public DodgeSpec Spec { get; }
        /// <summary>Seconds since the last dodge started.</summary>
        public float Elapsed { get; private set; } = float.PositiveInfinity;
        public bool Moving => Elapsed + Tolerance < Spec.Duration;
        public bool Invulnerable => Elapsed + Tolerance < Spec.Invulnerable;
        /// <summary>True during the motion and its recovery.</summary>
        public bool Busy => Elapsed + Tolerance < Spec.Duration + Spec.Recovery;
        public bool Ready => !airSpent && Elapsed + Tolerance >= Spec.Cooldown;

        public bool TryStart(bool grounded)
        {
            if (!Ready)
                return false;
            Elapsed = 0f;
            airSpent = !grounded;
            return true;
        }

        public void Tick(float deltaTime, bool grounded)
        {
            Elapsed += deltaTime;
            if (grounded && !Moving)
                airSpent = false;
        }

        /// <summary>Ends the motion early, e.g. when hit. Recovery and cooldown still apply.</summary>
        public void Stop()
        {
            if (Moving)
                Elapsed = Spec.Duration;
        }

        /// <summary>Held direction, or facing when there is no horizontal input.</summary>
        public static int Direction(float input, int facing) => input > 0f ? 1 : input < 0f ? -1 : facing;
    }
}
