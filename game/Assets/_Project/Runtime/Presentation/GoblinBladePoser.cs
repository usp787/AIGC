using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Poses the melee goblin from its Pursuer state. The cleaver rises behind the head through the windup, holds
    /// with a tremble, chops down during the swing and stays low through the recovery, so the attack reads from
    /// the silhouette before any damage. Presentation only.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class GoblinBladePoser : BlockoutPoser
    {
        public BladeTrail Trail;
        [SerializeField] private Color swingTrail = new(1f, 0.55f, 0.25f, 0.85f);

        private Pursuer pursuer;
        private Rigidbody2D body;
        private Vector2 velocity;
        private Pursuer.State lastState = (Pursuer.State)(-1);

        public Transform CleaverTip { get; private set; }
        public Transform HeadJoint => head.Transform;
        /// <summary>How far the cleaver has risen during the current windup, 0 to 1.</summary>
        public float Raise { get; private set; }

        protected override void Awake()
        {
            base.Awake();
            pursuer = GetComponentInParent<Pursuer>();
            FlinchWith(pursuer.GetComponent<Health>(), () => pursuer.Facing);
            body = pursuer.GetComponent<Rigidbody2D>();
            CleaverTip = Find("Cleaver.Tip");
            if (Trail != null)
            {
                Trail.Base = Find("Cleaver");
                Trail.Tip = CleaverTip;
                Trail.Pivot = upperR.Transform;
                Trail.Color = swingTrail;
            }
        }

        private void LateUpdate()
        {
            // A strike that lands stops the goblin for a moment, so its pose stands still with it.
            bool frozen = pursuer.Health.Frozen;
            float dt = frozen ? 1e-4f : Mathf.Max(Time.deltaTime, 1e-4f);
            ApplyFacing(pursuer.Facing);
            if (!frozen)
                velocity = body.linearVelocity;
            float speed = Mathf.Abs(velocity.x);
            float forward = velocity.x * pursuer.Facing;
            var state = pursuer.Current;
            float t = pursuer.StateTime + (frozen ? 0f : SincePhysics);
            if (state != lastState)
            {
                Retarget(state switch { Pursuer.State.Swing => 0.02f, Pursuer.State.Windup => 0.05f, _ => 0.1f });
                lastState = state;
            }

            var loco = Locomotion(speed, forward, dt);
            var raised = Raised(loco);
            var chop = Chop(loco);
            Raise = 0f;
            BodyPose target;
            switch (state)
            {
                case Pursuer.State.Windup:
                    float lift = RigMath.EaseOut(t / (pursuer.WindupSeconds * 0.55f));
                    Raise = lift;
                    target = BodyPose.Lerp(loco, raised, lift);
                    if (lift >= 1f)
                    {
                        target.ShoulderR += 2.5f * Mathf.Sin(t * 60f);
                        target.Hip.y -= 0.02f * RigMath.Ease((t / pursuer.WindupSeconds - 0.55f) / 0.45f);
                    }
                    break;
                case Pursuer.State.Swing:
                    Raise = 1f;
                    target = BodyPose.Lerp(raised, chop, RigMath.Ease(t / pursuer.SwingSeconds));
                    break;
                case Pursuer.State.Recover:
                    float r = t / pursuer.RecoverSeconds;
                    target = BodyPose.Lerp(chop, loco, RigMath.Ease((r - 0.4f) / 0.6f));
                    break;
                case Pursuer.State.Stagger:
                    target = Pose(loco, 22f, -10f, 25f, 70f, 40f, 80f, 85f, 30f);
                    target.Hip.x -= 0.08f;
                    break;
                case Pursuer.State.Defeated:
                    target = Pose(loco, -55f, 0f, -30f, 10f, 10f, -90f, 15f, 10f);
                    target.Hip = new Vector2(0.02f, -0.26f);
                    target.FootR = new Vector2(0.2f, ankleHeight);
                    target.FootL = new Vector2(-0.22f, ankleHeight);
                    break;
                default:
                    target = loco;
                    break;
            }
            var pose = Rocked(Blend(target, dt), dt);
            Apply(pose);
            float drag = 16f * Mathf.Clamp01(speed / 3.4f) * (forward >= 0f ? 1f : -0.4f);
            SwingFlaps(pose.HipBend, drag, dt);

            if (Trail != null)
            {
                Trail.Emitting = state == Pursuer.State.Swing || (state == Pursuer.State.Recover && t < 0.03f);
                Trail.Sample();
            }
        }

        private BodyPose Guard()
        {
            float breathe = Mathf.Sin(Time.time * 3.1f);
            var p = new BodyPose
            {
                Hip = new Vector2(0f, -0.05f + breathe * 0.006f), Spine = -26f + breathe, SpineTwist = 6f, Head = 10f,
                ShoulderR = 35f, ElbowR = 55f, ShoulderL = 30f, ElbowL = 45f,
                FootR = new Vector2(0.13f, ankleHeight), FootL = new Vector2(-0.12f, ankleHeight)
            };
            p.AimRight(-15f);
            return p;
        }

        private BodyPose Locomotion(float speed, float forward, float dt)
        {
            var p = Guard();
            float k = Mathf.Clamp01(speed / 3.4f);
            float run = RigMath.Ease(speed / 0.8f);
            float halfStep = Mathf.Lerp(0.1f, 0.24f, k);
            float stance = Mathf.Lerp(0.6f, 0.42f, k);
            AdvanceGait(speed, halfStep, stance, dt);
            float dir = forward >= 0f ? 1f : -1f;
            var r = GaitFoot(gaitPhase + 0.5f, halfStep, stance, 0.05f + 0.12f * k);
            var l = GaitFoot(gaitPhase, halfStep, stance, 0.05f + 0.12f * k);
            p.FootR = Vector2.Lerp(p.FootR, new Vector2(r.x * dir, ankleHeight + r.y), run);
            p.FootL = Vector2.Lerp(p.FootL, new Vector2(l.x * dir, ankleHeight + l.y), run);
            p.FootAngleR = r.z * run;
            p.FootAngleL = l.z * run;
            float cycle = gaitPhase * 2f * Mathf.PI;
            p.Hip.y += -Mathf.Cos(2f * cycle) * 0.03f * k - 0.03f * k;
            p.Spine -= 6f * k;
            p.ShoulderR += 14f * k * Mathf.Cos(cycle);
            p.ShoulderL += 30f * k * Mathf.Cos(cycle - Mathf.PI);
            p.AimRight(-15f + 10f * k * Mathf.Cos(cycle));
            return p;
        }

        private static BodyPose Pose(in BodyPose basePose, float spine, float twist, float head, float shR, float elR, float dirR,
            float shL, float elL)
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
            return p;
        }

        /// <summary>Cleaver lifted above and behind the head, body leaning back and front foot planted.</summary>
        private BodyPose Raised(in BodyPose loco)
        {
            var p = Pose(loco, 10f, 25f, 28f, 200f, 45f, 115f, 75f, 20f);
            p.Hip = new Vector2(-0.04f, -0.03f);
            p.FootR = new Vector2(0.22f, ankleHeight);
            p.FootL = new Vector2(-0.16f, ankleHeight);
            p.FootAngleR = p.FootAngleL = 0f;
            return p;
        }

        /// <summary>End of the chop: blade forward and low, body folded over the front foot.</summary>
        private BodyPose Chop(in BodyPose loco)
        {
            var p = Pose(loco, -42f, -15f, -5f, 12f, 0f, -70f, -35f, 20f);
            p.Hip = new Vector2(0.06f, -0.1f);
            p.FootR = new Vector2(0.3f, ankleHeight);
            p.FootL = new Vector2(-0.2f, ankleHeight);
            p.FootAngleR = p.FootAngleL = 0f;
            return p;
        }
    }
}
