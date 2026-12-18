using UnityEngine;

namespace AIGC
{
    public sealed class SignalGate : MonoBehaviour
    {
        public GameObject Waiting;
        public GameObject Reached;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.TryGetComponent<PlayerMotor>(out _))
            {
                Waiting.SetActive(false);
                Reached.SetActive(true);
            }
        }
    }
}
