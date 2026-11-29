// Draws the code-made placeholder textures and makes their materials. The modelled pieces (tiles,
// banner, marker, lamp, road, island, props) come from the Blender kit instead: see PlaceholderKit.
using System.Linq;
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.EditorTools
{
    internal sealed class PlaceholderLook
    {
        public Material FogCap = null!;
        public Material ContestedCap = null!;
        public Material Sea = null!;
        public Material Scholar = null!;
        public Material Cloud = null!;
        public Material Shadow = null!;
        public Material Cursor = null!;
        public Material Plate = null!;
        public Material Mote = null!;
        public Material[] Icons = new Material[5];

        public static PlaceholderLook Build()
        {
            var look = new PlaceholderLook();
            var white = Color.white;
            var states = new[] { HexState.unavailable, HexState.fogged, HexState.open, HexState.contested, HexState.cleared };
            look.FogCap = PlaceholderMaterials.Lit("tile-top-fogged", PlaceholderArt.FogTop(), white);
            look.ContestedCap = PlaceholderMaterials.Lit("tile-top-contested", PlaceholderArt.ContestedTop(), white);
            look.Sea = PlaceholderMaterials.Lit("sea", PlaceholderArt.Water(), white, smoothness: 0.55f);
            look.Scholar = PlaceholderMaterials.Lit("scholar", ScholarArt.Sheet(PlaceholderArt.Folder + "scholar.png"), white, clip: true, twoSided: true);
            look.Cloud = PlaceholderMaterials.Unlit("fog-cloud", PlaceholderArt.Cloud(), new Color(0.84f, 0.88f, 0.95f, 0.78f), transparent: true, queueOffset: -50);
            look.Shadow = PlaceholderMaterials.Unlit("blob-shadow", PlaceholderArt.BlobShadow(), white, transparent: true, queueOffset: -10);
            look.Cursor = PlaceholderMaterials.Unlit("selection-cursor", PlaceholderArt.Ring(), new Color(2.2f, 1.8f, 0.6f, 1f), transparent: true, queueOffset: -5);
            look.Plate = PlaceholderMaterials.Overlay("label-plate", null, new Color(0.07f, 0.06f, 0.05f, 0.58f), 3998);
            look.Mote = PlaceholderMaterials.Unlit("dust-mote", PlaceholderArt.Mote(), new Color(1f, 0.9f, 0.7f, 0.6f), transparent: true, additive: true);
            look.Icons = states.Select(s => PlaceholderMaterials.Overlay($"icon-{s}", PlaceholderArt.Icon(s), white, 4001)).ToArray();
            return look;
        }
    }
}
