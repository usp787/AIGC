using System.Collections.Generic;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Pose of a biped blockout rig in its model space (facing +X, feet on Y = 0). Shoulders and the head use
    /// absolute angles. Elbows and wrists are relative to their parent segment. Feet are ankle targets for IK.
    /// </summary>
    public struct BodyPose
    {
        public Vector2 Hip;
        public float HipBend, Spine, SpineTwist, Head, HeadYaw;
        public float ShoulderR, ShoulderRollR, ElbowR, WristR, ShoulderL, ShoulderRollL, ElbowL, WristL;
        public Vector2 FootR, FootL;
        public float FootAngleR, FootAngleL;

        /// <summary>Sets the right wrist so the held weapon points along a direction angle.</summary>
        public void AimRight(float direction) => WristR = direction - ShoulderR - ElbowR;

        public static BodyPose Lerp(in BodyPose a, in BodyPose b, float t) => new()
        {
            Hip = Vector2.LerpUnclamped(a.Hip, b.Hip, t),
            HipBend = Mathf.LerpUnclamped(a.HipBend, b.HipBend, t),
            Spine = Mathf.LerpUnclamped(a.Spine, b.Spine, t),
            SpineTwist = Mathf.LerpUnclamped(a.SpineTwist, b.SpineTwist, t),
            Head = Mathf.LerpUnclamped(a.Head, b.Head, t),
            HeadYaw = Mathf.LerpUnclamped(a.HeadYaw, b.HeadYaw, t),
            ShoulderR = Mathf.LerpUnclamped(a.ShoulderR, b.ShoulderR, t),
            ShoulderRollR = Mathf.LerpUnclamped(a.ShoulderRollR, b.ShoulderRollR, t),
            ElbowR = Mathf.LerpUnclamped(a.ElbowR, b.ElbowR, t),
            WristR = Mathf.LerpUnclamped(a.WristR, b.WristR, t),
            ShoulderL = Mathf.LerpUnclamped(a.ShoulderL, b.ShoulderL, t),
            ShoulderRollL = Mathf.LerpUnclamped(a.ShoulderRollL, b.ShoulderRollL, t),
            ElbowL = Mathf.LerpUnclamped(a.ElbowL, b.ElbowL, t),
            WristL = Mathf.LerpUnclamped(a.WristL, b.WristL, t),
            FootR = Vector2.LerpUnclamped(a.FootR, b.FootR, t),
            FootL = Vector2.LerpUnclamped(a.FootL, b.FootL, t),
            FootAngleR = Mathf.LerpUnclamped(a.FootAngleR, b.FootAngleR, t),
            FootAngleL = Mathf.LerpUnclamped(a.FootAngleL, b.FootAngleL, t)
        };
    }

    /// <summary>
    /// Shared driver for the articulated blockout models. It finds joints by name, keeps the right side toward
    /// the camera by mirroring the model when the body faces left, solves the legs with planar IK and blends
    /// between poses from the last displayed pose. It only moves transforms under <see cref="Model"/>; gameplay
    /// bodies, colliders and hitboxes never read it.
    /// </summary>
    public abstract class BlockoutPoser : MonoBehaviour
    {
        [Tooltip("Imported model root under the visual. Mirrored and turned toward the camera here.")]
        public Transform Model;
        [Tooltip("Degrees the model turns toward the camera, so a side view shows a little of the front.")]
        [SerializeField, Range(0f, 45f)] protected float yaw = 18f;

        protected Dictionary<string, Transform> joints;
        protected RigJoint hips, spine, neck, head, upperR, foreR, handR, upperL, foreL, handL;
        protected RigJoint thighR, shinR, footR, thighL, shinL, footL;
        protected Vector2 hipsRest, thighOffsetR, thighOffsetL;
        protected float thighLength, shinLength, ankleHeight;
        protected float gaitPhase;
        protected float activeYaw;

        private readonly List<RigJoint> bound = new();
        private RigJoint flapFront, flapBack;
        private float flapFrontAngle, flapFrontVelocity, flapBackAngle, flapBackVelocity;
        private BodyPose blendFrom;
        private float blendElapsed;
        private float blendDuration;
        private bool posed;
        private float flinch, flinchSide;

        /// <summary>Pose shown last frame.</summary>
        public BodyPose Displayed { get; private set; }
        /// <summary>Absolute limb angles of the thighs after the last IK solve.</summary>
        public float ThighAngleR { get; private set; }
        public float ThighAngleL { get; private set; }

        protected virtual string FootJoint => "Foot";

        protected virtual void Awake() => Bind();

        /// <summary>
        /// Switches to another model with the same joint names, such as a different hunter look. The previous
        /// model's joints return to their rest pose, so it can be bound again later, and the next pose snaps.
        /// </summary>
        public void Rebind(Transform model)
        {
            foreach (var joint in bound)
                joint.Pose(0f);
            Model = model;
            Bind();
            posed = false;
        }

        /// <summary>Finds the joints under <see cref="Model"/> and measures its rest skeleton.</summary>
        protected virtual void Bind()
        {
            bound.Clear();
            joints = RigMath.Index(Model);
            hips = Joint("Hips");
            spine = Joint("Spine");
            neck = Joint("Neck");
            head = Joint("Head");
            upperR = Joint("UpperArm.R");
            foreR = Joint("Forearm.R");
            handR = Joint("Hand.R");
            upperL = Joint("UpperArm.L");
            foreL = Joint("Forearm.L");
            handL = Joint("Hand.L");
            thighR = Joint("Thigh.R");
            shinR = Joint("Shin.R");
            footR = Joint($"{FootJoint}.R");
            thighL = Joint("Thigh.L");
            shinL = Joint("Shin.L");
            footL = Joint($"{FootJoint}.L");
            flapFront = OptionalJoint("Loincloth.Front");
            flapBack = OptionalJoint("Loincloth.Back");
            flapFrontAngle = flapFrontVelocity = flapBackAngle = flapBackVelocity = 0f;
            activeYaw = yaw;

            // Measure the rest skeleton in model space before any posing or mirroring.
            hipsRest = ModelPoint(hips.Transform);
            thighOffsetR = ModelPoint(thighR.Transform) - hipsRest;
            thighOffsetL = ModelPoint(thighL.Transform) - hipsRest;
            thighLength = Vector2.Distance(ModelPoint(thighR.Transform), ModelPoint(shinR.Transform));
            shinLength = Vector2.Distance(ModelPoint(shinR.Transform), ModelPoint(footR.Transform));
            ankleHeight = ModelPoint(footR.Transform).y;
        }

        protected RigJoint Joint(string name)
        {
            var joint = OptionalJoint(name);
            if (!joint.Exists)
                Debug.LogWarning($"[AIGC] {name} is missing from {Model.name}.", this);
            return joint;
        }

        /// <summary>A joint that some models have and others lack, such as a plume. Missing joints pose as no-ops.</summary>
        protected RigJoint OptionalJoint(string name)
        {
            var joint = new RigJoint(joints, name);
            if (joint.Exists)
                bound.Add(joint);
            return joint;
        }

        /// <summary>
        /// Swings optional Loincloth.Front and Loincloth.Back flaps, which pivot at the thigh joints: the front stays
        /// ahead of the leading thigh and the back behind the trailing thigh, springing toward a backward drag.
        /// </summary>
        protected void SwingFlaps(float hipBend, float drag, float deltaTime)
        {
            if (!flapFront.Exists && !flapBack.Exists)
                return;
            float lead = Mathf.Max(ThighAngleR, ThighAngleL);
            float trail = Mathf.Min(ThighAngleR, ThighAngleL);
            RigMath.Spring(ref flapFrontAngle, ref flapFrontVelocity, Mathf.Max(lead + 3f, -drag), 8f, deltaTime);
            RigMath.Spring(ref flapBackAngle, ref flapBackVelocity, Mathf.Min(trail - 3f, -1.5f * drag), 8f, deltaTime);
            flapFrontAngle = Mathf.Max(flapFrontAngle, lead + 1f);
            flapBackAngle = Mathf.Min(flapBackAngle, trail - 1f);
            flapFront.Pose(flapFrontAngle - hipBend);
            flapBack.Pose(flapBackAngle - hipBend);
        }

        protected Transform Find(string name) => joints.TryGetValue(name, out var t) ? t : null;

        private Vector2 ModelPoint(Transform t) => t != null ? (Vector2)Model.InverseTransformPoint(t.position) : Vector2.zero;

        /// <summary>
        /// Turns the model toward the camera and mirrors it when facing left, so the right side (weapon hand)
        /// stays nearest the camera. The parent visual already turns 180 degrees for left facing.
        /// </summary>
        protected void ApplyFacing(int facing, float extraYaw = 0f)
        {
            bool right = facing >= 0;
            activeYaw = yaw + extraYaw;
            Model.localRotation = Quaternion.Euler(0f, right ? activeYaw : -activeYaw, 0f);
            Model.localScale = new Vector3(1f, 1f, right ? 1f : -1f);
        }

        /// <summary>Starts blending from the pose shown last frame to whatever target follows.</summary>
        protected void Retarget(float seconds)
        {
            blendFrom = Displayed;
            blendElapsed = 0f;
            blendDuration = posed ? seconds : 0f;
        }

        protected BodyPose Blend(in BodyPose target, float deltaTime)
        {
            blendElapsed += deltaTime;
            float t = blendDuration > 1e-4f ? RigMath.Ease(blendElapsed / blendDuration) : 1f;
            var pose = t >= 1f ? target : BodyPose.Lerp(blendFrom, target, t);
            Displayed = pose;
            posed = true;
            return pose;
        }

        /// <summary>
        /// Advances a distance-driven gait so the stance foot stays planted. The model is turned by the yaw, so the
        /// foot travels a little faster along the model's X to match the body's speed along the world X.
        /// </summary>
        protected void AdvanceGait(float speed, float halfStep, float stance, float deltaTime)
        {
            float modelSpeed = speed / Mathf.Cos(activeYaw * Mathf.Deg2Rad);
            if (speed > 0.02f)
                gaitPhase = Mathf.Repeat(gaitPhase + modelSpeed * deltaTime * stance / (2f * halfStep), 1f);
        }

        /// <summary>
        /// Ankle offset and foot angle at a gait phase. During stance the foot slides back at exactly the body speed
        /// relative to the hips, which keeps it still on the ground.
        /// </summary>
        protected static Vector3 GaitFoot(float phase, float halfStep, float stance, float lift)
        {
            phase = Mathf.Repeat(phase, 1f);
            if (phase < stance)
            {
                float t = phase / stance;
                return new Vector3(halfStep - 2f * halfStep * t, 0f, t > 0.75f ? -25f * (t - 0.75f) / 0.25f : 0f);
            }
            float q = (phase - stance) / (1f - stance);
            float x = -halfStep + 2f * halfStep * RigMath.Ease(q);
            return new Vector3(x, lift * Mathf.Sin(Mathf.PI * q), Mathf.Lerp(-30f, 12f, q));
        }

        /// <summary>True during the stance part of a gait phase.</summary>
        protected static bool InStance(float phase, float stance) => Mathf.Repeat(phase, 1f) < stance;

        /// <summary>Every hit on this Health rocks the pose, also one that does not interrupt an attack.</summary>
        protected void FlinchWith(Health health, System.Func<int> facing) => health.Damaged += hit =>
        {
            flinch = 1f;
            // Away from the blow: backward from the front, forward from behind.
            flinchSide = hit.Knockback.x * facing() > 0f ? -0.6f : 1f;
        };

        /// <summary>
        /// Adds the rock of the last hit. It is at its widest while the strike holds the body still. The right arm stays
        /// out of it, so a raised weapon keeps warning.
        /// </summary>
        protected BodyPose Rocked(BodyPose pose, float deltaTime)
        {
            float f = flinch * flinch * flinchSide;
            flinch = Mathf.Max(0f, flinch - deltaTime / 0.24f);
            pose.Hip.x -= 0.07f * f;
            pose.Spine += 20f * f;
            pose.Head += 26f * f;
            pose.ShoulderL += 25f * Mathf.Abs(f);
            return pose;
        }

        protected void Apply(in BodyPose target)
        {
            var pose = target;
            // Lower the pelvis when a foot target is out of reach, so a planted foot never slides with the body.
            pose.Hip.y -= Mathf.Max(0f, Mathf.Max(Overreach(pose, thighOffsetR, pose.FootR), Overreach(pose, thighOffsetL, pose.FootL)));
            hips.Pose(pose.HipBend, 0f, new Vector3(pose.Hip.x, pose.Hip.y, 0f));
            Vector2 hip = hipsRest + pose.Hip;
            ThighAngleR = SolveLeg(thighR, shinR, footR, hip + Rotate(thighOffsetR, pose.HipBend), pose.FootR, pose.FootAngleR, pose.HipBend);
            ThighAngleL = SolveLeg(thighL, shinL, footL, hip + Rotate(thighOffsetL, pose.HipBend), pose.FootL, pose.FootAngleL, pose.HipBend);

            spine.Pose(pose.Spine, pose.SpineTwist);
            float spineAbs = pose.HipBend + pose.Spine;
            float headRel = pose.Head - spineAbs;
            neck.Pose(headRel * 0.4f, pose.HeadYaw * 0.35f);
            head.Pose(headRel * 0.6f, pose.HeadYaw * 0.65f);
            upperR.Pose(pose.ShoulderR - spineAbs, 0f, default, pose.ShoulderRollR);
            foreR.Pose(pose.ElbowR);
            handR.Pose(pose.WristR);
            upperL.Pose(pose.ShoulderL - spineAbs, 0f, default, pose.ShoulderRollL);
            foreL.Pose(pose.ElbowL);
            handL.Pose(pose.WristL);
        }

        /// <summary>How far the hip joint sits above the highest point from which the leg still reaches the ankle.</summary>
        private float Overreach(in BodyPose pose, Vector2 thighOffset, Vector2 ankle)
        {
            float reach = (thighLength + shinLength) * 0.995f;
            Vector2 joint = hipsRest + pose.Hip + Rotate(thighOffset, pose.HipBend);
            float dx = Mathf.Min(Mathf.Abs(ankle.x - joint.x), reach * 0.97f);
            return joint.y - (ankle.y + Mathf.Sqrt(reach * reach - dx * dx));
        }

        private float SolveLeg(RigJoint thigh, RigJoint shin, RigJoint foot, Vector2 hipJoint, Vector2 ankle, float footAngle, float hipBend)
        {
            var (upper, lower) = RigMath.TwoBone(hipJoint, ankle, thighLength, shinLength, true);
            thigh.Pose(upper - hipBend);
            shin.Pose(lower - upper);
            foot.Pose(footAngle - lower);
            return upper;
        }

        protected static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        /// <summary>Rotation of a joint relative to the model, ignoring the mirror held in the model's scale.</summary>
        protected Quaternion ModelRotation(Transform t) => Quaternion.Inverse(Model.rotation) * t.rotation;

        /// <summary>Point in model space. Uses the unmirrored frame, so X is always the facing.</summary>
        protected Vector2 InModel(Transform t) => Model.InverseTransformPoint(t.position);

        /// <summary>Time since the last physics step, for extrapolating fixed-step timers to the rendered frame.</summary>
        protected static float SincePhysics => Mathf.Clamp(Time.time - Time.fixedTime, 0f, Time.fixedDeltaTime);
    }
}
