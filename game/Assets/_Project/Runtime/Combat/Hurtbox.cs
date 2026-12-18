using UnityEngine;

namespace AIGC
{
    /// <summary>Trigger collider that forwards hits to a Health. Keep it on the Hurtbox layer.</summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class Hurtbox : MonoBehaviour
    {
        [Tooltip("Receives hits on this collider. Defaults to the nearest parent Health.")]
        public Health Owner;

        private void Awake()
        {
            if (Owner == null)
                Owner = GetComponentInParent<Health>();
        }
    }
}
