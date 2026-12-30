using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Candles in front of a <see cref="Landmark"/>. The first look at it lights them, one after the other, while the camera
    /// comes closer. They burn until the room is loaded again.
    /// </summary>
    public sealed class CandleRow : MonoBehaviour
    {
        public Landmark Mark;
        [Tooltip("What the key does before they burn. Afterwards the landmark has its own label.")]
        public string Label = "Light the candles";
        [Tooltip("Flames with their light, switched off in the scene.")]
        public GameObject[] Flames;
        [Tooltip("Seconds from the key to the first flame, and from one flame to the next.")]
        [Min(0f)] public float Delay = 0.8f, Step = 0.45f;

        private string after;
        private float clock = -1f;
        private int lit;

        /// <summary>How many of them burn.</summary>
        public int Lit => lit;

        private void Awake()
        {
            after = Mark.Label;
            Mark.Label = Label;
        }

        private void Update()
        {
            if (lit == Flames.Length)
                return;
            if (clock < 0f)
            {
                if (!Mark.Looking)
                    return;
                clock = 0f;
                Mark.Label = after;
            }
            clock += Time.deltaTime;
            while (lit < Flames.Length && clock >= Delay + Step * lit)
                Flames[lit++].SetActive(true);
        }
    }
}
