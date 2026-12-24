using UnityEngine;

namespace AIGC
{
    /// <summary>Presentation-only flicker for a fire's light: layered noise on the intensity and a small drift.</summary>
    [RequireComponent(typeof(Light))]
    public sealed class FireFlicker : MonoBehaviour
    {
        [Min(0)] public float Intensity = 6f;
        [Tooltip("Share of the intensity that flickers.")]
        [Range(0f, 1f)] public float Depth = 0.3f;
        [Min(0)] public float Speed = 6.5f;
        [Tooltip("Largest offset of the light from its rest position, in metres.")]
        [Min(0)] public float Drift = 0.05f;
        [Tooltip("Pictures of the same fire. The _Intensity of their materials flickers with the light.")]
        public Renderer[] Glow = new Renderer[0];

        private static readonly int GlowIntensity = Shader.PropertyToID("_Intensity");
        private MaterialPropertyBlock block;
        private float[] glowRest;

        private Light glow;
        private Vector3 rest;
        private float seed;

        private void Awake()
        {
            glow = GetComponent<Light>();
            rest = transform.localPosition;
            block = new MaterialPropertyBlock();
            glowRest = System.Array.ConvertAll(Glow, r => r.sharedMaterial.GetFloat(GlowIntensity));
            seed = transform.position.x * 13.37f + transform.position.z * 3.1f;
        }

        private void Update()
        {
            // Scaled time, so the fire holds still while the game is paused.
            float t = Time.time * Speed + seed;
            float n = Mathf.PerlinNoise(t, 0.37f) * 0.65f + Mathf.PerlinNoise(t * 2.3f, 4.1f) * 0.35f;
            float level = 1f - Depth + Depth * 2f * n;
            glow.intensity = Intensity * level;
            for (int i = 0; i < Glow.Length; i++)
            {
                block.SetFloat(GlowIntensity, glowRest[i] * level);
                Glow[i].SetPropertyBlock(block);
            }
            var offset = new Vector3(Mathf.PerlinNoise(t * 0.6f, 9.2f) - 0.5f, Mathf.PerlinNoise(t * 0.8f, 2.6f) - 0.5f, 0f);
            transform.localPosition = rest + offset * (2f * Drift);
        }
    }
}
