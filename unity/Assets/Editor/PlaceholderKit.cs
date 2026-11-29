// The Blender placeholder kit (Assets/Placeholders/Models, source unity/ArtSource/placeholders.blend):
// one URP/Lit material per model with its own PNG, and helpers that place a model inside a prefab.
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace KnowledgeEmpire.EditorTools
{
    internal static class PlaceholderKit
    {
        private const string Folder = KitImportSettings.Folder;

        public static Texture2D Texture(string model) => AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + model + ".png");

        public static Material Material(string model, Color? emission = null, Texture2D? emissionMap = null) =>
            PlaceholderMaterials.Lit("kit-" + model, Texture(model), Color.white, emission: emission, smoothness: 0.1f, emissionMap: emissionMap);

        /// <summary>A copy of the model under `parent`, every renderer using `material`, casting shadows.</summary>
        public static GameObject Model(string model, Transform parent, Material material, Vector3 position, float scale)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + model + ".fbx");
            var go = Object.Instantiate(asset, parent);
            go.name = model;
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * scale;
            foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.sharedMaterials = System.Array.ConvertAll(renderer.sharedMaterials, _ => material);
                renderer.shadowCastingMode = ShadowCastingMode.On;
            }
            return go;
        }

        public static Mesh Mesh(string model) => AssetDatabase.LoadAssetAtPath<GameObject>(Folder + model + ".fbx").GetComponentInChildren<MeshFilter>().sharedMesh;

        /// <summary>Black except the lit lantern panes, which the modeller put in the top-right quarter of the lamp's PNG.</summary>
        public static Texture2D LampEmissionMask()
        {
            var source = Texture("lamp_post");
            var canvas = new PixelCanvas(source.width, source.height);
            var pixels = source.GetPixels32();
            for (var y = 0; y < source.height; y++)
                for (var x = 0; x < source.width; x++)
                {
                    // GetPixels32 rows run bottom-up; the canvas runs top-down.
                    var lit = x >= source.width / 2 && y >= source.height / 2;
                    canvas.Set(x, source.height - 1 - y, lit ? pixels[y * source.width + x] : new Color32(0, 0, 0, 255));
                }
            return canvas.Save(Path.Combine(PlaceholderArt.Folder, "lamp-post-emission.png").Replace('\\', '/'), repeat: false);
        }
    }
}
