using UnityEditor;

namespace EndlessCrowd.EditorTools
{
    /// <summary>Import rules for the Blender environment and prop meshes in metres.</summary>
    public class ModelImportSettings : AssetPostprocessor
    {
        // Bump when the rules change so Unity reimports the models.
        public override uint GetVersion() => 2;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Game/")) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.importNormals = ModelImporterNormals.Import; // Blender exports per-face normals
            importer.importTangents = ModelImporterTangents.None;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            // Imported materials only carry the Blender material names; the content builder maps those names to
            // the game's palette material assets, and no prefab references the imported ones.
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            // The content builder reads these meshes at edit time (terrain heights, combined chunk dressing).
            importer.isReadable = assetPath.EndsWith("/MeadowEnvironment.fbx") || assetPath.EndsWith("/Props.fbx")
                                  || assetPath.EndsWith("/RedRockCanyonProps.fbx")
                                  || assetPath.EndsWith("/AutumnOrchardProps.fbx");
            importer.meshCompression = ModelImporterMeshCompression.Off;
        }
    }
}
