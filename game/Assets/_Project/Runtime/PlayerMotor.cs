using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AIGC
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        public Transform Visual;
        public Transform Spawn;
        public Collider2D FallZone;
        [SerializeField, Min(0)] private float speed = 7.2f;
        [SerializeField, Min(0)] private float acceleration = 65f;
        [SerializeField, Min(0)] private float jumpSpeed = 12.2f;
        [SerializeField, Min(0)] private float coyoteSeconds = 0.10f;
        [SerializeField, Min(0.02f)] private float bufferSeconds = 0.12f;
        [Tooltip("Horizontal deceleration while input is locked, e.g. during hit stun or defeat.")]
        [SerializeField, Min(0)] private float lockedDeceleration = 12f;

        private const float ExitSpeed = 5f, ExitTurn = 0.16f;

        private Rigidbody2D body;
        private CapsuleCollider2D capsule;
        private ContactFilter2D groundFilter;
        private InputAction move;
        private InputAction jump;
        private JumpWindow window;
        private float horizontal;
        private float gravityScale;
        private float dashVelocity;
        private float dashRemaining;
        private bool dashing;
        private bool held;
        private Vector2 heldVelocity;
        private Vector3 way;
        private float leaving = -1f, leaveAfter;

        public bool Grounded { get; private set; }
        /// <summary>Horizontal move input sampled this frame, from -1 to 1.</summary>
        public float MoveInput => horizontal;
        /// <summary>+1 when facing right, -1 when facing left.</summary>
        public int Facing { get; private set; } = 1;
        /// <summary>Ignores run and jump input. Horizontal speed eases to zero, so knockback slides briefly.</summary>
        public bool InputLocked { get; set; }
        /// <summary>Keeps the current facing, e.g. while a strike is committed.</summary>
        public bool FacingLocked { get; set; }
        public bool Dashing => dashing;
        public float RunSpeed => speed;
        /// <summary>True while the player walks out of the room. Only loading another room ends it.</summary>
        public bool Leaving => leaving >= 0f;
        /// <summary>The speed to pose. It differs from the body's while the player walks out of the room.</summary>
        public Vector2 ShownVelocity =>
            Leaving && leaving < leaveAfter ? Vector2.zero : Leaving ? new Vector2(ExitSpeed * Facing, 0f) : body.linearVelocity;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            capsule = GetComponent<CapsuleCollider2D>();
            gravityScale = body.gravityScale;
            groundFilter.SetNormalAngle(45f, 135f);
            groundFilter.useTriggers = false;
            move = InputSystem.actions.FindAction("Player/Move", true);
            jump = InputSystem.actions.FindAction("Player/Jump", true);
        }

        private void Update()
        {
            horizontal = move.ReadValue<Vector2>().x;
            if (jump.WasPressedThisFrame())
                window.Press(bufferSeconds);
            if (Leaving)
                WalkOut();
        }

        private void FixedUpdate()
        {
            if (held)
                return;
            if (Leaving)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                return;
            }
            var velocity = body.linearVelocity;
            // Ignore the previous contact on the first frame of ascent.
            Grounded = velocity.y <= 0.01f && capsule.IsTouching(groundFilter);
            if (dashing && dashRemaining > 0.0001f)
            {
                // A dash suspends gravity, running and jumping. Jump presses stay in the normal buffer.
                window.Age(Grounded, coyoteSeconds, Time.fixedDeltaTime);
                dashRemaining -= Time.fixedDeltaTime;
                body.linearVelocity = new Vector2(dashVelocity, 0f);
                return;
            }

            if (dashing)
            {
                StopDash();
                // Leave the dash at no more than run speed, then accelerate normally.
                velocity.x = Mathf.Clamp(velocity.x, -speed, speed);
            }

            if (InputLocked)
            {
                window.Age(Grounded, coyoteSeconds, Time.fixedDeltaTime);
                velocity.x = Mathf.MoveTowards(velocity.x, 0f, lockedDeceleration * Time.fixedDeltaTime);
                body.linearVelocity = velocity;
                return;
            }

            if (window.Tick(Grounded, coyoteSeconds, Time.fixedDeltaTime))
            {
                velocity.y = jumpSpeed;
                Grounded = false;
            }

            velocity.x = Mathf.MoveTowards(velocity.x, horizontal * speed, acceleration * Time.fixedDeltaTime);
            body.linearVelocity = velocity;
            if (horizontal != 0f && !FacingLocked)
                Face(horizontal < 0f ? -1 : 1);
        }

        public void Face(int direction)
        {
            Facing = direction < 0 ? -1 : 1;
            Visual.localRotation = Quaternion.Euler(0f, Facing < 0 ? 180f : 0f, 0f);
        }

        /// <summary>
        /// Stops the body where it is and later lets it go on at the same speed. A jump press waits meanwhile. A dash, a
        /// knock or a warp ends the hold.
        /// </summary>
        public void Hold(bool on)
        {
            if (held == on)
                return;
            if (on)
            {
                heldVelocity = body.linearVelocity;
                body.linearVelocity = Vector2.zero;
                body.gravityScale = 0f;
            }
            else
            {
                body.linearVelocity = heldVelocity;
                body.gravityScale = dashing ? 0f : gravityScale;
            }
            held = on;
        }

        /// <summary>Moves horizontally at a fixed speed for the given time with gravity suspended.</summary>
        public void Dash(float velocityX, float seconds)
        {
            Hold(false);
            dashing = true;
            dashVelocity = velocityX;
            dashRemaining = seconds;
            body.gravityScale = 0f;
            body.linearVelocity = new Vector2(velocityX, 0f);
        }

        /// <summary>Replaces the current velocity and ends any dash.</summary>
        public void Knock(Vector2 velocity)
        {
            Hold(false);
            StopDash();
            body.linearVelocity = velocity;
        }

        /// <summary>Moves the body to a point without a camera sweep and clears its velocity.</summary>
        public void Warp(Vector2 position)
        {
            var target = new Vector3(position.x, position.y, 0f);
            Vector3 delta = target - transform.position;
            Hold(false);
            body.linearVelocity = Vector2.zero;
            body.position = position;
            // Cinemachine reads the render transform before the next physics step.
            transform.position = target;
            CinemachineCore.OnTargetObjectWarped(transform, delta);
        }

        /// <summary>
        /// Hands the player over to a room exit. The body stops, and only the visual walks on in the given direction,
        /// which may lead into the picture. With a wait, the player first turns that way and stands.
        /// </summary>
        public void Leave(Vector3 direction, float wait = 0f)
        {
            if (Leaving)
                return;
            leaveAfter = wait;
            Hold(false);
            StopDash();
            way = direction.normalized;
            if (Mathf.Abs(way.x) > 0.5f)
                Face(way.x < 0f ? -1 : 1);
            leaving = 0f;
        }

        private void WalkOut()
        {
            leaving += Time.deltaTime;
            var from = Quaternion.Euler(0f, Facing < 0 ? 180f : 0f, 0f);
            var to = Quaternion.Euler(0f, -Mathf.Atan2(way.z, way.x) * Mathf.Rad2Deg, 0f);
            Visual.localRotation = Quaternion.Slerp(from, to, leaving / ExitTurn);
            if (leaving >= leaveAfter)
                Visual.localPosition += way * (ExitSpeed * Time.deltaTime);
        }

        private void StopDash()
        {
            if (!dashing)
                return;
            dashing = false;
            dashRemaining = 0f;
            body.gravityScale = gravityScale;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other != FallZone)
                return;

            StopDash();
            window = default;
            Warp(Spawn.position);
            Grounded = false;
            Face(1);
        }
    }
}
