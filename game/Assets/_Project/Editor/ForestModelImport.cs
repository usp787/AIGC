using UnityEditor;

namespace AIGC.Editor
{
    /// <summary>
    /// First-import defaults for the Blender blockout models in Forest/Models: metre scale, Unity axes baked into
    /// the meshes, no animation, cameras, lights or colliders. Later imports keep whatever the .meta records.
    /// </summary>
    public sealed class ForestModelImport : AssetPostprocessor
    {
        public const string Folder = "Assets/_Project/Forest/Models/";

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder) || !assetImporter.importSettingsMissing)
                return;
            var importer = (ModelImporter)assetImporter;
            Configure(importer);
        }

        public static void Configure(ModelImporter importer)
        {
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.preserveHierarchy = true;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.addCollider = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importNormals = ModelImporterNormals.Import;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }
    }
}
