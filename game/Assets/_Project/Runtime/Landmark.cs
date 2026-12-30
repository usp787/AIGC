using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Something in the room that is worth a look. The key lets the camera show it while the player stands still. Once it is
    /// in the picture, the same key or a step away brings the camera back.
    /// </summary>
    public sealed class Landmark : Interactable
    {
        [Tooltip("What the key does here, e.g. Look at the statue.")]
        public string Label = "Look";
        [Tooltip("What the key does while the thing is in the picture.")]
        public string BackLabel = "Look away";
        public RevealCamera View;
        [Tooltip("Metres that the player may move before the camera comes back.")]
        [Min(0.05f)] public float Step = 0.3f;

        private PlayerMotor viewer;
        private float stood;

        /// <summary>True from the key until the camera starts to come back.</summary>
        public bool Looking => viewer != null;
        // Nothing covers the picture while it moves. The key works all the same.
        public override string Prompt => !Looking ? Label : View.Arrived ? BackLabel : "";
        protected override bool Usable => View != null;

        public override void Use()
        {
            if (Looking)
            {
                End();
                return;
            }
            viewer = Visitor;
            viewer.Knock(Vector2.zero);
            viewer.InputLocked = true;
            stood = viewer.transform.position.x;
            View.Reveal = true;
        }

        private void Update()
        {
            if (!Looking)
                return;
            // A dodge or a blow moves the player even while the camera is on its way.
            if (Visitor != viewer || !viewer.Grounded || Mathf.Abs(viewer.transform.position.x - stood) > Step)
                End();
            else if (View.Arrived)
                Release();
        }

        protected override void OnDisable()
        {
            if (Looking)
                End();
            base.OnDisable();
        }

        private void End()
        {
            Release();
            viewer = null;
            View.Reveal = false;
        }

        private void Release()
        {
            // A stagger or defeat has its own lock.
            if (!viewer.TryGetComponent(out PlayerCombat combat) || !combat.Stunned && !combat.Health.Dead)
                viewer.InputLocked = false;
        }
    }
}
