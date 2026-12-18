using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Presentation for a Health: hit flash, tint, blink, a world-space health bar and a defeat squash.
    /// Renderers under the visual root are recoloured with a property block, so materials stay shared.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class CombatFeedback : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public Transform VisualRoot;
        [Tooltip("Optional. Scaled on X by remaining health, so pivot it at the bar's left edge.")]
        public Transform HealthFill;
        [Tooltip("Optional. Hidden on defeat.")]
        public GameObject HealthBar;
        [SerializeField] private Color flashColor = Color.white;
        [SerializeField, Min(0)] private float flashSeconds = 0.08f;
        [SerializeField] private Color defeatColor = new(0.22f, 0.24f, 0.28f);
        [SerializeField, Min(0.01f)] private float defeatSquashSeconds = 0.25f;

        private Health health;
        private Renderer[] renderers;
        private MaterialPropertyBlock block;
        private Color? appliedColor;
        private bool hidden;
        private float flashUntil = float.NegativeInfinity;
        private float defeatedAt = float.NegativeInfinity;

        /// <summary>Colour set by the owner each frame, e.g. an attack telegraph. Null keeps the material colour.</summary>
        public Color? Tint { get; set; }
        /// <summary>Flickers the visual while true.</summary>
        public bool Blink { get; set; }

        private void Awake()
        {
            health = GetComponent<Health>();
            renderers = VisualRoot != null ? VisualRoot.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            block = new MaterialPropertyBlock();
            health.Damaged += _ => { flashUntil = Time.time + flashSeconds; UpdateBar(); };
            health.Died += () => defeatedAt = Time.time;
            health.Restored += OnRestored;
            UpdateBar();
        }

        private void OnRestored()
        {
            defeatedAt = float.NegativeInfinity;
            if (VisualRoot != null)
                VisualRoot.localScale = Vector3.one;
            UpdateBar();
        }

        private void UpdateBar()
        {
            if (HealthFill != null)
                HealthFill.localScale = new Vector3(Mathf.Max(0.0001f, (float)health.Current / health.Max), 1f, 1f);
            if (HealthBar != null && HealthBar.activeSelf == health.Dead)
                HealthBar.SetActive(!health.Dead);
        }

        private void LateUpdate()
        {
            Color? color = Time.time < flashUntil ? flashColor : health.Dead ? defeatColor : Tint;
            if (color != appliedColor)
            {
                appliedColor = color;
                if (color.HasValue)
                    block.SetColor(BaseColor, color.Value);
                foreach (var r in renderers)
                    r.SetPropertyBlock(color.HasValue ? block : null);
            }

            bool hide = Blink && Mathf.Repeat(Time.time * 16f, 2f) < 1f;
            if (hide != hidden)
            {
                hidden = hide;
                foreach (var r in renderers)
                    r.enabled = !hide;
            }

            if (health.Dead && VisualRoot != null)
            {
                float t = Mathf.Clamp01((Time.time - defeatedAt) / defeatSquashSeconds);
                VisualRoot.localScale = new Vector3(1f + 0.15f * t, Mathf.Lerp(1f, 0.3f, t), 1f);
            }
        }
    }
}
