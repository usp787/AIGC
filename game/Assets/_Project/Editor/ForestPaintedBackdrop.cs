using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AIGC.Editor
{
    /// <summary>
    /// Non-destructive editor pass that wires the Neon hand-painted forest backdrop layers and road dirt texture
    /// into the saved ForestEncounter scene. Keeps all gameplay objects, prefabs, camera settings and scene IDs
    /// intact; hides only the superseded low-poly far trees, plain sky quad and obstructive mid-tree cones while
    /// keeping the pitcher-supporting trunks and edge framing trees. Safe to run repeatedly.
    /// </summary>
    public static class ForestPaintedBackdrop
    {
        private const string ScenePath = ForestEncounterBuilder.ScenePath;
        private const string TextureDir = "Assets/_Project/Forest/Textures";
        private const string MaterialDir = "Assets/_Project/Forest/Materials";
        private const string FarTexPath = TextureDir + "/ForestBackdropFarNeon.png";
        private const string PinesTexPath = TextureDir + "/ForestBackdropMidPinesNeon.png";
        private const string DirtTexPath = TextureDir + "/ForestRoadDirtNeon.png";
        private const string BackdropNodeName = "Painted backdrop (Neon)";

        [MenuItem("Tools/AIGC/Forest/Install Painted Backdrop (Neon)")]
        public static void Install()
        {
            ConfigureTexture(FarTexPath, alpha: false, repeat: false, maxSize: 2048);
            ConfigureTexture(PinesTexPath, alpha: true, repeat: false, maxSize: 2048);
            ConfigureTexture(DirtTexPath, alpha: false, repeat: true, maxSize: 1024);

            var farTex = LoadTexture(FarTexPath);
            var pinesTex = LoadTexture(PinesTexPath);
            var dirtTex = LoadTexture(DirtTexPath);

            var farMat = BackdropMaterial("BackdropFarNeon", farTex, new Color(0.96f, 0.98f, 1f, 1f), transparent: false);
            var pinesFarMat = BackdropMaterial("BackdropMidPinesFarNeon", pinesTex, new Color(0.62f, 0.72f, 0.80f, 0.78f), transparent: true);
            var pinesNearMat = BackdropMaterial("BackdropMidPinesNearNeon", pinesTex, new Color(0.46f, 0.54f, 0.60f, 0.94f), transparent: true);

            ApplyRoadDirtTexture(dirtTex);
            BalanceMistMaterials();
            UpdateScene(farMat, pinesFarMat, pinesNearMat);

            Debug.Log("[AIGC] Installed Neon painted forest backdrop and road dirt texture in ForestEncounter.");
        }

        private static void ConfigureTexture(string path, bool alpha, bool repeat, int maxSize)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter ??
                           throw new InvalidOperationException($"Missing texture {path}. Run tools/pipeline/process_forest_backdrop_neon.py.");
            bool changed = false;
            void Set<T>(ref T field, T value)
            {
                if (!Equals(field, value))
                {
                    field = value;
                    changed = true;
                }
            }

            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
            if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
            var expectedAlpha = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            if (importer.alphaSource != expectedAlpha) { importer.alphaSource = expectedAlpha; changed = true; }
            if (importer.alphaIsTransparency != alpha) { importer.alphaIsTransparency = alpha; changed = true; }
            var expectedWrap = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            if (importer.wrapMode != expectedWrap) { importer.wrapMode = expectedWrap; changed = true; }
            if (importer.maxTextureSize != maxSize) { importer.maxTextureSize = maxSize; changed = true; }
            if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
            if (repeat && importer.anisoLevel < 4) { importer.anisoLevel = 4; changed = true; }
            if (changed)
                importer.SaveAndReimport();
        }

        private static Texture2D LoadTexture(string path) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>(path) ??
            throw new InvalidOperationException($"Could not load texture {path}.");

        private static Material BackdropMaterial(string name, Texture2D texture, Color tint, bool transparent)
        {
            string path = $"{MaterialDir}/{name}.mat";
            var shader = Shader.Find("AIGC/ForestBackdrop") ??
                         throw new InvalidOperationException("Missing AIGC/ForestBackdrop shader.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", tint);
            if (transparent)
            {
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                material.SetFloat("_SrcBlend", (float)BlendMode.One);
                material.SetFloat("_DstBlend", (float)BlendMode.Zero);
                material.SetFloat("_ZWrite", 1f);
                material.SetOverrideTag("RenderType", "Opaque");
                material.renderQueue = (int)RenderQueue.Geometry;
            }
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        private static void ApplyRoadDirtTexture(Texture2D dirtTex)
        {
            string path = $"{MaterialDir}/Dirt.mat";
            var dirt = AssetDatabase.LoadAssetAtPath<Material>(path) ??
                       throw new InvalidOperationException($"Missing {path}.");
            dirt.SetTexture("_BaseMap", dirtTex);
            // Road dirt block is 104 x 5.5 units; 26 x 1.4 tiling maps each tile to ~4 x 4 m with zero stretching.
            dirt.SetTextureScale("_BaseMap", new Vector2(26f, 1.4f));
            dirt.SetColor("_BaseColor", new Color(0.92f, 0.89f, 0.85f, 1f));
            dirt.SetFloat("_Smoothness", 0.06f);
            EditorUtility.SetDirty(dirt);
            AssetDatabase.SaveAssetIfDirty(dirt);
        }

        private static void BalanceMistMaterials()
        {
            // Lighten the uniform mist sheets so the painted moonlit sky, rays and mountain ridges stay clear,
            // while keeping soft ground mist to blend the painted tree bases cleanly behind the road.
            SetMist("MistNear", new Color(0.56f, 0.65f, 0.71f, 0.04f));
            SetMist("MistMid", new Color(0.56f, 0.65f, 0.71f, 0.08f));
            SetMist("MistFar", new Color(0.56f, 0.65f, 0.71f, 0.11f));
            SetMist("MistGround", new Color(0.64f, 0.72f, 0.78f, 0.42f));
        }

        private static void SetMist(string name, Color color)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/{name}.mat");
            if (mat == null)
                return;
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
        }

        private static void UpdateScene(Material farMat, Material pinesFarMat, Material pinesNearMat)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = GameObject.Find("ForestEncounter") ??
                       throw new InvalidOperationException("ForestEncounter root missing in scene.");
            var scenery = root.transform.Find("Scenery") ??
                          throw new InvalidOperationException("ForestEncounter/Scenery missing in scene.");

            // Non-destructively disable the 200 low-poly background cone pines, flat distant floor slab and plain sky.
            SetChildActive(scenery, "Far trees", false);
            var roadVisuals = scenery.Find("Road visuals");
            if (roadVisuals != null)
                SetChildActive(roadVisuals, "Forest floor", false);
            var atmosphere = scenery.Find("Atmosphere");
            if (atmosphere != null)
            {
                SetChildActive(atmosphere, "Sky", false);
                // Disable the hard-edged ground mist strips; the painted far backdrop already provides soft rolling
                // valley mist without horizontal seams behind the road.
                foreach (Transform child in atmosphere)
                {
                    if (child.name == "Ground mist")
                        child.gameObject.SetActive(false);
                }
            }

            // Keep only the pitcher-supporting pines (x ~ 16.8 and 23.2), the Pitcher line, and two quiet edge
            // framing pines (x <= -2 or x >= 39.5) so the painted mid-pines and moonlit valley open up cleanly.
            var midTrees = scenery.Find("Mid trees");
            if (midTrees != null)
            {
                foreach (Transform child in midTrees)
                {
                    if (child.name == "Pitcher line")
                    {
                        child.gameObject.SetActive(true);
                        continue;
                    }
                    float x = child.position.x;
                    bool keep = Mathf.Abs(x - 16.8f) < 0.3f || Mathf.Abs(x - 23.2f) < 0.3f || x <= -2f || x >= 39.5f;
                    child.gameObject.SetActive(keep);
                }
            }

            // Replace our dedicated backdrop container cleanly on repeated runs.
            var existing = scenery.Find(BackdropNodeName);
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var container = new GameObject(BackdropNodeName);
            container.transform.SetParent(scenery, false);
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");

            // Far moonlit sky, diagonal rays, layered mountain ridges and glowing mist horizon.
            // At Z = 78 the camera sees y in [-29.8, +20.1] on the road and up to +22 on the ledge; placing the
            // 116 x 54 backdrop at y = -3.0 keeps the moon and rays cleanly visible in the upper sky while the
            // pale mist band sits behind the combat lane.
            BackdropQuad("Far ridges", container.transform, quad, farMat,
                new Vector3(20f, -3.0f, 78f), new Vector3(116f, 54f, 1f));

            // Deeper mid-distance pine silhouettes between MistMid (21) and MistFar (40).
            BackdropQuad("Mid pines far L", container.transform, quad, pinesFarMat,
                new Vector3(-13f, 2.0f, 36f), new Vector3(-35f, 19.7f, 1f));
            BackdropQuad("Mid pines far C", container.transform, quad, pinesFarMat,
                new Vector3(20f, 1.4f, 36.2f), new Vector3(-35f, 19.7f, 1f));
            BackdropQuad("Mid pines far R", container.transform, quad, pinesFarMat,
                new Vector3(53f, 2.2f, 36f), new Vector3(-35f, 19.7f, 1f));

            // Nearer mid-distance pine silhouettes between MistNear (9.5) and MistMid (21).
            BackdropQuad("Mid pines near L", container.transform, quad, pinesNearMat,
                new Vector3(-6f, 1.8f, 17f), new Vector3(24f, 13.5f, 1f));
            BackdropQuad("Mid pines near C", container.transform, quad, pinesNearMat,
                new Vector3(17f, 1.5f, 17.2f), new Vector3(24f, 13.5f, 1f));
            BackdropQuad("Mid pines near R", container.transform, quad, pinesNearMat,
                new Vector3(40f, 1.9f, 17f), new Vector3(24f, 13.5f, 1f));

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException($"Failed to save {ScenePath}.");
        }

        private static void SetChildActive(Transform parent, string name, bool active)
        {
            var child = parent.Find(name);
            if (child != null)
                child.gameObject.SetActive(active);
        }

        private static void BackdropQuad(string name, Transform parent, Mesh quad, Material mat, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }
}
