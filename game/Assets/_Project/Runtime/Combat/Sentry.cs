using System;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Stationary ranged enemy. Tracks the target, locks its aim halfway through a glowing charge, then fires a
    /// slow projectile that can be jumped, dodged through or struck. Shots fly horizontally unless Aim At Target
    /// is on, in which case each shot heads for the target's position at the moment the aim locks. With Knockable
    /// on, hits slide it back along X within its leash, and a staggering hit also cancels the shot being aimed and
    /// knocks it into a short hop. A kinematic Rigidbody2D on the same object, if present, smooths that motion.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class Sentry : MonoBehaviour, IHostile
    {
        private const float Tolerance = 0.0001f;
        public enum State { Idle, Aim, Cooldown, Stagger, Defeated }

        public Transform Visual;
        public Transform Muzzle;
        public Transform Lens;
        public Projectile ProjectilePrefab;
        [SerializeField, Min(0.02f)] private float aim = 0.75f;
        [SerializeField, Min(0)] private float cooldown = 1.25f;
        [Tooltip("Horizontal distance within which the sentry keeps firing.")]
        [SerializeField, Min(0)] private float range = 18f;
        [SerializeField, Min(0)] private float projectileSpeed = 7f;
        [Tooltip("Aim each shot at the target when the aim locks, for a shooter above or below the target.")]
        [SerializeField] private bool aimAtTarget;
        [Tooltip("Steepest aimed shot, in degrees from horizontal.")]
        [SerializeField, Range(0f, 80f)] private float maxAimAngle = 35f;
        [SerializeField] private Color telegraphTint = new(1f, 0.42f, 0.08f);
        [SerializeField, Min(0)] private float removeAfter = 1f;
        [Header("Hit reaction")]
        [Tooltip("Hits push the sentry back and staggering hits interrupt it. Off keeps it fixed in place.")]
        [SerializeField] private bool knockable;
        [SerializeField, Min(0)] private float stagger = 0.7f;
        [Tooltip("Slows a knocked sentry, in units per second squared.")]
        [SerializeField, Min(0.01f)] private float slideDeceleration = 12f;
        [SerializeField, Min(0.01f)] private float hopGravity = 30f;
        [Tooltip("World X range a knocked sentry stays within, such as the edges of its ledge.")]
        [SerializeField] private Vector2 leash = new(-1000f, 1000f);

        private Health health;
        private Rigidbody2D body;
        private Vector2 knock;
        private float lift;
        private float groundY;
        private CombatFeedback feedback;
        private Transform target;
        private Vector3 lensRest = Vector3.one;

        public event Action<Projectile> Fired;
        public State Current { get; private set; }
        public float StateTime { get; private set; }
        public float AimSeconds => aim;
        public float CooldownSeconds => cooldown;
        public float StaggerSeconds => stagger;
        public float ProjectileSpeed => projectileSpeed;
        public bool Knockable => knockable;
        public Vector2 Leash => leash;
        /// <summary>Height above the ground during a knocked hop.</summary>
        public float Lift => lift;
        /// <summary>Unit direction of the next shot. Tracks the target until the aim locks.</summary>
        public Vector2 AimDirection { get; private set; } = Vector2.left;
        public int Facing { get; private set; } = -1;
        public Health Health => health;

        private void Awake()
        {
            health = GetComponent<Health>();
            feedback = GetComponent<CombatFeedback>();
            body = GetComponent<Rigidbody2D>();
            groundY = transform.position.y;
            if (knockable)
                health.Damaged += OnDamaged;
            health.Died += () => Enter(State.Defeated);
            if (Lens != null)
                lensRest = Lens.localScale;
            Face(Facing);
        }

        public void Engage(Transform newTarget)
        {
            target = newTarget;
            if (Current == State.Idle)
                Enter(State.Aim);
        }

        private void FixedUpdate()
        {
            // A strike that lands stops it for a moment. The knockback starts afterwards.
            if (health.Frozen)
                return;
            StateTime += Time.fixedDeltaTime;
            switch (Current)
            {
                case State.Aim:
                    if (StateTime < aim * 0.5f)
                    {
                        FaceTarget();
                        TrackAim();
                    }
                    if (StateTime + Tolerance >= aim)
                    {
                        Fire();
                        Enter(State.Cooldown);
                    }
                    break;
                case State.Cooldown:
                    if (StateTime + Tolerance >= cooldown && Mathf.Abs(target.position.x - transform.position.x) <= range)
                        Enter(State.Aim);
                    break;
                case State.Stagger:
                    if (StateTime + Tolerance >= stagger)
                        Resume();
                    break;
                case State.Defeated:
                    if (StateTime >= removeAfter)
                        gameObject.SetActive(false);
                    break;
            }
            if (knockable)
                Slide(Time.fixedDeltaTime);
        }

        private void OnDamaged(HitInfo hit)
        {
            if (Current == State.Defeated)
                return;
            knock.x = hit.Knockback.x;
            if (!hit.Staggers)
                return;
            // A staggering hit launches the sentry even when it is the last one.
            knock.y = Mathf.Max(knock.y, hit.Knockback.y);
            if (Mathf.Abs(hit.Knockback.x) > 0.01f)
                Face(hit.Knockback.x > 0f ? -1 : 1);
            if (!health.Dead)
                Enter(State.Stagger);
        }

        /// <summary>After a stagger, draws again at once if the target is in range, else waits for it.</summary>
        private void Resume()
        {
            if (target == null)
            {
                Enter(State.Idle);
                return;
            }
            Enter(State.Cooldown);
            StateTime = cooldown;
        }

        private void Slide(float dt)
        {
            if (knock == Vector2.zero && lift <= 0f)
                return;
            Vector2 position = body != null ? body.position : (Vector2)transform.position;
            knock.x = Mathf.MoveTowards(knock.x, 0f, slideDeceleration * dt);
            float x = position.x + knock.x * dt;
            if (x < leash.x || x > leash.y)
            {
                x = Mathf.Clamp(x, leash.x, leash.y);
                knock.x = 0f;
            }
            knock.y -= hopGravity * dt;
            lift = Mathf.Max(0f, lift + knock.y * dt);
            if (lift <= 0f)
                knock.y = 0f;
            var next = new Vector2(x, groundY + lift);
            if (body != null)
                body.MovePosition(next);
            else
                transform.position = new Vector3(next.x, next.y, transform.position.z);
        }

        private void Fire()
        {
            if (ProjectilePrefab == null)
                return;
            var position = Muzzle != null ? Muzzle.position : transform.position;
            var projectile = Instantiate(ProjectilePrefab, new Vector3(position.x, position.y, 0f), Quaternion.identity);
            projectile.Launch(AimDirection * projectileSpeed);
            Fired?.Invoke(projectile);
        }

        private void FaceTarget()
        {
            float dx = target.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.05f)
                Face(dx < 0f ? -1 : 1);
        }

        private void TrackAim()
        {
            if (!aimAtTarget || target == null)
            {
                AimDirection = new Vector2(Facing, 0f);
                return;
            }
            Vector2 origin = Muzzle != null ? Muzzle.position : transform.position;
            Vector2 offset = (Vector2)target.position - origin;
            float angle = Mathf.Clamp(Mathf.Atan2(offset.y, Mathf.Abs(offset.x)) * Mathf.Rad2Deg, -maxAimAngle, maxAimAngle);
            float radians = angle * Mathf.Deg2Rad;
            AimDirection = new Vector2(Facing * Mathf.Cos(radians), Mathf.Sin(radians));
        }

        private void Enter(State state)
        {
            Current = state;
            StateTime = 0f;
        }

        private void Face(int direction)
        {
            Facing = direction < 0 ? -1 : 1;
            AimDirection = new Vector2(Facing * Mathf.Abs(AimDirection.x), AimDirection.y);
            if (Visual != null)
                Visual.localRotation = Quaternion.Euler(0f, Facing < 0 ? 180f : 0f, 0f);
        }

        private void LateUpdate()
        {
            bool aiming = Current == State.Aim;
            float t = aiming ? Mathf.Clamp01(StateTime / aim) : 0f;
            if (Lens != null)
                Lens.localScale = lensRest * (1f + 1.2f * t);
            if (feedback != null)
                feedback.Tint = aiming && Mathf.Repeat(StateTime * Mathf.Lerp(5f, 14f, t), 1f) < 0.6f ? telegraphTint : null;
        }
    }
}
