using System.Collections;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// A gate with two heavy leaves that leads into another room. The key opens it: the player turns to the gate and waits,
    /// the camera draws back until the whole gate is in the picture, the leaves swing inward, and the player walks into the
    /// dark. It is closed again whenever the room is loaded.
    /// </summary>
    public sealed class GreatGate : RoomExit
    {
        [Header("Gate")]
        [Tooltip("The hinges. Each leaf hangs on its own and turns away from the camera.")]
        public Transform Left;
        public Transform Right;
        [Range(0f, 90f)] public float OpenAngle = 78f;
        [Tooltip("Seconds in which the closed gate comes into the picture before its leaves move.")]
        [Min(0f)] public float Pause = 1.4f;
        [Tooltip("Seconds in which the leaves turn.")]
        [Min(0.1f)] public float Seconds = 2.6f;
        [Tooltip("Share of the opening after which the player starts to walk.")]
        [Range(0f, 1f)] public float WalkAt = 0.62f;
        [Tooltip("Seconds of walking before the picture fades.")]
        [Min(0f)] public float WalkSeconds = 0.55f;
        [Tooltip("Colour of an open leaf, away from the light of the sky.")]
        public Color OpenTint = new(0.5f, 0.46f, 0.6f);

        [Header("Weight")]
        public ParticleSystem Dust;
        public RevealCamera View;
        [Tooltip("Metres by which the leaves shake the camera when they come loose.")]
        [Min(0f)] public float Shake = 0.07f;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private MaterialPropertyBlock block;
        private Renderer[] leaves;
        private bool moving;

        /// <summary>How far the gate is open, from 0 to 1.</summary>
        public float Swing { get; private set; }
        protected override bool Usable => base.Usable && !moving;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            leaves = new[] { Left.GetComponentInChildren<Renderer>(), Right.GetComponentInChildren<Renderer>() };
            Show();
        }

        public override void Use()
        {
            if (!moving && Visitor != null && RoomTravel.CanReach(Destination))
                StartCoroutine(Opening(Visitor));
        }

        private IEnumerator Opening(PlayerMotor player)
        {
            moving = true;
            float walk = Pause + Seconds * WalkAt;
            TakeOver(player, walk);
            if (View != null)
                View.Reveal = true;
            for (float time = 0f; time < Pause + Seconds || !RoomTravel.Busy; time += Time.deltaTime)
            {
                if (Dust != null && time >= Pause && Swing <= 0f)
                    Dust.Play();
                Swing = Mathf.Clamp01((time - Pause) / Seconds);
                Show();
                if (View != null)
                    View.Shake = time < Pause ? 0f : Shake * Mathf.Exp(-3f * (time - Pause));
                if (time >= walk + WalkSeconds && !RoomTravel.Busy)
                    StartTravel();
                yield return null;
            }
            Swing = 1f;
            Show();
        }

        private void Show()
        {
            // Slow to come loose and slow to stop.
            float eased = Swing * Swing * Swing * (Swing * (6f * Swing - 15f) + 10f);
            Left.localRotation = Quaternion.Euler(0f, -OpenAngle * eased, 0f);
            Right.localRotation = Quaternion.Euler(0f, OpenAngle * eased, 0f);
            block.SetColor(BaseColor, Color.Lerp(Color.white, OpenTint, eased));
            foreach (var leaf in leaves)
                leaf.SetPropertyBlock(block);
        }
    }
}
