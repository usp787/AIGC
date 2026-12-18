using System;
using UnityEngine;

namespace AIGC
{
    /// <summary>An enemy that stays idle until its encounter engages it with a target.</summary>
    public interface IHostile
    {
        void Engage(Transform target);
    }

    /// <summary>
    /// A group of enemies engaged when the player enters this trigger. Clearing the group opens its barriers.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class Encounter : MonoBehaviour
    {
        public string Title;
        [TextArea] public string Hint;
        public Health[] Enemies = new Health[0];
        public Barrier[] OpenOnClear = new Barrier[0];

        public event Action<Encounter> Completed;
        public bool Engaged { get; private set; }
        public bool Cleared { get; private set; }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var body = other.attachedRigidbody;
            if (!Engaged && body != null && body.TryGetComponent(out PlayerCombat player))
                Engage(player.transform);
        }

        public void Engage(Transform player)
        {
            Engaged = true;
            foreach (var enemy in Enemies)
            {
                if (enemy != null && enemy.TryGetComponent(out IHostile hostile))
                    hostile.Engage(player);
            }
        }

        private void FixedUpdate()
        {
            if (!Engaged || Cleared)
                return;
            foreach (var enemy in Enemies)
            {
                if (enemy != null && !enemy.Dead)
                    return;
            }

            Cleared = true;
            foreach (var barrier in OpenOnClear)
                barrier.Open();
            Completed?.Invoke(this);
        }
    }
}
