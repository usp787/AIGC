using System.Collections.Generic;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Planar pose helpers for the articulated blockout rigs. Angles are degrees about +Z in a model's local space,
    /// where the model faces +X. A limb angle of 0 points straight down, and positive angles swing its far end
    /// toward +X. Direction angles (weapons) are measured from +X, counterclockwise as seen by the camera.
    /// </summary>
    public static class RigMath
    {
        /// <summary>Unit direction of a limb at the given angle.</summary>
        public static Vector2 Limb(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(r), -Mathf.Cos(r));
        }

        /// <summary>Limb angle of a direction. Inverse of <see cref="Limb"/>.</summary>
        public static float LimbAngle(Vector2 direction) => Mathf.Atan2(direction.x, -direction.y) * Mathf.Rad2Deg;

        /// <summary>
        /// Two-bone planar IK. Returns the limb angles of the upper and lower segments that place the end on the
        /// target, or as close as the segment lengths allow. The middle joint bends toward +X when bendForward is
        /// true, as a knee does.
        /// </summary>
        public static (float upper, float lower) TwoBone(Vector2 root, Vector2 target, float upperLength, float lowerLength,
            bool bendForward)
        {
            Vector2 offset = target - root;
            float distance = offset.magnitude;
            Vector2 direction = distance > 1e-5f ? offset / distance : Vector2.down;
            float reach = Mathf.Clamp(distance, Mathf.Abs(upperLength - lowerLength) + 1e-4f, upperLength + lowerLength - 1e-4f);
            float cos = (upperLength * upperLength + reach * reach - lowerLength * lowerLength) / (2f * upperLength * reach);
            float bend = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
            float upper = LimbAngle(direction) + (bendForward ? bend : -bend);
            Vector2 middle = root + Limb(upper) * upperLength;
            float lower = LimbAngle(root + direction * reach - middle);
            return (upper, lower);
        }

        /// <summary>Critically damped spring step toward a target. Frequency in hertz.</summary>
        public static float Spring(ref float value, ref float velocity, float target, float frequency, float deltaTime)
        {
            float omega = 2f * Mathf.PI * frequency;
            float x = omega * deltaTime;
            float exp = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x);
            float change = value - target;
            float temp = (velocity + omega * change) * deltaTime;
            velocity = (velocity - omega * temp) * exp;
            value = target + (change + temp) * exp;
            return value;
        }

        public static float Ease(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        public static float EaseOut(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t);
        }

        /// <summary>Maps every transform under the root by name. The first match wins.</summary>
        public static Dictionary<string, Transform> Index(Transform root)
        {
            var map = new Dictionary<string, Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                map.TryAdd(t.name, t);
            return map;
        }
    }

    /// <summary>A joint of a blockout rig. Rotations are applied on top of the imported rest pose.</summary>
    public readonly struct RigJoint
    {
        public readonly Transform Transform;
        private readonly Vector3 restPosition;
        private readonly Quaternion restRotation;

        public RigJoint(Dictionary<string, Transform> map, string name)
        {
            Transform = map.TryGetValue(name, out var t) ? t : null;
            restPosition = Transform != null ? Transform.localPosition : Vector3.zero;
            restRotation = Transform != null ? Transform.localRotation : Quaternion.identity;
        }

        public bool Exists => Transform != null;
        public Vector3 RestPosition => restPosition;

        /// <summary>Sets the local bend about Z, an optional twist about Y, an offset from the rest position and an optional roll about X.</summary>
        public void Pose(float bend, float twist = 0f, Vector3 offset = default, float roll = 0f)
        {
            if (Transform == null)
                return;
            Transform.localRotation = restRotation * Quaternion.Euler(roll, twist, bend);
            Transform.localPosition = restPosition + offset;
        }
    }
}
