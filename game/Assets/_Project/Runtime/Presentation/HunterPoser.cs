using System.Collections.Generic;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Procedural poses for the hunter model, driven by the motor and combat state on the parent body. Strike
    /// poses follow the chain's startup, active and recovery times exactly, so the saber is on the target from
    /// the start of the active window that PlayerCombat uses for hits. While a strike that landed holds still, the
    /// pose does too. The legs use a distance-driven gait with IK, so the planted foot does not slide. Coat tails follow the thighs, and optional trailing pieces (a scarf tail,
    /// a helmet crest, a hat feather or a ponytail) lag behind. Presentation only: the body never moves because of
    /// a pose.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class HunterPoser : BlockoutPoser
    {
        public enum WeaponState { Sheathed, Drawn, Sheathing }
        private enum Action { None, Strike, Dodge, Hurt, Dead }

        private const float SheatheDelay = 2.05f;
        private const float FlourishDuration = 0.36f;
        private const float AlignDuration = 0.20f;
        private const float SlideDuration = 0.24f;
        private const float SheatheDuration = FlourishDuration + AlignDuration + SlideDuration;
        private const float ScabbardAngleDeg = -148f;
        /// <summary>The bend of the left wrist that lays the glove over the hilt. Any lower and the fingers dangle beside it.</summary>
        private const float HiltHand = 22f;
        /// <summary>Strides per second of the heroine at a slow walk and at full speed. A stride is two steps.</summary>
        private const float WalkCadence = 0.9f, RunCadence = 1.75f;
        /// <summary>
        /// How far ahead of her hips the leading foot comes down at the end of a dodge. A run takes that foot over as the
        /// first of its stride. When she stops, a small second step brings it back into her guard.
        /// </summary>
        private const float DodgeStep = 0.49f;
        /// <summary>Seconds of that second step.</summary>
        private const float DodgeReturn = 0.18f;
        /// <summary>The cape fling: its length, and when the hand has gathered the cloth, thrown it and starts to sink.</summary>
        private const float FlingSeconds = 0.85f, FlingGathered = 0.15f, FlingThrown = 0.31f, FlingHeld = 0.48f;
        /// <summary>
        /// Degrees the free end of the mantle turns when it is thrown. Against the turn of her chest, so the cloth flies
        /// across the picture and not away from the camera.
        /// </summary>
        private const float FlingTwist = -36f;

        public BladeTrail Trail;
        [SerializeField] private Color strikeTrail = new(0.8f, 0.93f, 1f, 0.8f);
        [SerializeField] private Color finisherTrail = new(1f, 0.64f, 0.2f, 0.9f);
        [SerializeField] private Color flourishTrail = new(0.86f, 0.95f, 1f, 0.30f);
        /// <summary>The spark of the first two strikes. Warm, so it stands out from the cool forest and the pale smear.</summary>
        private static readonly Color StrikeSpark = new(1f, 0.86f, 0.48f);
        // In code and not in the prefab, so that tuning them reaches every saved room.
        /// <summary>The mantle: heavy cloth, slow, with a long travel.</summary>
        private static readonly SwingChain.Feel MantleFeel = new()
            { Drag = 0.24f, First = 1.75f, Last = 1.25f, Damping = 0.5f, FirstLift = 62f, LastLift = 112f, Flutter = 7f };
        /// <summary>The ponytail: lighter and quicker than the mantle.</summary>
        private static readonly SwingChain.Feel HairFeel = new()
            { Drag = 0.27f, First = 2.2f, Last = 1.55f, Damping = 0.42f, FirstLift = 80f, LastLift = 122f, Flutter = 9f };

        private PlayerMotor motor;
        private PlayerCombat combat;
        private Rigidbody2D body;
        private RigJoint coatFront, coatBack, scarfTail, crest, feather, ponytail, ponytailTip, mantleBack, mantleTail;
        private float coatFrontAngle, coatFrontVelocity, coatBackAngle, coatBackVelocity, scarfAngle, scarfVelocity;
        private float crestAngle, crestVelocity, featherAngle, featherVelocity, ponytailAngle, ponytailVelocity;
        private float ponytailTipAngle, ponytailTipVelocity, mantleBackAngle, mantleBackVelocity, mantleTailAngle, mantleTailVelocity;
        private SwingChain mantleChain, hairChain;
        private Vector2 mantleRoot, hairRoot, mantleWind, hairWind;
        private int chainFacing;
        private bool wasGrounded = true;
        private bool jumpedTakeoff;
        private float airTime, landTime = 1f, landImpact, fallSpeed, hurtTime;
        private Action lastAction;
        private int lastStrike = -1;
        private float stance = 0.6f;
        private Vector2 lastVelocity, ball;
        private Vector2 dodgeFrom;
        private float dodgeTime = float.PositiveInfinity, dodgePush, dodgePlant, dodgeFooting, sinceDodge = 1f;
        private float ranFor, sinceRun, flingTime = -1f, clothTwist;
        private bool clothThrown;
        private ImpactBurst burst;

        private Transform saber, scabbard, saberHolster, saberRestParent;
        private Vector3 saberRestPos;
        private Quaternion saberRestRot = Quaternion.identity;
        private WeaponState weaponState = WeaponState.Drawn;
        private float armedTimer, sheatheTime, idleYaw, idleYawVelocity;

        /// <summary>Size of the shown model. A room may show her larger than her body, and the ground then passes fewer of
        /// the model's own metres.</summary>
        private float Size => Mathf.Max(Model.lossyScale.y, 0.01f);

        public Transform Saber => saber;
        public Transform SaberTip { get; private set; }
        public Transform Scabbard => scabbard;
        /// <summary>True while the right or left boot is in the stance part of a full-speed run cycle.</summary>
        public bool RightFootPlanted { get; private set; }
        public bool LeftFootPlanted { get; private set; }
        public Transform RightBoot => footR.Transform;
        public Transform LeftBoot => footL.Transform;
        /// <summary>The ball of each foot, which stays on its spot while the heel rises at the end of a step.</summary>
        public Vector3 RightBall => Ball(footR);
        public Vector3 LeftBall => Ball(footL);
        /// <summary>True while she throws the mantle back after a run.</summary>
        public bool Flinging => flingTime >= 0f;
        /// <summary>The spark of the last strikes that landed. Null until the first one.</summary>
        public ImpactBurst Burst => burst;
        public Transform Headwear { get; private set; }
        public Transform MantleBack => mantleBack.Transform;
        public Transform MantleTail => mantleTail.Transform;
        public Transform Ponytail => ponytail.Transform;
        public Transform PonytailTip => ponytailTip.Transform;
        /// <summary>The separate mantle and ponytail of the illustrated look. Null on models without them.</summary>
        public SwingChain MantleChain => mantleChain;
        public SwingChain HairChain => hairChain;
        public bool IsHeroine => mantleBack.Exists;
        public WeaponState HeroineWeaponState => IsHeroine ? weaponState : WeaponState.Drawn;
        public bool IsWeaponDrawn => !IsHeroine || weaponState != WeaponState.Sheathed;
        public bool IsSheathing => IsHeroine && weaponState == WeaponState.Sheathing;

        protected override string FootJoint => "Boot";

        protected override void Awake()
        {
            base.Awake();
            motor = GetComponentInParent<PlayerMotor>();
            combat = GetComponentInParent<PlayerCombat>();
            body = motor.GetComponent<Rigidbody2D>();
            combat.StrikeLanded += OnStrikeLanded;
        }

        private void OnDestroy()
        {
            if (combat != null)
                combat.StrikeLanded -= OnStrikeLanded;
            if (burst != null)
                Destroy(burst.gameObject);
        }

        private void OnStrikeLanded(int strike, Vector2 point)
        {
            if (Trail == null)
                return;
            if (burst == null)
                burst = ImpactBurst.Create(Trail.GetComponent<MeshRenderer>().sharedMaterial);
            // Along the path of the blade: down through the target, back up through it, or straight ahead.
            float along = strike switch { 0 => -38f, 1 => 52f, _ => 0f };
            bool finisher = combat.Chain.IsFinisher;
            burst.Spark(point, motor.Facing > 0 ? along : 180f - along, finisher ? 1.5f : 1f, finisher ? finisherTrail : StrikeSpark);
        }

        /// <summary>Switches to another hunter model and its own blade trail. Both models share the joint names.</summary>
        public void Rebind(Transform model, BladeTrail trail)
        {
            if (Trail != null && Trail != trail)
                Trail.Emitting = false;
            Trail = trail;
            Rebind(model);
        }

        protected override void Bind()
        {
            if (saber != null && saberRestParent != null)
            {
                saber.SetParent(saberRestParent, false);
                saber.localPosition = saberRestPos;
                saber.localRotation = saberRestRot;
                saber.localScale = Vector3.one;
            }
            base.Bind();
            coatFront = Joint("CoatTail.Front");
            coatBack = Joint("CoatTail.Back");
            // Optional trailing pieces: the Phase 3A hunter had a scarf, the knight has a crest on the helmet,
            // the duelist has a feather on the hat and a ponytail, and the Phase 3D heroine adds a two-segment
            // high ponytail and a two-segment dual-face shoulder mantle.
            scarfTail = OptionalJoint("ScarfTail");
            crest = OptionalJoint("Crest");
            feather = OptionalJoint("Feather");
            ponytail = OptionalJoint("Ponytail");
            ponytailTip = OptionalJoint("Ponytail.Tip");
            mantleBack = OptionalJoint("Mantle.Back");
            mantleTail = OptionalJoint("Mantle.Tail");
            // The illustrated look has its mantle and ponytail on longer chains instead of these.
            mantleChain = Chain("Mantle", MantleFeel);
            hairChain = Chain("Hair", HairFeel);
            chainFacing = 0;
            ball = new Vector2(0.13f, 0.02f - ankleHeight);
            dodgeTime = float.PositiveInfinity;
            flingTime = -1f;
            ranFor = clothTwist = 0f;
            coatFrontAngle = coatFrontVelocity = coatBackAngle = coatBackVelocity = scarfAngle = scarfVelocity = 0f;
            crestAngle = crestVelocity = featherAngle = featherVelocity = ponytailAngle = ponytailVelocity = 0f;
            ponytailTipAngle = ponytailTipVelocity = mantleBackAngle = mantleBackVelocity = mantleTailAngle = mantleTailVelocity = 0f;
            jumpedTakeoff = false;
            saber = Find("Saber");
            scabbard = Find("Scabbard");
            saberHolster = Find("Saber.Holster");
            SaberTip = Find("Saber.Tip");
            Headwear = Find("Headwear");
            if (saber != null)
            {
                saberRestParent = saber.parent;
                saberRestPos = saber.localPosition;
                saberRestRot = saber.localRotation;
            }
            else
            {
                saberRestParent = null;
                saberRestPos = Vector3.zero;
                saberRestRot = Quaternion.identity;
            }

            weaponState = (IsHeroine && saberHolster != null) ? WeaponState.Sheathed : WeaponState.Drawn;
            armedTimer = 0f;
            sheatheTime = 0f;
            idleYaw = 0f;
            idleYawVelocity = 0f;
            if (weaponState == WeaponState.Sheathed)
                AttachSaberToHolster(0f);

            if (Trail != null)
            {
                Trail.Base = saber;
                Trail.Tip = SaberTip;
                Trail.Pivot = upperR.Transform;
            }
        }

        /// <summary>The joints name.1, name.2 and so on as a swinging chain, or null when the model has none.</summary>
        private SwingChain Chain(string name, in SwingChain.Feel feel)
        {
            var links = new List<RigJoint>();
            for (var link = OptionalJoint($"{name}.1"); link.Exists; link = OptionalJoint($"{name}.{links.Count + 1}"))
                links.Add(link);
            return links.Count > 0 ? new SwingChain(links, feel) : null;
        }

        private void LateUpdate()
        {
            bool frozen = combat.Frozen;
            float dt = frozen ? 1e-4f : Mathf.Max(Time.deltaTime, 1e-4f);
            Vector2 velocity = lastVelocity = frozen ? lastVelocity : motor.ShownVelocity;
            float forward = velocity.x * motor.Facing;
            float speed = Mathf.Abs(velocity.x);
            bool grounded = motor.Grounded;

            if (grounded && !wasGrounded && airTime > 0.08f)
            {
                landTime = 0f;
                landImpact = Mathf.Clamp01(fallSpeed / 14f);
            }
            if (grounded)
            {
                airTime = 0f;
                jumpedTakeoff = false;
            }
            else
            {
                if (wasGrounded)
                    jumpedTakeoff = velocity.y > 4.0f;
                airTime += dt;
                fallSpeed = Mathf.Max(0f, -velocity.y);
            }
            wasGrounded = grounded;
            landTime += dt;

            var (action, time) = CurrentAction(dt);
            if (IsHeroine)
            {
                UpdateHeroineWeapon(action, dt);

                // Bloodstained-style 3/4 turn toward the camera during unarmed idle, returning smoothly to the
                // standard 18-deg run yaw as soon as she moves, jumps, attacks or dodges so planted feet stay exact.
                // The cape fling is thrown in profile, where the cloth shows best, and the turn follows it.
                bool unarmedIdle = weaponState == WeaponState.Sheathed && action == Action.None && grounded && !motor.Dashing
                                && speed < 0.35f && !(Flinging && flingTime < FlingHeld);
                float wantYaw = unarmedIdle ? 28f : 0f;
                if (speed > 1.0f || action != Action.None)
                {
                    idleYaw = Mathf.MoveTowards(idleYaw, 0f, 360f * dt);
                    idleYawVelocity = 0f;
                }
                else
                {
                    RigMath.Spring(ref idleYaw, ref idleYawVelocity, wantYaw, 5.5f, dt);
                }
                ApplyFacing(motor.Facing, idleYaw);
            }
            else
            {
                ApplyFacing(motor.Facing);
            }

            UpdateFling(action, grounded, speed, dt);
            if (action != Action.Dodge)
                dodgeTime = float.PositiveInfinity;
            var loco = Locomotion(grounded && !motor.Dashing, forward, speed, velocity.y, dt);
            int strike = combat.Chain.Started;
            if (action != lastAction || (action == Action.Strike && strike != lastStrike))
            {
                bool stepped = IsHeroine && lastAction == Action.Dodge && action == Action.None && grounded;
                if (stepped)
                    sinceDodge = 0f;
                Retarget(stepped ? (motor.MoveInput != 0f ? 0f : DodgeReturn) : action switch
                {
                    Action.Strike => Mathf.Max(combat.Chain.Current.Startup - StrikeSpec.Snap, 0.02f),
                    Action.None => 0.12f,
                    Action.Dead => 0.2f,
                    Action.Hurt => 0.04f,
                    _ => 0.05f
                });
                lastAction = action;
                lastStrike = strike;
            }

            var target = action switch
            {
                Action.Strike => StrikePose(loco, time, grounded, speed),
                Action.Dodge => DodgePose(loco, time, grounded, dt),
                Action.Hurt => HurtPose(loco),
                Action.Dead => DeadPose(loco),
                _ => IsHeroine && weaponState == WeaponState.Sheathing ? SheathePose(loco, sheatheTime)
                    : Flinging ? FlingPose(loco, flingTime) : loco
            };
            sinceDodge += dt;
            if (action == Action.None && grounded && sinceDodge < DodgeReturn && speed < 0.5f)
                target.FootR.y += 0.10f * Mathf.Sin(Mathf.PI * sinceDodge / DodgeReturn);
            var pose = Blend(target, dt);
            Apply(pose);
            if (IsHeroine)
                UpdateHeroineSaber(action);
            Secondary(pose, action, forward, speed, velocity.y, dt);

            if (Trail != null)
            {
                if (action == Action.Strike)
                {
                    var spec = combat.Chain.Current;
                    Trail.Pivot = upperR.Transform;
                    Trail.Emitting = time >= spec.Startup - StrikeSpec.Snap - 0.012f && time <= spec.ActiveEnd + 0.04f;
                    Trail.Color = combat.Chain.IsFinisher ? finisherTrail : strikeTrail;
                }
                else if (IsHeroine && action == Action.None && weaponState == WeaponState.Sheathing)
                {
                    Trail.Pivot = handR.Transform;
                    Trail.Emitting = sheatheTime >= 0.04f && sheatheTime <= FlourishDuration - 0.03f;
                    Trail.Color = flourishTrail;
                }
                else
                {
                    Trail.Pivot = upperR.Transform;
                    Trail.Emitting = false;
                }
                Trail.Sample(frozen);
            }
        }

        /// <summary>
        /// She throws the mantle back when she stops from a real run with her hands free, and only on the looks whose
        /// mantle is separate cloth. Anything she does next ends it at once.
        /// </summary>
        private void UpdateFling(Action action, bool grounded, float speed, float dt)
        {
            bool free = action == Action.None && grounded && mantleChain != null && weaponState == WeaponState.Sheathed;
            bool still = Mathf.Abs(motor.MoveInput) < 0.1f && speed < 0.2f * motor.RunSpeed;
            if (Flinging)
            {
                flingTime += dt;
                if (free && still && flingTime < FlingSeconds)
                    return;
                flingTime = -1f;
                Retarget(0.1f);
                return;
            }

            if (!free)
            {
                ranFor = 0f;
                return;
            }
            if (speed > 0.7f * motor.RunSpeed)
            {
                ranFor += dt;
                sinceRun = 0f;
                return;
            }
            sinceRun += dt;
            if (sinceRun > 0.25f)
                ranFor = 0f;
            if (ranFor < 0.7f || !still)
                return;
            ranFor = 0f;
            flingTime = 0f;
            clothThrown = false;
        }

        private void UpdateHeroineWeapon(Action action, float dt)
        {
            if (saberHolster == null)
            {
                weaponState = WeaponState.Drawn;
                return;
            }

            if (action == Action.Strike)
            {
                // Pressing attack immediately snaps the saber into the right hand for the strike.
                weaponState = WeaponState.Drawn;
                armedTimer = 0f;
                sheatheTime = 0f;
                return;
            }

            if (weaponState == WeaponState.Drawn)
            {
                if (action == Action.None)
                {
                    armedTimer += dt;
                    if (armedTimer >= SheatheDelay)
                    {
                        weaponState = WeaponState.Sheathing;
                        sheatheTime = 0f;
                        Retarget(0.08f);
                    }
                }
            }
            else if (weaponState == WeaponState.Sheathing)
            {
                if (action == Action.None)
                {
                    sheatheTime += dt;
                    if (sheatheTime >= SheatheDuration)
                    {
                        weaponState = WeaponState.Sheathed;
                        sheatheTime = 0f;
                        armedTimer = 0f;
                        Retarget(0.14f);
                    }
                }
                else if (sheatheTime >= FlourishDuration + AlignDuration)
                {
                    // Blade is already sliding into the scabbard: complete sheathing cleanly.
                    weaponState = WeaponState.Sheathed;
                    sheatheTime = 0f;
                    armedTimer = 0f;
                }
                else if (action != Action.Dead)
                {
                    // Interrupted mid-flourish by dodge or hurt: stay drawn and re-sheathe shortly after recovery.
                    weaponState = WeaponState.Drawn;
                    sheatheTime = 0f;
                    armedTimer = 1.2f;
                }
            }
        }

        private void UpdateHeroineSaber(Action action)
        {
            if (saber == null || saberHolster == null)
                return;
            if (action == Action.Strike || weaponState == WeaponState.Drawn)
            {
                AttachSaberToHand(0f);
                return;
            }
            if (weaponState == WeaponState.Sheathed)
            {
                AttachSaberToHolster(0f);
                return;
            }
            // WeaponState.Sheathing: 360-deg flourish in hand -> align to scabbard mouth -> slide home into holster.
            if (sheatheTime < FlourishDuration)
            {
                float spin = -360f * RigMath.Ease(sheatheTime / FlourishDuration);
                AttachSaberToHand(spin);
            }
            else if (sheatheTime < FlourishDuration + AlignDuration)
            {
                AttachSaberToHand(0f);
            }
            else
            {
                float slide = RigMath.EaseOut((sheatheTime - FlourishDuration - AlignDuration) / SlideDuration);
                AttachSaberToHolster(Mathf.Lerp(0.42f, 0f, slide));
            }
        }

        private void AttachSaberToHand(float spinDegrees)
        {
            if (saber == null || saberRestParent == null)
                return;
            if (saber.parent != saberRestParent)
                saber.SetParent(saberRestParent, false);
            saber.localPosition = saberRestPos;
            saber.localRotation = saberRestRot * Quaternion.Euler(0f, 0f, spinDegrees);
            saber.localScale = Vector3.one;
        }

        private void AttachSaberToHolster(float pullOutDistance)
        {
            if (saber == null || saberHolster == null)
                return;
            if (saber.parent != saberHolster)
                saber.SetParent(saberHolster, false);
            float rad = ScabbardAngleDeg * Mathf.Deg2Rad;
            Vector3 axis = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
            saber.localPosition = -axis * pullOutDistance;
            saber.localRotation = Quaternion.Euler(0f, 0f, ScabbardAngleDeg);
            saber.localScale = Vector3.one;
        }

        private (Action, float) CurrentAction(float dt)
        {
            if (combat.Health.Dead)
                return (Action.Dead, 0f);
            if (combat.Stunned)
            {
                hurtTime = lastAction == Action.Hurt ? hurtTime + dt : 0f;
                return (Action.Hurt, hurtTime);
            }
            if (combat.Dodge.Busy)
                return (Action.Dodge, combat.Dodge.Elapsed + SincePhysics);
            if (!combat.Chain.Idle)
                return (Action.Strike, combat.StrikeTime);
            return (Action.None, 0f);
        }

        private BodyPose Guard()
        {
            float breathe = Mathf.Sin(Time.time * 2.1f);
            if (IsHeroine)
            {
                if (weaponState == WeaponState.Sheathed)
                {
                    // Bloodstained-inspired unarmed idle: torso turned 3/4 toward the camera, gloved right arm
                    // poised open away from the hip, bare left hand resting on the saber hilt at the left waist.
                    float shR = -26f + breathe * 1.2f;
                    float rollR = 28f;
                    float elR = 12f - breathe * 0.8f;
                    float wrR = -10f;
                    float twist = 10f;
                    return new BodyPose
                    {
                        Hip = new Vector2(0f, -0.024f + breathe * 0.004f),
                        Spine = 2.0f + breathe * 0.7f,
                        SpineTwist = twist,
                        Head = 4.5f + breathe * 1.0f,
                        HeadYaw = -idleYaw * 0.85f,
                        ShoulderR = shR,
                        ShoulderRollR = rollR,
                        ElbowR = elR,
                        WristR = wrR,
                        ShoulderL = -18f,
                        ShoulderRollL = -4f,
                        ElbowL = 76f,
                        WristL = HiltHand,
                        FootR = new Vector2(0.14f, ankleHeight), FootL = new Vector2(-0.15f, ankleHeight)
                    };
                }

                // Armed fencer ready guard during the post-attack window before flourishing & sheathing.
                var hp = new BodyPose
                {
                    Hip = new Vector2(0f, -0.025f + breathe * 0.004f),
                    Spine = -1.5f + breathe * 0.7f,
                    SpineTwist = 6f,
                    Head = 4.5f + breathe * 1.0f,
                    ShoulderR = 16f,
                    ShoulderRollR = 10f,
                    ElbowR = 38f,
                    ShoulderL = 12f,
                    ElbowL = 40f,
                    FootR = new Vector2(0.14f, ankleHeight), FootL = new Vector2(-0.13f, ankleHeight)
                };
                hp.AimRight(-26f);
                return hp;
            }
            var p = new BodyPose
            {
                Hip = new Vector2(0f, -0.02f + breathe * 0.004f), Spine = -3f + breathe * 0.8f, SpineTwist = 4f, Head = 0f,
                ShoulderR = 25f, ElbowR = 35f, ShoulderL = 12f, ElbowL = 30f,
                FootR = new Vector2(0.12f, ankleHeight), FootL = new Vector2(-0.11f, ankleHeight)
            };
            p.AimRight(-35f);
            return p;
        }

        private BodyPose Locomotion(bool grounded, float forward, float speed, float vy, float dt)
        {
            var p = Guard();
            if (grounded)
            {
                float k = Mathf.Clamp01(speed / motor.RunSpeed);
                float run = RigMath.Ease(speed / 1.4f);
                float halfStep = Mathf.Lerp(0.2f, 0.43f, k), pace = speed / Size;
                stance = Mathf.Lerp(0.6f, 0.3f, k);
                if (IsHeroine)
                {
                    // The speed is the motor's. The number of steps is chosen here, and the time a foot stays down
                    // follows from both. At full speed that is short, so most of a stride is spent in the air.
                    halfStep = Mathf.Lerp(0.16f, 0.45f, RigMath.EaseOut(k / 0.35f));
                    float ground = Mathf.Max(pace / Mathf.Cos(activeYaw * Mathf.Deg2Rad), 0.1f);
                    stance = Mathf.Clamp(2f * halfStep * Mathf.Lerp(WalkCadence, RunCadence, k) / ground, 0.18f, 0.62f);
                }
                AdvanceGait(pace, halfStep, stance, dt);
                float lift = 0.05f + 0.12f * k;
                float dir = forward >= 0f ? 1f : -1f;
                var r = IsHeroine ? StrideFoot(gaitPhase + 0.5f, halfStep, stance, k) : GaitFoot(gaitPhase + 0.5f, halfStep, stance, lift);
                var l = IsHeroine ? StrideFoot(gaitPhase, halfStep, stance, k) : GaitFoot(gaitPhase, halfStep, stance, lift);
                p.FootR = Vector2.Lerp(p.FootR, new Vector2(r.x * dir, ankleHeight + r.y), run);
                p.FootL = Vector2.Lerp(p.FootL, new Vector2(l.x * dir, ankleHeight + l.y), run);
                p.FootAngleR = r.z * run;
                p.FootAngleL = l.z * run;
                RightFootPlanted = run > 0.99f && InStance(gaitPhase + 0.5f, stance);
                LeftFootPlanted = run > 0.99f && InStance(gaitPhase, stance);

                float cycle = gaitPhase * 2f * Mathf.PI;
                // Lowest over the planted foot. The longer steps of the heroine carry her higher in between.
                float bob = -Mathf.Cos(2f * cycle - stance * 2f * Mathf.PI) * (IsHeroine ? 0.042f : 0.024f) * k;
                if (IsHeroine)
                {
                    p.Hip = new Vector2(0.055f * k, Mathf.Lerp(p.Hip.y, -0.09f + bob, run));
                    p.HeadYaw = Mathf.Lerp(p.HeadYaw, 0f, run);
                    if (weaponState == WeaponState.Sheathed)
                    {
                        // Unarmed run: left hand steadies the sheathed saber hilt at the left waist while the
                        // right arm pumps naturally in anatomical opposition to the right leg.
                        p.HipBend = -7.5f * k;
                        p.Spine = Mathf.Lerp(p.Spine, -18f, run * k);
                        p.SpineTwist = Mathf.Lerp(p.SpineTwist, -6f * Mathf.Cos(cycle), run * k);
                        p.Head = Mathf.Lerp(p.Head, -2f, run * k);
                        p.ShoulderR = Mathf.Lerp(p.ShoulderR, 2f + 42f * Mathf.Cos(cycle - 0.2f), run * k);
                        p.ShoulderRollR = Mathf.Lerp(p.ShoulderRollR, 6f, run);
                        p.ElbowR = Mathf.Lerp(p.ElbowR, 78f + 18f * Mathf.Cos(cycle - 0.2f), run * k);
                        p.WristR = Mathf.Lerp(p.WristR, 4f, run * k);
                        p.ShoulderL = Mathf.Lerp(p.ShoulderL, -34f + 4f * Mathf.Cos(cycle), run * k);
                        p.ShoulderRollL = Mathf.Lerp(p.ShoulderRollL, -4f, run);
                        p.ElbowL = Mathf.Lerp(p.ElbowL, 96f - 4f * Mathf.Cos(cycle), run * k);
                        p.WristL = Mathf.Lerp(p.WristL, HiltHand - 4f, run * k);
                    }
                    else
                    {
                        // Fluid armed walk/run: poised low-forward fencing carry with natural stride rhythm,
                        // keeping the saber clear of the legs and aligned with guard, strikes and dodge.
                        p.HipBend = -7f * k;
                        p.Spine = Mathf.Lerp(p.Spine, -17f, run * k);
                        p.SpineTwist = Mathf.Lerp(p.SpineTwist, -6f - 6f * Mathf.Cos(cycle), run * k);
                        p.Head = Mathf.Lerp(p.Head, -2f, run * k);
                        p.ShoulderR = Mathf.Lerp(p.ShoulderR, -10f + 12f * Mathf.Cos(cycle), run * k);
                        p.ShoulderRollR = Mathf.Lerp(p.ShoulderRollR, 12f, run);
                        p.ElbowR = Mathf.Lerp(p.ElbowR, 46f + 8f * Mathf.Cos(cycle), run * k);
                        p.AimRight(Mathf.Lerp(-26f, -28f + 6f * Mathf.Cos(cycle), run * k));
                        p.ShoulderL = Mathf.Lerp(p.ShoulderL, 2f - 34f * Mathf.Cos(cycle), run * k);
                        p.ShoulderRollL = Mathf.Lerp(p.ShoulderRollL, 0f, run);
                        p.ElbowL = Mathf.Lerp(p.ElbowL, 72f - 14f * Mathf.Cos(cycle), run * k);
                        p.WristL = 0f;
                    }
                }
                else
                {
                    p.Hip = new Vector2(0.055f * k, Mathf.Lerp(p.Hip.y, -0.09f + bob, run));
                    p.HipBend = -8f * k;
                    p.Spine = Mathf.Lerp(p.Spine, -20f, run * k);
                    p.SpineTwist = Mathf.Lerp(p.SpineTwist, 5f * Mathf.Sin(cycle), run * k);
                    p.Head = Mathf.Lerp(p.Head, -4f, run * k);
                    p.ShoulderR = Mathf.Lerp(p.ShoulderR, -22f + 10f * Mathf.Cos(cycle), run * k);
                    p.ElbowR = Mathf.Lerp(p.ElbowR, 42f, run * k);
                    p.AimRight(Mathf.Lerp(-35f, -155f, run * k));
                    p.ShoulderL = Mathf.Lerp(p.ShoulderL, -4f + 26f * Mathf.Cos(cycle - Mathf.PI), run * k);
                    p.ElbowL = Mathf.Lerp(p.ElbowL, 74f + 12f * Mathf.Cos(cycle - Mathf.PI), run * k);
                }
            }
            else
            {
                RightFootPlanted = LeftFootPlanted = false;
                float rise = Mathf.Clamp01((vy + 3f) / 10f);
                Vector2 hip = hipsRest + new Vector2(0.02f, 0f);
                p.Hip = new Vector2(0.02f, 0f);
                p.FootR = hip + Vector2.Lerp(new Vector2(0.12f, -0.76f), new Vector2(0.24f, -0.5f), rise);
                p.FootL = hip + Vector2.Lerp(new Vector2(-0.1f, -0.8f), new Vector2(-0.16f, -0.68f), rise);
                p.FootAngleR = Mathf.Lerp(-5f, 22f, rise);
                p.FootAngleL = Mathf.Lerp(-18f, -40f, rise);
                p.Spine = Mathf.Lerp(4f, -7f, rise);
                p.HeadYaw = 0f;
                if (IsHeroine && weaponState == WeaponState.Sheathed)
                {
                    if (jumpedTakeoff && airTime < 0.34f)
                    {
                        // Unarmed jump takeoff: both arms quickly bend at the elbows (0 -> 0.09s) and then
                        // drive crisply downward (0.09 -> 0.26s) before easing into airborne balance.
                        if (airTime < 0.09f)
                        {
                            float u = RigMath.EaseOut(airTime / 0.09f);
                            p.Spine = Mathf.Lerp(-8f, -12f, u);
                            p.ShoulderR = Mathf.Lerp(28f, 64f, u);
                            p.ShoulderRollR = Mathf.Lerp(10f, 16f, u);
                            p.ElbowR = Mathf.Lerp(70f, 114f, u);
                            p.WristR = 10f;
                            p.ShoulderL = Mathf.Lerp(20f, 64f, u);
                            p.ShoulderRollL = Mathf.Lerp(-8f, -16f, u);
                            p.ElbowL = Mathf.Lerp(78f, 114f, u);
                            p.WristL = 10f;
                        }
                        else if (airTime < 0.26f)
                        {
                            float u = RigMath.EaseOut((airTime - 0.09f) / 0.17f);
                            p.Spine = Mathf.Lerp(-12f, -4f, u);
                            p.ShoulderR = Mathf.Lerp(64f, -34f, u);
                            p.ShoulderRollR = Mathf.Lerp(16f, 22f, u);
                            p.ElbowR = Mathf.Lerp(114f, 14f, u);
                            p.WristR = Mathf.Lerp(10f, -18f, u);
                            p.ShoulderL = Mathf.Lerp(64f, -34f, u);
                            p.ShoulderRollL = Mathf.Lerp(-16f, -16f, u);
                            p.ElbowL = Mathf.Lerp(114f, 14f, u);
                            p.WristL = Mathf.Lerp(10f, -18f, u);
                        }
                        else
                        {
                            float u = RigMath.Ease((airTime - 0.26f) / 0.08f);
                            p.ShoulderR = Mathf.Lerp(-34f, -18f, u);
                            p.ShoulderRollR = Mathf.Lerp(22f, 12f, u);
                            p.ElbowR = Mathf.Lerp(14f, 34f, u);
                            p.WristR = Mathf.Lerp(-18f, 0f, u);
                            p.ShoulderL = Mathf.Lerp(-34f, -14f, u);
                            p.ShoulderRollL = Mathf.Lerp(-16f, -8f, u);
                            p.ElbowL = Mathf.Lerp(14f, 36f, u);
                            p.WristL = Mathf.Lerp(-18f, 0f, u);
                        }
                    }
                    else
                    {
                        float fall = Mathf.Clamp01((-vy + 1f) / 10f);
                        p.ShoulderR = Mathf.Lerp(-18f, 32f, fall);
                        p.ShoulderRollR = Mathf.Lerp(12f, 16f, fall);
                        p.ElbowR = Mathf.Lerp(34f, 44f, fall);
                        p.WristR = 0f;
                        p.ShoulderL = Mathf.Lerp(-14f, 38f, fall);
                        p.ShoulderRollL = Mathf.Lerp(-8f, -12f, fall);
                        p.ElbowL = Mathf.Lerp(36f, 44f, fall);
                        p.WristL = 0f;
                    }
                }
                else if (IsHeroine)
                {
                    p.ShoulderR = Mathf.Lerp(34f, -12f, rise);
                    p.ShoulderRollR = 10f;
                    p.ElbowR = Mathf.Lerp(36f, 44f, rise);
                    p.AimRight(Mathf.Lerp(-12f, -38f, rise));
                    p.ShoulderL = Mathf.Lerp(48f, 76f, rise);
                    p.ShoulderRollL = 0f;
                    p.ElbowL = Mathf.Lerp(28f, 52f, rise);
                    p.WristL = 0f;
                }
                else
                {
                    p.ShoulderR = Mathf.Lerp(55f, -30f, rise);
                    p.ElbowR = Mathf.Lerp(25f, 45f, rise);
                    p.AimRight(Mathf.Lerp(-15f, -160f, rise));
                    p.ShoulderL = Mathf.Lerp(55f, 85f, rise);
                    p.ElbowL = Mathf.Lerp(25f, 50f, rise);
                }
            }

            if (landTime < 0.16f)
                p.Hip.y -= 0.11f * landImpact * Mathf.Sin(Mathf.PI * landTime / 0.16f);
            return p;
        }

        /// <summary>
        /// The heroine's running foot. The heel rises and rolls over the ball of the foot, kicks up behind her, and the
        /// foot swings through under the bent knee and reaches out before it comes down again.
        /// </summary>
        private Vector3 StrideFoot(float phase, float halfStep, float stance, float k)
        {
            const float push = -34f;
            phase = Mathf.Repeat(phase, 1f);
            if (phase < stance)
            {
                float t = phase / stance;
                float roll = push * RigMath.Ease((t - 0.45f) / 0.55f);
                Vector2 heel = OnBall(roll);
                return new Vector3(halfStep - 2f * halfStep * t + heel.x, heel.y, Mathf.Lerp(7f * k, 0f, t / 0.2f) + roll);
            }

            float q = (phase - stance) / (1f - stance), q2 = q * q, q3 = q2 * q;
            Vector2 off = OnBall(push);
            // Both ends of the swing move backward with the ground, so the foot leaves and meets it without a jerk.
            float drag = -0.4f * 2f * halfStep * (1f - stance) / stance;
            float x = (2f * q3 - 3f * q2 + 1f) * (off.x - halfStep) + (q3 - 2f * q2 + q) * drag
                    + (3f * q2 - 2f * q3) * halfStep + (q3 - q2) * drag * 0.8f;
            float y = Mathf.Lerp(off.y, 0f, RigMath.Ease(q / 0.5f))
                    + (0.05f + 0.20f * k) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(q, 0.75f))), 1.2f);
            float angle = q < 0.28f ? Mathf.Lerp(push, push - 34f * k, RigMath.Ease(q / 0.28f))
                : Mathf.Lerp(push - 34f * k, 7f * k, RigMath.Ease((q - 0.28f) / 0.6f));
            return new Vector3(x, y, angle);
        }

        /// <summary>Where the ankle goes when the foot turns about its ball, relative to the flat foot.</summary>
        private Vector2 OnBall(float angle) => ball + Rotate(-ball, angle);

        private Vector3 Ball(RigJoint foot)
        {
            // The boots point along the model's X at rest and the pose turns them in its plane only.
            Vector2 at = InModel(foot.Transform);
            float angle = foot.Transform == footR.Transform ? Displayed.FootAngleR : Displayed.FootAngleL;
            Vector2 point = at + Rotate(ball, angle);
            return Model.TransformPoint(new Vector3(point.x, point.y, Model.InverseTransformPoint(foot.Transform.position).z));
        }

        /// <summary>
        /// The cape fling, over the upper body only: the right hand reaches across for the edge of the mantle and throws it
        /// out and back, while the left hand stays on the hilt.
        /// </summary>
        private static BodyPose FlingPose(in BodyPose loco, float t)
        {
            static BodyPose Arm(BodyPose p, float shoulder, float roll, float elbow, float wrist, float twist, float lean, float head)
            {
                p.ShoulderR = shoulder;
                p.ShoulderRollR = roll;
                p.ElbowR = elbow;
                p.WristR = wrist;
                p.SpineTwist = twist;
                p.Spine += lean;
                p.Head += head;
                return p;
            }

            var gather = Arm(loco, 46f, -16f, 92f, 12f, -14f, -5f, -4f);
            var thrown = Arm(loco, -62f, 50f, 8f, -28f, 24f, 4f, 3f);
            if (t < FlingGathered)
                return BodyPose.Lerp(loco, gather, RigMath.EaseOut(t / FlingGathered));
            if (t < FlingThrown)
                return BodyPose.Lerp(gather, thrown, RigMath.Ease((t - FlingGathered) / (FlingThrown - FlingGathered)));
            if (t < FlingHeld)
                return thrown;
            return BodyPose.Lerp(thrown, loco, RigMath.Ease((t - FlingHeld) / (FlingSeconds - FlingHeld)));
        }

        private BodyPose SheathePose(in BodyPose loco, float t)
        {
            // Upper-body flourish & sheathe overlay so it works smoothly both standing and on the move:
            //   1) Flourish: lift right hand and spin saber 360 deg around the wrist while left hand braces scabbard.
            //   2) Align:    sweep right arm across waist toward left hip, aligning blade with scabbard mouth.
            //   3) Slide:    guide hilt home into the left-waist scabbard, then relax right arm outward.
            var p = loco;
            p.HeadYaw = 0f;
            if (t < FlourishDuration)
            {
                float e = RigMath.Ease(t / FlourishDuration);
                float lift = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / FlourishDuration));
                p.SpineTwist = Mathf.Lerp(loco.SpineTwist, 6f, e);
                p.Head = Mathf.Lerp(loco.Head, 3f, e);
                p.ShoulderR = Mathf.Lerp(loco.ShoulderR, 38f + 6f * lift, e);
                p.ShoulderRollR = Mathf.Lerp(loco.ShoulderRollR, 14f, e);
                p.ElbowR = Mathf.Lerp(loco.ElbowR, 54f, e);
                p.WristR = -12f;
                p.ShoulderL = Mathf.Lerp(loco.ShoulderL, -12f, e);
                p.ShoulderRollL = -4f;
                p.ElbowL = Mathf.Lerp(loco.ElbowL, 84f, e);
                p.WristL = HiltHand - 6f;
                return p;
            }

            if (t < FlourishDuration + AlignDuration)
            {
                float e = RigMath.Ease((t - FlourishDuration) / AlignDuration);
                p.SpineTwist = Mathf.Lerp(6f, -16f, e);
                p.Head = Mathf.Lerp(3f, -5f, e);
                p.ShoulderR = Mathf.Lerp(38f, 28f, e);
                p.ShoulderRollR = Mathf.Lerp(14f, -28f, e);
                p.ElbowR = Mathf.Lerp(54f, 82f, e);
                p.AimRight(Mathf.Lerp(-20f, ScabbardAngleDeg, e));
                p.ShoulderL = -18f;
                p.ShoulderRollL = -4f;
                p.ElbowL = 76f;
                p.WristL = HiltHand;
                return p;
            }

            float u = Mathf.Clamp01((t - FlourishDuration - AlignDuration) / SlideDuration);
            float push = RigMath.EaseOut(Mathf.Clamp01(u / 0.72f));
            float release = RigMath.Ease((u - 0.68f) / 0.32f);
            p.SpineTwist = Mathf.Lerp(-16f, 4f, RigMath.EaseOut(u));
            p.Head = Mathf.Lerp(-5f, 3f, release);
            p.ShoulderR = Mathf.Lerp(Mathf.Lerp(28f, 14f, push), -14f, release);
            p.ShoulderRollR = Mathf.Lerp(Mathf.Lerp(-28f, -18f, push), 16f, release);
            p.ElbowR = Mathf.Lerp(Mathf.Lerp(82f, 64f, push), 24f, release);
            p.WristR = Mathf.Lerp(-40f, -10f, release);
            p.ShoulderL = -18f;
            p.ShoulderRollL = -4f;
            p.ElbowL = 76f;
            p.WristL = HiltHand;
            return p;
        }

        private static BodyPose Upper(in BodyPose basePose, float spine, float twist, float head, float shR, float elR, float dirR,
            float shL, float elL, float hipY = 0f)
        {
            var p = basePose;
            p.Spine = spine;
            p.SpineTwist = twist;
            p.Head = head;
            p.HeadYaw = 0f;
            p.ShoulderR = shR;
            p.ShoulderRollR = 0f;
            p.ElbowR = elR;
            p.AimRight(dirR);
            p.ShoulderL = shL;
            p.ShoulderRollL = 0f;
            p.ElbowL = elL;
            p.WristL = 0f;
            p.Hip.y += hipY;
            return p;
        }

        /// <summary>
        /// Each strike has four poses: the wind-up, the contact, the run-on past the target and the way back. The blade
        /// crosses from the wind-up to the contact in two or three frames around the start of the active time. The contact
        /// pose is the one that stands while a strike that landed is held, so it is the strongest of the four.
        /// </summary>
        private BodyPose StrikePose(in BodyPose loco, float t, bool grounded, float speed)
        {
            var spec = combat.Chain.Current;
            float settle = grounded ? 1f - Mathf.Clamp01(speed / 2.2f) : 0f;
            // Standing, the feet step into the strike. On the move they keep running.
            BodyPose Feet(BodyPose p, float hipX, float hipY, float right, float left, float leftAngle = 0f)
            {
                p.Hip = Vector2.Lerp(p.Hip, new Vector2(hipX, hipY), settle);
                p.FootR = Vector2.Lerp(p.FootR, new Vector2(right, ankleHeight), settle);
                p.FootL = Vector2.Lerp(p.FootL, new Vector2(left, ankleHeight) + OnBall(leftAngle), settle);
                p.FootAngleR = Mathf.Lerp(p.FootAngleR, 0f, settle);
                p.FootAngleL = Mathf.Lerp(p.FootAngleL, leftAngle, settle);
                return p;
            }

            BodyPose antic, contact, over;
            switch (combat.Chain.Index)
            {
                case 0:
                    // Overhead slash: from behind the head over the top and down through the target.
                    antic = Feet(Upper(loco, 10f, 26f, 6f, 162f, 42f, 150f, 62f, 42f), -0.03f, -0.03f, 0.18f, -0.18f);
                    contact = Feet(Upper(loco, -14f, -14f, -4f, 70f, 8f, 2f, -25f, 22f, -0.04f), 0.07f, -0.07f, 0.31f, -0.24f, -8f);
                    over = Feet(Upper(loco, -20f, -22f, -9f, 20f, 5f, -42f, -38f, 20f, -0.05f), 0.09f, -0.09f, 0.31f, -0.24f, -12f);
                    break;
                case 1:
                    // Rising backhand: the hand drawn back past the hip, then up through the target. The point starts low in
                    // front, because a smear that sweeps along the road looks like a reflection of the blade.
                    antic = Feet(Upper(loco, -17f, -24f, -6f, -48f, 34f, -56f, 42f, 30f, -0.05f), 0.02f, -0.09f, 0.31f, -0.24f, -6f);
                    contact = Feet(Upper(loco, -4f, 8f, 0f, 78f, 6f, 16f, -8f, 26f, -0.03f), 0.08f, -0.06f, 0.31f, -0.24f, -10f);
                    over = Feet(Upper(loco, 7f, 22f, 6f, 138f, 10f, 122f, -24f, 25f), 0.06f, -0.03f, 0.31f, -0.24f, -14f);
                    break;
                default:
                    // Finisher lunge: chambered at the hip, then a full extension thrust.
                    if (IsHeroine)
                    {
                        // Plate C court-fencing lunge: planted front boot, long extended rear leg, level saber point
                        // and bare free arm sweeping straight back as counterweight.
                        antic = Feet(Upper(loco, -2f, 32f, 3f, -28f, 120f, 8f, 46f, 58f, -0.08f), -0.06f, -0.10f, 0.26f, -0.32f);
                        contact = Feet(Upper(loco, -14f, -26f, 5f, 88f, 0f, 0f, -92f, 6f), 0.16f, -0.22f, 0.70f, -0.58f, -24f);
                        over = Feet(Upper(loco, -18f, -30f, 4f, 91f, 0f, 0f, -98f, 4f), 0.20f, -0.25f, 0.70f, -0.58f, -28f);
                        break;
                    }
                    antic = Feet(Upper(loco, -3f, 32f, 0f, -30f, 122f, 10f, 52f, 60f, -0.08f), -0.05f, -0.09f, 0.26f, -0.30f);
                    contact = Feet(Upper(loco, -20f, -25f, -5f, 88f, 0f, 0f, -70f, 15f), 0.16f, -0.14f, 0.62f, -0.46f, -18f);
                    over = Feet(Upper(loco, -24f, -28f, -7f, 91f, 0f, 0f, -78f, 12f), 0.19f, -0.17f, 0.62f, -0.46f, -22f);
                    break;
            }

            if (t < spec.Startup + StrikeSpec.Snap)
                return BodyPose.Lerp(antic, contact, spec.Crossed(t));
            if (t < spec.ActiveEnd)
                return BodyPose.Lerp(contact, over, spec.RunOn(t));
            float recover = Mathf.Clamp01((t - spec.ActiveEnd) / Mathf.Max(spec.Recovery, 0.01f));
            return BodyPose.Lerp(over, loco, RigMath.Ease((recover - 0.35f) / 0.65f));
        }

        private BodyPose DodgePose(in BodyPose loco, float t, bool grounded, float dt)
        {
            var spec = combat.Dodge.Spec;
            if (IsHeroine)
                return DodgeStepPose(loco, t, grounded, dt);
            var p = Upper(loco, -32f, 0f, 18f, -40f, 20f, 180f, -50f, 30f);
            if (grounded)
            {
                p.Hip = new Vector2(0.04f, -0.2f);
                p.FootR = new Vector2(0.32f, ankleHeight);
                p.FootL = new Vector2(-0.46f, ankleHeight + 0.03f);
                p.FootAngleL = -30f;
            }
            float recover = (t - spec.Duration) / Mathf.Max(spec.Recovery, 0.01f);
            return recover <= 0f ? p : BodyPose.Lerp(p, loco, RigMath.Ease(recover));
        }

        /// <summary>
        /// The heroine dodges with one long step forward. The left foot pushes off from the spot where it stands, the right
        /// foot reaches ahead and comes down as the dash ends, and her weight settles over it while the left foot is drawn
        /// in. A run that goes on after the dodge starts from that planted foot.
        /// </summary>
        private BodyPose DodgeStepPose(in BodyPose loco, float t, bool grounded, float dt)
        {
            var spec = combat.Dodge.Spec;
            float x = Model.position.x, across = motor.Facing * Mathf.Cos(activeYaw * Mathf.Deg2Rad) * Size;
            float Ahead(float world) => (world - x) / across;
            if (t < dodgeTime)
            {
                dodgeFrom = Displayed.FootR;
                dodgePush = x + Mathf.Clamp(Displayed.FootL.x, -0.35f, 0.1f) * across;
                dodgeFooting = grounded ? 1f : 0f;
                gaitPhase = 0.5f;
            }
            if (t >= spec.Duration && (dodgeTime < spec.Duration || t < dodgeTime))
                dodgePlant = x + DodgeStep * across;
            dodgeTime = t;
            dodgeFooting = Mathf.MoveTowards(dodgeFooting, grounded ? 1f : 0f, dt / 0.06f);

            float d = Mathf.Clamp01(t / Mathf.Max(spec.Duration, 0.01f));
            float after = t - spec.Duration;
            float push = RigMath.EaseOut(d / 0.35f);
            float land = RigMath.Ease(after / 0.05f);
            BodyPose p;
            if (weaponState == WeaponState.Sheathed)
            {
                // Left hand on the hilt, right arm swept back against the leading leg.
                p = loco;
                p.SpineTwist = Mathf.Lerp(6f, -8f, push);
                p.HeadYaw = 0f;
                p.ShoulderR = Mathf.Lerp(-20f, -54f, push) + 22f * land;
                p.ShoulderRollR = 22f;
                p.ElbowR = Mathf.Lerp(14f, 24f, push);
                p.WristR = -12f;
                p.ShoulderL = -30f;
                p.ShoulderRollL = -4f;
                p.ElbowL = 92f;
                p.WristL = HiltHand - 4f;
            }
            else
            {
                // The saber stays low in front, and the free arm balances it.
                p = Upper(loco, 0f, -8f, 0f, Mathf.Lerp(-34f, -16f, land), 52f, -20f, Mathf.Lerp(20f, 46f, push), Mathf.Lerp(40f, 18f, push));
                p.ShoulderRollR = 10f;
            }
            p.HipBend = Mathf.Lerp(-9f, -4f, land);
            p.Spine = Mathf.Lerp(-22f, -10f, land);
            p.Head = -5f;

            // On the ground. The ankle of the trailing foot rises with its heel, so the toes never sink into the road.
            float left = Ahead(dodgePush);
            float heel = -38f * RigMath.Ease((-0.1f - left) / 0.4f);
            float drag = RigMath.Ease((d - 0.25f) / 0.75f);
            bool pushing = left > -0.56f && d < 0.5f;
            if (!pushing)
                heel = Mathf.Lerp(-42f, -54f, drag);
            Vector2 raised = OnBall(heel);
            var footL = pushing
                ? new Vector2(Mathf.Max(left, -0.56f) + 0.6f * raised.x, raised.y)
                : new Vector2(Mathf.Lerp(-0.54f, -0.48f, drag), raised.y + 0.05f * Mathf.Sin(Mathf.PI * drag));
            // The knee drives up first, then the leg reaches out and the foot comes down.
            var footR = new Vector2(Mathf.Lerp(dodgeFrom.x, DodgeStep, RigMath.EaseOut(d / 0.95f)), 0.24f * Mathf.Sin(Mathf.PI * Mathf.Pow(d, 0.7f)));
            float toe = Mathf.Lerp(-6f, 14f, RigMath.Ease(d / 0.5f)) * (1f - RigMath.Ease((d - 0.85f) / 0.15f));
            if (after >= 0f)
                footR = new Vector2(Mathf.Clamp(Ahead(dodgePlant), -0.4f, DodgeStep), 0f);
            float dip = Mathf.Sin(Mathf.PI * Mathf.Clamp01(after / 0.10f));
            var hipOnGround = new Vector2(Mathf.Lerp(0f, 0.10f, push) - 0.02f * land, -0.10f - 0.06f * push - 0.05f * dip);

            // In the air she takes the same step without a floor.
            var hipInAir = new Vector2(0.06f, -0.04f);
            Vector2 below = hipsRest + hipInAir - new Vector2(0f, ankleHeight);
            p.Hip = Vector2.Lerp(hipInAir, hipOnGround, dodgeFooting);
            p.FootR = new Vector2(0f, ankleHeight) + Vector2.Lerp(below + new Vector2(0.38f, -0.56f), footR, dodgeFooting);
            p.FootL = new Vector2(0f, ankleHeight) + Vector2.Lerp(below + new Vector2(-0.46f, -0.58f), footL, dodgeFooting);
            p.FootAngleR = Mathf.Lerp(12f, toe, dodgeFooting);
            p.FootAngleL = Mathf.Lerp(-46f, heel, dodgeFooting);
            if (after <= 0f)
                return p;

            // The body moves on over the planted foot. Only the left foot lifts, to come in from behind. A run takes the
            // planted foot over before the dodge ends, so its stride goes on without a blend.
            float recover = after / Mathf.Max(spec.Recovery, 0.01f);
            float settle = RigMath.Ease((recover - 0.15f) / 0.85f);
            var pose = BodyPose.Lerp(p, loco, settle);
            if (grounded)
            {
                float release = motor.MoveInput != 0f ? RigMath.Ease((recover - 0.6f) / 0.4f) : 0f;
                pose.FootR = Vector2.Lerp(p.FootR, loco.FootR, release);
                pose.FootAngleR = Mathf.Lerp(p.FootAngleR, loco.FootAngleR, release);
                pose.FootL.y += 0.07f * Mathf.Sin(Mathf.PI * settle);
            }
            return pose;
        }

        private BodyPose HurtPose(in BodyPose loco)
        {
            var p = Upper(loco, 24f, -10f, 16f, 45f, 40f, 70f, 75f, 30f, -0.03f);
            p.Hip.x -= 0.07f;
            return p;
        }

        private BodyPose DeadPose(in BodyPose loco)
        {
            var p = Upper(loco, -38f, 0f, -25f, 8f, 10f, -80f, 15f, 10f);
            p.Hip = new Vector2(0.02f, -0.38f);
            p.FootR = new Vector2(0.28f, ankleHeight);
            p.FootL = new Vector2(-0.32f, ankleHeight);
            return p;
        }

        /// <summary>
        /// Coat tails, scarf and crest react to the legs and velocity. The front tail stays ahead of the leading thigh.
        /// </summary>
        private void Secondary(in BodyPose pose, Action action, float forward, float speed, float vy, float dt)
        {
            float k = Mathf.Clamp01(speed / motor.RunSpeed);
            float fall = Mathf.Clamp01(-vy / 12f);
            float rise = Mathf.Clamp01(vy / 12f);
            float lead = Mathf.Max(ThighAngleR, ThighAngleL);
            float trail = Mathf.Min(ThighAngleR, ThighAngleL);
            float backDrag = forward >= 0f ? 1f : -0.4f;
            float front = -10f * k * backDrag + 26f * fall - 6f * rise;
            float back = -24f * k * backDrag - 30f * fall + 6f * rise;
            if (action == Action.Dodge)
            {
                front = -28f;
                back = -72f;
            }
            RigMath.Spring(ref coatFrontAngle, ref coatFrontVelocity, Mathf.Max(lead + 4f, front), 9f, dt);
            RigMath.Spring(ref coatBackAngle, ref coatBackVelocity, Mathf.Min(trail - 4f, back), 9f, dt);
            coatFrontAngle = Mathf.Max(coatFrontAngle, lead + 2f);
            coatBackAngle = Mathf.Min(coatBackAngle, trail - 2f);
            coatFront.Pose(coatFrontAngle - pose.HipBend);
            coatBack.Pose(coatBackAngle - pose.HipBend);

            float scarf = Mathf.Lerp(55f, -6f, k) - 90f * fall + 15f * rise + 10f * k * Mathf.Sin(Time.time * 17f);
            if (action == Action.Dodge)
                scarf = -12f;
            RigMath.Spring(ref scarfAngle, ref scarfVelocity, scarf, 5f, dt);
            scarfTail.Pose(scarfAngle - (pose.HipBend + pose.Spine));

            // The plume trails behind the helmet: positive bends lower its tail, negative bends lift it. Running and
            // falling lift it, rising lowers it and the head's own tilt is half cancelled so it lags behind.
            float plume = -18f * k * backDrag - 20f * fall + 12f * rise + 3f * k * Mathf.Sin(Time.time * 15f) - 0.5f * pose.Head;
            if (action == Action.Dodge)
                plume = -24f;
            RigMath.Spring(ref crestAngle, ref crestVelocity, plume, 4f, dt);
            crest.Pose(crestAngle);

            // The hat feather points up and back, so positive bends tilt it back. Running sweeps it back, a fall
            // pushes it up and the head's own tilt is half cancelled.
            float quill = 14f * k * backDrag - 18f * fall + 10f * rise + 3f * k * Mathf.Sin(Time.time * 16f) - 0.5f * pose.Head;
            if (action == Action.Dodge)
                quill = 25f;
            RigMath.Spring(ref featherAngle, ref featherVelocity, quill, 5f, dt);
            feather.Pose(featherAngle);

            // The ponytail hangs down and back, so negative bends swing it back and up. The head's tilt is cancelled,
            // so it keeps hanging while the head nods. On the heroine, a second segment lags behind for expressive whip.
            bool isLunge = action == Action.Strike && combat.Chain.Index == 2;
            float hair = -30f * k * backDrag - 35f * fall + 10f * rise + 4f * k * Mathf.Sin(Time.time * 13f) - pose.Head;
            if (IsHeroine)
            {
                hair = -38f * k * backDrag - 42f * fall + 10f * rise + 5f * k * Mathf.Sin(Time.time * 13f)
                     + 1.5f * Mathf.Sin(Time.time * 2.1f) - pose.Head;
                if (isLunge)
                    hair = -48f - pose.Head;
            }
            if (action == Action.Dodge)
                hair = IsHeroine ? -10f : -44f;
            RigMath.Spring(ref ponytailAngle, ref ponytailVelocity, hair, IsHeroine ? 4.2f : 4.5f, dt);
            ponytail.Pose(ponytailAngle);

            if (ponytailTip.Exists)
            {
                float hairTip = -22f * k * backDrag - 24f * fall + 8f * rise + 8f * k * Mathf.Sin(Time.time * 13f - 1.0f);
                if (isLunge)
                    hairTip = -28f;
                else if (action == Action.Dodge)
                    hairTip = -12f;
                RigMath.Spring(ref ponytailTipAngle, ref ponytailTipVelocity, hairTip, 2.9f, dt);
                ponytailTip.Pose(ponytailTipAngle);
            }

            if (mantleBack.Exists)
            {
                // Russet shoulder mantle billows backward and up (negative Z bend) on runs, jumps, dodges and the
                // Plate C lunge, revealing the muted striped inner lining while clamping clear of the back & hips.
                float mantle = -34f * k * backDrag - 44f * fall + 10f * rise + 5f * k * Mathf.Sin(Time.time * 14f)
                             + 1.5f * Mathf.Sin(Time.time * 2.1f);
                if (isLunge)
                    mantle = -52f;
                else if (action == Action.Strike)
                    mantle = -22f;
                else if (action == Action.Dodge)
                    mantle = -58f;
                mantle = Mathf.Min(mantle, 6f);
                RigMath.Spring(ref mantleBackAngle, ref mantleBackVelocity, mantle, 3.4f, dt);
                mantleBackAngle = Mathf.Min(mantleBackAngle, 6f);
                mantleBack.Pose(mantleBackAngle);

                if (mantleTail.Exists)
                {
                    float tailTarget = -18f * k * backDrag - 24f * fall + 6f * rise + 8f * k * Mathf.Sin(Time.time * 14f - 1.1f);
                    if (isLunge)
                        tailTarget = -26f;
                    else if (action == Action.Dodge)
                        tailTarget = -30f;
                    tailTarget = Mathf.Min(tailTarget, 8f);
                    RigMath.Spring(ref mantleTailAngle, ref mantleTailVelocity, tailTarget, 2.5f, dt);
                    mantleTailAngle = Mathf.Min(mantleTailAngle, 8f);
                    mantleTail.Pose(mantleTailAngle);
                }
            }

            if (mantleChain != null || hairChain != null)
                SwingChains(pose, action, new Vector2(forward, vy), trail, dt);
        }

        /// <summary>
        /// Swings the separate mantle and ponytail. Their wind is the speed of the body plus the speed of the
        /// shoulders and the head within the pose, so a lunge or a duck throws them without extra rules.
        /// </summary>
        private void SwingChains(in BodyPose pose, Action action, Vector2 velocity, float trailingThigh, float dt)
        {
            bool turned = chainFacing != motor.Facing;
            bool fresh = chainFacing == 0;
            chainFacing = motor.Facing;
            // The cloth keeps flying through the short hold of the finisher.
            if (action == Action.Strike && combat.Chain.Index == 2)
                velocity.x += 4f;
            float back = pose.HipBend + pose.Spine;

            Vector2 Wind(SwingChain chain, ref Vector2 root, ref Vector2 wind)
            {
                Vector2 at = InModel(chain.Root);
                var own = fresh ? Vector2.zero : Vector2.ClampMagnitude((at - root) / dt, 8f);
                root = at;
                if (turned && !fresh)
                    chain.Turn();
                // The body moves in physics steps, so its speed is smoothed over about three frames.
                return wind = fresh ? velocity : Vector2.Lerp(wind, velocity + own, 1f - Mathf.Exp(-dt / 0.05f));
            }

            if (mantleChain != null)
            {
                var wind = Wind(mantleChain, ref mantleRoot, ref mantleWind);
                // The hand throws the cloth out and back, and it swings to rest.
                float thrown = flingTime - FlingGathered, open = 0f;
                if (Flinging && thrown > 0f)
                {
                    if (!clothThrown)
                        mantleChain.Throw(-480f);
                    clothThrown = true;
                    wind += new Vector2(30f, -10f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(thrown / 0.30f));
                    float swing = Mathf.Max(0f, thrown - 0.14f);
                    open = FlingTwist * RigMath.Ease(thrown / 0.14f) * Mathf.Exp(-5f * swing) * Mathf.Cos(7f * swing);
                }
                clothTwist = Mathf.Lerp(clothTwist, open, 1f - Mathf.Exp(-dt / 0.04f));
                mantleChain.Step(wind, back + 4f, trailingThigh + 8f, dt);
                mantleChain.Pose(back, clothTwist);
            }
            if (hairChain != null)
            {
                hairChain.Step(Wind(hairChain, ref hairRoot, ref hairWind), Mathf.Min(pose.Head + 6f, back + 14f), back + 8f, dt);
                hairChain.Pose(pose.Head);
            }
        }
    }
}
