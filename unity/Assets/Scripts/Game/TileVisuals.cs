// Everything drawn for one concept: the tile, its label, and the state pieces (fog, lamp light,
// contested marker, banner, rubble). Pieces are created from the PlaceholderSet when a state needs
// them and removed when it no longer does, so the picture always follows the derived state.
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    internal sealed class TileVisuals
    {
        private readonly PlaceholderSet _set;
        private GameObject? _light;
        private GameObject? _marker;
        private GameObject? _rubble;
        private FogVolume? _fog;
        private BannerRaise? _banner;
        private GameObject? _flag;

        public TileVisuals(PlaceholderSet set, Concept concept, HexTile tile, TileLabel label, float radius)
        {
            _set = set;
            Concept = concept;
            Tile = tile;
            Label = label;
            Radius = radius;
        }

        public Concept Concept { get; }
        public HexTile Tile { get; }
        public TileLabel Label { get; }
        public float Radius { get; }
        public HexState State { get; private set; } = (HexState)(-1);

        public Vector3 Centre => Tile.transform.position;

        /// <summary>Where the scholar stands: the back half of the top, so the label in front never hides them.</summary>
        public Vector3 StandPoint => Upgrade?.Current > Tier.none
            ? new(Centre.x + 0.5f * Radius, Tile.TopY, Centre.z - 0.25f * Radius) // beside the tier building, still behind the label
            : new(Centre.x + 0.2f * Radius, Tile.TopY, Centre.z + 0.3f * Radius);

        /// <summary>The tier building and its surroundings; null without terrain (the old flat island).</summary>
        public TileTier? Upgrade { get; set; }

        public void SetTier(Tier tier, bool animate)
        {
            if (Upgrade == null) return;
            Upgrade.Set(tier, animate);
            ShowLabel();
            PlaceBanner();
        }

        private void ShowLabel()
        {
            var tier = Upgrade?.Current ?? Tier.none;
            if (State == HexState.cleared && tier > Tier.none && _set.tierIcons.Length >= 3) Label.Set(Concept.Title, State, TierRules.Word(tier), _set.tierIcons[(int)tier - 1]);
            else Label.Set(Concept.Title, State);
        }

        public void SetState(HexState state, bool animate)
        {
            var was = State;
            State = state;
            Tile.SetState(state);
            ShowLabel();
            // The label hangs at the tile's front edge with its top at tile-top height, so the tile and its
            // building show above it. It draws over everything, so nothing in front can cover it.
            Label.transform.position = new Vector3(Centre.x, Tile.TopY - Label.TopHeight + 0.06f, Centre.z - Radius - 0.05f);
            SetFog(state == HexState.fogged, animate);
            _light = Toggle(_light, state == HexState.open, _set.tileLight, new Vector3(0f, 1.1f, 0f));
            _marker = Toggle(_marker, state == HexState.contested, _set.contestedMarker, new Vector3(-0.5f * Radius, 0f, 0.42f * Radius)); // back-left, clear of the scholar
            _rubble = Toggle(_rubble, state == HexState.unavailable, _set.rubble, Vector3.zero);
            SetBanner(state == HexState.cleared, animate && was != HexState.cleared);
        }

        private void SetFog(bool on, bool animate)
        {
            // The world-wide parchment (WorldFog) replaced the per-tile puffs: an empty fog slot draws none.
            if (on && _fog == null && _set.fog != null) _fog = Object.Instantiate(_set.fog, Centre + Vector3.up * Tile.TopY, Quaternion.identity, Tile.transform.parent);
            if (on || _fog == null) return;
            if (animate) _fog.Lift();
            else Object.Destroy(_fog.gameObject);
            _fog = null;
        }

        private void SetBanner(bool on, bool animate)
        {
            if (!on)
            {
                if (_banner != null) Object.Destroy(_banner.gameObject);
                _banner = null;
                return;
            }
            if (_banner != null) return;
            var at = new Vector3(Centre.x - 0.5f * Radius, Tile.TopY, Centre.z + 0.42f * Radius);
            _banner = Object.Instantiate(_set.banner, at, Quaternion.identity, Tile.transform.parent);
            _banner.Show(animate);
            PlaceBanner();
        }

        // On a town hall the banner flies small from the hall's mast instead of standing over the roof.
        private void PlaceBanner()
        {
            if (_banner == null) return;
            var mast = Upgrade?.MastTop;
            _banner.transform.position = mast ?? new Vector3(Centre.x - 0.5f * Radius, Tile.TopY, Centre.z + 0.42f * Radius);
            _banner.transform.localScale = Vector3.one * (mast == null ? 1f : 0.4f);
        }

        /// <summary>The note pin, front-left on the tile, while the concept has an escalation.</summary>
        public void SetFlag(bool on)
        {
            if (_set.flagMarker == null) return;
            _flag = Toggle(_flag, on, _set.flagMarker, new Vector3(-0.55f * Radius, 0f, -0.3f * Radius));
        }

        private GameObject? Toggle(GameObject? current, bool on, GameObject prefab, Vector3 offset)
        {
            if (on && current == null)
                return Object.Instantiate(prefab, new Vector3(Centre.x, Tile.TopY, Centre.z) + offset, Quaternion.identity, Tile.transform.parent);
            if (!on && current != null) Object.Destroy(current);
            return on ? current : null;
        }
    }
}
