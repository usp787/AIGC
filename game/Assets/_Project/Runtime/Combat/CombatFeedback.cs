using System.Collections.Generic;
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
        [Tooltip("Optional. Renderers that show the owner's Tint, such as a weapon. Empty tints every renderer. " +
                 "Hit flash and defeat colour still cover the whole visual.")]
        public Renderer[] TintTargets = new Renderer[0];
        [SerializeField] private Color flashColor = Color.white;
        [SerializeField, Min(0)] private float flashSeconds = 0.08f;
        [SerializeField] private Color defeatColor = new(0.22f, 0.24f, 0.28f);
        [SerializeField, Min(0.01f)] private float defeatSquashSeconds = 0.25f;

        private Health health;
        private Renderer[] renderers;
        // Only these come back after a blink. A model can keep renderers off for good, such as the parts of the
        // original heroine that her sculpted looks replace.
        private readonly List<Renderer> blinked = new();
        private readonly HashSet<Renderer> tintTargets = new();
        private MaterialPropertyBlock block;
        private Color? appliedColor;
        private Color? appliedTint;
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
            foreach (var r in TintTargets)
            {
                if (r != null)
                    tintTargets.Add(r);
            }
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

        private void Paint(Color? color, bool targets)
        {
            if (color.HasValue)
                block.SetColor(BaseColor, color.Value);
            foreach (var r in renderers)
            {
                if (r != null && tintTargets.Contains(r) == targets)
                    r.SetPropertyBlock(color.HasValue ? block : null);
            }
        }

        private void LateUpdate()
        {
            Color? color = Time.time < flashUntil ? flashColor : health.Dead ? defeatColor : tintTargets.Count == 0 ? Tint : null;
            Color? tint = color ?? Tint;
            if (color != appliedColor || tint != appliedTint)
            {
                appliedColor = color;
                appliedTint = tint;
                Paint(color, false);
                if (tintTargets.Count > 0)
                    Paint(tint, true);
            }

            bool hide = Blink && Mathf.Repeat(Time.time * 16f, 2f) < 1f;
            if (hide != hidden)
            {
                hidden = hide;
                if (hide)
                {
                    foreach (var r in renderers)
                    {
                        if (r.enabled)
                            blinked.Add(r);
                    }
                }
                foreach (var r in blinked)
                    r.enabled = !hide;
                if (!hide)
                    blinked.Clear();
            }

            if (health.Dead && VisualRoot != null)
            {
                float t = Mathf.Clamp01((Time.time - defeatedAt) / defeatSquashSeconds);
                VisualRoot.localScale = new Vector3(1f + 0.15f * t, Mathf.Lerp(1f, 0.3f, t), 1f);
            }
        }
    }
}
