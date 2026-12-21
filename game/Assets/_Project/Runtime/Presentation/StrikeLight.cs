using System.Collections.Generic;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Presentation-only light carried by the drawn blade. Each strike briefly lights the road and throws the fighters'
    /// shadows onto the stage behind them, as the battle effects in Octopath Traveler do: cool and small for the first
    /// two strikes, warm white, wide and shadowed for the finisher, with a pulse when a strike lands. The finisher stays
    /// well clear of the orange the cleaver goblin flashes while it winds up, so the light never reads as a threat. It
    /// reads combat state and never changes it.
    /// </summary>
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(Light))]
    public sealed class StrikeLight : MonoBehaviour
    {
        public PlayerCombat Player;
        public Color StrikeColor = new(0.74f, 0.87f, 1f);
        public Color FinisherColor = new(1f, 0.85f, 0.62f);
        [Min(0)] public float StrikeIntensity = 2.2f;
        [Min(0)] public float FinisherIntensity = 8f;
        [Min(0)] public float HitIntensity = 5f;
        [Min(0.1f)] public float StrikeRange = 4.5f;
        [Min(0.1f)] public float FinisherRange = 8f;
        [Tooltip("Metres from the blade toward the camera, so the fighters' shadows fall on the stage behind them.")]
        public float TowardCamera = 0.8f;
        [Tooltip("Seconds for the pulse of a landed strike to fade.")]
        [Min(0.01f)] public float PulseTime = 0.2f;

        private Light glow;
        private HunterPoser poser;
        private Health[] targets = System.Array.Empty<Health>();
        private float pulse;

        /// <summary>Brightness relative to the peak of the current strike kind. Read by tests.</summary>
        public float Level { get; private set; }
        public bool Finisher { get; private set; }

        private void Awake()
        {
            glow = GetComponent<Light>();
            glow.enabled = false;
        }

        private void Start()
        {
            var room = FindAnyObjectByType<CombatRoom>();
            if (Player == null && room != null)
                Player = room.Player;
            if (Player != null)
                poser = Player.GetComponentInChildren<HunterPoser>(true);
            var enemies = new List<Health>();
            if (room != null)
            {
                foreach (var encounter in room.Encounters)
                {
                    if (encounter != null)
                        enemies.AddRange(encounter.Enemies);
                }
            }
            targets = enemies.ToArray();
            foreach (var target in targets)
            {
                if (target != null)
                    target.Damaged += OnTargetHit;
            }
        }

        private void OnDestroy()
        {
            foreach (var target in targets)
            {
                if (target != null)
                    target.Damaged -= OnTargetHit;
            }
        }

        private void OnTargetHit(HitInfo hit)
        {
            // Enemies take damage only from the player's strikes here. The chain check keeps other damage dark.
            if (Player != null && !Player.Chain.Idle)
                pulse = 1f;
        }

        private void LateUpdate()
        {
            if (Player == null)
            {
                Level = 0f;
                glow.enabled = false;
                return;
            }
            var chain = Player.Chain;
            float envelope = 0f;
            if (!chain.Idle)
            {
                Finisher = chain.IsFinisher;
                var spec = chain.Current;
                float t = chain.Elapsed + Mathf.Clamp(Time.time - Time.fixedTime, 0f, Time.fixedDeltaTime);
                float rise = Mathf.InverseLerp(spec.Startup * 0.4f, spec.Startup + spec.Active * 0.35f, t);
                float fall = 1f - Mathf.InverseLerp(spec.ActiveEnd, spec.ActiveEnd + (Finisher ? 0.26f : 0.12f), t);
                envelope = Mathf.SmoothStep(0f, 1f, Mathf.Min(rise, fall));
            }
            pulse = Mathf.MoveTowards(pulse, 0f, Time.deltaTime / PulseTime);

            float peak = Finisher ? FinisherIntensity : StrikeIntensity;
            float intensity = peak * envelope + HitIntensity * pulse * pulse * (Finisher ? 1.6f : 1f);
            Level = peak > 0f ? intensity / peak : 0f;
            bool lit = intensity > 0.02f;
            glow.enabled = lit;
            if (!lit)
                return;
            glow.intensity = intensity;
            glow.color = Finisher ? FinisherColor : StrikeColor;
            glow.range = Finisher ? FinisherRange : StrikeRange;
            var shadows = Finisher ? LightShadows.Soft : LightShadows.None;
            if (glow.shadows != shadows)
                glow.shadows = shadows;
            Vector3 tip = poser != null && poser.SaberTip != null
                ? poser.SaberTip.position
                : Player.transform.position + Vector3.up * 0.4f;
            transform.position = new Vector3(tip.x, tip.y, tip.z - TowardCamera);
        }
    }
}
