using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Leads to a named entry in another room, when the player presses the interact key in it or as soon as the player
    /// walks in. Without the other room in the build, the exit shows no prompt and does nothing.
    /// </summary>
    public class RoomExit : Interactable
    {
        [Tooltip("Name of the scene to load.")]
        public string Destination;
        [Tooltip("The RoomEntry in that scene where the player arrives.")]
        public string EntryId;
        [Tooltip("Leaves as soon as the player stands or walks in it, without the key and without a prompt.")]
        public bool Automatic;
        [Tooltip("What the key does here, e.g. Enter the forest.")]
        public string Label = "Leave";
        [Tooltip("The point the player walks toward while the picture fades: along the lane, or into the picture through a gate.")]
        public Vector3 Toward;

        private string checkedFor;
        private bool open;

        public override string Prompt => Label;
        public override bool NeedsKey => !Automatic;

        protected override bool Usable
        {
            get
            {
                if (checkedFor != Destination)
                {
                    checkedFor = Destination;
                    open = RoomTravel.CanReach(Destination);
                }
                return open;
            }
        }

        private void Update()
        {
            if (Automatic && Ready)
                Use();
        }

        public override void Use()
        {
            var motor = Visitor;
            if (motor != null && StartTravel())
                TakeOver(motor);
        }

        /// <summary>Starts the fade to the other room.</summary>
        protected bool StartTravel() => RoomTravel.Instance != null && RoomTravel.Instance.Go(Destination, EntryId);

        /// <summary>The player takes no more input and walks toward the other room, after a wait if there is one.</summary>
        protected void TakeOver(PlayerMotor motor, float wait = 0f)
        {
            if (motor.TryGetComponent(out PlayerCombat combat))
            {
                // Nothing may hit the player or start a strike on the way out.
                combat.Health.Shield(10f + wait);
                combat.enabled = false;
            }
            Vector3 way = Toward - motor.transform.position;
            way.y = 0f;
            motor.Leave(way, wait);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(transform.position, new Vector3(Toward.x, transform.position.y, Toward.z));
        }
    }
}
