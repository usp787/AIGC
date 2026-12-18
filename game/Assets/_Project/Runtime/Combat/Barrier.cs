using UnityEngine;

namespace AIGC
{
    /// <summary>Solid gate between arenas. Its encounter opens it once every enemy is defeated.</summary>
    public sealed class Barrier : MonoBehaviour
    {
        public Collider2D Block;
        public GameObject Closed;
        public GameObject Opened;

        public bool IsOpen { get; private set; }

        public void Open()
        {
            IsOpen = true;
            if (Block != null)
                Block.enabled = false;
            if (Closed != null)
                Closed.SetActive(false);
            if (Opened != null)
                Opened.SetActive(true);
        }
    }
}
