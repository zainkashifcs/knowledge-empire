// TextMeshPro font assets for the two open-licence fonts in Assets/Fonts (see ASSETS.md):
// Pixelify Sans for tile titles and the caption title, Atkinson Hyperlegible for everything else.
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace KnowledgeEmpire.EditorTools
{
    internal static class FontAssets
    {
        public const string Pixel = "Assets/Fonts/PixelifySans/PixelifySans-VariableWeight.ttf";
        public const string Regular = "Assets/Fonts/AtkinsonHyperlegible/AtkinsonHyperlegible-Regular.ttf";
        public const string Bold = "Assets/Fonts/AtkinsonHyperlegible/AtkinsonHyperlegible-Bold.ttf";

        // ASCII, the punctuation and symbols campaigns use (curly quotes, dashes, the section sign, maths signs)
        // and common accented letters. Baked once into a static atlas, so play mode never rewrites the asset.
        private const string Characters =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "·•–—‘’“”…§°×÷±−≤≥€£" +
            "àáâäãåæçèéêëìíîïñòóôöõøœùúûüýÿßÀÁÂÄÃÅÆÇÈÉÊËÌÍÎÏÑÒÓÔÖÕØŒÙÚÛÜÝ";

        /// <summary>
        /// Rebuilds each font asset's atlas from the fixed character list and makes it static, so a player
        /// build renders the same glyphs and play mode never grows the atlas and dirties the asset.
        /// Returns the characters a font lacks (they fall back to TextMesh Pro's default font).
        /// </summary>
        public static string BakeStatic()
        {
            var report = "";
            foreach (var path in new[] { Pixel, Regular, Bold })
            {
                var asset = Get(path);
                asset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                asset.ClearFontAssetData(true);
                asset.TryAddCharacters(Characters, out var missing);
                asset.atlasPopulationMode = AtlasPopulationMode.Static;
                EditorUtility.SetDirty(asset);
                if (!string.IsNullOrEmpty(missing)) report += $"{asset.name} lacks {missing}. ";
            }
            AssetDatabase.SaveAssets();
            return report;
        }

        /// <summary>
        /// True once TextMeshPro's shaders are in the project. The first call imports Unity's
        /// "TMP Essential Resources" package (shipped inside com.unity.ugui) and returns false: the import
        /// finishes after this frame, so run the builder again.
        /// </summary>
        public static bool EnsureEssentials()
        {
            if (Shader.Find("TextMeshPro/Distance Field") != null) return true;
            var package = Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage");
            UnityEditor.AssetPackage.Package.Import(package, false);
            return false;
        }

        public static TMP_FontAsset Get(string fontPath)
        {
            var assetPath = Path.ChangeExtension(fontPath, null) + " SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null) return existing;
            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            var asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
            asset.name = Path.GetFileNameWithoutExtension(assetPath);
            AssetDatabase.CreateAsset(asset, assetPath);
            asset.atlasTextures[0].name = asset.name + " Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            asset.material.name = asset.name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            asset.TryAddCharacters(Characters, out _);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }
    }
}
