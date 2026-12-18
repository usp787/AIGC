using UnityEngine;

namespace AIGC
{
    public sealed class CourierStride : MonoBehaviour
    {
        public Transform FrontBoot;
        public Transform RearBoot;
        public Transform Scarf;

        private PlayerMotor motor;
        private Rigidbody2D body;
        private Vector3 frontRest;
        private Vector3 rearRest;
        private float phase;

        private void Awake()
        {
            motor = GetComponentInParent<PlayerMotor>();
            body = motor.GetComponent<Rigidbody2D>();
            frontRest = FrontBoot.localPosition;
            rearRest = RearBoot.localPosition;
        }

        private void LateUpdate()
        {
            float speed = Mathf.Abs(body.linearVelocity.x);
            float running = Mathf.Clamp01(speed / 5f);
            phase += speed * Time.deltaTime * 3.2f;
            float stride = motor.Grounded ? Mathf.Sin(phase) * running : 0.35f;
            float lift = motor.Grounded ? Mathf.Cos(phase) * running : 0.8f;
            FrontBoot.localPosition = frontRest + new Vector3(stride * 0.14f, Mathf.Max(0, lift) * 0.12f, 0);
            RearBoot.localPosition = rearRest + new Vector3(-stride * 0.14f, Mathf.Max(0, -lift) * 0.12f, 0);
            Scarf.localRotation = Quaternion.Euler(0, 0, -12f + running * Mathf.Sin(phase) * 9f +
                Mathf.Clamp(body.linearVelocity.y, -12f, 12f) * 1.5f);
        }
    }
}
