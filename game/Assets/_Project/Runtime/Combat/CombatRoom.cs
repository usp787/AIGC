using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Room-level combat state: objective text, completion and automatic retry after defeat. A retry reloads the
    /// scene, which resets health, enemies, projectiles and pending input.
    /// </summary>
    public sealed class CombatRoom : MonoBehaviour
    {
        public PlayerCombat Player;
        [Tooltip("Engaged and cleared in order. Each opens the barrier to the next.")]
        public Encounter[] Encounters = new Encounter[0];
        public GameObject ExitWaiting;
        public GameObject ExitReached;
        [TextArea] public string TrainingHint = "Strike the target. Press attack again during a swing to chain up to three hits.";
        [TextArea] public string ClearedHint = "Room clear. Press R / View to fight again, or Tab / R3 for the next room.";
        [SerializeField, Min(0)] private float retryDelay = 1.6f;

        private float defeatedFor;

        public bool Completed { get; private set; }
        public bool PlayerDefeated => Player != null && Player.Health.Dead;
        public float RetryDelay => retryDelay;

        public string Objective
        {
            get
            {
                if (PlayerDefeated)
                    return "Defeated. Retrying...";
                if (Completed)
                    return ClearedHint;
                bool anyEngaged = false;
                foreach (var encounter in Encounters)
                {
                    if (encounter.Engaged && !encounter.Cleared)
                        return $"{encounter.Title}. {encounter.Hint}";
                    anyEngaged |= encounter.Engaged;
                }
                return anyEngaged ? "Gate open. Continue right." : TrainingHint;
            }
        }

        private void Awake()
        {
            foreach (var encounter in Encounters)
                encounter.Completed += _ => CheckCompletion();
        }

        private void FixedUpdate()
        {
            if (!PlayerDefeated)
                return;
            defeatedFor += Time.fixedDeltaTime;
            if (defeatedFor >= retryDelay)
            {
                defeatedFor = float.NegativeInfinity;
                SessionControls.Retry();
            }
        }

        private void CheckCompletion()
        {
            foreach (var encounter in Encounters)
            {
                if (!encounter.Cleared)
                    return;
            }
            Completed = true;
            if (ExitWaiting != null)
                ExitWaiting.SetActive(false);
            if (ExitReached != null)
                ExitReached.SetActive(true);
        }

        /// <summary>
        /// Frame-pacing scenario: opens every gate, places the player in the last arena and keeps the player and
        /// its enemies alive so combat continues for the whole measurement. A room without encounters starts as it is.
        /// </summary>
        public void BeginBenchmark()
        {
            Player.Health.Immortal = true;
            if (Encounters.Length == 0)
                return;
            foreach (var encounter in Encounters)
            {
                foreach (var barrier in encounter.OpenOnClear)
                    barrier.Open();
            }
            var last = Encounters[Encounters.Length - 1];
            foreach (var enemy in last.Enemies)
                enemy.Immortal = true;
            var bounds = last.GetComponent<Collider2D>().bounds;
            // The arena may lie higher than the spawn.
            Player.Motor.Warp(new Vector2(bounds.min.x + 2f, Mathf.Max(Player.transform.position.y, bounds.min.y + 1f)));
            last.Engage(Player.transform);
        }
    }
}
