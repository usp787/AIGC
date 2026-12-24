using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Poses the goblin archer from its Sentry state. During the aim the bow rises along the aim direction and the
    /// string is drawn back to the cheek, reaching full draw before the shot. After the release the bow lowers and
    /// the archer reaches to the quiver for the next arrow. A stagger rocks the body away from the hit and loses the
    /// nocked arrow. Presentation only: the shot and the knockback come from Sentry.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class GoblinArcherPoser : BlockoutPoser
    {
        [SerializeField, Range(-90f, 0f)] private float loweredBowAngle = -70f;

        private Sentry sentry;
        private RigJoint bow, limbUpper, limbLower, stringUpper, stringLower;
        private Transform tipUpper, tipLower, nocked;
        private Quaternion nockedRest;
        private float stringRest = 0.52f;
        private Sentry.State lastState = (Sentry.State)(-1);

        /// <summary>How far the string is drawn, 0 to 1.</summary>
        public float Draw { get; private set; }
        public bool ArrowNocked => nocked != null && nocked.gameObject.activeSelf;
        public Transform NockedArrow => nocked;
        public Transform BowJoint => bow.Transform;

        protected override void Awake()
        {
            base.Awake();
            sentry = GetComponentInParent<Sentry>();
            FlinchWith(sentry.GetComponent<Health>(), () => sentry.Facing);
            bow = Joint("Bow");
            limbUpper = Joint("BowLimb.Upper");
            limbLower = Joint("BowLimb.Lower");
            stringUpper = Joint("String.Upper");
            stringLower = Joint("String.Lower");
            tipUpper = Find("BowTip.Upper");
            tipLower = Find("BowTip.Lower");
            nocked = Find("NockedArrow");
            if (nocked != null)
                nockedRest = nocked.localRotation;
            if (stringUpper.Exists && stringLower.Exists)
                stringRest = Vector3.Distance(stringUpper.RestPosition, stringLower.RestPosition) / 2f;
        }

        private void LateUpdate()
        {
            // A strike that lands stops the goblin for a moment, so its pose stands still with it.
            bool frozen = sentry.Health.Frozen;
            float dt = frozen ? 1e-4f : Mathf.Max(Time.deltaTime, 1e-4f);
            ApplyFacing(sentry.Facing);
            var state = sentry.Current;
            float t = sentry.StateTime + (frozen ? 0f : SincePhysics);
            if (state != lastState)
            {
                Retarget(state == Sentry.State.Cooldown ? 0.03f : state == Sentry.State.Stagger ? 0.04f : 0.08f);
                lastState = state;
            }

            Vector2 aim = sentry.AimDirection;
            float aimAngle = Mathf.Atan2(aim.y, Mathf.Abs(aim.x)) * Mathf.Rad2Deg;
            var rest = Rest();
            var aiming = Aiming(rest, aimAngle);
            float raise = 0f;
            float draw = 0f;
            float handBack = 0f;
            bool arrow = true;
            BodyPose target;
            switch (state)
            {
                case Sentry.State.Aim:
                    float u = t / sentry.AimSeconds;
                    raise = RigMath.EaseOut(u / 0.35f);
                    draw = RigMath.Ease((u - 0.3f) / 0.55f);
                    target = BodyPose.Lerp(rest, aiming, raise);
                    if (u > 0.85f)
                        target.ShoulderL += 0.8f * Mathf.Sin(t * 70f);
                    break;
                case Sentry.State.Cooldown:
                    // Release: the hand flies back, then the bow lowers and the hand reaches for the quiver.
                    raise = 1f - RigMath.Ease((t - 0.25f) / 0.35f);
                    handBack = 1f - RigMath.Ease((t - 0.12f) / 0.2f);
                    target = BodyPose.Lerp(rest, aiming, raise);
                    float reach = RigMath.Ease((t - 0.55f) / 0.25f) * (1f - RigMath.Ease((t - 0.9f) / 0.25f));
                    target.ShoulderR = Mathf.Lerp(target.ShoulderR, -40f, reach);
                    target.ElbowR = Mathf.Lerp(target.ElbowR, 150f, reach);
                    arrow = t > 0.8f;
                    break;
                case Sentry.State.Stagger:
                    // Rocked back by the hit: the bow arm flies forward, the draw hand drops behind and a back foot
                    // catches the weight. Recovers toward rest over the last third.
                    target = Flinch(rest, 28f);
                    target = BodyPose.Lerp(target, rest, RigMath.Ease((t / sentry.StaggerSeconds - 0.65f) / 0.35f));
                    arrow = false;
                    break;
                case Sentry.State.Defeated:
                    // Falls back away from the killing blow.
                    target = Flinch(rest, 48f);
                    target.Hip = new Vector2(-0.12f, -0.32f);
                    arrow = false;
                    break;
                default:
                    target = rest;
                    break;
            }
            Draw = draw;
            var pose = Rocked(Blend(target, dt), dt);
            Apply(pose);
            SwingFlaps(pose.HipBend, 0f, dt);
            PoseBowAndDrawArm(pose, aimAngle, raise, draw, handBack);
            if (nocked != null && nocked.gameObject.activeSelf != arrow)
                nocked.gameObject.SetActive(arrow);
        }

        private BodyPose Rest()
        {
            float breathe = Mathf.Sin(Time.time * 2.6f);
            return new BodyPose
            {
                Hip = new Vector2(0f, -0.03f + breathe * 0.005f), Spine = -8f + breathe, SpineTwist = 4f, Head = 6f,
                ShoulderR = 10f, ElbowR = 30f, ShoulderL = 15f, ElbowL = 20f,
                FootR = new Vector2(-0.15f, ankleHeight), FootL = new Vector2(0.13f, ankleHeight)
            };
        }

        private BodyPose Flinch(in BodyPose rest, float lean)
        {
            var p = rest;
            p.Spine = lean;
            p.Head = lean * 0.6f;
            p.Hip = new Vector2(-0.08f, -0.06f);
            p.ShoulderL = 55f;
            p.ElbowL = 25f;
            p.ShoulderR = -35f;
            p.ElbowR = 40f;
            p.FootR = new Vector2(-0.3f, ankleHeight);
            p.FootL = new Vector2(0.16f, ankleHeight);
            return p;
        }

        private static BodyPose Aiming(in BodyPose rest, float aimAngle)
        {
            var p = rest;
            p.Spine = 3f;
            p.SpineTwist = 8f;
            p.Head = aimAngle * 0.5f + 4f;
            p.ShoulderL = 90f + aimAngle;
            p.ElbowL = 0f;
            p.WristL = 0f;
            p.ShoulderR = 80f + aimAngle;
            p.ElbowR = 100f;
            p.FootR = new Vector2(-0.2f, rest.FootR.y);
            p.FootL = new Vector2(0.18f, rest.FootL.y);
            return p;
        }

        /// <summary>
        /// Turns the bow to the aim, flexes its limbs, pulls the right hand to the nock point with IK and stretches
        /// the two string halves from the tips to the nock.
        /// </summary>
        private void PoseBowAndDrawArm(in BodyPose pose, float aimAngle, float raise, float draw, float handBack)
        {
            if (!bow.Exists)
                return;
            float bowAngle = Mathf.Lerp(loweredBowAngle, aimAngle, raise);
            bow.Transform.localRotation = Quaternion.Inverse(ModelRotation(handL.Transform)) * Quaternion.Euler(0f, 0f, bowAngle);
            limbUpper.Pose(10f * draw);
            limbLower.Pose(-10f * draw);

            // Right hand on the string, behind the grip along the aim line.
            Vector2 aimDir = new(Mathf.Cos(aimAngle * Mathf.Deg2Rad), Mathf.Sin(aimAngle * Mathf.Deg2Rad));
            Vector2 grip = InModel(bow.Transform);
            Vector2 nock = grip - aimDir * (0.17f + 0.33f * draw) + (Vector2)(new Vector2(-0.1f, 0.05f) * handBack);
            float ikWeight = Mathf.Max(raise, handBack);
            if (ikWeight > 0.001f && upperR.Exists && foreR.Exists && handR.Exists)
            {
                float spineAbs = pose.HipBend + pose.Spine;
                Vector2 shoulder = InModel(upperR.Transform);
                float upperLength = Vector2.Distance(InModel(upperR.Transform), InModel(foreR.Transform));
                float lowerLength = Vector2.Distance(InModel(foreR.Transform), InModel(handR.Transform)) + 0.05f;
                var (upper, lower) = RigMath.TwoBone(shoulder, nock, upperLength, lowerLength, false);
                upperR.Pose(Mathf.LerpAngle(pose.ShoulderR, upper, ikWeight) - spineAbs);
                foreR.Pose(Mathf.LerpAngle(pose.ElbowR, lower - upper, ikWeight));
                handR.Pose(0f);
            }

            if (nocked != null)
            {
                var aimed = Quaternion.Inverse(ModelRotation(handR.Transform)) * Quaternion.Euler(0f, 0f, aimAngle);
                nocked.localRotation = Quaternion.Slerp(nockedRest, aimed, raise);
            }

            if (tipUpper == null || tipLower == null || !stringUpper.Exists || !stringLower.Exists)
                return;
            Transform b = bow.Transform;
            Vector3 upperTip = b.InverseTransformPoint(tipUpper.position);
            Vector3 lowerTip = b.InverseTransformPoint(tipLower.position);
            Vector3 middle = (upperTip + lowerTip) * 0.5f;
            Vector3 hand = handR.Exists ? b.InverseTransformPoint(handR.Transform.TransformPoint(new Vector3(0f, -0.05f, 0f))) : middle;
            hand.z = middle.z;
            Vector3 nockPoint = Vector3.Lerp(middle, hand, draw);
            Stretch(stringUpper, upperTip, nockPoint, Vector3.down);
            Stretch(stringLower, lowerTip, nockPoint, Vector3.up);
        }

        private void Stretch(RigJoint half, Vector3 tip, Vector3 nockPoint, Vector3 axis)
        {
            Vector3 span = nockPoint - tip;
            Transform t = half.Transform;
            t.localPosition = tip;
            t.localRotation = Quaternion.FromToRotation(axis, span.sqrMagnitude > 1e-8f ? span : axis);
            t.localScale = new Vector3(1f, Mathf.Max(span.magnitude, 0.01f) / stringRest, 1f);
        }
    }
}
