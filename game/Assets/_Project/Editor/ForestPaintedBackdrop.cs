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
        private const string RockTexPath = TextureDir + "/ForestRockNeon.png";
        private const string MossTexPath = TextureDir + "/ForestMossNeon.png";
        private const string BarkTexPath = TextureDir + "/ForestBarkNeon.png";
        private const string NeedlesTexPath = TextureDir + "/ForestNeedlesNeon.png";
        private const string SoilTexPath = TextureDir + "/ForestSoilNeon.png";
        private const string BackdropNodeName = "Painted backdrop (Neon)";

        [MenuItem("Tools/AIGC/Forest/Install Painted Backdrop (Neon)")]
        public static void Install()
        {
            ConfigureTexture(FarTexPath, alpha: false, repeat: false, maxSize: 2048);
            ConfigureTexture(PinesTexPath, alpha: true, repeat: false, maxSize: 2048);
            ConfigureTexture(DirtTexPath, alpha: false, repeat: true, maxSize: 1024);

            foreach (var baseTex in new[] { RockTexPath, MossTexPath, BarkTexPath, NeedlesTexPath, SoilTexPath })
            {
                ConfigureTexture(baseTex, alpha: false, repeat: true, maxSize: 1024);
                ConfigureNormalMap(NormalPath(baseTex), maxSize: 1024);
            }

            var farTex = LoadTexture(FarTexPath);
            var pinesTex = LoadTexture(PinesTexPath);
            var dirtTex = LoadTexture(DirtTexPath);

            var farMat = BackdropMaterial("BackdropFarNeon", farTex, new Color(0.96f, 0.98f, 1f, 1f), transparent: false);
            var pinesFarMat = BackdropMaterial("BackdropMidPinesFarNeon", pinesTex, new Color(0.62f, 0.72f, 0.80f, 0.78f), transparent: true);
            var pinesNearMat = BackdropMaterial("BackdropMidPinesNearNeon", pinesTex, new Color(0.46f, 0.54f, 0.60f, 0.94f), transparent: true);

            ApplyRoadDirtTexture(dirtTex);
            ApplyTriplanarPropTextures();
            BalanceMistMaterials();
            UpdateScene(farMat, pinesFarMat, pinesNearMat);

            Debug.Log("[AIGC] Installed Neon painted forest backdrop, prop textures and removed pitchers in ForestEncounter.");
        }

        private static string NormalPath(string basePath) => basePath.Replace(".png", "_Normal.png");

        private static void ConfigureNormalMap(string path, int maxSize)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter ??
                           throw new InvalidOperationException($"Missing normal map {path}. Run tools/pipeline/generate_forest_prop_textures_neon.py.");
            bool changed = false;
            if (importer.textureType != TextureImporterType.NormalMap) { importer.textureType = TextureImporterType.NormalMap; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Repeat) { importer.wrapMode = TextureWrapMode.Repeat; changed = true; }
            if (importer.maxTextureSize != maxSize) { importer.maxTextureSize = maxSize; changed = true; }
            if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
            if (importer.anisoLevel < 4) { importer.anisoLevel = 4; changed = true; }
            if (changed)
                importer.SaveAndReimport();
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

        private static void ApplyTriplanarPropTextures()
        {
            var shader = Shader.Find("AIGC/ForestTriplanarLit") ??
                         throw new InvalidOperationException("Missing AIGC/ForestTriplanarLit shader.");
            var rockTex = LoadTexture(RockTexPath);
            var rockNorm = LoadTexture(NormalPath(RockTexPath));
            var mossTex = LoadTexture(MossTexPath);
            var mossNorm = LoadTexture(NormalPath(MossTexPath));
            var barkTex = LoadTexture(BarkTexPath);
            var barkNorm = LoadTexture(NormalPath(BarkTexPath));
            var needlesTex = LoadTexture(NeedlesTexPath);
            var needlesNorm = LoadTexture(NormalPath(NeedlesTexPath));
            var soilTex = LoadTexture(SoilTexPath);
            var soilNorm = LoadTexture(NormalPath(SoilTexPath));

            void Apply(string matName, Texture2D albedo, Texture2D normal, float tiling, float bump, float smooth, Color tint)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/{matName}.mat");
                if (mat == null)
                    return;
                if (mat.shader != shader)
                    mat.shader = shader;
                mat.SetTexture("_BaseMap", albedo);
                mat.SetTexture("_BumpMap", normal);
                mat.SetColor("_BaseColor", tint);
                mat.SetFloat("_Tiling", tiling);
                mat.SetFloat("_BumpScale", bump);
                mat.SetFloat("_Smoothness", smooth);
                mat.SetFloat("_Metallic", 0f);
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssetIfDirty(mat);
            }

            // Rocks, masonry ledge and buried stones.
            Apply("Rock", rockTex, rockNorm, 0.36f, 0.9f, 0.14f, new Color(0.92f, 0.95f, 0.97f, 1f));
            Apply("RockShade", rockTex, rockNorm, 0.50f, 0.8f, 0.10f, new Color(0.46f, 0.45f, 0.44f, 1f));
            Apply("LedgeCore", rockTex, rockNorm, 0.36f, 0.8f, 0.10f, new Color(0.60f, 0.63f, 0.64f, 1f));
            // Moss slabs, bright ledge landing lip and grass tufts.
            Apply("Moss", mossTex, mossNorm, 0.55f, 0.85f, 0.08f, new Color(0.98f, 1.0f, 0.94f, 1f));
            Apply("MossLip", mossTex, mossNorm, 0.72f, 0.75f, 0.08f, new Color(1.18f, 1.20f, 0.94f, 1f));
            Apply("Grass", mossTex, mossNorm, 0.95f, 0.6f, 0.08f, new Color(1.06f, 1.12f, 0.90f, 1f));
            // Modeled pine trunks, dark foreground trunk, roots and pine canopies.
            Apply("Bark", barkTex, barkNorm, 0.34f, 1.0f, 0.08f, new Color(0.94f, 0.90f, 0.86f, 1f));
            Apply("BarkDark", barkTex, barkNorm, 0.30f, 0.9f, 0.08f, new Color(0.42f, 0.40f, 0.38f, 1f));
            Apply("Root", barkTex, barkNorm, 0.85f, 0.8f, 0.08f, new Color(0.92f, 0.88f, 0.82f, 1f));
            Apply("Needles", needlesTex, needlesNorm, 0.38f, 0.85f, 0.08f, new Color(0.94f, 0.98f, 0.94f, 1f));
            // Subterranean cut-face earth beneath the road.
            Apply("Soil", soilTex, soilNorm, 0.28f, 0.8f, 0.05f, new Color(0.92f, 0.90f, 0.88f, 1f));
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

            // Remove the hanging pitcher line and keep only the two framing mid-road pines (x ~ 16.8 and 23.2) and
            // edge framing pines (x <= -2 or x >= 39.5) so the painted mid-pines and moonlit valley stay open.
            var midTrees = scenery.Find("Mid trees");
            if (midTrees != null)
            {
                foreach (Transform child in midTrees)
                {
                    if (child.name == "Pitcher line")
                    {
                        child.gameObject.SetActive(false);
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
