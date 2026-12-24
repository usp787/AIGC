using UnityEngine;

namespace AIGC
{
    /// <summary>Stationary practice target. Wobbles when struck and restores its health after a quiet period.</summary>
    [RequireComponent(typeof(Health))]
    public sealed class TargetDummy : MonoBehaviour
    {
        public Transform Visual;
        [SerializeField, Min(0)] private float resetDelay = 1.5f;

        private Health health;
        private float quiet;
        private float wobble;

        public Health Health => health;

        private void Awake()
        {
            health = GetComponent<Health>();
            health.Damaged += hit =>
            {
                quiet = 0f;
                wobble = Mathf.Sign(hit.Knockback.x) * (hit.Staggers ? 1f : 0.45f);
            };
        }

        private void FixedUpdate()
        {
            quiet += Time.fixedDeltaTime;
            if (health.Current < health.Max && quiet >= resetDelay)
                health.Restore();
        }

        private void LateUpdate()
        {
            if (!health.Frozen)
                wobble = Mathf.MoveTowards(wobble, 0f, Time.deltaTime * 3f);
            if (Visual != null)
                Visual.localRotation = Quaternion.Euler(0f, 0f, -wobble * 18f);
        }
    }
}
