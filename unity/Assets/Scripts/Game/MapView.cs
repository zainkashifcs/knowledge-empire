// The diorama, driven only by the M1 core: campaign in, attempt log in, picture out.
// Show builds the world once; Apply re-derives every state from the log and animates what changed.
// It keeps the last log only to know what to animate: the truth is always the attempt log.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using KnowledgeEmpire.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KnowledgeEmpire.Game
{
    public sealed class MapView : MonoBehaviour
    {
        [SerializeField] private PlaceholderSet set = null!;
        [SerializeField] private Camera view = null!;
        [SerializeField] private Volume volume = null!;
        [SerializeField] private float spacing = 1.4f;
        [SerializeField] private float tileRadius = 1.05f;
        [SerializeField] private float titleEmPixels = 38f;
        [SerializeField] private float lampSpacing = 0.9f;
        [SerializeField] private float lampOffset = 0.42f;
        [Tooltip("Height above a tile top that must stay in frame: the top of a raised banner.")]
        [SerializeField] private float tallestPiece = 2.1f;

        private readonly Dictionary<string, TileVisuals> _tiles = new();
        private readonly Dictionary<(string, string), RoadView> _roads = new();
        private Campaign? _campaign;
        private IReadOnlyList<Attempt> _attempts = Array.Empty<Attempt>();
        private IReadOnlyDictionary<string, HexState> _states = new Dictionary<string, HexState>();
        private IReadOnlyDictionary<string, HexPoint> _centres = new Dictionary<string, HexPoint>();
        private Transform? _world;
        private Scholar? _scholar;
        private GameObject? _cursor;
        private Coroutine? _playing;

        /// <summary>Enter, Space or a click on a playable tile. M3 opens its question panel here.</summary>
        public event Action<string>? TileChosen;

        /// <summary>The selected concept and its state, or null when nothing is playable.</summary>
        public event Action<Concept?, HexState>? SelectionChanged;

        public string? Selected { get; private set; }
        public bool Animating => _playing != null;
        public string? ScholarOn { get; private set; }
        public IReadOnlyDictionary<string, HexState> States => _states;
        public float Spacing => spacing;

        /// <summary>Where a tile is: its centre on the ground, its top height and its radius. False for an unknown concept.</summary>
        public bool TryGetTile(string conceptId, out Vector3 centre, out float topY, out float radius)
        {
            var found = _tiles.TryGetValue(conceptId, out var tile);
            centre = found ? tile!.Centre : Vector3.zero;
            topY = found ? tile!.Tile.TopY : 0f;
            radius = tileRadius;
            return found;
        }

        public void Show(Campaign campaign, Progress progress)
        {
            if (_world != null) Destroy(_world.gameObject);
            _tiles.Clear();
            _roads.Clear();
            _playing = null;
            _world = new GameObject("World").transform;
            _world.SetParent(transform, false);
            _campaign = campaign;
            _attempts = progress.Attempts;
            BuildWorld(campaign);
            SnapTo(ProgressRules.HexStates(campaign, _attempts));
            Select(Selection.Initial(campaign, _states, ScholarOn));
        }

        public void Apply(Progress progress)
        {
            if (_campaign == null) return;
            if (_playing != null)
            {
                StopCoroutine(_playing);
                SnapTo(_states);
            }
            var before = _attempts;
            _attempts = progress.Attempts;
            _playing = StartCoroutine(Play(_states, ProgressRules.HexStates(_campaign, _attempts), MapRules.ScholarWalk(_campaign, before, _attempts)));
        }

        public void Move(Direction direction) =>
            Select(_campaign == null ? null : Selection.Move(_campaign, _states, _centres, Selected, direction));

        public void Cycle(int step) => Select(_campaign == null ? null : Selection.Cycle(_campaign, _states, Selected, step));

        public void Choose()
        {
            if (Selected != null) TileChosen?.Invoke(Selected);
        }

        /// <summary>Selects and chooses a tile, as a click does. Ignored unless the tile is playable.</summary>
        public void ChooseTile(string conceptId)
        {
            if (!_states.TryGetValue(conceptId, out var state) || !Selection.IsPlayable(state)) return;
            Select(conceptId);
            Choose();
        }

        public void Select(string? conceptId)
        {
            Selected = conceptId != null && _states.TryGetValue(conceptId, out var s) && Selection.IsPlayable(s) ? conceptId : null;
            if (_cursor != null)
            {
                _cursor.SetActive(Selected != null);
                if (Selected != null)
                {
                    var tile = _tiles[Selected];
                    _cursor.transform.position = new Vector3(tile.Centre.x, tile.Tile.TopY + 0.015f, tile.Centre.z);
                }
            }
            var concept = Selected == null ? null : _tiles[Selected].Concept;
            SelectionChanged?.Invoke(concept, Selected == null ? HexState.unavailable : _states[Selected]);
        }

        private void BuildWorld(Campaign campaign)
        {
            var layout = HexLayout.LayoutMap(campaign.Concepts, spacing);
            _centres = layout.Centres;
            Vector3 World(HexPoint p) => new((float)(p.X - layout.Width / 2), 0f, (float)(layout.Height / 2 - p.Y));
            foreach (var concept in campaign.Concepts)
            {
                var tile = Instantiate(set.tile, World(layout.Centres[concept.Id]), Quaternion.identity, _world);
                tile.name = $"Tile {concept.Id}";
                tile.Bind(concept.Id);
                var label = Instantiate(set.label, tile.transform.position, Quaternion.identity, _world);
                _tiles[concept.Id] = new TileVisuals(set, concept, tile, label, tileRadius);
            }
            var roads = MapRules.Roads(campaign, ProgressRules.HexStates(campaign, Array.Empty<Attempt>()));
            foreach (var road in roads) _roads[(road.From, road.To)] = LayRoad(road);
            FrameAndDress(campaign, roads);
            _scholar = Instantiate(set.scholar, _world);
            Instantiate(set.blobShadow, _scholar.transform);
            _cursor = Instantiate(set.selectionCursor, _world);
        }

        private RoadView LayRoad(Road road)
        {
            var from = _tiles[road.From].Centre + Vector3.up * 0.02f;
            var to = _tiles[road.To].Centre + Vector3.up * 0.02f;
            var view = Instantiate(set.road, _world);
            view.Lay(from, to);
            // Lamps only where the road is visible, in the gaps between tiles.
            var lamps = new List<GameObject>();
            var count = Mathf.FloorToInt(Vector3.Distance(from, to) / lampSpacing);
            for (var i = 1; i < count; i++)
            {
                var at = Vector3.Lerp(from, to, (float)i / count);
                if (_tiles.Values.Any(t => Vector3.Distance(Flat(t.Centre), Flat(at)) < tileRadius + 0.08f)) continue;
                var side = Vector3.Cross(Vector3.up, (to - from).normalized) * lampOffset * (lamps.Count % 2 == 0 ? 1 : -1);
                lamps.Add(Instantiate(set.lampPost, at + side, Quaternion.identity, view.transform));
            }
            view.AddLamps(lamps.ToArray());
            return view;
        }

        private void FrameAndDress(Campaign campaign, IReadOnlyList<Road> roads)
        {
            var centres = _tiles.Values.Select(t => t.Centre).ToArray();
            var mustSee = centres
                .SelectMany(c => new[] { -1f, 1f }.SelectMany(sx => new[] { -1f, 1f }.Select(sz => c + new Vector3(sx * tileRadius, 0f, sz * tileRadius))))
                .Concat(centres.Select(c => c + new Vector3(0f, tallestPiece, tileRadius)))
                .Concat(centres.Select(c => c + new Vector3(0f, 1.3f, -tileRadius - 0.3f)))
                .ToArray();
            DioramaCamera.Frame(view, mustSee);
            var bounds = new Bounds(centres[0], Vector3.zero);
            foreach (var p in mustSee) bounds.Encapsulate(new Vector3(p.x, 0f, p.z));
            var roadLines = roads.Select(r => (_tiles[r.From].Centre, _tiles[r.To].Centre)).ToArray();
            DioramaDressing.Build(set, _world!, bounds, centres, tileRadius, roadLines, campaign.Id);
            foreach (var tile in _tiles.Values) tile.Label.SizeFor(view, titleEmPixels);
            FocusOn(bounds.center);
        }

        // The middle rows stay sharp; the far top and near bottom of the frame blur like a miniature.
        private void FocusOn(Vector3 point)
        {
            if (volume == null || !volume.profile.TryGet<DepthOfField>(out var dof)) return;
            dof.focusDistance.Override(DioramaCamera.FocusDistance(view, point));
        }

        private IEnumerator Play(IReadOnlyDictionary<string, HexState> was, IReadOnlyDictionary<string, HexState> now, Walk walk)
        {
            _states = now;
            var changed = _tiles.Keys.Where(id => !was.TryGetValue(id, out var old) || old != now[id]).ToArray();
            var cleared = changed.Where(id => now[id] == HexState.cleared).ToArray();
            var unfogged = changed.Where(id => was.TryGetValue(id, out var old) && old == HexState.fogged).ToArray();
            foreach (var id in changed.Except(unfogged)) _tiles[id].SetState(now[id], animate: true);
            if (cleared.Length > 0) yield return new WaitForSeconds(1.0f);
            var lit = MapRules.Roads(_campaign!, now).Where(r => r.Lit && !_roads[(r.From, r.To)].Lit).ToArray();
            foreach (var road in lit) _roads[(road.From, road.To)].SetLit(true, animate: true);
            if (lit.Length > 0) yield return new WaitForSeconds(0.7f);
            foreach (var id in unfogged) _tiles[id].SetState(now[id], animate: true);
            if (unfogged.Length > 0) yield return new WaitForSeconds(0.8f);
            yield return WalkScholar(walk);
            // The selection follows the scholar only after a walk; otherwise it stays where the student left it.
            var keep = walk.Tiles.Count < 2 && Selected != null && Selection.IsPlayable(now[Selected]);
            Select(keep ? Selected : ScholarOn != null && Selection.IsPlayable(now[ScholarOn]) ? ScholarOn : Selection.Initial(_campaign!, now, null));
            _playing = null;
        }

        private IEnumerator WalkScholar(Walk walk)
        {
            ScholarOn = walk.Tiles.Count > 0 ? walk.Tiles[walk.Tiles.Count - 1] : null;
            if (_scholar == null) yield break;
            _scholar.gameObject.SetActive(ScholarOn != null);
            if (walk.Tiles.Count < 2) yield break;
            var arrived = false;
            _scholar.Walk(WalkPoints(walk.Tiles), () => arrived = true);
            while (!arrived) yield return null;
        }

        // Off the top of one tile, down onto the road, along it, and up onto the next tile.
        private List<Vector3> WalkPoints(IReadOnlyList<string> tiles)
        {
            var points = new List<Vector3>();
            for (var i = 0; i + 1 < tiles.Count; i++)
            {
                var a = _tiles[tiles[i]];
                var b = _tiles[tiles[i + 1]];
                var dir = Flat(b.Centre - a.Centre).normalized;
                points.Add(new Vector3(a.Centre.x, a.Tile.TopY, a.Centre.z) + dir * 0.8f * tileRadius);
                points.Add(a.Centre + dir * (tileRadius + 0.12f) + Vector3.up * 0.03f);
                points.Add(b.Centre - dir * (tileRadius + 0.12f) + Vector3.up * 0.03f);
                points.Add(new Vector3(b.Centre.x, b.Tile.TopY, b.Centre.z) - dir * 0.8f * tileRadius);
            }
            points.Add(_tiles[tiles[tiles.Count - 1]].StandPoint);
            return points;
        }

        private void SnapTo(IReadOnlyDictionary<string, HexState> states)
        {
            _states = states;
            foreach (var pair in _tiles) pair.Value.SetState(states[pair.Key], animate: false);
            foreach (var road in MapRules.Roads(_campaign!, states)) _roads[(road.From, road.To)].SetLit(road.Lit, animate: false);
            ScholarOn = MapRules.ScholarTile(_campaign!, _attempts);
            if (_scholar == null) return;
            _scholar.gameObject.SetActive(ScholarOn != null);
            if (ScholarOn != null) _scholar.Place(_tiles[ScholarOn].StandPoint);
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
