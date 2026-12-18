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

        private Rigidbody2D body;
        private CapsuleCollider2D capsule;
        private ContactFilter2D groundFilter;
        private InputAction move;
        private InputAction jump;
        private JumpWindow window;
        private float horizontal;

        public bool Grounded { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            capsule = GetComponent<CapsuleCollider2D>();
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
        }

        private void FixedUpdate()
        {
            var velocity = body.linearVelocity;
            // Ignore the previous contact on the first frame of ascent.
            Grounded = velocity.y <= 0.01f && capsule.IsTouching(groundFilter);
            if (window.Tick(Grounded, coyoteSeconds, Time.fixedDeltaTime))
            {
                velocity.y = jumpSpeed;
                Grounded = false;
            }

            velocity.x = Mathf.MoveTowards(velocity.x, horizontal * speed, acceleration * Time.fixedDeltaTime);
            body.linearVelocity = velocity;
            if (horizontal != 0f)
                Visual.localRotation = Quaternion.Euler(0f, horizontal < 0f ? 180f : 0f, 0f);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other != FallZone)
                return;

            Vector3 delta = Spawn.position - transform.position;
            body.linearVelocity = Vector2.zero;
            body.position = Spawn.position;
            // Cinemachine reads the render transform before the next physics step.
            transform.position = Spawn.position;
            window = default;
            Grounded = false;
            Visual.localRotation = Quaternion.identity;
            CinemachineCore.OnTargetObjectWarped(transform, delta);
        }
    }
}
