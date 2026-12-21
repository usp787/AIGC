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
        private enum Action { None, Strike, Dodge, Hurt, Dead }

        public BladeTrail Trail;
        [SerializeField] private Color strikeTrail = new(0.8f, 0.93f, 1f, 0.8f);
        [SerializeField] private Color finisherTrail = new(1f, 0.64f, 0.2f, 0.9f);

        private PlayerMotor motor;
        private PlayerCombat combat;
        private Rigidbody2D body;
        private RigJoint coatFront, coatBack, scarfTail, crest, feather, ponytail, ponytailTip, mantleBack, mantleTail;
        private float coatFrontAngle, coatFrontVelocity, coatBackAngle, coatBackVelocity, scarfAngle, scarfVelocity;
        private float crestAngle, crestVelocity, featherAngle, featherVelocity, ponytailAngle, ponytailVelocity;
        private float ponytailTipAngle, ponytailTipVelocity, mantleBackAngle, mantleBackVelocity, mantleTailAngle, mantleTailVelocity;
        private bool wasGrounded = true;
        private bool wasRunningFast;
        private float airTime, landTime = 1f, landImpact, fallSpeed, hurtTime, stopCatchTimer;
        private Action lastAction;
        private int lastStrike = -1;
        private float stance = 0.6f;

        public Transform SaberTip { get; private set; }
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
            stopCatchTimer = 0f;
            SaberTip = Find("Saber.Tip");
            Headwear = Find("Headwear");
            if (Trail != null)
            {
                Trail.Base = Find("Saber");
                Trail.Tip = SaberTip;
                Trail.Pivot = upperR.Transform;
            }
        }

        private void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            ApplyFacing(motor.Facing);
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
                airTime = 0f;
            else
            {
                airTime += dt;
                fallSpeed = Mathf.Max(0f, -velocity.y);
            }
            wasGrounded = grounded;
            landTime += dt;

            var (action, time) = CurrentAction(dt);
            // Heroine-only brief catch of the shoulder mantle on stopping from a run: completely interruptible
            // whenever the player moves, jumps, attacks or dodges.
            if (IsHeroine)
            {
                if (grounded && !motor.Dashing && action == Action.None)
                {
                    if (speed > 4.0f)
                    {
                        wasRunningFast = true;
                        stopCatchTimer = 0f;
                    }
                    else if (wasRunningFast && speed < 1.2f)
                    {
                        wasRunningFast = false;
                        stopCatchTimer = 0.44f;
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
                _ => loco
            };
            var pose = Blend(target, dt);
            Apply(pose);
            Secondary(pose, action, forward, speed, velocity.y, dt);

            if (Trail != null)
            {
                var spec = combat.Chain.Current;
                Trail.Emitting = action == Action.Strike && time >= spec.Startup - 0.02f && time <= spec.ActiveEnd + 0.04f;
                Trail.Color = combat.Chain.IsFinisher ? finisherTrail : strikeTrail;
                Trail.Sample();
            }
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
                // Poised fencer guard with a curious slightly lifted chin and a brief, interruptible mantle-catch
                // gesture right after stopping from a run.
                float catchBlend = stopCatchTimer > 0f ? Mathf.Sin(Mathf.PI * (stopCatchTimer / 0.44f)) : 0f;
                var hp = new BodyPose
                {
                    Hip = new Vector2(0f, -0.02f + breathe * 0.004f),
                    Spine = 1.5f + breathe * 0.7f - 2f * catchBlend,
                    SpineTwist = 5f + 6f * catchBlend,
                    Head = 5.5f + breathe * 1.1f + 4.5f * catchBlend,
                    ShoulderR = 22f, ElbowR = 36f,
                    ShoulderL = Mathf.Lerp(10f, 62f, catchBlend),
                    ElbowL = Mathf.Lerp(34f, 114f, catchBlend),
                    FootR = new Vector2(0.13f, ankleHeight), FootL = new Vector2(-0.12f, ankleHeight)
                };
                hp.AimRight(-28f);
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
                p.ShoulderR = Mathf.Lerp(55f, -30f, rise);
                p.ElbowR = Mathf.Lerp(25f, 45f, rise);
                p.AimRight(Mathf.Lerp(-15f, -160f, rise));
                p.ShoulderL = Mathf.Lerp(55f, 85f, rise);
                p.ElbowL = Mathf.Lerp(25f, 50f, rise);
            }

            if (landTime < 0.16f)
                p.Hip.y -= 0.11f * landImpact * Mathf.Sin(Mathf.PI * landTime / 0.16f);
            return p;
        }

        private static BodyPose Upper(in BodyPose basePose, float spine, float twist, float head, float shR, float elR, float dirR,
            float shL, float elL, float hipY = 0f)
        {
            var p = basePose;
            p.Spine = spine;
            p.SpineTwist = twist;
            p.Head = head;
            p.ShoulderR = shR;
            p.ElbowR = elR;
            p.AimRight(dirR);
            p.ShoulderL = shL;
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
                hair = -44f;
            RigMath.Spring(ref ponytailAngle, ref ponytailVelocity, hair, IsHeroine ? 4.2f : 4.5f, dt);
            ponytail.Pose(ponytailAngle);

            if (ponytailTip.Exists)
            {
                float hairTip = -22f * k * backDrag - 24f * fall + 8f * rise + 8f * k * Mathf.Sin(Time.time * 13f - 1.0f);
                if (isLunge)
                    hairTip = -28f;
                else if (action == Action.Dodge)
                    hairTip = -26f;
                RigMath.Spring(ref ponytailTipAngle, ref ponytailTipVelocity, hairTip, 2.9f, dt);
                ponytailTip.Pose(ponytailTipAngle);
            }

            if (mantleBack.Exists)
            {
                // Russet shoulder mantle billows backward and up (negative Z bend) on runs, jumps, dodges and the
                // Plate C lunge, revealing the muted striped inner lining while clamping clear of the back & hips.
                float catchSettle = stopCatchTimer > 0f ? 5f * Mathf.Sin(Mathf.PI * (stopCatchTimer / 0.44f)) : 0f;
                float mantle = -34f * k * backDrag - 44f * fall + 10f * rise + 5f * k * Mathf.Sin(Time.time * 14f)
                             + 1.5f * Mathf.Sin(Time.time * 2.1f) + catchSettle;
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
