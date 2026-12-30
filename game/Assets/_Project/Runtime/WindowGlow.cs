using System;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Presentation-only. The light behind a stained window breathes slowly, and it swells while the camera shows the window.
    /// The glass, the light that falls through it and the lamps that carry its colours to the characters share one strength.
    /// </summary>
    public sealed class WindowGlow : MonoBehaviour
    {
        [Tooltip("The light swells with the share of the picture that this camera gives to the window.")]
        public RevealCamera View;
        [Tooltip("The glass, and the light on the floor and in the dust. Their materials have a _Rise.")]
        public Renderer[] Glass = Array.Empty<Renderer>();
        [Tooltip("Lamps in the colours of the glass.")]
        public Light[] Lamps = Array.Empty<Light>();
        [Tooltip("Strength while nobody looks, and in front of the camera.")]
        [Min(0f)] public float Rest = 1f, Shown = 1.5f;
        [Tooltip("Share by which it breathes, and seconds of one breath.")]
        [Range(0f, 0.5f)] public float Breath = 0.1f;
        [Min(0.1f)] public float Period = 7f;

        private static readonly int Rise = Shader.PropertyToID("_Rise");
        private MaterialPropertyBlock block;
        private float[] lampRest;

        /// <summary>The strength of the light in this frame.</summary>
        public float Strength { get; private set; } = 1f;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            lampRest = Array.ConvertAll(Lamps, l => l.intensity);
        }

        private void LateUpdate()
        {
            // Scaled time, so it holds still while the game is paused.
            float breath = 1f + Breath * Mathf.Sin(Time.time * (2f * Mathf.PI / Period));
            Strength = breath * Mathf.Lerp(Rest, Shown, View != null ? View.Share : 0f);
            block.SetFloat(Rise, Strength);
            foreach (var pane in Glass)
                pane.SetPropertyBlock(block);
            for (int i = 0; i < Lamps.Length; i++)
                Lamps[i].intensity = lampRest[i] * Strength;
        }
    }
}
