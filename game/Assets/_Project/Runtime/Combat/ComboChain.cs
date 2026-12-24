using System;
using UnityEngine;

namespace AIGC
{
    public enum StrikePhase { None, Startup, Active, Recovery }

    /// <summary>Timing, damage and reach of one melee strike. Times are seconds from the start of the strike.</summary>
    [Serializable]
    public struct StrikeSpec
    {
        [Min(0)] public float Startup;
        [Min(0.02f)] public float Active;
        [Min(0)] public float Recovery;
        [Tooltip("Seconds after the strike starts when a queued follow-up begins.")]
        [Min(0)] public float LinkAfter;
        [Min(0)] public int Damage;
        [Tooltip("Velocity given to the target. X points along the attacker's facing.")]
        public Vector2 Knockback;
        [Tooltip("Interrupts enemy attacks.")]
        public bool Staggers;
        [Tooltip("Hitbox centre relative to the body. X points along the attacker's facing.")]
        public Vector2 HitboxOffset;
        public Vector2 HitboxSize;

        /// <summary>
        /// Seconds before and after the start of the active time in which the weapon crosses from the wind-up to the
        /// target. That is two or three frames, so the strongest pose stands when a hit freezes it.
        /// </summary>
        public const float Snap = 0.02f;

        public float ActiveEnd => Startup + Active;
        public float Duration => Startup + Active + Recovery;

        /// <summary>For poses: how far the weapon has crossed at a time, 0 in the wind-up and 1 at contact.</summary>
        public float Crossed(float time)
        {
            float t = Mathf.InverseLerp(Startup - Snap, Startup + Snap, time);
            return t * t;
        }

        /// <summary>For poses: how far the weapon has run on after contact, 0 to 1 at the end of the active time.</summary>
        public float RunOn(float time)
        {
            float t = 1f - Mathf.InverseLerp(Startup + Snap, ActiveEnd, time);
            return 1f - t * t;
        }
    }

    /// <summary>
    /// Melee chain rules advanced by elapsed time. A fresh press starts a strike when idle. From the start of a
    /// strike's active period until the end of its recovery, one more press queues the next strike, which begins
    /// at LinkAfter. Further presses in that window are ignored, as are presses during startup and during the
    /// finisher. After an unqueued strike ends, a press continues the chain only within the link timeout.
    /// </summary>
    public sealed class ComboChain
    {
        private const float Tolerance = 0.0001f;
        private readonly StrikeSpec[] strikes;
        private readonly float linkTimeout;
        private int next;
        private float linger;

        public ComboChain(StrikeSpec[] strikes, float linkTimeout)
        {
            if (strikes == null || strikes.Length == 0)
                throw new ArgumentException("A chain needs at least one strike.", nameof(strikes));
            this.strikes = strikes;
            this.linkTimeout = linkTimeout;
        }

        /// <summary>Index of the current strike, or -1 when idle.</summary>
        public int Index { get; private set; } = -1;
        /// <summary>Number of strikes started. Changes whenever a new strike begins.</summary>
        public int Started { get; private set; }
        public float Elapsed { get; private set; }
        public bool Queued { get; private set; }
        /// <summary>Index the next press starts from when idle.</summary>
        public int NextIndex => Index < 0 ? next : Index + 1;
        public bool Idle => Index < 0;
        public bool IsFinisher => Index == strikes.Length - 1;
        public StrikeSpec Current => strikes[Mathf.Max(Index, 0)];

        public StrikePhase Phase
        {
            get
            {
                if (Index < 0)
                    return StrikePhase.None;
                var strike = strikes[Index];
                if (Elapsed + Tolerance < strike.Startup)
                    return StrikePhase.Startup;
                return Elapsed + Tolerance < strike.ActiveEnd ? StrikePhase.Active : StrikePhase.Recovery;
            }
        }

        /// <summary>Handles one fresh press. Returns true when a strike starts immediately.</summary>
        public bool Press()
        {
            if (Index < 0)
            {
                Begin(next);
                return true;
            }

            if (Queued || IsFinisher || Phase == StrikePhase.Startup)
                return false;
            if (Elapsed + Tolerance >= strikes[Index].LinkAfter)
            {
                Begin(Index + 1);
                return true;
            }

            Queued = true;
            return false;
        }

        public void Tick(float deltaTime)
        {
            if (Index < 0)
            {
                if (next > 0 && (linger -= deltaTime) <= Tolerance)
                    next = 0;
                return;
            }

            Elapsed += deltaTime;
            var strike = strikes[Index];
            if (Queued && Elapsed + Tolerance >= Mathf.Min(strike.LinkAfter, strike.Duration))
            {
                Begin(Index + 1);
                return;
            }

            if (Elapsed + Tolerance >= strike.Duration)
            {
                next = IsFinisher ? 0 : Index + 1;
                linger = linkTimeout;
                Index = -1;
                Elapsed = 0f;
            }
        }

        /// <summary>Drops the current strike, any queued press and the chain position.</summary>
        public void Cancel()
        {
            Index = -1;
            next = 0;
            linger = 0f;
            Elapsed = 0f;
            Queued = false;
        }

        private void Begin(int index)
        {
            Index = index;
            Elapsed = 0f;
            Queued = false;
            next = 0;
            Started++;
        }
    }
}
