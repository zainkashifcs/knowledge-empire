// The prefabs between and around the tiles: roads, lamps, the scholar, cursor, island, sea, dust, props.
using KnowledgeEmpire.Game;
using UnityEngine;
using UnityEngine.Rendering;
using static KnowledgeEmpire.EditorTools.PlaceholderPrefabs;

namespace KnowledgeEmpire.EditorTools
{
    internal static class PlaceholderWorldPrefabs
    {
        public static RoadView Road(PlaceholderLook look)
        {
            // The kit segment is 0.35 wide and 1 long, running toward +Z once its axes are baked on import; widened so it reads at the camera distance.
            var root = new GameObject("RoadSegment");
            var segment = new GameObject("Segment", typeof(MeshFilter), typeof(MeshRenderer));
            segment.transform.SetParent(root.transform, false);
            segment.transform.localScale = new Vector3(1.6f, 1f, 1f);
            segment.GetComponent<MeshFilter>().sharedMesh = PlaceholderKit.Mesh("road_segment");
            // Unlit: a dull, darker path, so the links always read; lit: the same stones glowing gold.
            var dark = PlaceholderMaterials.Lit("kit-road_segment", PlaceholderKit.Texture("road_segment"), new Color(0.6f, 0.56f, 0.52f), smoothness: 0.1f);
            var lit = PlaceholderMaterials.Lit("kit-road_segment-lit", PlaceholderKit.Texture("road_segment"), Color.white,
                emission: new Color(2.4f, 1.6f, 0.55f), smoothness: 0.1f, emissionFromTexture: true);
            var renderer = segment.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = dark;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var road = root.AddComponent<RoadView>();
            Wire(road, "strip", renderer);
            Wire(road, "dark", dark);
            Wire(road, "lit", lit);
            return Save<RoadView>(root);
        }

        public static GameObject LampPost(PlaceholderLook look)
        {
            var root = new GameObject("LampPost");
            var material = PlaceholderKit.Material("lamp_post", new Color(3.2f, 2.2f, 0.9f), PlaceholderKit.LampEmissionMask());
            PlaceholderKit.Model("lamp_post", root.transform, material, Vector3.zero, 0.85f);
            return Save<GameObject>(root);
        }

        public static Scholar Scholar(PlaceholderLook look)
        {
            var root = new GameObject("Scholar");
            // 32x48 pixels, 1.3 units tall so the glasses and satchel read at 1280x720; feet at the root.
            var sprite = Part("Sprite", PrimitiveType.Quad, root.transform, new Vector3(0f, 0.65f, 0f), new Vector3(1.3f * 32f / 48f, 1.3f, 1f), look.Scholar);
            sprite.GetComponent<MeshRenderer>().receiveShadows = true;
            var scholar = root.AddComponent<Scholar>();
            Wire(scholar, "sprite", sprite.GetComponent<MeshRenderer>());
            return Save<Scholar>(root);
        }

        public static GameObject BlobShadow(PlaceholderLook look)
        {
            var root = new GameObject("BlobShadow");
            Part("Shadow", PrimitiveType.Quad, root.transform, new Vector3(0f, 0.012f, 0f), new Vector3(0.8f, 0.52f, 1f), look.Shadow, shadows: false, euler: new Vector3(90f, 0f, 0f));
            return Save<GameObject>(root);
        }

        public static GameObject Cursor(PlaceholderLook look)
        {
            var root = new GameObject("SelectionCursor");
            Part("Ring", PrimitiveType.Quad, root.transform, Vector3.zero, Vector3.one * 2.75f, look.Cursor, shadows: false, euler: new Vector3(90f, 0f, 0f));
            root.AddComponent<Pulse>();
            return Save<GameObject>(root);
        }

        public static GameObject Ground(PlaceholderLook look)
        {
            // The kit island is 12.2 by 9 with its top at -0.6; scaled to hold a seven-concept map with a shore, top lifted to 0.
            const float scale = 1.55f;
            var root = new GameObject("Ground");
            PlaceholderKit.Model("table_island", root.transform, PlaceholderKit.Material("table_island"), new Vector3(0f, 0.6f * scale, 0f), scale);
            return Save<GameObject>(root);
        }

        public static GameObject Backdrop(PlaceholderLook look)
        {
            var root = new GameObject("Sea");
            var sea = new GameObject("Water", typeof(MeshFilter), typeof(MeshRenderer));
            sea.transform.SetParent(root.transform, false);
            sea.transform.localPosition = new Vector3(0f, -0.42f, 0f);
            sea.GetComponent<MeshFilter>().sharedMesh = PlaceholderMeshes.Plane(160f, 8f / 32f);
            sea.GetComponent<MeshRenderer>().sharedMaterial = look.Sea;
            sea.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return Save<GameObject>(root);
        }

        public static GameObject Dust(PlaceholderLook look)
        {
            var root = new GameObject("DustMotes");
            var system = root.AddComponent<ParticleSystem>();
            var main = system.main;
            main.startLifetime = 10f;
            main.startSpeed = 0.04f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            var emission = system.emission;
            emission.rateOverTime = 7f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(12f, 1.6f, 9f);
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.08f;
            noise.frequency = 0.2f;
            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = look.Mote;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return Save<GameObject>(root);
        }

        public static GameObject[] Props(PlaceholderLook look) => new[]
        {
            Prop("TreeConifer", "tree_conifer", 0.95f),
            Prop("TreeRound", "tree_round", 0.95f),
            Prop("RockSmall", "rock_small", 1.1f),
            Prop("RockLarge", "rock_large", 0.75f),
            Prop("Signpost", "signpost", 1.3f),
        };

        private static GameObject Prop(string name, string model, float scale)
        {
            var root = new GameObject(name);
            PlaceholderKit.Model(model, root.transform, PlaceholderKit.Material(model), Vector3.zero, scale);
            return Save<GameObject>(root);
        }
    }
}
