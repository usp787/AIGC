using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;

namespace AIGC.Editor
{
    // All positions are local to the generated decoration. No runtime mesh generation or colliders.
    internal sealed class AstraMesh
    {
        readonly List<Vector3> positions = new();
        readonly List<Vector2> uvs = new();
        readonly List<Color> colors = new();
        readonly List<int> indices = new();
        public Vector3 Position(int i) => positions[i];

        public int Point(Vector3 point, float u, float v, Color tint)
        {
            positions.Add(point);
            colors.Add(tint);
            uvs.Add(new Vector2(u,v));
            return positions.Count - 1;
        }

        public void Quad(int a, int b, int c, int d)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
            indices.Add(a); indices.Add(c); indices.Add(d);
        }

        // Stem attachment is offset vertically in the bough atlas.
        public void Bough(Vector3 basePoint, Vector3 end, float height, int cell, Color color)
        {
            float u = (cell % 2) * .5f, v = cell < 2 ? .5f : 0;
            float pivot = cell == 3 ? .54f : .59f;
            Vector3 rise = Vector3.up * height;
            Vector3 foot = basePoint - rise * pivot, tip = end - rise * pivot;
            int i = Point(foot, u+.002f,v+.006f,color*.62f);
            Point(foot+rise,u+.002f,v+.494f,color);
            Point(tip+rise,u+.498f,v+.494f,color);
            Point(tip,u+.498f,v+.006f,color*.75f);
            Quad(i,i+1,i+2,i+3);
        }

        public void Limb(Vector3 a, Vector3 b, float radius, float tipRadius, int sides, Color tint)
        {
            var axis = (b-a).normalized;
            var tangent = Vector3.Cross(axis, Vector3.forward).normalized;
            var bitangent = Vector3.Cross(axis,tangent);
            int first = positions.Count;
            for (int j=0; j<sides; ++j)
            {
                float angle = j * 2f * Mathf.PI / sides;
                Vector3 dir = tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle);
                Point(a+dir*radius,0,0,tint);
                Point(b+dir*tipRadius,0,1,tint);
                int k = first+j*2, next = first+((j+1)%sides)*2;
                Quad(k,next,next+1,k+1);
            }
        }

        public MeshRenderer Save(Transform parent, string name, Material material, bool shadows=true, string folder=null)
        {
            var path = $"{folder ?? AstraForest.Output}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh,path);
            }
            mesh.Clear();
            mesh.SetVertices(positions);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
            var part = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            part.transform.SetParent(parent,false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return renderer;
        }
    }
}
