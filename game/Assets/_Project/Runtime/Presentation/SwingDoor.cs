using System;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// A painted door that opens and closes with the interact key. The leaves lie flat in the painting. Their meshes are
    /// drawn in perspective for a fixed eye in front of the door, as the painter did, so an open leaf covers the painted
    /// one from every camera position. The doorway cuts off what would stand over its arch.
    /// </summary>
    public sealed class SwingDoor : Interactable
    {
        [Serializable]
        public struct Leaf
        {
            public MeshFilter Mesh;
            [Tooltip("Hinge, measured from the middle of the doorway. The leaf reaches from here across the opening.")]
            public float Hinge;
            [Tooltip("Width of the leaf. Negative for a leaf that reaches to the left.")]
            public float Width;
        }

        private const int Columns = 24;

        public Leaf[] Leaves = new Leaf[0];
        [Tooltip("Upper edge of the doorway from left to right, measured from the middle of its sill.")]
        public Vector2[] Arch = new Vector2[0];
        [Tooltip("Height that the picture of a leaf covers.")]
        public float LeafHeight = 2f;
        [Tooltip("Degrees by which an open leaf has turned into the house.")]
        [Range(0f, 89f)] public float OpenAngle = 66f;
        [Tooltip("The eye for which the door is painted: distance to the wall and height over the sill.")]
        public Vector2 Eye = new(9f, 1.2f);
        [Min(0.05f)] public float Seconds = 0.6f;
        [Tooltip("Colour of an open leaf in the light from inside.")]
        public Color OpenTint = new(1.35f, 1.12f, 0.86f);
        [Tooltip("The light that falls out of the door.")]
        public Light Spill;
        [Tooltip("Share of that light with the door closed.")]
        [Range(0f, 1f)] public float ClosedSpill = 0.15f;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private Vector3[] points;
        private Vector2[] uvs;
        private Mesh[] meshes;
        private Renderer[] renderers;
        private MaterialPropertyBlock block;
        private float spill;
        private float swing;

        public bool Open { get; private set; }
        /// <summary>How far the door is open, from 0 to 1.</summary>
        public float Swing => swing;
        public override string Prompt => Open ? "Close the door" : "Open the door";

        private void Awake()
        {
            points = new Vector3[(Columns + 1) * 2];
            uvs = new Vector2[points.Length];
            meshes = new Mesh[Leaves.Length];
            renderers = new Renderer[Leaves.Length];
            block = new MaterialPropertyBlock();
            for (int i = 0; i < Leaves.Length; i++)
            {
                // A copy, because the saved mesh shows the closed door in the editor.
                meshes[i] = Leaves[i].Mesh.mesh;
                meshes[i].MarkDynamic();
                renderers[i] = Leaves[i].Mesh.GetComponent<Renderer>();
            }
            if (Spill != null)
                spill = Spill.intensity;
            Show();
        }

        private void OnDestroy()
        {
            foreach (var mesh in meshes)
                Destroy(mesh);
        }

        public override void Use() => Open = !Open;

        private void Update()
        {
            float target = Open ? 1f : 0f;
            if (swing == target)
                return;
            swing = Mathf.MoveTowards(swing, target, Time.deltaTime / Seconds);
            Show();
        }

        private void Show()
        {
            float eased = Mathf.SmoothStep(0f, 1f, swing);
            for (int i = 0; i < Leaves.Length; i++)
            {
                Shape(Leaves[i], Arch, LeafHeight, OpenAngle * eased, Eye, points, uvs);
                meshes[i].SetVertices(points);
                meshes[i].SetUVs(0, uvs);
                meshes[i].RecalculateBounds();
                block.SetColor(BaseColor, Color.Lerp(Color.white, OpenTint, eased));
                renderers[i].SetPropertyBlock(block);
            }
            if (Spill != null)
                Spill.intensity = spill * Mathf.Lerp(ClosedSpill, 1f, eased);
        }

        /// <summary>Points and texture coordinates of a leaf that has turned by some degrees: bottom and top per column,
        /// from the hinge on.</summary>
        public static void Shape(in Leaf leaf, Vector2[] arch, float height, float degrees, Vector2 eye, Vector3[] points, Vector2[] uvs)
        {
            float turn = degrees * Mathf.Deg2Rad;
            int columns = points.Length / 2 - 1;
            for (int i = 0; i <= columns; i++)
            {
                float u = i / (float)columns, reach = leaf.Width * u;
                // Things behind the wall shrink toward the eye's height.
                float scale = eye.x / (eye.x + Mathf.Abs(reach) * Mathf.Sin(turn));
                float x = leaf.Hinge + reach * Mathf.Cos(turn) * scale;
                float top = eye.y + (Height(arch, leaf.Hinge + reach) - eye.y) * scale;
                top = Mathf.Min(top, Height(arch, x));
                points[i * 2] = new Vector3(x, eye.y - eye.y * scale, 0f);
                points[i * 2 + 1] = new Vector3(x, top, 0f);
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, ((top - eye.y) / scale + eye.y) / height);
            }
        }

        /// <summary>Two triangles per column for the points of <see cref="Shape"/>.</summary>
        public static int[] Triangles(int columns = Columns)
        {
            var indices = new int[columns * 6];
            for (int i = 0; i < columns; i++)
            {
                int a = i * 2, k = i * 6;
                indices[k] = a; indices[k + 1] = a + 1; indices[k + 2] = a + 3;
                indices[k + 3] = a; indices[k + 4] = a + 3; indices[k + 5] = a + 2;
            }
            return indices;
        }

        private static float Height(Vector2[] arch, float x)
        {
            if (arch.Length == 0)
                return 0f;
            for (int i = 1; i < arch.Length; i++)
            {
                if (x <= arch[i].x)
                    return Mathf.Lerp(arch[i - 1].y, arch[i].y, Mathf.InverseLerp(arch[i - 1].x, arch[i].x, x));
            }
            return arch[^1].y;
        }

        /// <summary>The closed leaf as a mesh, for the saved scene.</summary>
        public static Mesh ClosedMesh(in Leaf leaf, Vector2[] arch, float height, Vector2 eye)
        {
            var points = new Vector3[(Columns + 1) * 2];
            var uvs = new Vector2[points.Length];
            Shape(leaf, arch, height, 0f, eye, points, uvs);
            var mesh = new Mesh { vertices = points, uv = uvs, triangles = Triangles() };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
