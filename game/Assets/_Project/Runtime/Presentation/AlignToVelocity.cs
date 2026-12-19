using UnityEngine;

namespace AIGC
{
    /// <summary>Points a projectile's visual along its flight direction. Presentation only.</summary>
    public sealed class AlignToVelocity : MonoBehaviour
    {
        public Projectile Source;

        private void LateUpdate()
        {
            if (Source == null)
                return;
            Vector2 v = Source.Velocity;
            if (v.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg);
        }
    }
}
