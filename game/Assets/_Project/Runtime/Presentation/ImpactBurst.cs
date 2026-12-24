using System.Collections.Generic;
using UnityEngine;

namespace AIGC
{
    /// <summary>
    /// The spark where a strike lands: a short star of tapered shards with one long shard along the path of the blade. It
    /// is drawn flat toward the camera, like the smear of the blade, and gives no light. Presentation only.
    /// </summary>
    [DefaultExecutionOrder(150)]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class ImpactBurst : MonoBehaviour
    {
        private struct Spot
        {
            public Vector3 At;
            public float Direction, Size, Start;
            public Color Color;
            public int Seed;
        }

        private const float Life = 0.17f;
        private const int Shards = 7;
        /// <summary>Metres in front of the plane of the game, so the fighters do not cover it.</summary>
        private const float TowardCamera = 0.6f;

        private readonly List<Spot> spots = new();
        private readonly List<Vector3> vertices = new();
        private readonly List<Color> colors = new();
        private readonly List<int> triangles = new();
        private Mesh mesh;

        /// <summary>Number of sparks on screen.</summary>
        public int Count => spots.Count;
        /// <summary>Number of sparks since the start of the room.</summary>
        public int Total { get; private set; }

        public static ImpactBurst Create(Material material)
        {
            var burst = new GameObject("Impact burst", typeof(MeshFilter), typeof(MeshRenderer)).AddComponent<ImpactBurst>();
            var renderer = burst.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return burst;
        }

        private void Awake()
        {
            mesh = new Mesh { name = "Impact burst" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        private void OnDestroy() => Destroy(mesh);

        /// <summary>Shows a spark at a point. The direction of the long shard is in degrees from +X, counterclockwise.</summary>
        public void Spark(Vector2 point, float direction, float size, Color color)
        {
            color.a = 1f;
            spots.Add(new Spot
            {
                At = new Vector3(point.x, point.y, -TowardCamera), Direction = direction, Size = size, Start = Time.time, Color = color,
                Seed = Total++
            });
        }

        private void LateUpdate()
        {
            spots.RemoveAll(s => Time.time - s.Start > Life * s.Size);
            mesh.Clear();
            if (spots.Count == 0)
                return;
            vertices.Clear();
            colors.Clear();
            triangles.Clear();
            foreach (var spot in spots)
                Draw(spot);
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        private void Draw(in Spot spot)
        {
            float age = (Time.time - spot.Start) / (Life * spot.Size);
            // Full size within two frames, then the shards fly on and thin out.
            float grown = Mathf.Lerp(0.55f, 1f, RigMath.EaseOut(age / 0.2f));
            float width = 1f - RigMath.Ease((age - 0.3f) / 0.7f);
            float gap = 0.10f + 0.30f * RigMath.EaseOut(age);
            var random = new System.Random(977 * spot.Seed + 13);
            float turn = (float)random.NextDouble() * 360f / Shards;
            for (int i = 0; i < Shards; i++)
            {
                float angle = turn + (i + 0.5f * (float)random.NextDouble()) * 360f / Shards;
                float length = Mathf.Lerp(0.28f, 0.60f, (float)random.NextDouble());
                Shard(spot, angle, spot.Size * gap, spot.Size * (gap + length * grown), 0.036f * spot.Size * width);
            }
            // The path of the blade, longer on the far side.
            Shard(spot, spot.Direction, 0f, spot.Size * 1.05f * grown, 0.045f * spot.Size * width);
            Shard(spot, spot.Direction + 180f, 0f, spot.Size * 0.60f * grown, 0.045f * spot.Size * width);
        }

        /// <summary>A thin kite from one radius to another: pale in the middle, coloured at the ends.</summary>
        private void Shard(in Spot spot, float angle, float from, float to, float halfWidth)
        {
            // Thinner than about a pixel, a shard breaks up into dots.
            if (halfWidth < 0.004f)
                return;
            float r = angle * Mathf.Deg2Rad;
            var along = new Vector3(Mathf.Cos(r), Mathf.Sin(r), 0f);
            var across = new Vector3(-along.y, along.x, 0f) * halfWidth;
            Vector3 waist = spot.At + along * Mathf.Lerp(from, to, 0.3f);
            var pale = Color.Lerp(spot.Color, Color.white, 0.75f);
            int v = vertices.Count;
            vertices.Add(spot.At + along * from);
            vertices.Add(waist + across);
            vertices.Add(waist - across);
            vertices.Add(spot.At + along * to);
            colors.Add(pale);
            colors.Add(pale);
            colors.Add(pale);
            colors.Add(spot.Color);
            triangles.AddRange(new[] { v, v + 1, v + 2, v + 1, v + 3, v + 2 });
        }
    }
}
