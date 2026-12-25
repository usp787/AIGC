using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AIGC
{
    /// <summary>
    /// Presentation-only lighting pass for a stage, after the HD-2D lighting of Octopath Traveler. In the forest: brighter
    /// pools of moonlight that throw the fighters' shadows in a dimmer night, visible shafts with dust, a warm campfire, a
    /// strike light and a post-processing volume. In the village: a low sun behind the houses, painted walls that take the
    /// light of the lamps, and a volume. The pass can be compared with the original lights in the same room, from the pause
    /// menu or with <c>-stage-lighting off</c> on the command line. The choice lasts for the session, so a retry and the way
    /// into the other room keep it. Gameplay never reads this component.
    /// </summary>
    public sealed class StageLighting : MonoBehaviour
    {
        public const string Argument = "-stage-lighting";

        /// <summary>A renderer that shows another material while the pass is on.</summary>
        [Serializable]
        public struct Repaint
        {
            public Renderer Renderer;
            public Material Material;
        }

        [Tooltip("Objects that exist only in the pass: shafts, particles, the campfire, the strike light and the volume.")]
        public GameObject[] Added = Array.Empty<GameObject>();
        [Tooltip("Authored lights that cast soft shadows only while the pass is on.")]
        public Light[] Shadowed = Array.Empty<Light>();
        [Tooltip("Shadow atlas tier for the shadowed lights: 0 low, 1 medium, 2 high. Smaller slices keep every " +
                 "shadowed light of the pass in the atlas at once.")]
        [Range(0, 2)] public int ShadowTier = 1;
        [Tooltip("Brightness of the shadowed lights while the pass is on, relative to the authored value. 1 leaves it to " +
                 "whoever drives the light, such as a door or a flicker.")]
        [Min(0)] public float ShadowedGain = 1.3f;
        [Tooltip("Authored lights that dim while the pass is on, so the pools stand out from the night.")]
        public Light[] Dimmed = Array.Empty<Light>();
        [Range(0, 1)] public float DimmedGain = 0.85f;
        [Tooltip("Authored renderers with another material while the pass is on.")]
        public Repaint[] Repainted = Array.Empty<Repaint>();
        [Tooltip("The pass brings its own ambient light.")]
        public bool ReplacesAmbient;
        public Color AmbientSky = Color.grey, AmbientEquator = Color.grey, AmbientGround = Color.grey;

        private static bool? preferred;
        private LightShadows[] original = Array.Empty<LightShadows>();
        private float[] shadowedIntensity = Array.Empty<float>(), dimmedIntensity = Array.Empty<float>();
        private Material[] painted = Array.Empty<Material>();
        private Color ambientSky, ambientEquator, ambientGround;

        public static StageLighting Instance { get; private set; }
        public bool On { get; private set; }

        /// <summary>The session's choice. It starts on unless the command line has <c>-stage-lighting off</c>.</summary>
        public static bool Preferred
        {
            get => preferred ??= !OffOnCommandLine(Environment.GetCommandLineArgs());
            set => preferred = value;
        }

        public static bool OffOnCommandLine(string[] args)
        {
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == Argument && string.Equals(args[i + 1], "off", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private void Awake()
        {
            Instance = this;
            original = new LightShadows[Shadowed.Length];
            shadowedIntensity = new float[Shadowed.Length];
            for (int i = 0; i < Shadowed.Length; i++)
            {
                if (Shadowed[i] == null)
                    continue;
                original[i] = Shadowed[i].shadows;
                shadowedIntensity[i] = Shadowed[i].intensity;
                // URP adds this data at runtime with the high tier. The setter only works in Play Mode.
                Shadowed[i].GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier = ShadowTier;
            }
            dimmedIntensity = new float[Dimmed.Length];
            for (int i = 0; i < Dimmed.Length; i++)
                dimmedIntensity[i] = Dimmed[i] != null ? Dimmed[i].intensity : 0f;
            painted = Array.ConvertAll(Repainted, r => r.Renderer != null ? r.Renderer.sharedMaterial : null);
            ambientSky = RenderSettings.ambientSkyColor;
            ambientEquator = RenderSettings.ambientEquatorColor;
            ambientGround = RenderSettings.ambientGroundColor;
            Apply(Preferred);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>Switches between the pass and the original lights and remembers the choice for the session.</summary>
        public void Toggle()
        {
            Preferred = !On;
            Apply(Preferred);
        }

        public void Apply(bool on)
        {
            On = on;
            foreach (var added in Added)
            {
                if (added != null)
                    added.SetActive(on);
            }
            for (int i = 0; i < Shadowed.Length; i++)
            {
                if (Shadowed[i] == null)
                    continue;
                Shadowed[i].shadows = on ? LightShadows.Soft : original[i];
                if (ShadowedGain != 1f)
                    Shadowed[i].intensity = shadowedIntensity[i] * (on ? ShadowedGain : 1f);
            }
            for (int i = 0; i < Dimmed.Length; i++)
            {
                if (Dimmed[i] != null)
                    Dimmed[i].intensity = dimmedIntensity[i] * (on ? DimmedGain : 1f);
            }
            for (int i = 0; i < Repainted.Length; i++)
            {
                if (Repainted[i].Renderer != null)
                    Repainted[i].Renderer.sharedMaterial = on ? Repainted[i].Material : painted[i];
            }
            if (ReplacesAmbient)
            {
                RenderSettings.ambientSkyColor = on ? AmbientSky : ambientSky;
                RenderSettings.ambientEquatorColor = on ? AmbientEquator : ambientEquator;
                RenderSettings.ambientGroundColor = on ? AmbientGround : ambientGround;
            }
        }
    }
}
