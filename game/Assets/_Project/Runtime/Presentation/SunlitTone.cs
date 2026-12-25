using System;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Presentation-only. The illustrated characters bring their own key light, so the sun of a room and the shade of its
    /// houses do not reach them. This finds out whether the subject stands in the sun or behind the skyline, and tints the
    /// characters to match. The values are global shader variables, and a disabled component sets them back to nothing.
    /// </summary>
    public sealed class SunlitTone : MonoBehaviour
    {
        public Transform Subject;
        [Tooltip("The directional light that shines over the skyline toward the camera.")]
        public Light Sun;
        [Tooltip("Depth of the pictures that cast the shade.")]
        public float SkylineZ = 4f;
        [Tooltip("X of the first height, and the distance between two.")]
        public float Left, Step = 0.5f;
        [Tooltip("Height of the skyline from left to right. Lower than this, the sun is hidden.")]
        public float[] Skyline = Array.Empty<float>();
        [Tooltip("Metres over which shade turns into sun.")]
        [Min(0.01f)] public float Softness = 1.2f;
        [Tooltip("The characters' own light, in the shade and in the sun. White changes nothing.")]
        public Color Shade = Color.white, Lit = Color.white;
        [Tooltip("Added to the rim light in the sun.")]
        [ColorUsage(false, true)] public Color Rim = Color.black;
        [Tooltip("Share of the rim light that stays in the shade.")]
        [Range(0f, 1f)] public float ShadeRim = 0.3f;

        private static readonly int StageTone = Shader.PropertyToID("_StageTone"), StageRim = Shader.PropertyToID("_StageRim");

        /// <summary>Share of the sun on the subject, from 0 to 1.</summary>
        public float Exposure { get; private set; }

        private void LateUpdate()
        {
            if (Subject == null || Sun == null)
                return;
            Exposure = ExposureAt(Subject.position);
            Shader.SetGlobalVector(StageTone, (Vector4)(Color.Lerp(Shade, Lit, Exposure).linear - Color.white));
            Shader.SetGlobalVector(StageRim, (Vector4)(Rim * Mathf.Lerp(ShadeRim, 1f, Exposure)));
        }

        private void OnDisable()
        {
            Exposure = 0f;
            Shader.SetGlobalVector(StageTone, Vector4.zero);
            Shader.SetGlobalVector(StageRim, Vector4.zero);
        }

        /// <summary>Follows the light back to the skyline and compares the heights there.</summary>
        public float ExposureAt(Vector3 point)
        {
            Vector3 ray = Sun.transform.forward;
            // A sun in front of the houses reaches everything.
            if (ray.z > -0.01f || Skyline.Length == 0)
                return 1f;
            Vector3 there = point - ray * ((SkylineZ - point.z) / -ray.z);
            return Mathf.SmoothStep(0f, 1f, (there.y - HeightAt(there.x)) / Softness + 0.5f);
        }

        /// <summary>Height of the skyline, averaged over about the width of a body.</summary>
        public float HeightAt(float x)
        {
            float sum = 0f;
            for (int i = -1; i <= 1; i++)
            {
                float at = Mathf.Clamp((x + i * 0.35f - Left) / Step, 0f, Skyline.Length - 1);
                int k = Mathf.Min((int)at, Skyline.Length - 1), next = Mathf.Min(k + 1, Skyline.Length - 1);
                sum += Mathf.Lerp(Skyline[k], Skyline[next], at - k);
            }
            return sum / 3f;
        }
    }
}
