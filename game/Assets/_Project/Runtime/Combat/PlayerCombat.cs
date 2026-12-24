using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AIGC
{
    /// <summary>
    /// Melee chain, dodge and hurt reactions for the courier. Runs before the motor in each physics step, so a
    /// dodge or stagger changes the body in the step that triggers it.
    /// </summary>
    /// <remarks>
    /// Interaction with movement: running and jumping continue during strikes, but facing locks from startup to
    /// the end of the active period. A dodge cancels the chain, suspends gravity, running and jumping for its
    /// motion and keeps jump presses in the normal buffer. During dodge recovery the courier can run and jump but
    /// not attack or dodge. A hit cancels the chain and dodge and locks input for the stun time. A strike that lands
    /// stops the courier and the target for a moment. Presses still count meanwhile, and a dodge breaks out of it.
    /// </remarks>
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(PlayerMotor), typeof(Health))]
    public sealed class PlayerCombat : MonoBehaviour
    {
        [SerializeField] private StrikeSpec[] strikes = DefaultStrikes();
        [Tooltip("Seconds after an unqueued strike ends during which a press continues the chain.")]
        [SerializeField, Min(0)] private float linkTimeout = 0.25f;
        [SerializeField] private DodgeSpec dodgeSpec = DodgeSpec.Default;
        [Tooltip("Seconds without control after taking a hit.")]
        [SerializeField, Min(0)] private float hurtStun = 0.22f;
        [Tooltip("Seconds the courier and the target stand still when a strike lands.")]
        [SerializeField, Min(0)] private float strikeFreeze = 0.06f;
        [Tooltip("The same for the last strike of the chain.")]
        [SerializeField, Min(0)] private float finisherFreeze = 0.12f;

        [Header("Presentation")]
        public Transform Blade;
        public Renderer BladeEdge;
        public Material FinisherMaterial;
        [SerializeField] private Color dodgeTint = new(0.55f, 0.95f, 1f);

        private readonly HashSet<Health> struck = new();
        private readonly List<Vector2> contacts = new();
        private PlayerMotor motor;
        private Health health;
        private Rigidbody2D body;
        private CombatFeedback feedback;
        private InputAction attackAction;
        private InputAction dodgeAction;
        private Material bladeMaterial;
        private Vector3 bladeRest;
        private bool attackPressed;
        private bool dodgePressed;
        private float stunRemaining;
        private int strikeId, landedId;
        private float impact;

        public event Action<int> StrikeStarted;
        /// <summary>A strike hit something: its index in the chain and the point of contact, once per target.</summary>
        public event Action<int, Vector2> StrikeLanded;
        public event Action DodgeStarted;

        public ComboChain Chain { get; private set; }
        public DodgeRules Dodge { get; private set; }
        public PlayerMotor Motor => motor;
        public Health Health => health;
        public bool Stunned => stunRemaining > 0f;
        /// <summary>True while a strike that landed holds still.</summary>
        public bool Frozen => health.Frozen;
        /// <summary>Seconds into the current strike for the rendered frame.</summary>
        public float StrikeTime => Chain.Elapsed + (Frozen ? 0f : Mathf.Clamp(Time.time - Time.fixedTime, 0f, Time.fixedDeltaTime));
        public IReadOnlyList<StrikeSpec> Strikes => strikes;

        public static StrikeSpec[] DefaultStrikes() => new[]
        {
            new StrikeSpec
            {
                Startup = 0.06f, Active = 0.10f, Recovery = 0.18f, LinkAfter = 0.20f, Damage = 1,
                Knockback = new Vector2(2.5f, 0f), HitboxOffset = new Vector2(0.85f, 0.1f), HitboxSize = new Vector2(1.5f, 1.1f)
            },
            new StrikeSpec
            {
                Startup = 0.06f, Active = 0.10f, Recovery = 0.18f, LinkAfter = 0.20f, Damage = 1,
                Knockback = new Vector2(2.5f, 0f), HitboxOffset = new Vector2(0.85f, 0.1f), HitboxSize = new Vector2(1.5f, 1.1f)
            },
            new StrikeSpec
            {
                Startup = 0.10f, Active = 0.12f, Recovery = 0.30f, LinkAfter = 0.52f, Damage = 2, Staggers = true,
                Knockback = new Vector2(8f, 4f), HitboxOffset = new Vector2(1.0f, 0.1f), HitboxSize = new Vector2(2.0f, 1.4f)
            }
        };

        /// <summary>World-space hitbox centre of a strike for the current position and facing.</summary>
        public Vector2 HitboxCenter(in StrikeSpec strike) =>
            body.position + new Vector2(strike.HitboxOffset.x * motor.Facing, strike.HitboxOffset.y);

        private void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            health = GetComponent<Health>();
            body = GetComponent<Rigidbody2D>();
            feedback = GetComponent<CombatFeedback>();
            attackAction = InputSystem.actions.FindAction("Player/Attack", true);
            dodgeAction = InputSystem.actions.FindAction("Player/Dodge", true);
            Chain = new ComboChain(strikes, linkTimeout);
            Dodge = new DodgeRules(dodgeSpec);
            health.Damaged += OnDamaged;
            health.Died += OnDied;
            if (Blade != null)
            {
                bladeRest = Blade.localPosition;
                Blade.gameObject.SetActive(false);
            }
            if (BladeEdge != null)
                bladeMaterial = BladeEdge.sharedMaterial;
        }

        private void Update()
        {
            // Latch fresh presses until the next physics step. A held button never repeats.
            attackPressed |= attackAction.WasPressedThisFrame();
            // B on a gamepad is also the interact key. A press that used something is not a dodge.
            dodgePressed |= dodgeAction.WasPressedThisFrame() && !Interaction.TookPress;
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Dodge.Tick(dt, motor.Grounded);
            motor.Hold(health.Frozen);
            if (health.Frozen)
            {
                bool able = !health.Dead && stunRemaining <= 0f;
                if (dodgePressed && able && Dodge.TryStart(motor.Grounded))
                    StartDodge();
                else if (attackPressed && able)
                    Chain.Press();
                attackPressed = dodgePressed = false;
                return;
            }
            Chain.Tick(dt);
            if (impact > 0f)
            {
                // One step after the hit, when the blade has reached the target.
                health.Freeze(impact);
                motor.Hold(true);
                impact = 0f;
            }
            if (stunRemaining > 0f && (stunRemaining -= dt) <= 0.0001f)
            {
                stunRemaining = 0f;
                motor.InputLocked = health.Dead;
            }

            bool free = !health.Dead && stunRemaining <= 0f;
            if (dodgePressed && free && Dodge.TryStart(motor.Grounded))
                StartDodge();
            if (attackPressed && free && !Dodge.Busy)
                Chain.Press();
            attackPressed = dodgePressed = false;

            if (Chain.Started != strikeId)
                BeginStrike();
            var phase = Chain.Phase;
            motor.FacingLocked = phase == StrikePhase.Startup || phase == StrikePhase.Active;
            if (phase == StrikePhase.Active)
            {
                var strike = Chain.Current;
                int facing = motor.Facing;
                float freeze = Chain.IsFinisher ? finisherFreeze : strikeFreeze;
                // The target stops at once and the courier one step later. Both move on together.
                var hit = new HitInfo(strike.Damage, new Vector2(strike.Knockback.x * facing, strike.Knockback.y), strike.Staggers,
                    freeze > 0f ? freeze + dt : 0f);
                contacts.Clear();
                if (HitQuery.Strike(HitboxCenter(strike), strike.HitboxSize, Team.Player, hit, struck, contacts) > 0 && landedId != strikeId)
                {
                    landedId = strikeId;
                    impact = freeze;
                }
                foreach (var point in contacts)
                    StrikeLanded?.Invoke(Chain.Index, point);
            }
        }

        /// <summary>Drops the current strike and any stop on contact.</summary>
        private void CancelStrike()
        {
            Chain.Cancel();
            impact = 0f;
            health.Thaw();
            motor.Hold(false);
        }

        private void StartDodge()
        {
            CancelStrike();
            int direction = DodgeRules.Direction(motor.MoveInput, motor.Facing);
            motor.Face(direction);
            motor.Dash(direction * dodgeSpec.Speed, dodgeSpec.Duration);
            health.Shield(dodgeSpec.Invulnerable);
            DodgeStarted?.Invoke();
        }

        private void BeginStrike()
        {
            strikeId = Chain.Started;
            struck.Clear();
            // Each new strike may turn toward the held direction before its facing locks.
            if (motor.MoveInput != 0f)
                motor.Face(motor.MoveInput < 0f ? -1 : 1);
            StrikeStarted?.Invoke(Chain.Index);
        }

        private void OnDamaged(HitInfo hit)
        {
            CancelStrike();
            Dodge.Stop();
            motor.Knock(hit.Knockback);
            motor.InputLocked = true;
            stunRemaining = hurtStun;
        }

        private void OnDied()
        {
            CancelStrike();
            Dodge.Stop();
            motor.InputLocked = true;
            stunRemaining = 0f;
        }

        private void LateUpdate()
        {
            if (feedback != null)
            {
                feedback.Tint = Dodge.Invulnerable ? dodgeTint : null;
                feedback.Blink = health.Invulnerable && !Dodge.Invulnerable && !health.Dead;
            }

            if (Blade == null)
                return;
            bool show = !Chain.Idle;
            if (Blade.gameObject.activeSelf != show)
                Blade.gameObject.SetActive(show);
            if (!show)
                return;

            // Presentation only. The blade reaches the target early in the active time and then runs on.
            var strike = Chain.Current;
            float t = 0.75f * strike.Crossed(StrikeTime) + 0.25f * strike.RunOn(StrikeTime);
            if (Chain.IsFinisher)
            {
                Blade.localPosition = bladeRest + new Vector3(Mathf.Lerp(-0.25f, 0.45f, t), 0f, 0f);
                Blade.localRotation = Quaternion.Euler(0f, 0f, -90f);
                Blade.localScale = new Vector3(1.6f, Mathf.Lerp(1f, 1.5f, t), 1.6f);
            }
            else
            {
                bool rising = Chain.Index % 2 == 1;
                Blade.localPosition = bladeRest;
                Blade.localRotation = Quaternion.Euler(0f, 0f, rising ? Mathf.Lerp(-70f, 110f, t) : Mathf.Lerp(120f, -60f, t));
                Blade.localScale = Vector3.one;
            }
            if (BladeEdge != null && FinisherMaterial != null)
                BladeEdge.sharedMaterial = Chain.IsFinisher ? FinisherMaterial : bladeMaterial;
        }

        private void OnDrawGizmosSelected()
        {
            if (body == null || Chain == null || Chain.Phase != StrikePhase.Active)
                return;
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(HitboxCenter(Chain.Current), Chain.Current.HitboxSize);
        }
    }
}
