// Rebuilds every placeholder (textures, materials, meshes, prefabs, the PlaceholderSet), the font
// assets and the Map scene from code. Safe to run again at any time.
// Menu: Knowledge Empire > Rebuild Placeholders and Scene.
// CLI:  unity command script eval --project-path unity -- --code 'return KnowledgeEmpire.EditorTools.PlaceholderBuilder.BuildAll();' --timeout 300000
using KnowledgeEmpire.Game;
using UnityEditor;
using UnityEngine;

namespace KnowledgeEmpire.EditorTools
{
    public static class PlaceholderBuilder
    {
        public const string SetPath = "Assets/Placeholders/PlaceholderSet.asset";

        [MenuItem("Knowledge Empire/Rebuild Placeholders and Scene")]
        public static void BuildFromMenu() => Debug.Log(BuildAll());

        public static string BuildAll()
        {
            if (!FontAssets.EnsureEssentials()) return "Imported TMP Essential Resources; run the builder again once the import finishes.";
            var missingGlyphs = FontAssets.BakeStatic();
            var pixel = FontAssets.Get(FontAssets.Pixel);
            var regular = FontAssets.Get(FontAssets.Regular);
            var bold = FontAssets.Get(FontAssets.Bold);
            var look = PlaceholderLook.Build();
            var set = LoadOrCreateSet();
            set.tile = PlaceholderPrefabs.Tile(look);
            set.label = PlaceholderPrefabs.Label(look, pixel, bold);
            set.fog = PlaceholderPrefabs.Fog(look);
            set.banner = PlaceholderPrefabs.Banner(look);
            set.contestedMarker = PlaceholderPrefabs.ContestedMarker(look);
            set.tileLight = PlaceholderPrefabs.TileLight();
            set.rubble = PlaceholderPrefabs.Rubble(look);
            set.road = PlaceholderWorldPrefabs.Road(look);
            set.lampPost = PlaceholderWorldPrefabs.LampPost(look);
            set.scholar = PlaceholderWorldPrefabs.Scholar(look);
            set.blobShadow = PlaceholderWorldPrefabs.BlobShadow(look);
            set.selectionCursor = PlaceholderWorldPrefabs.Cursor(look);
            set.ground = PlaceholderWorldPrefabs.Ground(look);
            set.backdrop = PlaceholderWorldPrefabs.Backdrop(look);
            set.dust = PlaceholderWorldPrefabs.Dust(look);
            set.props = PlaceholderWorldPrefabs.Props(look);
            set.questionPanel = PanelPrefab.Build(pixel, regular, bold);
            set.rivalScholar = RivalPrefabs.Sprite();
            set.rivalBanner = RivalPrefabs.Banner();
            set.rivalBorder = RivalPrefabs.Border();
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            MapSceneBuilder.Build(SetPath);
            AssetDatabase.SaveAssets();
            return $"Built {set.props.Length + 19} prefabs, the PlaceholderSet and {MapSceneBuilder.ScenePath}. {missingGlyphs}";
        }

        private static PlaceholderSet LoadOrCreateSet()
        {
            var set = AssetDatabase.LoadAssetAtPath<PlaceholderSet>(SetPath);
            if (set != null) return set;
            set = ScriptableObject.CreateInstance<PlaceholderSet>();
            AssetDatabase.CreateAsset(set, SetPath);
            return set;
        }
    }
}
