// Brings the team's art in Assets/new_content into the game. The files there are read, never written:
// the two models become the scholar and the rival (head, neck and cone hat as modelled; the flat body is
// swapped for the Blender remodel in Placeholders/Models/newart_body.fbx), and their flat textures give the
// palettes and stroke patterns for the pixel textures drawn here (face, clothes, grass, sand, scroll).
// It edits only Scholar.prefab, RivalScholar.prefab, the grassland, forest, beach and scrub materials and the
// two scroll sprites, and creates assets named newart-*. PlaceholderSet and the scene are not touched.
// Menu: Knowledge Empire > New Content > Build.
// CLI: unity command script eval --project-path unity -- --code 'return KnowledgeEmpire.EditorTools.NewContentBuilder.Build();' --timeout 300000
using System;
using System.IO;
using System.Linq;
using KnowledgeEmpire.Game;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KnowledgeEmpire.EditorTools
{
    public static class NewContentBuilder
    {
        private const string Source = "Assets/new_content/";
        private static readonly string[] Images = { "grass", "sand", "head_texture", "lilguy_clothes", "rivalguy_clothes", "traffic_cone", "scroll_ui" };

        private static readonly string[] Parts = { "Torso", "ArmLeft", "ArmRight", "LegLeft", "LegRight" };

        private static readonly Color32 Ink = PixelCanvas.Hex("1b2836");
        private static readonly Color32 SoftInk = PixelCanvas.Hex("2f3a4a");
        private static readonly Color32 Gold = PixelCanvas.Hex("e8b848");
        private static readonly Color32 Leather = PixelCanvas.Hex("34221c");

        [MenuItem("Knowledge Empire/New Content/Build")]
        public static void BuildFromMenu() => Debug.Log(Build());

        public static string Build()
        {
            foreach (var image in Images) PixelImport(Source + image + ".png");
            var report = Characters() + Ground() + Scroll();
            AssetDatabase.SaveAssets();
            return report;
        }

        // ---- Characters ----

        private static string Characters()
        {
            var skin = Read("head_texture").Common(0);
            var body = BodyParts();
            var cone = ConeMesh(ModelMesh("lilguy", "Circle"));
            var coneMaterial = CharacterMaterial("newart-cone", Texture("traffic_cone"));
            var skinMaterial = CharacterMaterial("newart-skin", Texture("head_texture"));
            foreach (var (prefab, model, rival, trim, hair, height, armRest) in new[]
            {
                ("Scholar", "lilguy", false, Gold, PixelCanvas.Hex("3c261e"), 1.1f, 62f),
                // No hat, taller, arms raised and a headband: told apart from the scholar by outline alone.
                ("RivalScholar", "rivalguy", true, PixelCanvas.Hex("f2e6c8"), PixelCanvas.Hex("1e181c"), 1.25f, -28f),
            })
            {
                var folds = Read(model + "_clothes");
                var clothes = CharacterMaterial($"newart-{model}-clothes", ClothesTexture(model, folds, skin, trim));
                var head = CharacterMaterial($"newart-{model}-head", HeadTexture(model, skin, hair, rival ? folds.Common(0) : trim, rival));
                Character(prefab, model, body, rival ? null : cone, clothes, head, skinMaterial, coneMaterial, height, armRest);
            }
            return "Characters: Scholar and RivalScholar prefabs now hold the lilguy and rivalguy models. ";
        }

        private static void Character(string prefab, string model, (Mesh Mesh, Vector3 Hinge)[] body, Mesh? cone, Material clothes, Material head, Material skin,
            Material coneMaterial, float height, float armRest)
        {
            using var scope = new PrefabUtility.EditPrefabContentsScope(PlaceholderPrefabs.Folder + prefab + ".prefab");
            var root = scope.prefabContentsRoot;
            // The Scholar script still turns and re-frames its sprite quad, so the quad stays and draws nothing.
            var quad = root.transform.Find("Sprite");
            quad.GetComponent<MeshRenderer>().enabled = false;
            quad.GetComponent<MeshRenderer>().sharedMaterials = Array.Empty<Material>();
            quad.GetComponent<MeshFilter>().sharedMesh = null;
            var old = root.transform.Find("Model");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source + model + ".fbx");
            var feet = source.transform.Find("Cube.002").GetComponent<Renderer>().bounds.min.y;
            var crown = source.transform.Find("Cube").GetComponent<Renderer>().bounds.max.y;
            var scale = height / (crown - feet); // the hat comes on top of `height`
            var turn = new GameObject("Model").transform;
            turn.SetParent(root.transform, false);
            turn.localScale = Vector3.one * scale;
            turn.localPosition = new Vector3(0f, -feet * scale, 0f);
            var poses = Piece("Bob", turn, null, null);

            Piece("Head", poses, source.transform.Find("Cube"), head);
            Piece("Neck", poses, source.transform.Find("Cube.001"), skin);
            if (cone != null) Piece("Cone Hat", poses, source.transform.Find("Circle"), coneMaterial, cone);
            var torso = Piece("Torso", poses, source.transform.Find("Cube.002"), clothes, body[0].Mesh);
            var limbs = Enumerable.Range(1, 4).Select(i =>
            {
                var limb = Piece(Parts[i], torso, null, clothes, body[i].Mesh);
                limb.localPosition = body[i].Hinge;
                return limb;
            }).ToArray();

            var character = root.GetComponent<CharacterModel>();
            if (character == null) character = root.AddComponent<CharacterModel>();
            var so = new SerializedObject(character);
            so.FindProperty("turn").objectReferenceValue = turn;
            so.FindProperty("bob").objectReferenceValue = poses;
            so.FindProperty("armLeft").objectReferenceValue = limbs[0];
            so.FindProperty("armRight").objectReferenceValue = limbs[1];
            so.FindProperty("legLeft").objectReferenceValue = limbs[2];
            so.FindProperty("legRight").objectReferenceValue = limbs[3];
            so.FindProperty("armRest").floatValue = armRest;
            so.ApplyModifiedPropertiesWithoutUndo();
            // The prefab shows the resting pose (arms down), which is also the pose with Reduce motion on.
            limbs[0].localRotation = Quaternion.AngleAxis(-armRest, Vector3.up);
            limbs[1].localRotation = Quaternion.AngleAxis(armRest, Vector3.up);
        }

        /// <summary>A child placed like `like` (a part of the model); with a material it draws `mesh`, or `like`'s own mesh.</summary>
        private static Transform Piece(string name, Transform parent, Transform? like, Material? material, Mesh? mesh = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (like != null)
            {
                go.transform.localPosition = like.localPosition;
                go.transform.localRotation = like.localRotation;
                go.transform.localScale = like.localScale;
            }
            if (material == null) return go.transform;
            go.AddComponent<MeshFilter>().sharedMesh = mesh != null ? mesh : like!.GetComponent<MeshFilter>().sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        /// <summary>
        /// The body, remodelled in Blender with real volume (unity/NewArtSource/build_body.py) over the model's own flat
        /// one: five parts, each about its hinge, put in the old body's space (X across, Z up) with the front projected as UVs.
        /// </summary>
        private static (Mesh Mesh, Vector3 Hinge)[] BodyParts()
        {
            var flat = AssetDatabase.LoadAssetAtPath<GameObject>(Source + "lilguy.fbx").transform.Find("Cube.002");
            var bounds = flat.GetComponent<MeshFilter>().sharedMesh.bounds;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(KitImportSettings.Folder + "newart_body.fbx");
            var parts = Parts.Select(name =>
            {
                var part = model.transform.Find(name);
                var source = part.GetComponent<MeshFilter>().sharedMesh;
                var toBody = flat.worldToLocalMatrix * part.localToWorldMatrix;
                var hinge = toBody.MultiplyPoint3x4(Vector3.zero);
                var v = source.vertices.Select(p => toBody.MultiplyPoint3x4(p)).ToArray();
                var mesh = new Mesh();
                mesh.SetVertices(v.Select(p => p - hinge).ToArray());
                mesh.SetNormals(source.normals.Select(n => toBody.MultiplyVector(n).normalized).ToArray());
                mesh.SetUVs(0, v.Select(p => new Vector2((p.x - bounds.min.x) / bounds.size.x, (p.z - bounds.min.z) / bounds.size.z)).ToArray());
                mesh.SetTriangles(source.triangles, 0);
                mesh.RecalculateBounds();
                return (Mesh: mesh, Hinge: hinge);
            }).ToArray();
            // Left is the -X side whatever the file calls it: the walk turns each arm by its side.
            var ordered = parts.Take(1).Concat(parts.Skip(1).Take(2).OrderBy(p => p.Hinge.x)).Concat(parts.Skip(3).OrderBy(p => p.Hinge.x)).ToArray();
            if (Mathf.Abs(ordered[2].Hinge.x - 0.053f) > 0.005f || Mathf.Abs(ordered[4].Hinge.z + 0.115f) > 0.005f)
                throw new InvalidOperationException($"newart_body.fbx does not sit over the model's body: shoulder {ordered[2].Hinge}, hip {ordered[4].Hinge}.");
            return ordered.Select((p, i) => (SaveMesh("newart-body-" + Parts[i].ToLowerInvariant(), p.Mesh), p.Hinge)).ToArray();
        }

        /// <summary>The cone with UVs by height (the file's are all zero), so the texture's bands ring it.</summary>
        private static Mesh ConeMesh(Mesh source)
        {
            var top = source.bounds.max.z;
            var mesh = new Mesh();
            mesh.SetVertices(source.vertices);
            mesh.SetNormals(source.normals);
            mesh.SetUVs(0, source.vertices.Select(p => new Vector2(Mathf.Atan2(p.y, p.x) / (2f * Mathf.PI) + 0.5f, Mathf.Clamp(p.z / top, 0.01f, 0.99f))).ToArray());
            mesh.SetTriangles(source.triangles, 0);
            mesh.RecalculateBounds();
            return SaveMesh("newart-cone", mesh);
        }

        // 40x32, the body seen from the front: arms across the top four rows, torso in the middle, legs below.
        private static Texture2D ClothesTexture(string model, Image folds, Color32 skin, Color32 trim)
        {
            var (cloth, dark) = (folds.Common(0), folds.Common(1));
            var canvas = new PixelCanvas(40, 32);
            canvas.Fill((x, y) =>
            {
                var side = Mathf.Abs(x - 19.5f);
                if (y < 5 && side > 17f) return skin; // hands
                if (y < 5 && side > 16f) return trim; // cuffs
                if (y >= 29) return Leather; // shoes
                if (y >= 27) return trim; // hem
                if (side < 7f && y is 14 or 15) return side < 1.5f ? trim : Leather; // belt and buckle
                if (side + y < 3f) return Shade(skin, 0.85f); // neck
                if (side + y < 4.5f) return trim; // collar
                if (side < 1f && y is 7 or 10) return trim; // buttons
                // The clothes texture's own strokes, turned upright, are the folds.
                var fold = Same(folds.At((int)(y * 3.1f) % folds.Width, (int)(x * 2.5f) % folds.Height), dark);
                return Shade(fold ? dark : cloth, 1f - 0.004f * y);
            });
            return canvas.Save($"{PlaceholderArt.Folder}newart-{model}-clothes.png", repeat: false);
        }

        // 64x64 over the head cube's own UVs: 16 px a face. The scholar wears glasses; the rival scowls under a headband.
        private static Texture2D HeadTexture(string model, Color32 skin, Color32 hair, Color32 accent, bool rival)
        {
            var mesh = ModelMesh(model, "Cube");
            var half = mesh.bounds.extents.x;
            int Cell(float t) => Mathf.Clamp((int)((t / half * 0.5f + 0.5f) * 16f), 0, 15);
            var white = PixelCanvas.Hex("f6f1e4");
            var dark = PixelCanvas.Hex("1a1418");

            Color32 Face(int col, int row)
            {
                var c = col < 8 ? col : 15 - col; // mirrored: 0 at the cheek, 7 at the nose
                if (rival)
                {
                    if (row <= 3) return hair;
                    if (row <= 5) return accent;
                    if (row == 6 && c is 2 or 3 || row == 7 && c is 4 or 5) return hair; // brows, slanting in
                    if (row is 8 or 9 && c is >= 3 and <= 5) return c == 5 ? dark : white;
                    if (row == 12 && c >= 6 || row == 13 && c == 5) return dark; // frown
                }
                else
                {
                    if (row <= 2 || row == 3 && col % 3 != 1) return hair; // fringe
                    if (row is >= 6 and <= 10 && c is >= 2 and <= 6)
                    {
                        if (row is 6 or 10 || c is 2 or 6) return accent; // glasses
                        return c == 4 && row >= 8 ? dark : white;
                    }
                    if (row == 7 && c == 7) return accent; // bridge
                    if (row == 13 && c >= 6 || row == 12 && c == 5) return dark; // smile
                    if (row == 11 && c is 2 or 3) return Mix(skin, PixelCanvas.Hex("e0604a"), 0.35f); // cheeks
                }
                return row >= 14 ? Shade(skin, 0.88f) : skin;
            }

            var canvas = new PixelCanvas(64, 64);
            canvas.Fill((x, y) => skin);
            Bake(mesh, canvas, (p, n) =>
            {
                var (ax, ay, az) = (Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                if (az >= ax && az >= ay) return n.z > 0f ? hair : Shade(skin, 0.8f);
                var row = 15 - Cell(p.z);
                if (ay >= ax && n.y < 0f) return Face(Cell(p.x), row);
                var depth = ay >= ax ? 15 : Cell(p.y); // 0 at the face, 15 at the back of the head
                if (rival && row is 4 or 5) return accent;
                if (row < 4 + depth * 3 / 8) return hair;
                return row >= 14 ? Shade(skin, 0.88f) : skin;
            });
            return canvas.Save($"{PlaceholderArt.Folder}newart-{model}-head.png", repeat: false);
        }

        /// <summary>Paints every texel a triangle covers in UV space from its position and normal on the mesh.</summary>
        private static void Bake(Mesh mesh, PixelCanvas canvas, Func<Vector3, Vector3, Color32> paint)
        {
            var (v, n, uv, t) = (mesh.vertices, mesh.normals, mesh.uv, mesh.triangles);
            var size = new Vector2(canvas.Width, canvas.Height);
            float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
            for (var i = 0; i < t.Length; i += 3)
            {
                var (a, b, c) = (uv[t[i]] * size, uv[t[i + 1]] * size, uv[t[i + 2]] * size);
                var area = Cross(b - a, c - a);
                if (Mathf.Abs(area) < 1e-4f) continue;
                var normal = (n[t[i]] + n[t[i + 1]] + n[t[i + 2]]).normalized;
                for (var y = Mathf.FloorToInt(Mathf.Min(a.y, b.y, c.y)); y <= Mathf.Max(a.y, b.y, c.y); y++)
                    for (var x = Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x)); x <= Mathf.Max(a.x, b.x, c.x); x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        var (wa, wb) = (Cross(b - p, c - p) / area, Cross(c - p, a - p) / area);
                        var wc = 1f - wa - wb;
                        if (wa < -0.01f || wb < -0.01f || wc < -0.01f) continue;
                        canvas.Set(x, canvas.Height - 1 - y, paint(v[t[i]] * wa + v[t[i + 1]] * wb + v[t[i + 2]] * wc, normal));
                    }
            }
        }

        // ---- Ground ----

        private static string Ground()
        {
            var grass = Read("grass");
            var sand = Read("sand");
            var (green, blade) = (grass.Common(0), grass.Common(1));
            var (grain, crest) = (sand.Common(0), sand.Brightest());
            var meadow = Mix(PixelCanvas.Hex("6aa84f"), green, 0.3f);
            var tuft = Mix(meadow, blade, 0.45f);
            var wood = PixelCanvas.Hex("3f7a3a");
            // The grass file's long strokes, cut into short tufts so they tile; the sand file's ripples, at half size.
            bool Tuft(int x, int y) => Same(grass.At(x, y), blade) && Hash(x / 3, y / 5) % 3 == 0;
            bool Ripple(int x, int y) => Luminance(sand.At(x * 2, y * 2)) > Luminance(grain) + 0.03f;

            Terrain("grassland", "newart-grass", 31, (x, y, r) =>
                Tuft(x, y) ? Vary(tuft, r) : Tuft(x, y + 1) ? PixelCanvas.Hex("9ad06a") : r.NextDouble() < 0.04 ? PixelCanvas.Hex("8cc063") : Vary(meadow, r));
            Terrain("forest", "newart-forest", 34, (x, y, r) =>
                Tuft(x + 16, y + 16) ? Vary(Mix(wood, blade, 0.4f), r) : r.NextDouble() < 0.06 ? PixelCanvas.Hex("6b5a34") : r.NextDouble() < 0.1 ? PixelCanvas.Hex("2c5a2a") : Vary(wood, r));
            var beach = Mix(PixelCanvas.Hex("e6d39c"), grain, 0.35f);
            Terrain("beach", "newart-beach", 32, (x, y, r) =>
                Ripple(x, y) ? Mix(beach, crest, 0.7f) : Ripple(x, y - 1) ? Shade(beach, 0.9f) : r.NextDouble() < 0.05 ? PixelCanvas.Hex("c9b47a") : Vary(beach, r, 0.04f));
            var scrub = PixelCanvas.Hex("c8a96a");
            Terrain("scrub", "newart-scrub", 33, (x, y, r) =>
                Ripple(x, y) && Hash(x / 5, y / 3) % 2 == 0 ? Mix(scrub, crest, 0.4f)
                : r.NextDouble() < 0.1 ? PixelCanvas.Hex("8a7a3a") : r.NextDouble() < 0.04 ? PixelCanvas.Hex("6a8a3a") : Vary(scrub, r));
            return "Ground: the grassland, forest, beach and scrub materials now use newart-grass, -forest, -beach and -scrub. ";
        }

        private static void Terrain(string biome, string texture, int seed, Func<int, int, System.Random, Color32> paint)
        {
            var canvas = new PixelCanvas(32, 32); // the size of every other terrain texture, so the texels match
            var random = new System.Random(seed);
            canvas.Fill((x, y) => paint(x, y, random));
            PlaceholderMaterials.Lit("terrain-" + biome, canvas.Save($"{PlaceholderArt.Folder}{texture}.png", repeat: true), Color.white);
        }

        // ---- Scroll ----

        private static string Scroll()
        {
            var art = Read("scroll_ui");
            var (tan, tanLight, outline) = (art.Common(0), art.Common(1), art.Common(2));
            // Text sits on a lighter panel of the scroll's own tan: ink straight on the tan is only 5.5:1, hint ink 4.2:1.
            var panel = PixelCanvas.Hex("ebd5ac");
            var random = new System.Random(5);
            const int size = 32;
            var parchment = new PixelCanvas(size, size);
            parchment.Fill((x, y) =>
            {
                var edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y)) - (Hash(x / 2, y / 2) % 5 == 0 ? 1 : 0); // a nibbled rim
                if (edge < 0) return new Color32(0, 0, 0, 0);
                if (edge == 0) return outline;
                if (edge <= 2) return Hash(x, y) % 3 == 0 ? tanLight : tan;
                if (edge == 3) return Mix(tanLight, panel, 0.5f);
                return Vary(panel, random, 0.015f);
            });
            parchment.SaveSprite(PlaceholderArt.Folder + "scroll-parchment.png", 8, 3f);

            var rows = new[] { outline, Mix(tanLight, Color.white, 0.35f), tanLight, tanLight, tanLight, tan, tan, tan, tan, Shade(tan, 0.8f), Shade(tan, 0.8f), Shade(tan, 0.62f), outline };
            var roller = new PixelCanvas(48, rows.Length);
            roller.Fill((x, y) =>
            {
                if (x < 6 || x > 41) return x is 2 or 45 ? tanLight : x is 5 or 42 || y is 0 or 12 ? Shade(outline, 0.7f) : outline; // end knobs with a ring
                return Hash(x / 4, y) % 6 == 0 ? Shade(rows[y], 0.92f) : rows[y];
            });
            roller.SaveSprite(PlaceholderArt.Folder + "scroll-roller.png", 6, 2f);

            var worst = Shade(panel, 0.985f);
            var (body, hint) = (Contrast(Ink, worst), Contrast(SoftInk, worst));
            if (hint < 4.5f) throw new InvalidOperationException($"Scroll text contrast is {hint:F2}:1, below 4.5:1.");
            return $"Scroll: body ink {body:F1}:1 and hint ink {hint:F1}:1 on the panel (ink on the file's bare tan would be {Contrast(Ink, tan):F1}:1 and {Contrast(SoftInk, tan):F1}:1). ";
        }

        // ---- Helpers ----

        private sealed class Image
        {
            private readonly Color32[] _px;
            private readonly Color32[] _common;

            public Image(Texture2D texture)
            {
                (Width, Height, _px) = (texture.width, texture.height, texture.GetPixels32());
                _common = _px.Where(c => c.a == 255).GroupBy(c => (c.r, c.g, c.b)).OrderByDescending(g => g.Count()).Select(g => g.First()).ToArray();
            }

            public int Width { get; }
            public int Height { get; }

            /// <summary>The pixel at x, y counted from the top-left; both wrap.</summary>
            public Color32 At(int x, int y) => _px[(Height - 1 - (y % Height + Height) % Height) * Width + (x % Width + Width) % Width];

            /// <summary>The opaque colours, most used first.</summary>
            public Color32 Common(int rank) => _common[rank];

            public Color32 Brightest() => _common.OrderByDescending(Luminance).First();
        }

        private static Image Read(string name)
        {
            var texture = new Texture2D(2, 2);
            texture.LoadImage(File.ReadAllBytes(Source + name + ".png"));
            var image = new Image(texture);
            Object.DestroyImmediate(texture);
            return image;
        }

        private static Texture2D Texture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Source + name + ".png");

        private static Mesh ModelMesh(string model, string name) => AssetDatabase.LoadAllAssetsAtPath(Source + model + ".fbx").OfType<Mesh>().First(m => m.name == name);

        private static void PixelImport(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }

        /// <summary>A material with the character shader (sun and shadow in flat steps; see Character.shader).</summary>
        private static Material CharacterMaterial(string name, Texture2D texture)
        {
            var path = PlaceholderMaterials.Folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find("KnowledgeEmpire/Character")), path);
            material.shader = Shader.Find("KnowledgeEmpire/Character");
            material.SetTexture("_BaseMap", texture);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Mesh SaveMesh(string name, Mesh mesh)
        {
            var path = PlaceholderMeshes.Folder + name + ".asset";
            mesh.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            return existing;
        }

        private static int Hash(int x, int y) => ((x * 73856093) ^ (y * 19349663)) & 0x7fffffff;

        private static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

        private static Color32 Mix(Color32 a, Color32 b, float t) => Color32.Lerp(a, b, t);

        private static Color32 Shade(Color32 c, float k) =>
            new((byte)Mathf.Clamp(c.r * k, 0, 255), (byte)Mathf.Clamp(c.g * k, 0, 255), (byte)Mathf.Clamp(c.b * k, 0, 255), c.a);

        private static Color32 Vary(Color32 c, System.Random r, float amount = 0.06f) => Shade(c, 1f + ((float)r.NextDouble() * 2f - 1f) * amount);

        /// <summary>WCAG relative luminance.</summary>
        private static float Luminance(Color32 c)
        {
            float Linear(byte b) => b / 255f <= 0.04045f ? b / 255f / 12.92f : Mathf.Pow((b / 255f + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * Linear(c.r) + 0.7152f * Linear(c.g) + 0.0722f * Linear(c.b);
        }

        private static float Contrast(Color32 a, Color32 b)
        {
            var (la, lb) = (Luminance(a), Luminance(b));
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }
    }
}
