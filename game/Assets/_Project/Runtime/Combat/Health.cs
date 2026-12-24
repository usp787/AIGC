using System;
using UnityEngine;

namespace AIGC
{
    public enum Team { Player, Enemy }

    public readonly struct HitInfo
    {
        public readonly int Damage;
        public readonly Vector2 Knockback;
        public readonly bool Staggers;
        /// <summary>Seconds the target stands still on contact before the knockback moves it. See <see cref="Health.Freeze"/>.</summary>
        public readonly float Freeze;

        public HitInfo(int damage, Vector2 knockback, bool staggers = false, float freeze = 0f)
        {
            Damage = damage;
            Knockback = knockback;
            Staggers = staggers;
            Freeze = freeze;
        }
    }

    /// <summary>Hit points and invulnerability. Times use the physics clock because hits resolve in FixedUpdate.</summary>
    [DisallowMultipleComponent]
    public sealed class Health : MonoBehaviour
    {
        private const float Tolerance = 0.0001f;
        [SerializeField, Min(1)] private int max = 5;
        [SerializeField] private Team team = Team.Enemy;
        [Tooltip("Seconds of invulnerability after taking damage.")]
        [SerializeField, Min(0)] private float hitGrace;
        private int current = -1;

        public event Action<HitInfo> Damaged;
        public event Action Died;
        public event Action Restored;

        public int Max => max;
        public Team Team => team;
        public int Current
        {
            get => current < 0 ? max : current;
            private set => current = value;
        }
        public bool Dead => Current <= 0;
        public int HitsTaken { get; private set; }
        public HitInfo LastHit { get; private set; }
        /// <summary>Takes hits but never drops below one point. Used by the frame benchmark.</summary>
        public bool Immortal { get; set; }
        public float InvulnerableUntil { get; private set; } = float.NegativeInfinity;
        public bool Invulnerable => Time.fixedTime + Tolerance < InvulnerableUntil;

        private float frozenUntil = float.NegativeInfinity;

        /// <summary>
        /// True during the short stop on contact of a strike. Whoever owns this Health keeps its state timers, motion and
        /// pose still meanwhile. The rest of the game runs on, so input, pausing and other enemies are not affected.
        /// </summary>
        public bool Frozen => Time.fixedTime + Tolerance < frozenUntil;

        /// <summary>Stops the owner for the given seconds, counted from the current physics step.</summary>
        public void Freeze(float seconds) => frozenUntil = Mathf.Max(frozenUntil, Time.fixedTime + seconds);

        public void Thaw() => frozenUntil = float.NegativeInfinity;

        /// <summary>Ignores hits for the given seconds, counted from the current physics step.</summary>
        public void Shield(float seconds) => InvulnerableUntil = Mathf.Max(InvulnerableUntil, Time.fixedTime + seconds);

        public bool TryDamage(in HitInfo hit)
        {
            if (Dead || Invulnerable)
                return false;
            Current = Mathf.Max(Current - hit.Damage, Immortal ? 1 : 0);
            HitsTaken++;
            LastHit = hit;
            if (hitGrace > 0f)
                Shield(hitGrace);
            if (hit.Freeze > 0f)
                Freeze(hit.Freeze);
            Damaged?.Invoke(hit);
            if (Dead)
                Died?.Invoke();
            return true;
        }

        public void Restore()
        {
            Current = max;
            InvulnerableUntil = float.NegativeInfinity;
            Thaw();
            Restored?.Invoke();
        }
    }
}
