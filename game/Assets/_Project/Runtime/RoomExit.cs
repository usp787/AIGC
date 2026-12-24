using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Leads to a named entry in another room. It takes the player when they stand in it without striking or dodging, so
    /// a jump or a dodge into the exit finishes first. Without the other room in the build, the exit does nothing.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class RoomExit : MonoBehaviour
    {
        [Tooltip("Name of the scene to load.")]
        public string Destination;
        [Tooltip("The RoomEntry in that scene where the player arrives.")]
        public string EntryId;
        [Tooltip("Where the player walks while the picture fades: along the lane, or into the picture through a gate.")]
        public Vector3 Way = Vector3.right;

        private void OnTriggerStay2D(Collider2D other)
        {
            var travel = RoomTravel.Instance;
            if (travel == null || RoomTravel.Busy || other.attachedRigidbody == null
                || !other.attachedRigidbody.TryGetComponent(out PlayerMotor motor) || !motor.Grounded || motor.Dashing)
                return;
            if (motor.TryGetComponent(out PlayerCombat combat)
                && (combat.Health.Dead || combat.Stunned || !combat.Chain.Idle || combat.Dodge.Busy))
                return;
            if (!travel.Go(Destination, EntryId))
                return;
            if (combat != null)
            {
                // Nothing may hit the player or start a strike on the way out.
                combat.Health.Shield(10f);
                combat.enabled = false;
            }
            motor.Leave(Way);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawRay(transform.position, Way.normalized * 1.5f);
        }
    }
}
