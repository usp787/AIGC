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
        MaterialPropertyBlock block;
        MeshRenderer surface;

        void Awake()
        {
            surface = GetComponent<MeshRenderer>();
            block = new MaterialPropertyBlock();
            for (int i=0; i<Feet.Length && i<Bodies.Length; i++)
                if (Bodies[i]) shapes[i] = Bodies[i].GetComponentInChildren<Collider2D>();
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
                    foot = new Vector4(bounds.center.x, 0, Mathf.Clamp01(1 - Mathf.Abs(lift)*1.32f), 0);
                }
                block.SetVector(Feet[i],foot);
            }
            surface.SetPropertyBlock(block);
        }
    }
}
