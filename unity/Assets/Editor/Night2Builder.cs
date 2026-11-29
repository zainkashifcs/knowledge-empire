// Night-2 additions, built WITHOUT PlaceholderBuilder.BuildAll (this branch is shared, and BuildAll
// regenerates every prefab, material, font and the scene). Each entry creates only its own new assets and
// makes targeted, additive edits to PlaceholderSet.asset and Map.unity.
// Menu: Knowledge Empire > Night 2 > Build World Fog.
// CLI:  unity command script eval --project-path unity -- --code 'return KnowledgeEmpire.EditorTools.Night2Builder.BuildFog();' --timeout 120000
using System.Linq;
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

        // Props and life: one prefab per PropKind from the kit (night-2 models copied in from ArtSource/night2;
        // the first kit's trees and rocks reuse their existing materials), the lighthouse lamp glowing, a
        // code-drawn bird, cloud shadows and chimney smoke. Touches only new assets and new PlaceholderSet fields.
        // Menu: Knowledge Empire > Night 2 > Build Props.
        // CLI: unity command script eval --project-path unity -- --code 'return KnowledgeEmpire.EditorTools.Night2Builder.BuildProps();' --timeout 180000
        [MenuItem("Knowledge Empire/Night 2/Build Props")]
        public static void BuildPropsFromMenu() => Debug.Log(BuildProps());

        public static string BuildProps()
        {
            var kinds = new (string Model, float Scale, bool TwoSided)[]
            {
                ("tree_conifer", 0.95f, false), ("tree_round", 0.95f, false), ("tree_birch", 1f, false), ("tree_palm", 1f, true),
                ("tree_dead", 1f, false), ("rock_small", 1.1f, false), ("rock_large", 0.75f, false), ("rock_snowy", 1f, false),
                ("bush", 1f, false), ("flowers_patch", 1f, true), ("reeds", 1f, true), ("cactus", 1f, false),
                ("field_crops", 1f, false), ("fence_segment", 1f, false), ("tent_small", 1f, false), ("well", 1f, false),
                ("windmill", 1f, false), ("lighthouse", 0.9f, false), ("boat_small", 1.6f, false), ("ruin_pillar", 1f, false), ("ruin_arch", 1f, false),
            };
            var prefabs = new GameObject[kinds.Length];
            for (var k = 0; k < kinds.Length; k++)
            {
                var (model, scale, twoSided) = kinds[k];
                if (System.IO.File.Exists("ArtSource/night2/" + model + ".fbx")) CopyKitModel(model);
                var root = new GameObject("Prop" + (KnowledgeEmpire.Core.PropKind)k);
                var body = new GameObject("Body").transform;
                body.SetParent(root.transform, false);
                PlaceholderKit.Model(model, body, KitMaterial(model, twoSided), Vector3.zero, scale);
                if (model == "windmill")
                {
                    CopyKitModel("windmill_sails");
                    var sails = PlaceholderKit.Model("windmill_sails", body, KitMaterial("windmill_sails", false), new Vector3(0f, 1.0f, -0.28f) * scale, scale);
                    sails.name = "Sails";
                }
                prefabs[k] = PlaceholderPrefabs.Save<GameObject>(root);
            }

            var bird = new PixelCanvas(9, 5);
            var ink = PixelCanvas.Hex("2a2a33");
            bird.Line(0, 1, 2, 3, ink); bird.Line(2, 3, 4, 2, ink); bird.Line(4, 2, 6, 3, ink); bird.Line(6, 3, 8, 1, ink);
            var birdMaterial = PlaceholderMaterials.Unlit("life-bird", bird.Save("Assets/Placeholders/Textures/life-bird.png", repeat: false), Color.white, transparent: false);
            var birdRoot = new GameObject("Bird");
            PlaceholderPrefabs.Part("Sprite", PrimitiveType.Quad, birdRoot.transform, Vector3.zero, new Vector3(0.36f, 0.2f, 1f), birdMaterial, shadows: false);
            birdRoot.AddComponent<FaceCamera>();
            var birdPrefab = PlaceholderPrefabs.Save<GameObject>(birdRoot);

            var clouds = PlaceholderMaterials.Unlit("life-cloud-shadow", CloudTexture(), new Color(0.05f, 0.06f, 0.12f, 0.22f), transparent: true, queueOffset: -35);
            clouds.mainTextureScale = new Vector2(0.06f, 0.06f);
            EditorUtility.SetDirty(clouds);
            var smoke = Smoke();

            var set = AssetDatabase.LoadAssetAtPath<PlaceholderSet>(PlaceholderBuilder.SetPath);
            var so = new SerializedObject(set);
            PlaceholderPrefabs.WireArray(set, "propKinds", prefabs);
            so.Update();
            so.FindProperty("bird").objectReferenceValue = birdPrefab;
            so.FindProperty("cloudShadow").objectReferenceValue = clouds;
            so.FindProperty("chimneySmoke").objectReferenceValue = smoke;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return $"Props: {prefabs.Length} kinds, bird, cloud shadows, chimney smoke; PlaceholderSet updated.";
        }

        // Read aloud: the talking cue, a small white speech mark with three dots, shown above the scholar from code
        // (the scholar prefabs are not touched). Menu: Knowledge Empire > Night 2 > Build Talking Cue.
        // CLI: unity command script eval --project-path <unity> -- --code 'return KnowledgeEmpire.EditorTools.Night2Builder.BuildTalkingCue();' --timeout 120000
        [MenuItem("Knowledge Empire/Night 2/Build Talking Cue")]
        public static void BuildTalkingCueFromMenu() => Debug.Log(BuildTalkingCue());

        public static string BuildTalkingCue()
        {
            var white = PlaceholderMaterials.Lit("talk-bubble", null, new Color(0.98f, 0.97f, 0.93f), emission: new Color(0.35f, 0.35f, 0.32f));
            var ink = PlaceholderMaterials.Lit("talk-ink", null, new Color(0.12f, 0.16f, 0.24f));
            var root = new GameObject("TalkingCue");
            PlaceholderPrefabs.Part("Bubble", PrimitiveType.Sphere, root.transform, Vector3.zero, new Vector3(0.42f, 0.28f, 0.08f), white, shadows: false);
            PlaceholderPrefabs.Part("Tail", PrimitiveType.Cube, root.transform, new Vector3(-0.1f, -0.15f, 0f), new Vector3(0.08f, 0.1f, 0.06f), white, shadows: false, euler: new Vector3(0f, 0f, 35f));
            foreach (var x in new[] { -0.1f, 0f, 0.1f })
                PlaceholderPrefabs.Part("Dot", PrimitiveType.Sphere, root.transform, new Vector3(x, 0f, -0.045f), new Vector3(0.05f, 0.05f, 0.02f), ink, shadows: false);
            var prefab = PlaceholderPrefabs.Save<GameObject>(root);
            var set = AssetDatabase.LoadAssetAtPath<PlaceholderSet>(PlaceholderBuilder.SetPath);
            var so = new SerializedObject(set);
            so.FindProperty("talkingCue").objectReferenceValue = prefab;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return "Talking cue: speech mark prefab; PlaceholderSet updated.";
        }

        // Region decoration: points the PlaceholderSet at the existing Signpost prefab for the link roads' border
        // signposts. Makes no asset; landmarks are built at run time from the kit prefabs already in the set.
        // CLI: unity command script eval --project-path <unity> -- --code 'return KnowledgeEmpire.EditorTools.Night2Builder.BuildRegionDecor();' --timeout 120000
        [MenuItem("Knowledge Empire/Night 2/Build Region Decor")]
        public static void BuildRegionDecorFromMenu() => Debug.Log(BuildRegionDecor());

        public static string BuildRegionDecor()
        {
            var signpost = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Placeholders/Prefabs/Signpost.prefab");
            if (signpost == null) return "Region decor: Signpost.prefab not found; nothing changed.";
            var set = AssetDatabase.LoadAssetAtPath<PlaceholderSet>(PlaceholderBuilder.SetPath);
            var so = new SerializedObject(set);
            so.FindProperty("signpost").objectReferenceValue = signpost;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return "Region decor: PlaceholderSet.signpost set to the existing Signpost prefab.";
        }

        // Notes for the lecturer: a note pin (a small white card on a red pin), unlike the banner, the contested
        // marker and the revisit pennant. Menu: Knowledge Empire > Night 2 > Build Flag.
        // CLI: unity command script eval --project-path unity -- --code 'return KnowledgeEmpire.EditorTools.Night2Builder.BuildFlag();' --timeout 120000
        [MenuItem("Knowledge Empire/Night 2/Build Flag")]
        public static void BuildFlagFromMenu() => Debug.Log(BuildFlag());

        public static string BuildFlag()
        {
            var pin = PlaceholderMaterials.Lit("note-pin", null, new Color(0.78f, 0.16f, 0.14f));
            var card = PlaceholderMaterials.Lit("note-card", null, new Color(0.97f, 0.96f, 0.9f), emission: new Color(0.25f, 0.25f, 0.22f));
            var ink = PlaceholderMaterials.Lit("note-ink", null, new Color(0.15f, 0.2f, 0.3f));
            var root = new GameObject("NotePin");
            PlaceholderPrefabs.Part("Pin", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.025f, 0.25f, 0.025f), pin);
            PlaceholderPrefabs.Part("Head", PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.52f, 0f), new Vector3(0.09f, 0.09f, 0.09f), pin);
            PlaceholderPrefabs.Part("Card", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.36f, -0.02f), new Vector3(0.24f, 0.18f, 0.015f), card, euler: new Vector3(0f, 0f, -8f));
            foreach (var y in new[] { 0.4f, 0.36f, 0.32f })
                PlaceholderPrefabs.Part("Line", PrimitiveType.Cube, root.transform, new Vector3(0f, y, -0.03f), new Vector3(0.16f, 0.012f, 0.005f), ink, shadows: false, euler: new Vector3(0f, 0f, -8f));
            root.transform.localScale = Vector3.one * 1.7f; // big enough to read beside the contested marker
            var prefab = PlaceholderPrefabs.Save<GameObject>(root);
            var set = AssetDatabase.LoadAssetAtPath<PlaceholderSet>(PlaceholderBuilder.SetPath);
            var so = new SerializedObject(set);
            so.FindProperty("flagMarker").objectReferenceValue = prefab;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return "Flag: note pin prefab; PlaceholderSet updated.";
        }

        // Scroll UI: a 9-slice parchment body with a darker deckled edge and a wooden roller with end caps,
        // both drawn here. Touches no existing prefab: the panels apply the scroll at runtime from PlaceholderSet.
        // Menu: Knowledge Empire > Night 2 > Build Scroll.
        // CLI: unity command script eval --project-path unity -- --code 'return KnowledgeEmpire.EditorTools.Night2Builder.BuildScroll();' --timeout 120000
        [MenuItem("Knowledge Empire/Night 2/Build Scroll")]
        public static void BuildScrollFromMenu() => Debug.Log(BuildScroll());

        public static string BuildScroll()
        {
            // The body is nearly flat (+-1.5%), so text on it keeps the contrast measured against #F4EBD3.
            const int size = 32;
            var random = new System.Random(5);
            var body = PixelCanvas.Hex("f4ebd3");
            var parchment = new PixelCanvas(size, size);
            parchment.Fill((x, y) =>
            {
                var edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));
                var deckle = 2 + (HashOf(x, y) % 3);
                if (edge < 1) return new Color32(0, 0, 0, 0);
                if (edge < deckle) return Vary(PixelCanvas.Hex("c2a874"), random, 0.05f);
                if (edge < deckle + 2) return Vary(PixelCanvas.Hex("e3d4ad"), random, 0.03f);
                return Vary(body, random, 0.015f);
            });
            var parchmentSprite = parchment.SaveSprite("Assets/Placeholders/Textures/scroll-parchment.png", 8, 3f);

            var roller = new PixelCanvas(48, 13);
            var wood = new[] { "4a2e16", "6b4322", "8a5a30", "a8743f", "b98450", "a8743f", "9a6a38", "8a5a30", "7a4f2a", "6b4322", "5a3a1e", "4a2e16", "3a2412" };
            roller.Fill((x, y) =>
            {
                if (x < 6 || x > 41) return (x is 2 or 45) ? PixelCanvas.Hex("d9b25a") : PixelCanvas.Hex(y is 0 or 12 ? "2a1a0c" : "3a2414"); // end caps with a brass ring
                return Vary(PixelCanvas.Hex(wood[y]), random, 0.03f);
            });
            var rollerSprite = roller.SaveSprite("Assets/Placeholders/Textures/scroll-roller.png", 6, 2f);
            var rollerRoot = new GameObject("ScrollRoller", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var image = rollerRoot.GetComponent<UnityEngine.UI.Image>();
            image.sprite = rollerSprite;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.raycastTarget = false;
            var rollerPrefab = PlaceholderPrefabs.Save<GameObject>(rollerRoot);

            var set = AssetDatabase.LoadAssetAtPath<PlaceholderSet>(PlaceholderBuilder.SetPath);
            var so = new SerializedObject(set);
            so.FindProperty("scrollParchment").objectReferenceValue = parchmentSprite;
            so.FindProperty("scrollRoller").objectReferenceValue = rollerPrefab;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return "Scroll: parchment sprite, roller prefab; PlaceholderSet updated.";
        }

        private static int HashOf(int x, int y) => (int)(KnowledgeEmpire.Core.HexLayout.SeedOf($"{x},{y}") % 1000);

        // Tile upgrades: the night-2 kit's camp, village and town hall, a dock and a mine entrance (copied in from
        // ArtSource/night2), label icons for the three tiers, and the "ready to revisit" pennant. New assets and
        // new PlaceholderSet fields only. Menu: Knowledge Empire > Night 2 > Build Tiers.
        // CLI: unity command script eval --project-path unity -- --code 'return KnowledgeEmpire.EditorTools.Night2Builder.BuildTiers();' --timeout 180000
        [MenuItem("Knowledge Empire/Night 2/Build Tiers")]
        public static void BuildTiersFromMenu() => Debug.Log(BuildTiers());

        public static string BuildTiers()
        {
            GameObject Kit(string model, string name, float turn = 0f)
            {
                CopyKitModel(model);
                var root = new GameObject(name);
                var body = new GameObject("Body").transform;
                body.SetParent(root.transform, false);
                body.localRotation = Quaternion.Euler(0f, turn, 0f);
                PlaceholderKit.Model(model, body, KitMaterial(model, false), Vector3.zero, 1f);
                return PlaceholderPrefabs.Save<GameObject>(root);
            }
            var tiers = new[] { Kit("tier1_camp", "TierCamp"), Kit("tier2_village", "TierVillage"), Kit("tier3_town_hall", "TierTownHall") };
            var dock = Kit("dock_small", "Dock");
            var mine = Kit("mine_entrance", "MineEntrance", 180f); // its timber front came out facing away from the camera
            var icons = new[] { "camp", "village", "town-hall" }.Select((name, k) => PlaceholderMaterials.Overlay($"icon-tier-{name}", TierIcon(k), Color.white, 4001)).ToArray();

            var pole = PlaceholderMaterials.Lit("revisit-pole", null, new Color(0.45f, 0.3f, 0.18f));
            var cloth = PlaceholderMaterials.Lit("revisit-pennant", null, new Color(0.2f, 0.75f, 0.7f), twoSided: true, emission: new Color(0.1f, 0.35f, 0.32f));
            var marker = new GameObject("RevisitPennant");
            PlaceholderPrefabs.Part("Pole", PrimitiveType.Cylinder, marker.transform, new Vector3(0f, 0.32f, 0f), new Vector3(0.04f, 0.32f, 0.04f), pole);
            PlaceholderPrefabs.Part("Pennant", PrimitiveType.Cube, marker.transform, new Vector3(0.13f, 0.54f, 0f), new Vector3(0.24f, 0.15f, 0.02f), cloth);
            PlaceholderPrefabs.Part("Knob", PrimitiveType.Sphere, marker.transform, new Vector3(0f, 0.66f, 0f), new Vector3(0.07f, 0.07f, 0.07f), cloth);
            var pennant = PlaceholderPrefabs.Save<GameObject>(marker);

            var set = AssetDatabase.LoadAssetAtPath<PlaceholderSet>(PlaceholderBuilder.SetPath);
            PlaceholderPrefabs.WireArray(set, "tierBuildings", tiers);
            PlaceholderPrefabs.WireArray(set, "tierIcons", icons);
            var so = new SerializedObject(set);
            so.FindProperty("dock").objectReferenceValue = dock;
            so.FindProperty("mine").objectReferenceValue = mine;
            so.FindProperty("revisitMarker").objectReferenceValue = pennant;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return "Tiers: camp, village, town hall, dock, mine, three icons, revisit pennant; PlaceholderSet updated.";
        }

        // Tent, a pair of houses, a hall with a tower: different shapes, so the tiers never depend on colour.
        private static Texture2D TierIcon(int tier)
        {
            var c = new PixelCanvas(16, 16);
            var wall = PixelCanvas.Hex("f2e2b8");
            var roof = PixelCanvas.Hex("d9824a");
            // Row 0 is the top of the picture.
            switch (tier)
            {
                case 0:
                    for (var y = 3; y < 14; y++) c.Rect(8 - (y - 3) / 2, y, (y - 3) / 2 * 2 + 1, 1, wall);
                    c.Rect(7, 9, 2, 5, PixelCanvas.Hex("6a4a2a"));
                    break;
                case 1:
                    for (var k = 0; k < 4; k++) { c.Rect(3 - k, 5 + k, 2 + 2 * k, 1, roof); c.Rect(11 - k, 2 + k, 2 + 2 * k, 1, roof); }
                    c.Rect(1, 9, 6, 5, wall);
                    c.Rect(9, 6, 6, 8, wall);
                    break;
                default:
                    c.Rect(1, 5, 10, 2, roof);
                    c.Rect(1, 7, 10, 7, wall);
                    c.Rect(11, 0, 4, 1, roof);
                    c.Rect(11, 1, 4, 13, wall);
                    c.Rect(12, 3, 2, 2, PixelCanvas.Hex("2a2a33"));
                    break;
            }
            c.Outline(PixelCanvas.Hex("101010"));
            return c.Save($"Assets/Placeholders/Textures/icon-tier-{tier + 1}.png", repeat: false);
        }

        // The first kit's materials are reused as they are; night-2 models get their own, the lighthouse with its lamp glowing.
        private static Material KitMaterial(string model, bool twoSided)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(PlaceholderMaterials.Folder + "kit-" + model + ".mat");
            if (existing != null) return existing;
            var texture = PlaceholderKit.Texture(model);
            if (model == "lighthouse")
                return PlaceholderMaterials.Lit("kit-" + model, texture, Color.white, emission: new Color(2.6f, 2.0f, 1.0f), smoothness: 0.1f, emissionMap: GlowMask(model));
            return PlaceholderMaterials.Lit("kit-" + model, texture, Color.white, twoSided: twoSided, smoothness: 0.1f);
        }

        // White where the texture holds the lamp-pane colours #FFE08A or #FFF6C8, black elsewhere.
        private static Texture2D GlowMask(string model)
        {
            var source = new Texture2D(2, 2);
            source.LoadImage(System.IO.File.ReadAllBytes(KitImportSettings.Folder + model + ".png"));
            var canvas = new PixelCanvas(source.width, source.height);
            var px = source.GetPixels32();
            canvas.Fill((x, y) =>
            {
                var c = px[(source.height - 1 - y) * source.width + x];
                var lit = (c.r == 0xFF && c.g == 0xE0 && c.b == 0x8A) || (c.r == 0xFF && c.g == 0xF6 && c.b == 0xC8);
                return lit ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 255);
            });
            Object.DestroyImmediate(source);
            return canvas.Save($"Assets/Placeholders/Textures/{model}-emission.png", repeat: false);
        }

        // Tileable soft blobs: the alpha of the cloud shadows.
        private static Texture2D CloudTexture()
        {
            const int size = 64;
            var random = new System.Random(41);
            var blobs = Enumerable.Range(0, 7).Select(_ => (X: random.Next(size), Y: random.Next(size), R: 7 + random.Next(9))).ToArray();
            var canvas = new PixelCanvas(size, size);
            canvas.Fill((x, y) =>
            {
                var a = 0f;
                foreach (var b in blobs)
                {
                    var dx = Mathf.Min(Mathf.Abs(x - b.X), size - Mathf.Abs(x - b.X));
                    var dy = Mathf.Min(Mathf.Abs(y - b.Y), size - Mathf.Abs(y - b.Y));
                    a = Mathf.Max(a, 1f - Mathf.Sqrt(dx * dx + dy * dy) / b.R);
                }
                return new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a * 1.6f) * 255));
            });
            var texture = canvas.Save("Assets/Placeholders/Textures/life-clouds.png", repeat: true);
            var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/Placeholders/Textures/life-clouds.png");
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Placeholders/Textures/life-clouds.png");
        }

        // A thin grey plume rising from a chimney (attached by the tier upgrades).
        private static GameObject Smoke()
        {
            var puff = new PixelCanvas(16, 16);
            puff.Fill((x, y) => new Color32(235, 235, 235, (byte)(Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), new Vector2(7.5f, 7.5f)) / 7.5f) * 255)));
            var material = PlaceholderMaterials.Unlit("life-smoke", puff.Save("Assets/Placeholders/Textures/life-smoke.png", repeat: false), Color.white, transparent: true);
            var root = new GameObject("ChimneySmoke");
            root.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = root.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 2.6f;
            main.startSpeed = 0.22f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.18f);
            main.startColor = new Color(0.82f, 0.82f, 0.84f, 0.75f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 30;
            var emission = ps.emission;
            emission.rateOverTime = 3f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.03f;
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return PlaceholderPrefabs.Save<GameObject>(root);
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
