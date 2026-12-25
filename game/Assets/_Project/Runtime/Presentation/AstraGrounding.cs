using UnityEngine;

namespace AIGC
{
    /// <summary>Soft contact darkening on the Astra path and ledge. No extra physics queries or moving decals.</summary>
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class AstraGrounding : MonoBehaviour
    {
        public Health[] Bodies;
        public float Height;
        static readonly int[] Feet = { Shader.PropertyToID("_Foot0"), Shader.PropertyToID("_Foot1"), Shader.PropertyToID("_Foot2") };
        readonly Collider2D[] shapes = new Collider2D[3];
        readonly PlayerMotor[] motors = new PlayerMotor[3];
        MaterialPropertyBlock block;
        MeshRenderer surface;

        void Awake()
        {
            surface = GetComponent<MeshRenderer>();
            block = new MaterialPropertyBlock();
            for (int i=0; i<Feet.Length && i<Bodies.Length; i++)
            {
                if (!Bodies[i]) continue;
                shapes[i] = Bodies[i].GetComponentInChildren<Collider2D>();
                motors[i] = Bodies[i].GetComponent<PlayerMotor>();
            }
        }

        void LateUpdate()
        {
            for (int i=0; i<Feet.Length; i++)
            {
                Vector4 foot = Vector4.zero;
                if (shapes[i] && shapes[i].enabled && Bodies[i].isActiveAndEnabled && !Bodies[i].Dead)
                {
                    Bounds bounds = shapes[i].bounds;
                    float lift = bounds.min.y - Height;
                    // On the way out of a room only the visual walks on, possibly into the picture.
                    Vector3 at = motors[i] && motors[i].Leaving ? motors[i].Visual.position : new Vector3(bounds.center.x,0,0);
                    // The last value is the size of the visual, for the surfaces that fit the shadow to it.
                    foot = new Vector4(at.x, at.z, Mathf.Clamp01(1 - Mathf.Abs(lift)*1.32f), motors[i] ? motors[i].Visual.lossyScale.y : 1);
                }
                block.SetVector(Feet[i],foot);
            }
            surface.SetPropertyBlock(block);
        }
    }
}
