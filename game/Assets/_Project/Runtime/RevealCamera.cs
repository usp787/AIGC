using System;
using Unity.Cinemachine;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Side camera for a room with one thing worth a look. It follows the player as in other rooms, until something in the
    /// room asks for the <see cref="Reveal"/>. Then it moves to a second framing that shows the thing, and later back.
    /// The framings are meant to be tuned in the scene: <see cref="Preview"/> shows the way there without playing.
    /// </summary>
    [ExecuteAlways, AddComponentMenu("AIGC/Reveal Camera")]
    public sealed class RevealCamera : CinemachineExtension
    {
        [Serializable]
        public struct Framing
        {
            [Tooltip("Distance from the lane. The picture grows with it.")]
            [Min(1f)] public float Distance;
            [Tooltip("Height of the ground of the lane in the picture, as a share from below. Below zero it leaves the picture.")]
            [Range(-1f, 0.5f)] public float Ground;
            [Tooltip("Degrees by which the camera looks down. Negative looks up.")]
            [Range(-20f, 20f)] public float Pitch;

            public Framing(float distance, float ground, float pitch) => (Distance, Ground, Pitch) = (distance, ground, pitch);

            public static Framing Lerp(in Framing a, in Framing b, float t) =>
                new(Mathf.Lerp(a.Distance, b.Distance, t), Mathf.Lerp(a.Ground, b.Ground, t), Mathf.Lerp(a.Pitch, b.Pitch, t));

            /// <summary>Height of the camera over the ground that puts the ground where <see cref="Ground"/> says.</summary>
            public float Height(float fieldOfView)
            {
                float below = Mathf.Atan((1f - 2f * Ground) * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad));
                return Distance * Mathf.Tan(Pitch * Mathf.Deg2Rad + below);
            }
        }

        [Header("Following the player")]
        public Framing Usual = new(20f, 0.145f, 5f);
        [Tooltip("Left and right end of what the picture may show, at the depth of the lane.")]
        public Vector2 Limits = new(0f, 60f);
        [Tooltip("Seconds in which the camera follows the player.")]
        [Min(0f)] public float FollowTime = 0.24f;
        [Tooltip("Also goes up and down with the ground that the player stands on. Off, the ground of the lane is at zero.")]
        public bool FollowHeight;
        [Tooltip("Seconds in which it does.")]
        [Min(0f)] public float HeightTime = 0.38f;
        [Tooltip("Lowest and highest ground that the picture follows to.")]
        public Vector2 Heights = new(-100f, 100f);
        [Tooltip("How far the player may be under the ground in the picture. In a long fall the picture then falls along, and she stays in it.")]
        [Min(0f)] public float Drop = 1f;

        [Header("Showing the thing")]
        public Framing Shown = new(47f, 0.105f, 2f);
        [Tooltip("X of the middle of the thing.")]
        public float Focus;
        [Tooltip("How far the picture moves from the player to the focus.")]
        [Range(0f, 1f)] public float Centre = 1f;
        [Tooltip("Seconds of the way there, and of the way back.")]
        [Min(0.01f)] public float RevealTime = 1.8f;
        [Min(0.01f)] public float ReturnTime = 1f;
        [Tooltip("A framing on the way there, e.g. close to the foot of a statue, from where the picture rises.")]
        public Framing Through = new(12f, 0.1f, 3f);
        [Tooltip("Share of the time after which the picture has reached it. Zero goes straight to the end.")]
        [Range(0f, 0.9f)] public float ThroughAt;

        [Header("Outside Play Mode")]
        [Tooltip("Shows the way to the thing while tuning. The game ignores it.")]
        [Range(0f, 1f)] public float Preview;

        /// <summary>True while the thing is to be shown.</summary>
        [NonSerialized] public bool Reveal;
        /// <summary>Largest shift of the picture, in metres at the depth of the lane.</summary>
        [NonSerialized] public float Shake;

        /// <summary>Height of the middle of the player over the ground.</summary>
        private const float StandHeight = 0.82f;
        private Framing now, before;
        private float share, shareBefore, clock = 1f, x, xSpeed, ground, level, levelSpeed;
        private bool revealing, settled;
        private PlayerMotor motor;

        /// <summary>How much of the picture belongs to the thing, from 0 to 1.</summary>
        public float Share => share;
        /// <summary>Height of the ground that the picture stands on. It is on its way while the player climbs or falls.</summary>
        public float Level => level;
        /// <summary>True when the camera has arrived at the framing it was asked for.</summary>
        public bool Arrived => revealing == Reveal && clock >= 1f;

        public override void OnTargetObjectWarped(CinemachineVirtualCameraBase vcam, Transform target, Vector3 positionDelta) => settled = false;

        protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Finalize || vcam.Follow == null)
                return;
            bool cut = !settled || deltaTime < 0f || !vcam.PreviousStateIsValid;
            if (Application.isPlaying)
                Move(cut, deltaTime);
            else
                Show(Usual, 0f, true, Preview);

            float half = now.Distance * Mathf.Tan(state.Lens.FieldOfView * 0.5f * Mathf.Deg2Rad) * state.Lens.Aspect;
            float player = vcam.Follow.position.x;
            float held = Limits.y - Limits.x <= 2f * half ? (Limits.x + Limits.y) * 0.5f : Mathf.Clamp(player, Limits.x + half, Limits.y - half);
            // The thing stays in the middle also where the picture is wider than the room.
            float goal = Mathf.Lerp(held, Mathf.Lerp(player, Focus, Centre), share);
            x = cut ? goal : Mathf.SmoothDamp(x, goal, ref xSpeed, FollowTime, float.PositiveInfinity, deltaTime);
            if (cut)
                xSpeed = 0f;
            FollowGround(vcam.Follow, cut, deltaTime);
            settled = true;

            var shake = Vector2.zero;
            if (Shake > 0f)
                shake = new Vector2(Mathf.PerlinNoise(Time.time * 21f, 0.3f) - 0.5f, Mathf.PerlinNoise(Time.time * 24f, 7.1f) - 0.5f) * (2f * Shake);
            state.RawPosition = new Vector3(x + shake.x, level + now.Height(state.Lens.FieldOfView) + shake.y, -now.Distance);
            state.RawOrientation = Quaternion.Euler(now.Pitch, 0f, 0f);
            state.PositionCorrection = Vector3.zero;
            state.OrientationCorrection = Quaternion.identity;
        }

        private void FollowGround(Transform player, bool cut, float deltaTime)
        {
            if (!FollowHeight)
            {
                ground = level = 0f;
                return;
            }
            if (motor == null || motor.transform != player)
                player.TryGetComponent(out motor);
            float feet = player.position.y - StandHeight;
            // A jump leaves the picture where it is. A fall takes it along at once, so nobody lands in the dark.
            if (cut || motor == null || motor.Grounded || feet < ground)
                ground = Mathf.Clamp(feet, Heights.x, Heights.y);
            float was = level, highest = Mathf.Max(feet, Heights.x) + Drop;
            level = cut ? ground : Mathf.SmoothDamp(level, ground, ref levelSpeed, HeightTime, float.PositiveInfinity, deltaTime);
            if (cut)
                levelSpeed = 0f;
            else if (level > highest && deltaTime > 0f)
            {
                level = highest;
                levelSpeed = (level - was) / deltaTime;
            }
        }

        private void Move(bool cut, float deltaTime)
        {
            if (revealing != Reveal)
            {
                // From wherever the picture is, also halfway.
                revealing = Reveal;
                (before, shareBefore, clock) = (now, share, 0f);
            }
            if (cut)
                (before, shareBefore, clock) = (Usual, 0f, 1f);
            else
                clock = Mathf.Min(clock + deltaTime / (revealing ? RevealTime : ReturnTime), 1f);
            Show(before, shareBefore, revealing, clock);
        }

        /// <summary>The picture at a time from 0 to 1 on the way to the thing or back.</summary>
        private void Show(in Framing from, float fromShare, bool there, float time)
        {
            float ease = Mathf.SmoothStep(0f, 1f, time);
            if (!there)
            {
                now = Framing.Lerp(from, Usual, ease);
                share = Mathf.Lerp(fromShare, 0f, ease);
            }
            else if (ThroughAt > 0f)
            {
                float first = Mathf.SmoothStep(0f, 1f, time / ThroughAt);
                now = time < ThroughAt ? Framing.Lerp(from, Through, first)
                    : Framing.Lerp(Through, Shown, Mathf.SmoothStep(0f, 1f, (time - ThroughAt) / (1f - ThroughAt)));
                share = Mathf.Lerp(fromShare, 1f, first);
            }
            else
            {
                now = Framing.Lerp(from, Shown, ease);
                share = Mathf.Lerp(fromShare, 1f, ease);
            }
        }
    }
}
