using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Procedural poses for the hunter model, driven by the motor and combat state on the parent body. Strike
    /// poses follow the chain's startup, active and recovery times exactly, so the saber is at full extension
    /// during the active window that PlayerCombat uses for hits. The legs use a distance-driven gait with IK, so
    /// the planted foot does not slide. Coat tails follow the thighs, and optional trailing pieces (a scarf tail,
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
        private const float StopFlickDuration = 0.48f;
        private const float ScabbardAngleDeg = -148f;

        public BladeTrail Trail;
        [SerializeField] private Color strikeTrail = new(0.8f, 0.93f, 1f, 0.8f);
        [SerializeField] private Color finisherTrail = new(1f, 0.64f, 0.2f, 0.9f);
        [SerializeField] private Color flourishTrail = new(0.86f, 0.95f, 1f, 0.30f);

        private PlayerMotor motor;
        private PlayerCombat combat;
        private Rigidbody2D body;
        private RigJoint coatFront, coatBack, scarfTail, crest, feather, ponytail, ponytailTip, mantleBack, mantleTail;
        private float coatFrontAngle, coatFrontVelocity, coatBackAngle, coatBackVelocity, scarfAngle, scarfVelocity;
        private float crestAngle, crestVelocity, featherAngle, featherVelocity, ponytailAngle, ponytailVelocity;
        private float ponytailTipAngle, ponytailTipVelocity, mantleBackAngle, mantleBackVelocity, mantleTailAngle, mantleTailVelocity;
        private bool wasGrounded = true;
        private bool wasRunningFast;
        private bool jumpedTakeoff;
        private float airTime, landTime = 1f, landImpact, fallSpeed, hurtTime, stopCatchTimer;
        private Action lastAction;
        private int lastStrike = -1;
        private float stance = 0.6f;

        private Transform saber, scabbard, saberHolster, saberRestParent;
        private Vector3 saberRestPos;
        private Quaternion saberRestRot = Quaternion.identity;
        private WeaponState weaponState = WeaponState.Drawn;
        private float armedTimer, sheatheTime, idleYaw, idleYawVelocity;

        public Transform Saber => saber;
        public Transform SaberTip { get; private set; }
        public Transform Scabbard => scabbard;
        /// <summary>True while the right or left boot is in the stance part of a full-speed run cycle.</summary>
        public bool RightFootPlanted { get; private set; }
        public bool LeftFootPlanted { get; private set; }
        public Transform RightBoot => footR.Transform;
        public Transform LeftBoot => footL.Transform;
        public Transform Headwear { get; private set; }
        public Transform MantleBack => mantleBack.Transform;
        public Transform MantleTail => mantleTail.Transform;
        public Transform Ponytail => ponytail.Transform;
        public Transform PonytailTip => ponytailTip.Transform;
        public bool IsHeroine => mantleBack.Exists;
        public bool CatchingMantle => stopCatchTimer > 0f;
        public bool FlickingRightHand => stopCatchTimer > 0f;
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
            coatFrontAngle = coatFrontVelocity = coatBackAngle = coatBackVelocity = scarfAngle = scarfVelocity = 0f;
            crestAngle = crestVelocity = featherAngle = featherVelocity = ponytailAngle = ponytailVelocity = 0f;
            ponytailTipAngle = ponytailTipVelocity = mantleBackAngle = mantleBackVelocity = mantleTailAngle = mantleTailVelocity = 0f;
            wasRunningFast = false;
            jumpedTakeoff = false;
            stopCatchTimer = 0f;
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

        private void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector2 velocity = body.linearVelocity;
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
                // Heroine-only brief catch of the shoulder mantle on stopping from a run: completely interruptible
                // whenever the player moves, jumps, attacks, dodges or begins sheathing.
                if (grounded && !motor.Dashing && action == Action.None && weaponState != WeaponState.Sheathing)
                {
                    if (speed > 4.0f)
                    {
                        wasRunningFast = true;
                        stopCatchTimer = 0f;
                    }
                    else if (wasRunningFast && speed < 1.2f)
                    {
                        wasRunningFast = false;
                        stopCatchTimer = StopFlickDuration;
                    }
                    else if (stopCatchTimer > 0f)
                    {
                        stopCatchTimer = speed > 1.8f ? 0f : Mathf.Max(0f, stopCatchTimer - dt);
                    }
                }
                else
                {
                    wasRunningFast = false;
                    stopCatchTimer = 0f;
                }

                // Bloodstained-style 3/4 turn toward the camera during unarmed idle, returning smoothly to the
                // standard 18-deg run yaw as soon as she moves, jumps, attacks or dodges so planted feet stay exact.
                bool unarmedIdle = weaponState == WeaponState.Sheathed && action == Action.None && grounded && !motor.Dashing
                                && speed < 0.35f && stopCatchTimer <= 0f;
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

            var loco = Locomotion(grounded && !motor.Dashing, forward, speed, velocity.y, dt);
            int strike = combat.Chain.Started;
            if (action != lastAction || (action == Action.Strike && strike != lastStrike))
            {
                Retarget(action switch
                {
                    Action.Strike => Mathf.Max(combat.Chain.Current.Startup, 0.03f),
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
                Action.Dodge => DodgePose(loco, time, grounded),
                Action.Hurt => HurtPose(loco),
                Action.Dead => DeadPose(loco),
                _ => (IsHeroine && weaponState == WeaponState.Sheathing) ? SheathePose(loco, sheatheTime) : loco
            };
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
                    Trail.Emitting = time >= spec.Startup - 0.02f && time <= spec.ActiveEnd + 0.04f;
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
                Trail.Sample();
            }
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
                return (Action.Strike, combat.Chain.Elapsed + SincePhysics);
            return (Action.None, 0f);
        }

        private BodyPose Guard()
        {
            float breathe = Mathf.Sin(Time.time * 2.1f);
            if (IsHeroine)
            {
                bool flicking = stopCatchTimer > 0f;
                float flickP = flicking ? 1f - Mathf.Clamp01(stopCatchTimer / StopFlickDuration) : 0f;
                if (weaponState == WeaponState.Sheathed)
                {
                    // Bloodstained-inspired unarmed idle: torso turned 3/4 toward the camera, gloved right arm
                    // poised open away from the hip, bare left hand resting on the saber hilt at the left waist.
                    float shR = -26f + breathe * 1.2f;
                    float rollR = 28f;
                    float elR = 12f - breathe * 0.8f;
                    float wrR = -10f;
                    float twist = 10f;
                    if (flicking)
                    {
                        // Crisp right-hand flick after stopping from a run (left hand stays on waist hilt):
                        // quick inertial wind-in -> brisk outward snap/flick -> smooth settle to open idle.
                        if (flickP < 0.33f)
                        {
                            float u = RigMath.Ease(flickP / 0.33f);
                            shR = Mathf.Lerp(-44f, 16f, u);
                            rollR = Mathf.Lerp(26f, 16f, u);
                            elR = Mathf.Lerp(16f, 48f, u);
                            wrR = Mathf.Lerp(-12f, 24f, u);
                            twist = Mathf.Lerp(8f, -6f, u);
                        }
                        else if (flickP < 0.71f)
                        {
                            float u = RigMath.EaseOut((flickP - 0.33f) / 0.38f);
                            shR = Mathf.Lerp(16f, -40f, u);
                            rollR = Mathf.Lerp(16f, 40f, u);
                            elR = Mathf.Lerp(48f, 4f, u);
                            wrR = Mathf.Lerp(24f, -36f, u);
                            twist = Mathf.Lerp(-6f, 14f, u);
                        }
                        else
                        {
                            float u = RigMath.Ease((flickP - 0.71f) / 0.29f);
                            shR = Mathf.Lerp(-40f, -26f, u);
                            rollR = Mathf.Lerp(40f, 28f, u);
                            elR = Mathf.Lerp(4f, 12f, u);
                            wrR = Mathf.Lerp(-36f, -10f, u);
                            twist = Mathf.Lerp(14f, 10f, u);
                        }
                    }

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
                        WristL = -18f,
                        FootR = new Vector2(0.14f, ankleHeight), FootL = new Vector2(-0.15f, ankleHeight)
                    };
                }

                // Armed fencer ready guard during the post-attack window before flourishing & sheathing,
                // with a light right-hand flick settle when stopping from a run.
                float armedFlick = flicking ? Mathf.Sin(Mathf.PI * flickP) : 0f;
                float flickSnap = flicking ? Mathf.Sin(2f * Mathf.PI * flickP) : 0f;
                var hp = new BodyPose
                {
                    Hip = new Vector2(0f, -0.025f + breathe * 0.004f),
                    Spine = -1.5f + breathe * 0.7f,
                    SpineTwist = 6f + 6f * armedFlick,
                    Head = 4.5f + breathe * 1.0f,
                    ShoulderR = 16f + 10f * flickSnap,
                    ShoulderRollR = 10f + 10f * armedFlick,
                    ElbowR = 38f - 10f * armedFlick,
                    ShoulderL = 12f,
                    ElbowL = 40f,
                    FootR = new Vector2(0.14f, ankleHeight), FootL = new Vector2(-0.13f, ankleHeight)
                };
                hp.AimRight(-26f - 14f * armedFlick + 10f * flickSnap);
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
                // Athletic forward-leaning jog at the same gameplay speed: calmer cadence, compact knee lift,
                // forward-pitched torso and controlled arm carriage.
                float halfStep = Mathf.Lerp(0.2f, 0.43f, k);
                stance = Mathf.Lerp(0.6f, 0.3f, k);
                AdvanceGait(speed, halfStep, stance, dt);
                float lift = 0.05f + 0.12f * k;
                float dir = forward >= 0f ? 1f : -1f;
                var r = GaitFoot(gaitPhase + 0.5f, halfStep, stance, lift);
                var l = GaitFoot(gaitPhase, halfStep, stance, lift);
                p.FootR = Vector2.Lerp(p.FootR, new Vector2(r.x * dir, ankleHeight + r.y), run);
                p.FootL = Vector2.Lerp(p.FootL, new Vector2(l.x * dir, ankleHeight + l.y), run);
                p.FootAngleR = r.z * run;
                p.FootAngleL = l.z * run;
                RightFootPlanted = run > 0.99f && InStance(gaitPhase + 0.5f, stance);
                LeftFootPlanted = run > 0.99f && InStance(gaitPhase, stance);

                float cycle = gaitPhase * 2f * Mathf.PI;
                float bob = -Mathf.Cos(2f * cycle - stance * 2f * Mathf.PI) * 0.024f * k;
                if (IsHeroine)
                {
                    p.Hip = new Vector2(0.055f * k, Mathf.Lerp(p.Hip.y, -0.085f + bob, run));
                    p.HeadYaw = Mathf.Lerp(p.HeadYaw, 0f, run);
                    if (weaponState == WeaponState.Sheathed)
                    {
                        // Unarmed run: left hand steadies the sheathed saber hilt at the left waist while the
                        // right arm pumps naturally in anatomical opposition to the right leg.
                        p.HipBend = -7.5f * k;
                        p.Spine = Mathf.Lerp(p.Spine, -18f, run * k);
                        p.SpineTwist = Mathf.Lerp(p.SpineTwist, -6f * Mathf.Cos(cycle), run * k);
                        p.Head = Mathf.Lerp(p.Head, -2f, run * k);
                        p.ShoulderR = Mathf.Lerp(p.ShoulderR, 4f + 36f * Mathf.Cos(cycle), run * k);
                        p.ShoulderRollR = Mathf.Lerp(p.ShoulderRollR, 6f, run);
                        p.ElbowR = Mathf.Lerp(p.ElbowR, 76f + 16f * Mathf.Cos(cycle), run * k);
                        p.WristR = Mathf.Lerp(p.WristR, 4f, run * k);
                        p.ShoulderL = Mathf.Lerp(p.ShoulderL, -34f + 4f * Mathf.Cos(cycle), run * k);
                        p.ShoulderRollL = Mathf.Lerp(p.ShoulderRollL, -4f, run);
                        p.ElbowL = Mathf.Lerp(p.ElbowL, 96f - 4f * Mathf.Cos(cycle), run * k);
                        p.WristL = Mathf.Lerp(p.WristL, -22f, run * k);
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
                p.WristL = -24f;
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
                p.WristL = -18f;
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
            p.WristL = -18f;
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

        private BodyPose StrikePose(in BodyPose loco, float t, bool grounded, float speed)
        {
            var spec = combat.Chain.Current;
            BodyPose antic, follow;
            switch (combat.Chain.Index)
            {
                case 0:
                    // Overhead slash: blade behind the head, then over the top to forward-down.
                    antic = Upper(loco, 8f, 25f, 4f, 160f, 40f, 170f, 60f, 40f);
                    follow = Upper(loco, -18f, -20f, -8f, 25f, 5f, -30f, -35f, 20f, -0.03f);
                    break;
                case 1:
                    // Rising backhand: blade low behind, then up through the front.
                    antic = Upper(loco, -15f, -20f, -4f, -20f, 30f, -110f, 40f, 30f, -0.04f);
                    follow = Upper(loco, 8f, 20f, 6f, 150f, 10f, 160f, -20f, 25f);
                    break;
                default:
                    // Finisher lunge: chambered at the hip, then a full extension thrust.
                    if (IsHeroine)
                    {
                        // Plate C court-fencing lunge: planted front boot, long extended rear leg, level saber point
                        // and bare free arm sweeping straight back as counterweight.
                        antic = Upper(loco, -4f, 30f, 3f, -26f, 118f, 8f, 44f, 56f, -0.08f);
                        follow = Upper(loco, -14f, -26f, 5f, 88f, 0f, 0f, -92f, 6f);
                        if (grounded && speed < 2.2f)
                        {
                            float settle = 1f - Mathf.Clamp01(speed / 2.2f);
                            antic.FootR = Vector2.Lerp(antic.FootR, new Vector2(0.28f, ankleHeight), settle);
                            antic.FootL = Vector2.Lerp(antic.FootL, new Vector2(-0.32f, ankleHeight), settle);
                            follow.Hip = Vector2.Lerp(follow.Hip, new Vector2(0.16f, -0.22f), settle);
                            follow.FootR = Vector2.Lerp(follow.FootR, new Vector2(0.70f, ankleHeight), settle);
                            follow.FootL = Vector2.Lerp(follow.FootL, new Vector2(-0.58f, ankleHeight), settle);
                            follow.FootAngleL = -24f * settle;
                        }
                        break;
                    }
                    antic = Upper(loco, -5f, 30f, 0f, -30f, 120f, 10f, 50f, 60f, -0.08f);
                    follow = Upper(loco, -22f, -25f, -6f, 88f, 0f, 0f, -70f, 15f);
                    if (grounded && speed < 2f)
                    {
                        float settle = 1f - Mathf.Clamp01(speed / 2f);
                        antic.FootR = Vector2.Lerp(antic.FootR, new Vector2(0.26f, ankleHeight), settle);
                        antic.FootL = Vector2.Lerp(antic.FootL, new Vector2(-0.3f, ankleHeight), settle);
                        follow.Hip = Vector2.Lerp(follow.Hip, new Vector2(0.17f, -0.15f), settle);
                        follow.FootR = Vector2.Lerp(follow.FootR, new Vector2(0.62f, ankleHeight), settle);
                        follow.FootL = Vector2.Lerp(follow.FootL, new Vector2(-0.46f, ankleHeight), settle);
                        follow.FootAngleL = -18f * settle;
                    }
                    break;
            }

            if (t < spec.Startup)
                return antic;
            if (t < spec.ActiveEnd)
                return BodyPose.Lerp(antic, follow, RigMath.Ease((t - spec.Startup) / spec.Active));
            float recover = Mathf.Clamp01((t - spec.ActiveEnd) / Mathf.Max(spec.Recovery, 0.01f));
            return BodyPose.Lerp(follow, loco, RigMath.Ease((recover - 0.35f) / 0.65f));
        }

        private BodyPose DodgePose(in BodyPose loco, float t, bool grounded)
        {
            var spec = combat.Dodge.Spec;
            BodyPose p;
            if (IsHeroine)
            {
                float d = Mathf.Clamp01(t / Mathf.Max(spec.Duration, 0.01f));
                float stepIn = RigMath.EaseOut(Mathf.Clamp01(d / 0.45f));
                float extend = RigMath.EaseOut(Mathf.Clamp01(d / 0.55f));
                float kickLift = Mathf.Sin(Mathf.PI * Mathf.Clamp01(d / 0.88f));

                if (weaponState == WeaponState.Sheathed)
                {
                    // Unarmed forward-leaning dash: torso and head pitch downward together in one aerodynamic line,
                    // left hand steadying waist hilt, right arm swept cleanly open-and-back.
                    p = loco;
                    p.HipBend = -12f;
                    p.Spine = -38f;
                    p.SpineTwist = 8f;
                    p.Head = -46f;
                    p.HeadYaw = 0f;
                    p.ShoulderR = -58f;
                    p.ShoulderRollR = 26f;
                    p.ElbowR = 16f;
                    p.WristR = -12f;
                    p.ShoulderL = -30f;
                    p.ShoulderRollL = -4f;
                    p.ElbowL = 94f;
                    p.WristL = -22f;
                }
                else
                {
                    // Armed forward-leaning dash without reversing the saber: blade stays angled forward-low
                    // in a natural fencing grip while both torso and head pitch downward together.
                    p = Upper(loco, -38f, -10f, -46f, -26f, 46f, -22f, -60f, 22f);
                    p.HipBend = -12f;
                    p.ShoulderRollR = 10f;
                }

                // Both armed and unarmed dodges step the left foot boldly forward while kicking the right foot
                // explosively backward off the ground.
                if (grounded)
                {
                    p.Hip = new Vector2(0.08f, -0.20f);
                    p.FootL = new Vector2(Mathf.Lerp(0.24f, 0.44f, stepIn), ankleHeight + 0.03f * Mathf.Sin(Mathf.PI * stepIn));
                    p.FootAngleL = Mathf.Lerp(10f, 0f, stepIn);
                    p.FootR = new Vector2(Mathf.Lerp(-0.24f, -0.56f, extend), ankleHeight + 0.12f * kickLift);
                    p.FootAngleR = Mathf.Lerp(-22f, -48f, extend);
                }
                else
                {
                    Vector2 hip = hipsRest + new Vector2(0.06f, -0.05f);
                    p.Hip = new Vector2(0.06f, -0.05f);
                    p.FootL = hip + new Vector2(0.36f, -0.56f);
                    p.FootAngleL = 12f;
                    p.FootR = hip + new Vector2(-0.44f, -0.60f + 0.08f * kickLift);
                    p.FootAngleR = -44f;
                }
            }
            else
            {
                p = Upper(loco, -32f, 0f, 18f, -40f, 20f, 180f, -50f, 30f);
                if (grounded)
                {
                    p.Hip = new Vector2(0.04f, -0.2f);
                    p.FootR = new Vector2(0.32f, ankleHeight);
                    p.FootL = new Vector2(-0.46f, ankleHeight + 0.03f);
                    p.FootAngleL = -30f;
                }
            }
            float recover = (t - spec.Duration) / Mathf.Max(spec.Recovery, 0.01f);
            return recover <= 0f ? p : BodyPose.Lerp(p, loco, RigMath.Ease(recover));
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
                float flickSettle = stopCatchTimer > 0f ? 4f * Mathf.Sin(Mathf.PI * (stopCatchTimer / StopFlickDuration)) : 0f;
                float mantle = -34f * k * backDrag - 44f * fall + 10f * rise + 5f * k * Mathf.Sin(Time.time * 14f)
                             + 1.5f * Mathf.Sin(Time.time * 2.1f) + flickSettle;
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
        }
    }
}
