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

        // Terrain: 32 px point-filtered textures drawn here (no third-party files), one material per biome,
        // cliff strata, water, shore foam, and the kit's bridge_wood. Touches only its own new assets and the new
        // terrain fields of PlaceholderSet. Menu: Knowledge Empire > Night 2 > Build Terrain.
        // CLI: unity command script eval --project-path unity -- --code 'return KnowledgeEmpire.EditorTools.Night2Builder.BuildTerrain();' --timeout 120000
        [MenuItem("Knowledge Empire/Night 2/Build Terrain")]
        public static void BuildTerrainFromMenu() => Debug.Log(BuildTerrain());

        public static string BuildTerrain()
        {
            Color32 H(string hex) => PixelCanvas.Hex(hex);
            var tops = new[]
            {
                Lit("grassland", 21, (x, y, r) => Speck(r, 0.12) ? H("4f8a3c") : Speck(r, 0.05) ? H("8cc063") : Vary(H("6aa84f"), r)),
                Lit("forest", 22, (x, y, r) => Speck(r, 0.18) ? H("2c5a2a") : Speck(r, 0.06) ? H("6b5a34") : Vary(H("3f7a3a"), r)),
                Lit("hills", 23, (x, y, r) => Speck(r, 0.06) ? H("8a8478") : Speck(r, 0.12) ? H("6e7a3e") : Vary(H("98a058"), r)),
                Lit("mountain", 24, (x, y, r) => (x + 2 * y) % 11 == 0 ? H("4e4a46") : Speck(r, 0.1) ? H("948f88") : Vary(H("77726c"), r)),
                Lit("snow", 25, (x, y, r) => Speck(r, 0.08) ? H("c8d4e0") : Vary(H("eef2f5"), r, 0.03f)),
                Lit("scrub", 26, (x, y, r) => Speck(r, 0.1) ? H("8a7a3a") : Speck(r, 0.04) ? H("6a8a3a") : Vary(H("c8a96a"), r)),
                Lit("beach", 27, (x, y, r) => Speck(r, 0.08) ? H("c9b47a") : Vary(H("e6d39c"), r, 0.04f)),
                Lit("shallow", 28, (x, y, r) => Speck(r, 0.1) ? H("b8a77a") : Vary(H("d8c896"), r, 0.04f)),
                Lit("deep", 29, (x, y, r) => Vary(H("23404e"), r, 0.06f)),
            };
            var sides = Lit("strata", 30, (x, y, r) =>
            {
                var band = (y / 5) % 3;
                var colour = band == 0 ? H("7a5634") : band == 1 ? H("9a7048") : H("6e6a66");
                return y % 5 == 4 ? Vary(H("4a3a2a"), r) : Vary(colour, r);
            });
            var water = new Material(Shader.Find("KnowledgeEmpire/Terrain Water"));
            water.SetTexture("_Noise", AssetDatabase.LoadAssetAtPath<Texture2D>(GrainPath));
            water = SaveMaterial(water, "Assets/Placeholders/Materials/terrain-water.mat");
            var foam = PlaceholderMaterials.Unlit("terrain-foam", null, new Color(0.92f, 0.96f, 1f, 0.45f), transparent: true, queueOffset: -30);

            // The night-2 kit's wooden bridge (original work, ArtSource/night2), copied in; the source folder is never changed.
            CopyKitModel("bridge_wood");
            var root = new GameObject("Bridge");
            PlaceholderKit.Model("bridge_wood", root.transform, PlaceholderKit.Material("bridge_wood"), new Vector3(0f, 0.06f, 0f), 1.4f);
            var bridge = PlaceholderPrefabs.Save<GameObject>(root);

            var set = AssetDatabase.LoadAssetAtPath<PlaceholderSet>(PlaceholderBuilder.SetPath);
            var so = new SerializedObject(set);
            var array = so.FindProperty("terrainTops");
            array.arraySize = tops.Length;
            for (var i = 0; i < tops.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = tops[i];
            so.FindProperty("terrainSides").objectReferenceValue = sides;
            so.FindProperty("water").objectReferenceValue = water;
            so.FindProperty("foam").objectReferenceValue = foam;
            so.FindProperty("bridge").objectReferenceValue = bridge;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return $"Terrain: {tops.Length} biome materials, strata, water, foam, {AssetDatabase.GetAssetPath(bridge)}; PlaceholderSet updated.";
        }

        private static void CopyKitModel(string model)
        {
            foreach (var ext in new[] { ".png", ".fbx" })
            {
                var target = KitImportSettings.Folder + model + ext;
                System.IO.File.Copy("ArtSource/night2/" + model + ext, target, overwrite: true);
                AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceSynchronousImport);
            }
        }

        private static bool Speck(System.Random r, double chance) => r.NextDouble() < chance;

        private static Color32 Vary(Color32 c, System.Random r, float amount = 0.06f)
        {
            var k = 1f + ((float)r.NextDouble() * 2f - 1f) * amount;
            return new Color32((byte)Mathf.Clamp(c.r * k, 0, 255), (byte)Mathf.Clamp(c.g * k, 0, 255), (byte)Mathf.Clamp(c.b * k, 0, 255), 255);
        }

        private static Material Lit(string name, int seed, System.Func<int, int, System.Random, Color32> paint)
        {
            var canvas = new PixelCanvas(32, 32);
            var random = new System.Random(seed);
            canvas.Fill((x, y) => paint(x, y, random));
            var texture = canvas.Save($"Assets/Placeholders/Textures/terrain-{name}.png", repeat: true);
            return PlaceholderMaterials.Lit($"terrain-{name}", texture, Color.white);
        }

        private static Material SaveMaterial(Material fresh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(fresh, path);
                return fresh;
            }
            existing.shader = fresh.shader;
            existing.CopyPropertiesFromMaterial(fresh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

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
