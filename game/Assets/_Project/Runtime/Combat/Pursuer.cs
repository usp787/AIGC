using System;
using System.Collections.Generic;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Melee enemy. Chases within its leash, stops and raises its blade for a readable windup, swings once, then
    /// recovers. Normal hits push it back. Staggering hits interrupt any state except defeat.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Health))]
    public sealed class Pursuer : MonoBehaviour, IHostile
    {
        private const float Tolerance = 0.0001f;
        public enum State { Idle, Chase, Windup, Swing, Recover, Stagger, Defeated }

        public Transform Visual;
        public Transform Arm;
        [Header("Movement")]
        [SerializeField, Min(0)] private float speed = 3.4f;
        [SerializeField, Min(0)] private float acceleration = 30f;
        [Tooltip("World X range the pursuer will walk within.")]
        [SerializeField] private Vector2 leash = new(-1000f, 1000f);
        [Header("Attack")]
        [SerializeField, Min(0)] private float engageRange = 1.6f;
        [SerializeField, Min(0)] private float verticalReach = 1.5f;
        [SerializeField, Min(0)] private float windup = 0.5f;
        [SerializeField, Min(0.02f)] private float swing = 0.12f;
        [SerializeField, Min(0)] private float recover = 0.6f;
        [SerializeField, Min(0)] private float stagger = 0.45f;
        [SerializeField, Min(0)] private int damage = 1;
        [SerializeField] private Vector2 knockback = new(6f, 5f);
        [SerializeField] private Vector2 hitboxOffset = new(1.05f, 0.1f);
        [SerializeField] private Vector2 hitboxSize = new(1.5f, 1.3f);
        [Header("Presentation")]
        [SerializeField] private Color telegraphTint = new(1f, 0.42f, 0.08f);
        [SerializeField, Min(0)] private float removeAfter = 1f;

        private readonly HashSet<Health> struck = new();
        private Rigidbody2D body;
        private Health health;
        private CombatFeedback feedback;
        private Transform target;
        private float gravityScale;
        private bool held;
        private Vector2 heldVelocity;

        public event Action<State> StateChanged;
        public State Current { get; private set; }
        public float StateTime { get; private set; }
        public int Facing { get; private set; } = -1;
        public float WindupSeconds => windup;
        public float SwingSeconds => swing;
        public float RecoverSeconds => recover;
        public Health Health => health;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            health = GetComponent<Health>();
            feedback = GetComponent<CombatFeedback>();
            gravityScale = body.gravityScale;
            health.Damaged += OnDamaged;
            health.Died += () => Enter(State.Defeated);
            Face(Facing);
        }

        public void Engage(Transform newTarget)
        {
            target = newTarget;
            if (Current == State.Idle)
                Enter(State.Chase);
        }

        private void FixedUpdate()
        {
            Hold(health.Frozen);
            if (held)
                return;
            float dt = Time.fixedDeltaTime;
            StateTime += dt;
            float desired = 0f;
            float accel = acceleration;
            switch (Current)
            {
                case State.Chase:
                    Vector2 offset = (Vector2)target.position - body.position;
                    if (Mathf.Abs(offset.x) > 0.05f)
                        Face(offset.x < 0f ? -1 : 1);
                    if (Mathf.Abs(offset.x) <= engageRange && Mathf.Abs(offset.y) <= verticalReach)
                        Enter(State.Windup);
                    else
                        desired = Facing * speed;
                    break;
                case State.Windup:
                    if (StateTime + Tolerance >= windup)
                        Enter(State.Swing);
                    break;
                case State.Swing:
                    var center = body.position + new Vector2(hitboxOffset.x * Facing, hitboxOffset.y);
                    var hit = new HitInfo(damage, new Vector2(knockback.x * Facing, knockback.y));
                    HitQuery.Strike(center, hitboxSize, Team.Enemy, hit, struck);
                    if (StateTime + Tolerance >= swing)
                        Enter(State.Recover);
                    break;
                case State.Recover:
                    if (StateTime + Tolerance >= recover)
                        Enter(State.Chase);
                    break;
                case State.Stagger:
                    accel *= 0.25f;
                    if (StateTime + Tolerance >= stagger)
                        Enter(State.Chase);
                    break;
                case State.Defeated:
                    if (StateTime >= removeAfter)
                        gameObject.SetActive(false);
                    return;
            }

            float x = body.position.x;
            if ((x <= leash.x && desired < 0f) || (x >= leash.y && desired > 0f))
                desired = 0f;
            var velocity = body.linearVelocity;
            velocity.x = Mathf.MoveTowards(velocity.x, desired, accel * dt);
            body.linearVelocity = velocity;
        }

        /// <summary>Stands still while a strike is in it, then moves on with the velocity the strike gave it.</summary>
        private void Hold(bool on)
        {
            if (held == on)
                return;
            held = on;
            if (on)
                heldVelocity = body.linearVelocity;
            body.linearVelocity = on ? Vector2.zero : heldVelocity;
            body.gravityScale = on ? 0f : gravityScale;
        }

        private void OnDamaged(HitInfo hit)
        {
            if (Current == State.Defeated)
                return;
            Hold(false);
            var velocity = body.linearVelocity;
            velocity.x = hit.Knockback.x;
            if (hit.Staggers)
                velocity.y = hit.Knockback.y;
            body.linearVelocity = velocity;
            Hold(health.Frozen);
            if (hit.Staggers && !health.Dead)
                Enter(State.Stagger);
        }

        private void Enter(State state)
        {
            Current = state;
            StateTime = 0f;
            if (state == State.Swing)
                struck.Clear();
            if (state == State.Defeated)
            {
                Hold(false);
                body.linearVelocity = new Vector2(0f, Mathf.Min(0f, body.linearVelocity.y));
                Hold(health.Frozen);
            }
            StateChanged?.Invoke(state);
        }

        private void Face(int direction)
        {
            Facing = direction < 0 ? -1 : 1;
            if (Visual != null)
                Visual.localRotation = Quaternion.Euler(0f, Facing < 0 ? 180f : 0f, 0f);
        }

        private void LateUpdate()
        {
            float angle = -30f;
            Color? tint = null;
            switch (Current)
            {
                case State.Windup:
                    float t = Mathf.Clamp01(StateTime / windup);
                    angle = Mathf.Lerp(-30f, 140f, Mathf.SmoothStep(0f, 1f, t * 1.6f));
                    // Pulse faster as the swing approaches.
                    tint = Mathf.Repeat(StateTime * Mathf.Lerp(6f, 16f, t), 1f) < 0.6f ? telegraphTint : Color.Lerp(telegraphTint, Color.white, 0.5f);
                    break;
                case State.Swing:
                    angle = Mathf.Lerp(140f, -95f, Mathf.Clamp01(StateTime / swing));
                    tint = telegraphTint;
                    break;
                case State.Recover:
                    angle = Mathf.Lerp(-95f, -30f, Mathf.Clamp01(StateTime / recover));
                    break;
                case State.Stagger:
                    angle = 60f;
                    break;
            }
            if (Arm != null)
                Arm.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (feedback != null)
                feedback.Tint = tint;
        }
    }
}
