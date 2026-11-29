// One prefab per thing, built from primitives, generated meshes and the placeholder materials.
using System.Linq;
using KnowledgeEmpire.Game;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace KnowledgeEmpire.EditorTools
{
    internal static class PlaceholderPrefabs
    {
        public const string Folder = "Assets/Placeholders/Prefabs/";
        public const float TileRadius = 1.05f;
        public const float TileHeight = 0.35f;

        public static void Wire(Object target, string field, Object? value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void WireArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var array = so.FindProperty(field);
            array.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static GameObject Part(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material,
            bool shadows = true, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler ?? Vector3.zero;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off;
            return go;
        }

        public static T Save<T>(GameObject root) where T : Object
        {
            System.IO.Directory.CreateDirectory(Folder);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + root.name + ".prefab");
            Object.DestroyImmediate(root);
            return typeof(T) == typeof(GameObject) ? (prefab as T)! : prefab.GetComponent(typeof(T)) as T ?? throw new System.InvalidOperationException(root.name);
        }

        public static HexTile Tile(PlaceholderLook look)
        {
            // The kit tile has its top at 0 and radius 1; it is raised to TileHeight and widened to TileRadius.
            var root = new GameObject("HexTile");
            var baseMaterial = PlaceholderKit.Material("hex_tile_base");
            var cap = PlaceholderMeshes.HexPrism("hex-cap", 0.97f, 0.035f, 16f / 32f);
            var offset = new Vector3(0f, TileHeight, 0f);
            GameObject Look(string name, Material? capMaterial, bool clearedTop)
            {
                var holder = new GameObject(name).transform;
                holder.SetParent(root.transform, false);
                var tileBase = PlaceholderKit.Model("hex_tile_base", holder, baseMaterial, offset, TileRadius);
                if (clearedTop) PlaceholderKit.Model("hex_tile_cleared_top", tileBase.transform, PlaceholderKit.Material("hex_tile_cleared_top"), Vector3.zero, 1f);
                if (capMaterial != null)
                {
                    var capGo = new GameObject("Cap", typeof(MeshFilter), typeof(MeshRenderer));
                    capGo.transform.SetParent(tileBase.transform, false);
                    capGo.GetComponent<MeshFilter>().sharedMesh = cap;
                    capGo.GetComponent<MeshRenderer>().sharedMaterials = new[] { capMaterial, capMaterial };
                }
                return holder.gameObject;
            }
            var looks = new Object?[]
            {
                null,
                Look("Fogged", look.FogCap, false),
                Look("Open", null, false),
                Look("Contested", look.ContestedCap, false),
                Look("Cleared", null, true),
            };
            var collider = new GameObject("Collider", typeof(MeshCollider));
            collider.transform.SetParent(root.transform, false);
            collider.transform.localPosition = offset;
            collider.transform.localScale = Vector3.one * TileRadius;
            collider.GetComponent<MeshCollider>().sharedMesh = PlaceholderKit.Mesh("hex_tile_base");
            var tile = root.AddComponent<HexTile>();
            WireArray(tile, "looks", looks!);
            // The kit rubble slab has its top at 0: lift it to tile height so an unavailable tile reads as a broken tile.
            var so = new SerializedObject(tile);
            so.FindProperty("sunkHeight").floatValue = TileHeight;
            so.ApplyModifiedPropertiesWithoutUndo();
            return Save<HexTile>(root);
        }

        public static TileLabel Label(PlaceholderLook look, TMP_FontAsset pixel, TMP_FontAsset bold)
        {
            var root = new GameObject("TileLabel");
            var plate = Part("Plate", PrimitiveType.Quad, root.transform, new Vector3(0f, 1.22f, 0.03f), new Vector3(6f, 2.15f, 1f), look.Plate, shadows: false);
            var title = Text("Title", root.transform, pixel, 10f, new Vector3(0f, 1.85f, 0f), Color.white);
            var word = Text("State", root.transform, bold, 7.5f, new Vector3(0.45f, 0.62f, 0f), new Color(1f, 0.93f, 0.8f));
            var icon = Part("Icon", PrimitiveType.Quad, root.transform, new Vector3(-1.2f, 0.62f, 0f), new Vector3(0.75f, 0.75f, 1f), look.Icons[2], shadows: false);
            title.fontSharedMaterial = PlaceholderMaterials.OverlayText("label-title-text", pixel.material);
            word.fontSharedMaterial = PlaceholderMaterials.OverlayText("label-state-text", bold.material);
            var label = root.AddComponent<TileLabel>();
            Wire(label, "title", title);
            Wire(label, "stateWord", word);
            Wire(label, "icon", icon.GetComponent<MeshRenderer>());
            Wire(label, "plate", plate.transform);
            WireArray(label, "icons", look.Icons);
            return Save<TileLabel>(root);
        }

        private static TextMeshPro Text(string name, Transform parent, TMP_FontAsset font, float size, Vector3 position, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var text = go.AddComponent<TextMeshPro>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(40f, 2f);
            text.text = name;
            text.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return text;
        }

        public static FogVolume Fog(PlaceholderLook look)
        {
            var root = new GameObject("Fog");
            var offsets = new[] { new Vector3(-0.45f, 0.35f, 0.25f), new Vector3(0.4f, 0.45f, 0.35f), new Vector3(0f, 0.55f, 0.05f), new Vector3(0.1f, 0.3f, 0.55f), new Vector3(-0.3f, 0.6f, -0.05f) };
            var sizes = new[] { 1.2f, 1.1f, 1.35f, 1.0f, 0.95f };
            var puffs = offsets.Select((o, i) => Part($"Puff {i}", PrimitiveType.Quad, root.transform, o, Vector3.one * sizes[i], look.Cloud, shadows: false).transform).ToArray();
            var fog = root.AddComponent<FogVolume>();
            WireArray(fog, "puffs", puffs.Cast<Object>().ToArray());
            return Save<FogVolume>(root);
        }

        public static BannerRaise Banner(PlaceholderLook look)
        {
            // The kit's navy-and-gold banner, scaled up so it stands clear above its tile; it rises and flutters as one piece.
            var root = new GameObject("Banner");
            var model = PlaceholderKit.Model("banner_pole", root.transform, PlaceholderKit.Material("banner_pole"), Vector3.zero, 1.25f);
            var banner = root.AddComponent<BannerRaise>();
            Wire(banner, "riser", model.transform);
            Wire(banner, "cloth", model.transform);
            var so = new SerializedObject(banner);
            so.FindProperty("loweredY").floatValue = -1.9f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return Save<BannerRaise>(root);
        }

        public static GameObject ContestedMarker(PlaceholderLook look)
        {
            var root = new GameObject("ContestedMarker");
            PlaceholderKit.Model("contested_marker", root.transform, PlaceholderKit.Material("contested_marker"), Vector3.zero, 1.6f);
            return Save<GameObject>(root);
        }

        public static GameObject TileLight()
        {
            var root = new GameObject("TileLight");
            var light = root.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.72f, 0.42f);
            light.range = 2.6f;
            light.intensity = 3.2f;
            light.shadows = LightShadows.None;
            return Save<GameObject>(root);
        }

        public static GameObject Rubble(PlaceholderLook look)
        {
            var root = new GameObject("Rubble");
            PlaceholderKit.Model("hex_tile_rubble", root.transform, PlaceholderKit.Material("hex_tile_rubble"), Vector3.zero, TileRadius);
            return Save<GameObject>(root);
        }
    }
}
