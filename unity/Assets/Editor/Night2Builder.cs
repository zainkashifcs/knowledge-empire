// Night-2 additions, built WITHOUT PlaceholderBuilder.BuildAll (this branch is shared, and BuildAll
// regenerates every prefab, material, font and the scene). Each entry creates only its own new assets and
// makes targeted, additive edits to PlaceholderSet.asset and Map.unity.
// Menu: Knowledge Empire > Night 2 > Build World Fog.
// CLI:  unity command script eval --project-path unity -- --code 'return KnowledgeEmpire.EditorTools.Night2Builder.BuildFog();' --timeout 120000
using KnowledgeEmpire.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KnowledgeEmpire.EditorTools
{
    public static class Night2Builder
    {
        private const string FogMaterialPath = "Assets/Placeholders/Materials/parchment-fog.mat";
        private const string GrainPath = "Assets/Placeholders/Textures/fog-grain.png";

        [MenuItem("Knowledge Empire/Night 2/Build World Fog")]
        public static void BuildFogFromMenu() => Debug.Log(BuildFog());

        public static string BuildFog()
        {
            var material = FogMaterial(Grain());
            var root = new GameObject("WorldFog");
            var plane = PlaceholderPrefabs.Part("Plane", PrimitiveType.Quad, root.transform, Vector3.zero, Vector3.one, material, shadows: false);
            plane.GetComponent<MeshRenderer>().receiveShadows = false;
            var prefab = PlaceholderPrefabs.Save<GameObject>(root);

            // PlaceholderSet: the new plane in, the old per-tile puffs out (their prefab stays on disk, unreferenced).
            var set = AssetDatabase.LoadAssetAtPath<PlaceholderSet>(PlaceholderBuilder.SetPath);
            var so = new SerializedObject(set);
            so.FindProperty("worldFog").objectReferenceValue = prefab;
            so.FindProperty("fog").objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();

            // Map.unity: add or update one object by name, then save.
            var scene = EditorSceneManager.OpenScene(MapSceneBuilder.ScenePath, OpenSceneMode.Single);
            var go = GameObject.Find("World Fog") ?? new GameObject("World Fog");
            var fog = go.GetComponent<WorldFog>() ?? go.AddComponent<WorldFog>();
            PlaceholderPrefabs.Wire(fog, "boot", Object.FindAnyObjectByType<Bootstrap>());
            PlaceholderPrefabs.Wire(fog, "map", Object.FindAnyObjectByType<MapView>());
            PlaceholderPrefabs.Wire(fog, "set", AssetDatabase.LoadAssetAtPath<PlaceholderSet>(PlaceholderBuilder.SetPath));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"World fog: {AssetDatabase.GetAssetPath(prefab)}, {FogMaterialPath}, {GrainPath}; PlaceholderSet and {MapSceneBuilder.ScenePath} updated.";
        }

        // Tileable value noise for the parchment grain and the burn edge, filtered smoothly.
        private static Texture2D Grain()
        {
            const int size = 128;
            var canvas = new PixelCanvas(size, size);
            var random = new System.Random(77);
            var octaves = new[] { 8, 16, 32 };
            var grids = System.Array.ConvertAll(octaves, n => { var g = new float[n * n]; for (var i = 0; i < g.Length; i++) g[i] = (float)random.NextDouble(); return g; });
            canvas.Fill((x, y) =>
            {
                var value = 0f;
                var weight = 0.55f;
                for (var o = 0; o < octaves.Length; o++)
                {
                    var n = octaves[o];
                    var fx = x * n / (float)size;
                    var fy = y * n / (float)size;
                    int x0 = (int)fx, y0 = (int)fy;
                    float tx = fx - x0, ty = fy - y0;
                    float At(int gx, int gy) => grids[o][(gy % n) * n + gx % n];
                    var top = Mathf.Lerp(At(x0, y0), At(x0 + 1, y0), Smooth(tx));
                    var bottom = Mathf.Lerp(At(x0, y0 + 1), At(x0 + 1, y0 + 1), Smooth(tx));
                    value += Mathf.Lerp(top, bottom, Smooth(ty)) * weight;
                    weight *= 0.55f;
                }
                var b = (byte)Mathf.Clamp(value / 0.9f * 255f, 0f, 255f);
                return new Color32(b, b, b, 255);
            });
            canvas.Save(GrainPath, repeat: true);
            var importer = (TextureImporter)AssetImporter.GetAtPath(GrainPath);
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(GrainPath);
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private static Material FogMaterial(Texture2D grain)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(FogMaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("KnowledgeEmpire/Parchment Fog"));
                AssetDatabase.CreateAsset(material, FogMaterialPath);
            }
            material.shader = Shader.Find("KnowledgeEmpire/Parchment Fog");
            material.SetTexture("_Noise", grain);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }
    }
}
