using System.Collections.Generic;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// Presentation-only smear behind a swung weapon. The owner calls <see cref="Sample"/> after posing each frame.
    /// The smear is a crescent: as wide as the blade at the blade, and narrowing along the path of the tip behind it.
    /// Samples are stored in this object's local space, which should be the model root, so running does not smear
    /// the arc. Between frames the blade is interpolated around a pivot (the shoulder), so a fast swing still draws
    /// a smooth arc at 30 to 144 FPS. Hit detection never reads this component.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class BladeTrail : MonoBehaviour
    {
        private struct Point
        {
            public Vector3 Base, Tip, Pivot;
            public float Time;
        }

        public Transform Base;
        public Transform Tip;
        public Transform Pivot;
        [SerializeField, Min(0.01f)] private float life = 0.11f;
        [SerializeField, Range(1, 10)] private int subdivisions = 5;
        [Tooltip("Alpha at the blade base relative to the tip.")]
        [SerializeField, Range(0f, 1f)] private float baseAlpha = 0.1f;

        private readonly List<Point> points = new();
        private readonly List<Vector3> vertices = new();
        private readonly List<Color> colors = new();
        private readonly List<int> triangles = new();
        private Mesh mesh;
        private MeshRenderer meshRenderer;

        public bool Emitting { get; set; }
        public Color Color { get; set; } = new(0.85f, 0.95f, 1f, 0.7f);
        public int PointCount => points.Count;

        private void Awake()
        {
            mesh = new Mesh { name = "Blade trail" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        private void OnDisable()
        {
            points.Clear();
            if (mesh != null)
                mesh.Clear();
        }

        /// <summary>
        /// Records the blade this frame while emitting, drops old points and rebuilds the mesh. While a strike that landed
        /// holds still, the smear stands with it and does not age.
        /// </summary>
        public void Sample(bool held = false)
        {
            if (mesh == null || Base == null || Tip == null)
                return;
            float now = UnityEngine.Time.time;
            if (held)
            {
                for (int i = 0; i < points.Count; i++)
                {
                    var p = points[i];
                    p.Time += UnityEngine.Time.deltaTime;
                    points[i] = p;
                }
            }
            if (Emitting && !(held && points.Count > 0 && (points[^1].Tip - transform.InverseTransformPoint(Tip.position)).sqrMagnitude < 1e-6f))
            {
                points.Add(new Point
                {
                    Base = transform.InverseTransformPoint(Base.position),
                    Tip = transform.InverseTransformPoint(Tip.position),
                    Pivot = transform.InverseTransformPoint(Pivot != null ? Pivot.position : Base.position),
                    Time = now
                });
            }
            while (points.Count > 0 && now - points[0].Time > life)
                points.RemoveAt(0);
            Rebuild(now);
        }

        private void Rebuild(float now)
        {
            mesh.Clear();
            if (points.Count < 2)
                return;
            vertices.Clear();
            colors.Clear();
            triangles.Clear();
            for (int i = 0; i < points.Count - 1; i++)
            {
                var a = points[i];
                var b = points[i + 1];
                int steps = i == points.Count - 2 ? subdivisions + 1 : subdivisions;
                for (int s = 0; s < steps; s++)
                {
                    float t = (float)s / subdivisions;
                    Vector3 pivot = Vector3.Lerp(a.Pivot, b.Pivot, t);
                    Vector3 tip = pivot + Vector3.Slerp(a.Tip - a.Pivot, b.Tip - b.Pivot, t);
                    Vector3 root = pivot + Vector3.Slerp(a.Base - a.Pivot, b.Base - b.Pivot, t);
                    float age = Mathf.Clamp01((now - Mathf.Lerp(a.Time, b.Time, t)) / life);
                    // From the blade at 0 to the oldest point at 1.
                    float behind = 1f - (i + t) / (points.Count - 1f);
                    root = Vector3.Lerp(root, tip, 0.92f * behind);
                    float alpha = Color.a * (1f - age) * (1f - age) * (1f - 0.6f * behind);
                    vertices.Add(root);
                    vertices.Add(tip);
                    colors.Add(new Color(Color.r, Color.g, Color.b, alpha * baseAlpha));
                    colors.Add(new Color(Color.r, Color.g, Color.b, alpha));
                }
            }
            for (int v = 0; v + 3 < vertices.Count; v += 2)
            {
                triangles.Add(v);
                triangles.Add(v + 1);
                triangles.Add(v + 3);
                triangles.Add(v);
                triangles.Add(v + 3);
                triangles.Add(v + 2);
            }
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }
    }
}
