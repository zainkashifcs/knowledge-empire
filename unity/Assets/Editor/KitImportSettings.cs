// Import settings for the Blender placeholder kit in Assets/Placeholders/Models, so any re-import
// gives the same result: models at true scale with no rig or animation, textures point-filtered.
using UnityEditor;
using UnityEngine;

namespace KnowledgeEmpire.EditorTools
{
    internal sealed class KitImportSettings : AssetPostprocessor
    {
        public const string Folder = "Assets/Placeholders/Models/";

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var model = (ModelImporter)assetImporter;
            model.globalScale = 1f;
            model.useFileScale = true; // "Convert Units"
            model.bakeAxisConversion = true;
            model.importNormals = ModelImporterNormals.Import;
            model.animationType = ModelImporterAnimationType.None;
            model.importAnimation = false;
            model.importCameras = false;
            model.importLights = false;
            model.importBlendShapes = false;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var texture = (TextureImporter)assetImporter;
            texture.textureType = TextureImporterType.Default;
            texture.filterMode = FilterMode.Point;
            texture.textureCompression = TextureImporterCompression.Uncompressed;
            texture.mipmapEnabled = false;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.sRGBTexture = true;
            texture.npotScale = TextureImporterNPOTScale.None;
            texture.isReadable = true; // the builder reads the lamp texture to make its emission mask
        }
    }
}
