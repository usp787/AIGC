using System;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Stationary ranged enemy. Tracks the target, locks its aim halfway through a glowing charge, then fires a
    /// slow projectile that can be jumped, dodged through or struck. Shots fly horizontally unless Aim At Target
    /// is on, in which case each shot heads for the target's position at the moment the aim locks.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class Sentry : MonoBehaviour, IHostile
    {
        private const float Tolerance = 0.0001f;
        public enum State { Idle, Aim, Cooldown, Defeated }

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

        private Health health;
        private CombatFeedback feedback;
        private Transform target;
        private Vector3 lensRest = Vector3.one;

        public event Action<Projectile> Fired;
        public State Current { get; private set; }
        public float StateTime { get; private set; }
        public float AimSeconds => aim;
        public float CooldownSeconds => cooldown;
        /// <summary>Unit direction of the next shot. Tracks the target until the aim locks.</summary>
        public Vector2 AimDirection { get; private set; } = Vector2.left;
        public int Facing { get; private set; } = -1;
        public Health Health => health;

        private void Awake()
        {
            health = GetComponent<Health>();
            feedback = GetComponent<CombatFeedback>();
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
                case State.Defeated:
                    if (StateTime >= removeAfter)
                        gameObject.SetActive(false);
                    break;
            }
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
