using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// A hollow behind the scenery. The surfaces in front of it fade out while the player is in the trigger and return
    /// when the player leaves. Presentation only: the way in is always open.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class HiddenRoom : MonoBehaviour
    {
        [Tooltip("What hides the hollow. The materials need the Fading Rock shader.")]
        public Renderer[] Covers = new Renderer[0];
        [SerializeField, Min(0.01f)] private float seconds = 0.4f;

        private static readonly int Fade = Shader.PropertyToID("_Fade");
        private MaterialPropertyBlock block;
        private bool inside;

        /// <summary>How much of the cover is there, from 0 to 1.</summary>
        public float Cover { get; private set; } = 1f;

        private void Awake() => block = new MaterialPropertyBlock();

        private void Update()
        {
            float target = inside ? 0f : 1f;
            if (Mathf.Approximately(Cover, target))
                return;
            Cover = Mathf.MoveTowards(Cover, target, Time.deltaTime / seconds);
            block.SetFloat(Fade, Cover);
            foreach (var cover in Covers)
            {
                cover.enabled = Cover > 0f;
                cover.SetPropertyBlock(Cover < 1f ? block : null);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (IsPlayer(other))
                inside = true;
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (IsPlayer(other))
                inside = false;
        }

        // The hurtbox of the player is a trigger and leaves at another moment than the body.
        private static bool IsPlayer(Collider2D other) =>
            !other.isTrigger && other.attachedRigidbody != null && other.attachedRigidbody.TryGetComponent(out PlayerMotor _);
    }
}
