// Every prefab the map draws, in one asset. Game code never loads art by path or name: swap a
// prefab here (or point the scene at another PlaceholderSet) and nothing else changes.
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    [CreateAssetMenu(menuName = "Knowledge Empire/Placeholder Set")]
    public sealed class PlaceholderSet : ScriptableObject
    {
        [Header("Per tile")]
        public HexTile tile = null!;
        public TileLabel label = null!;
        public FogVolume fog = null!;
        public BannerRaise banner = null!;
        public GameObject contestedMarker = null!;
        public GameObject tileLight = null!;
        public GameObject rubble = null!;

        [Header("Between tiles")]
        public RoadView road = null!;
        public GameObject lampPost = null!;

        [Header("Characters and cursor")]
        public Scholar scholar = null!;
        public GameObject blobShadow = null!;
        public GameObject selectionCursor = null!;

        [Header("VS Rival (simulated rival)")]
        public Scholar rivalScholar = null!;
        public BannerRaise rivalBanner = null!;
        public GameObject rivalBorder = null!;

        [Header("Screens")]
        public QuestionPanel questionPanel = null!;

        [Header("Diorama")]
        public GameObject ground = null!;
        public GameObject backdrop = null!;
        public GameObject dust = null!;
        [Tooltip("The world-wide parchment fog plane. When empty, no world fog is drawn.")]
        public GameObject? worldFog;
        public GameObject[] props = new GameObject[0];

        [Header("Terrain")]
        [Tooltip("Top material for each Biome, in Biome order. When empty, the old island and sea are drawn instead of terrain.")]
        public Material[] terrainTops = new Material[0];
        [Tooltip("Cliff sides: rock and earth strata.")]
        public Material? terrainSides;
        [Tooltip("The animated sea and river surface.")]
        public Material? water;
        [Tooltip("The lighter band where the sea meets land.")]
        public Material? foam;
        [Tooltip("Laid where a road crosses the river, its length along local +Z.")]
        public GameObject? bridge;
    }
}
