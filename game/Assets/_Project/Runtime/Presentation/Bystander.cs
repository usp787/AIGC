using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// A villager who stands and breathes. It drives a hunter model without a motor or combat, as a placeholder until the
    /// villagers have models of their own. Presentation only: no collider, no hurtbox.
    /// </summary>
    public sealed class Bystander : BlockoutPoser
    {
        [Tooltip("1 looks right, -1 left.")]
        public int Facing = 1;
        [Tooltip("Parts of the model that a villager does not carry.")]
        public string[] Hidden = { "Saber" };
        [Tooltip("Degrees the head turns away from the body, toward what this villager looks at.")]
        public float Glance;
        [Tooltip("Seconds of one breath.")]
        [Min(0.5f)] public float Breath = 3.6f;

        private float seed;

        protected override string FootJoint => "Boot";

        protected override void Awake()
        {
            base.Awake();
            seed = transform.position.x * 1.7f;
            foreach (string part in Hidden)
            {
                var hidden = Find(part);
                if (hidden != null)
                    hidden.gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            float t = Time.time / Breath + seed;
            float breath = Mathf.Sin(t * 2f * Mathf.PI);
            // The weight moves from one leg to the other now and then.
            float sway = Mathf.Sin(t * 0.37f * 2f * Mathf.PI);
            ApplyFacing(Facing);
            Apply(new BodyPose
            {
                Hip = new Vector2(0.012f * sway, -0.022f + 0.004f * breath),
                Spine = -1f + 0.9f * breath,
                SpineTwist = 2f * sway,
                Head = 1.5f - 0.8f * breath,
                HeadYaw = Glance + 5f * Mathf.Sin(t * 0.23f * 2f * Mathf.PI),
                ShoulderR = -4f - 1.5f * breath,
                ShoulderRollR = 5f,
                ElbowR = 16f + 2f * breath,
                ShoulderL = 5f - 1.5f * breath,
                ShoulderRollL = -5f,
                ElbowL = 20f + 2f * breath,
                FootR = new Vector2(-0.10f, ankleHeight),
                FootL = new Vector2(0.11f, ankleHeight)
            });
        }
    }
}
