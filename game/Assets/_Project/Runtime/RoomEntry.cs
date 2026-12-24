using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// A named place where the player can arrive in a room. A <see cref="RoomExit"/> in another room names it. The
    /// position is the centre of the player's body, as for the room's default spawn.
    /// </summary>
    public sealed class RoomEntry : MonoBehaviour
    {
        public string Id;
        [Tooltip("The side the player faces on arrival: 1 right, -1 left.")]
        public int Facing = 1;

        /// <summary>Puts the player here and makes this the place to come back to after a fall.</summary>
        public void Place(PlayerMotor motor)
        {
            motor.Spawn = transform;
            motor.Warp(transform.position);
            motor.Face(Facing);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, 0.3f);
            Gizmos.DrawRay(transform.position, Vector3.right * Facing);
        }
    }
}
