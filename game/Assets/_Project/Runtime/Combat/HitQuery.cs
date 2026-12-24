using System.Collections.Generic;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Physics queries for attacks. The Hurtbox layer collides with nothing, so hurtboxes are found only by these
    /// queries. Hit detection is independent of animation.
    /// </summary>
    public static class HitQuery
    {
        public const string HurtboxLayer = "Hurtbox";
        private static readonly List<Collider2D> Results = new();

        /// <summary>
        /// Damages each opposing Health overlapping the box once. Targets already in <paramref name="struck"/> are
        /// skipped, so one strike damages a target once however many hurtboxes or physics steps overlap. An
        /// invulnerable target is not recorded and can still be hit later in the same active window. The points where the
        /// box meets the targets are added to <paramref name="contacts"/>, for effects.
        /// </summary>
        public static int Strike(Vector2 center, Vector2 size, Team attacker, in HitInfo hit, HashSet<Health> struck,
            List<Vector2> contacts = null)
        {
            var filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = LayerMask.GetMask(HurtboxLayer) };
            int count = Physics2D.OverlapBox(center, size, 0f, filter, Results);
            int hits = 0;
            for (int i = 0; i < count; i++)
            {
                if (!Results[i].TryGetComponent(out Hurtbox box))
                    continue;
                var target = box.Owner;
                if (target == null || target.Team == attacker || struck.Contains(target))
                    continue;
                if (target.TryDamage(hit))
                {
                    struck.Add(target);
                    hits++;
                    contacts?.Add(Results[i].ClosestPoint(center));
                }
            }
            return hits;
        }
    }
}
