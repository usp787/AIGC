using System.Collections.Generic;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Kinematic enemy shot. Damages the player once, then disappears. Solid geometry and a player strike also
    /// remove it. It passes through an invulnerable target, so a dodge can slip through it.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Health))]
    public sealed class Projectile : MonoBehaviour
    {
        [SerializeField, Min(0)] private int damage = 1;
        [SerializeField] private Vector2 knockback = new(5f, 4f);
        [SerializeField, Min(0.01f)] private float radius = 0.22f;
        [SerializeField, Min(0)] private float lifetime = 4f;

        private readonly HashSet<Health> struck = new();
        private readonly List<Collider2D> blockers = new();
        private Rigidbody2D body;
        private float age;

        public Vector2 Velocity { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            GetComponent<Health>().Died += () => Destroy(gameObject);
        }

        public void Launch(Vector2 velocity) => Velocity = velocity;

        private void FixedUpdate()
        {
            age += Time.fixedDeltaTime;
            Vector2 next = body.position + Velocity * Time.fixedDeltaTime;
            var hit = new HitInfo(damage, new Vector2(Velocity.x < 0f ? -knockback.x : knockback.x, knockback.y));
            if (age >= lifetime || HitQuery.Strike(next, Vector2.one * (2f * radius), Team.Enemy, hit, struck) > 0 || Blocked(next))
            {
                Destroy(gameObject);
                return;
            }
            body.MovePosition(next);
        }

        private bool Blocked(Vector2 position)
        {
            var solid = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = LayerMask.GetMask("Default") };
            return Physics2D.OverlapCircle(position, radius, solid, blockers) > 0;
        }
    }
}
