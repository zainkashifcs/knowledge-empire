// The VS Rival placeholders: the rival's sprite, its banner (the kit banner mesh, recoloured) and its
// toothed rim, one prefab each, reached through PlaceholderSet.
using KnowledgeEmpire.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static KnowledgeEmpire.EditorTools.PlaceholderPrefabs;

namespace KnowledgeEmpire.EditorTools
{
    internal static class RivalPrefabs
    {
        public static Scholar Sprite()
        {
            var material = PlaceholderMaterials.Lit("rival-scholar", RivalArt.Sheet(PlaceholderArt.Folder + "rival-scholar.png"), Color.white, clip: true, twoSided: true);
            var root = new GameObject("RivalScholar");
            var sprite = Part("Sprite", PrimitiveType.Quad, root.transform, new Vector3(0f, 0.65f, 0f), new Vector3(1.3f * 32f / 48f, 1.3f, 1f), material);
            sprite.GetComponent<MeshRenderer>().receiveShadows = true;
            var scholar = root.AddComponent<Scholar>();
            Wire(scholar, "sprite", sprite.GetComponent<MeshRenderer>());
            return Save<Scholar>(root);
        }

        public static BannerRaise Banner()
        {
            var material = PlaceholderMaterials.Lit("kit-banner_pole-rival", RivalArt.Banner(PlaceholderKit.Texture("banner_pole")), Color.white, smoothness: 0.1f);
            var root = new GameObject("RivalBanner");
            var model = PlaceholderKit.Model("banner_pole", root.transform, material, Vector3.zero, 1.25f);
            var banner = root.AddComponent<BannerRaise>();
            Wire(banner, "riser", model.transform);
            Wire(banner, "cloth", model.transform);
            var so = new SerializedObject(banner);
            so.FindProperty("loweredY").floatValue = -1.9f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return Save<BannerRaise>(root);
        }

        public static GameObject Border()
        {
            var material = PlaceholderMaterials.Unlit("rival-border", RivalArt.Teeth(), Color.white, transparent: false);
            var root = new GameObject("RivalBorder");
            var ring = new GameObject("Ring", typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(root.transform, false);
            // Just above the tile top and any cap, round the rim.
            ring.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            ring.GetComponent<MeshFilter>().sharedMesh = PlaceholderMeshes.HexRing("rival-rim", 0.86f * TileRadius, 1.08f * TileRadius, 4f);
            var renderer = ring.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return Save<GameObject>(root);
        }
    }
}
