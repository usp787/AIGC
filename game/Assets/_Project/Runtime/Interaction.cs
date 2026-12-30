using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AIGC
{
    /// <summary>
    /// The interact key, on the session object. It uses the nearest <see cref="Interactable"/> that is ready. On a gamepad
    /// it shares B with the dodge: where something can be used, B uses it, and everywhere else it dodges. Runs before
    /// <see cref="PlayerCombat"/>, which asks <see cref="TookPress"/>.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class Interaction : MonoBehaviour
    {
        public const string Action = "Player/Interact";
        /// <summary>The keys as the HUD and the prompts name them: keyboard, then gamepad.</summary>
        public const string Keys = "F · B";

        private static readonly List<Interactable> near = new();
        private static int tookFrame = -1;
        private InputAction interact;

        /// <summary>What the key would use now, or null.</summary>
        public static Interactable Current { get; private set; }
        /// <summary>True in the frame in which a press was used here. The same press does nothing else.</summary>
        public static bool TookPress => tookFrame == Time.frameCount;

        public static void Add(Interactable item)
        {
            if (!near.Contains(item))
                near.Add(item);
        }

        public static void Remove(Interactable item)
        {
            near.Remove(item);
            if (Current == item)
                Current = null;
        }

        private void Awake()
        {
            near.Clear();
            Current = null;
            tookFrame = -1;
        }

        private void Update()
        {
            Current = Nearest();
            // Looked up lazily, as in SessionControls.
            interact ??= InputSystem.actions?.FindAction(Action);
            if (Current == null || interact == null || !interact.WasPressedThisFrame())
                return;
            tookFrame = Time.frameCount;
            Current.Use();
        }

        private static Interactable Nearest()
        {
            Interactable best = null;
            float least = float.PositiveInfinity;
            foreach (var item in near)
            {
                if (!item.NeedsKey || !item.Ready)
                    continue;
                float distance = Mathf.Abs(item.transform.position.x - item.Visitor.transform.position.x);
                if (distance >= least)
                    continue;
                least = distance;
                best = item;
            }
            return best;
        }
    }
}
