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

        public HitInfo(int damage, Vector2 knockback, bool staggers = false)
        {
            Damage = damage;
            Knockback = knockback;
            Staggers = staggers;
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
            Damaged?.Invoke(hit);
            if (Dead)
                Died?.Invoke();
            return true;
        }

        public void Restore()
        {
            Current = max;
            InvulnerableUntil = float.NegativeInfinity;
            Restored?.Invoke();
        }
    }
}
