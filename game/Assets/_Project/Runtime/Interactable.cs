using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Something the player uses with the interact key while standing in its trigger. <see cref="Interaction"/> picks the
    /// nearest one, shows its prompt and reads the key.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public abstract class Interactable : MonoBehaviour
    {
        /// <summary>What the key does here, in a few words. While it is empty, the key works without a label.</summary>
        public abstract string Prompt { get; }
        /// <summary>False for something that happens by itself as soon as it is <see cref="Ready"/>. It shows no prompt.</summary>
        public virtual bool NeedsKey => true;
        /// <summary>The player in the trigger, or null.</summary>
        public PlayerMotor Visitor { get; private set; }

        /// <summary>False while there is nothing to use, whatever the player does.</summary>
        protected virtual bool Usable => true;

        /// <summary>True when the key works right now. A jump, strike, dodge or stagger has to end first.</summary>
        public bool Ready
        {
            get
            {
                if (Visitor == null || !Usable || RoomTravel.Busy || !Visitor.Grounded || Visitor.Dashing || Visitor.Leaving)
                    return false;
                return !Visitor.TryGetComponent(out PlayerCombat combat)
                       || !combat.Health.Dead && !combat.Stunned && combat.Chain.Idle && !combat.Dodge.Busy;
            }
        }

        public abstract void Use();

        // Enter and exit instead of stay: a body at rest falls asleep and no longer reports that it stays.
        private void OnTriggerEnter2D(Collider2D other)
        {
            if (IsBody(other, out var motor))
            {
                Visitor = motor;
                Interaction.Add(this);
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (IsBody(other, out var motor) && motor == Visitor)
                Forget();
        }

        protected virtual void OnDisable() => Forget();

        private void Forget()
        {
            Visitor = null;
            Interaction.Remove(this);
        }

        // The hurtbox of the player is a trigger and leaves at another moment than the body.
        private static bool IsBody(Collider2D other, out PlayerMotor motor)
        {
            motor = null;
            return !other.isTrigger && other.attachedRigidbody != null && other.attachedRigidbody.TryGetComponent(out motor);
        }
    }
}
