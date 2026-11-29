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
        private WorldGrid? _grid;
        private WorldTerrain? _terrain;
        private MapLayout? _layout;
        private Scholar? _scholar;
        private GameObject? _cursor;
        private Coroutine? _playing;
        private float _nextRevisitCheck;
        private HashSet<string> _flagged = new();

        /// <summary>Enter, Space or a click on a playable tile. M3 opens its question panel here.</summary>
        public event Action<string>? TileChosen;

        /// <summary>The selected concept and its state, or null when nothing is playable.</summary>
        public event Action<Concept?, HexState>? SelectionChanged;

        public string? Selected { get; private set; }
        public bool Animating => _playing != null;
        public string? ScholarOn { get; private set; }
        public IReadOnlyDictionary<string, HexState> States => _states;
        public float Spacing => spacing;
        public WorldGrid? Grid => _grid;
        /// <summary>The regions of the world (null for a lone campaign shown without them).</summary>
        public RegionWorld? Regions => _regionWorld;
        public MapLayout? Layout => _layout;
        /// <summary>"Camps 5 of 12 across 2 regions", or null with one region.</summary>
        public string? SurveyLine { get; private set; }
        public int CameraRegion => _cameraRegion;

        private RegionWorld? _regionWorld;
        private int _cameraRegion;
        private Coroutine? _panning;
        private readonly List<(int Region, TileLabel Sign)> _signs = new();
        /// <summary>Null when the placeholder set has no terrain materials (the old flat island).</summary>
        public WorldTerrain? Terrain => _terrain;
        /// <summary>The highest point of the world: the top of the tallest peak.</summary>
        public float WorldTop { get; private set; }

        /// <summary>The guidance line naming tiles ready to revisit now, or null.</summary>
        public string? RevisitLine { get; private set; }

        public bool IsFlagged(string conceptId) => _flagged.Contains(conceptId);

        /// <summary>Pins a note flag on every tile whose concept has an escalation (derived from the log, nothing stored).</summary>
        public void ShowFlags(Progress progress)
        {
            if (_campaign == null) return;
            var flagged = new HashSet<string>(EscalationNotes.FlaggedConcepts(_campaign, progress));
            foreach (var pair in _tiles) pair.Value.SetFlag(flagged.Contains(pair.Key));
            if (flagged.SetEquals(_flagged)) return;
            _flagged = flagged;
            Select(Selected);
        }

        /// <summary>Goes up whenever any tile's tier changes, so the fog can follow tiers as well as states.</summary>
        public int TierVersion { get; private set; }

        public Tier TierOf(string conceptId) => _tiles.TryGetValue(conceptId, out var tile) ? tile.Upgrade?.Current ?? Tier.none : Tier.none;

        /// <summary>The word a tile shows: its tier for a cleared tile with one, else its state.</summary>
        public string StateWord(string conceptId, HexState state) =>
            state == HexState.cleared && TierOf(conceptId) > Tier.none ? TierRules.Word(TierOf(conceptId)) : TileLabel.Word(state);

        /// <summary>Rechecks which tiles are ready to revisit (on every progress change and about once a minute).</summary>
        public void RefreshRevisit()
        {
            _nextRevisitCheck = Time.time + 60f;
            if (_campaign == null) return;
            var now = GameClock.Now;
            foreach (var pair in _tiles) pair.Value.Upgrade?.SetRevisit(TierRules.RevisitReady(_campaign, pair.Key, _attempts, now));
            var line = TierRules.RevisitLine(_campaign, _attempts, now);
            var survey = _regionWorld?.SurveyLine(_tiles.ToDictionary(p => p.Key, p => p.Value.Upgrade?.Current ?? Tier.none));
            foreach (var (region, sign) in _signs) sign.gameObject.SetActive(RegionOpen(region));
            if (line == RevisitLine && survey == SurveyLine) return;
            RevisitLine = line;
            SurveyLine = survey;
            Select(Selected);
        }

        private void Update()
        {
            if (_campaign != null && _playing == null && Time.time >= _nextRevisitCheck) RefreshRevisit();
        }

        /// <summary>The centre of a grid cell's top surface, in world space.</summary>
        public Vector3 CellTop(int index)
        {
            var cell = _grid!.Cells[index];
            var y = _terrain == null ? 0f : TerrainBuilder.TopY(_terrain.Elevation[index], _terrain.Biomes[index]);
            return new Vector3((float)(cell.X - _layout!.Width / 2), y, (float)(_layout.Height / 2 - cell.Y));
        }

        /// <summary>Where a tile is: its centre on the ground, its top height and its radius. False for an unknown concept.</summary>
        public bool TryGetTile(string conceptId, out Vector3 centre, out float topY, out float radius)
        {
            var found = _tiles.TryGetValue(conceptId, out var tile);
            centre = found ? tile!.Centre : Vector3.zero;
            topY = found ? tile!.Tile.TopY : 0f;
            radius = tileRadius;
            return found;
        }

        /// <summary>Shows every region of the world; regions after the first stay locked until the one before is done.</summary>
        public void Show(RegionWorld world, Progress progress)
        {
            _regionWorld = world;
            _cameraRegion = 0;
            Show(world.Merged, progress);
        }

        public void Show(Campaign campaign, Progress progress)
        {
            if (_regionWorld != null && !ReferenceEquals(_regionWorld.Merged, campaign)) _regionWorld = null;
            _signs.Clear();
            if (_world != null) Destroy(_world.gameObject);
            _tiles.Clear();
            _roads.Clear();
            _playing = null;
            _world = new GameObject("World").transform;
            _world.SetParent(transform, false);
            _campaign = campaign;
            _attempts = progress.Attempts;
            BuildWorld(campaign);
            SnapTo(StatesOf(_attempts));
            _flagged = new HashSet<string>();
            ShowFlags(progress);
            // Start where the student is working (any open region); the scholar then appears in that region.
            Select(Selection.Initial(campaign, _states, _regionWorld == null ? ScholarOn : MapRules.ScholarTile(campaign, _attempts)));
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
            _playing = StartCoroutine(Play(_states, StatesOf(_attempts), _regionWorld?.ScholarWalk(_cameraRegion, before, _attempts) ?? MapRules.ScholarWalk(_campaign, before, _attempts)));
        }

        public void Move(Direction direction) =>
            Select(_campaign == null ? null : Selection.Move(_campaign, _states, _centres, Selected, direction));

        // Tab cycles the tiles of the region the selection is in.
        public void Cycle(int step) => Select(_campaign == null ? null : Selection.Cycle(_campaign, RegionStates(_cameraRegion), Selected, step));

        /// <summary>[ and ]: to the previous or next region that is open, onto its first playable tile.</summary>
        public void JumpRegion(int step)
        {
            if (_regionWorld == null) return;
            for (var r = _cameraRegion + step; r >= 0 && r < _regionWorld.Regions.Count; r += step)
                if (SelectRegion(r)) return;
        }

        /// <summary>Selects the first playable tile of a region; false when the region is still locked.</summary>
        public bool SelectRegion(int region)
        {
            if (_campaign == null || _regionWorld == null) return false;
            var first = _campaign.Concepts.FirstOrDefault(c => _regionWorld.RegionOf(c.Id) == region && Selection.IsPlayable(_states[c.Id]));
            if (first == null) return false;
            Select(first.Id);
            return true;
        }

        private bool RegionOpen(int region) =>
            _campaign != null && _campaign.Concepts.Any(c => (_regionWorld?.RegionOf(c.Id) ?? 0) == region && _states.TryGetValue(c.Id, out var s) && Selection.IsPlayable(s));

        private IReadOnlyDictionary<string, HexState> RegionStates(int region) =>
            _regionWorld == null ? _states : _states.ToDictionary(p => p.Key, p => _regionWorld.RegionOf(p.Key) == region ? p.Value : HexState.fogged);

        private IReadOnlyDictionary<string, HexState> StatesOf(IReadOnlyList<Attempt> attempts)
        {
            var states = ProgressRules.HexStates(_campaign!, attempts);
            return _regionWorld == null ? states : _regionWorld.Lock(states);
        }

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
            if (Selected != null && _regionWorld != null && _regionWorld.RegionOf(Selected) != _cameraRegion) FrameRegion(_regionWorld.RegionOf(Selected), animate: !Motion.Reduced);
            var concept = Selected == null ? null : _tiles[Selected].Concept;
            SelectionChanged?.Invoke(concept, Selected == null ? HexState.unavailable : _states[Selected]);
        }

        private void BuildWorld(Campaign campaign)
        {
            var layout = _regionWorld?.Layout ?? HexLayout.LayoutMap(campaign.Concepts, spacing);
            _layout = layout;
            _centres = layout.Centres;
            _grid = WorldGrid.Build(layout, spacing, minRings: _regionWorld?.Regions.Count > 1 ? 4 : 0);
            _terrain = set.terrainTops.Length == Enum.GetValues(typeof(Biome)).Length ? WorldTerrain.Build(campaign, _grid, _regionWorld?.Links, _regionWorld?.Ridge(_grid)) : null;
            WorldTop = _terrain == null ? 0f : Enumerable.Range(0, _grid.Cells.Count).Max(i => CellTop(i).y + TerrainBuilder.PeakHeight(_terrain.Biomes[i]));
            foreach (var concept in campaign.Concepts)
            {
                var tile = Instantiate(set.tile, CellTop(_grid.IndexOf(concept.Id)), Quaternion.identity, _world);
                tile.name = $"Tile {concept.Id}";
                tile.Bind(concept.Id);
                var label = Instantiate(set.label, tile.transform.position, Quaternion.identity, _world);
                _tiles[concept.Id] = new TileVisuals(set, concept, tile, label, tileRadius);
            }
            var roads = MapRules.Roads(campaign, ProgressRules.HexStates(campaign, Array.Empty<Attempt>()));
            foreach (var road in roads) _roads[(road.From, road.To)] = LayRoad(road);
            // The one road between neighbouring regions, over the ridge's pass.
            if (_terrain != null)
                foreach (var link in _terrain.Roads.Where(r => r.Link))
                {
                    var view = Instantiate(set.road, _world);
                    view.Lay(TerrainBuilder.PathPoints(link.Cells, CellTop, 0.02f));
                    view.SetLit(false, animate: false);
                }
            // A small "Sample" sign behind and left of the first tile (the top row), clear of every label's clear zone.
            if (_regionWorld != null)
                foreach (var region in _regionWorld.Regions.Where(r => RegionWorld.IsSample(r.Campaign)))
                {
                    var first = _tiles[region.Prefix + region.Campaign.Concepts[0].Id];
                    var sign = Instantiate(set.label, first.Centre + new Vector3(-1.9f * tileRadius, 0.2f, 2.3f * tileRadius), Quaternion.identity, _world);
                    sign.name = "Sample sign";
                    sign.SetSign("Sample", "placeholder questions");
                    _signs.Add((region.Index, sign));
                }
            FrameAndDress(campaign, roads);
            if (_terrain != null)
                foreach (var pair in _tiles)
                {
                    var tile = pair.Value;
                    tile.Upgrade = new TileTier(set, _world!, () => new Vector3(tile.Centre.x, tile.Tile.TopY, tile.Centre.z), Around(pair.Key));
                }
            _scholar = Instantiate(set.scholar, _world);
            Instantiate(set.blobShadow, _scholar.transform);
            _cursor = Instantiate(set.selectionCursor, _world);
        }

        private RoadView LayRoad(Road road)
        {
            var points = RoadPoints(road.From, road.To);
            var view = Instantiate(set.road, _world);
            view.Lay(points);
            // Lamps only where the road is visible, in the gaps between tiles.
            var lamps = new List<GameObject>();
            var legs = Enumerable.Range(0, points.Count - 1).Select(k => Vector3.Distance(points[k], points[k + 1])).ToArray();
            var count = Mathf.FloorToInt(legs.Sum() / lampSpacing);
            for (var i = 1; i < count; i++)
            {
                var (at, dir) = Along(points, legs, legs.Sum() * i / count);
                if (_tiles.Values.Any(t => Vector3.Distance(Flat(t.Centre), Flat(at)) < tileRadius + 0.08f)) continue;
                if (_terrain != null && _terrain.Bridges.Any(b => Vector3.Distance(Flat(CellTop(b)), Flat(at)) < 1.0f)) continue; // never on a bridge deck
                var side = Vector3.Cross(Vector3.up, Flat(dir).normalized) * lampOffset * (lamps.Count % 2 == 0 ? 1 : -1);
                var lamp = Instantiate(set.lampPost, at + side, Quaternion.identity, view.transform);
                RuntimeAssets.NoShadows(lamp);
                lamps.Add(lamp);
            }
            view.AddLamps(lamps.ToArray());
            return view;
        }

        // Through the cells of the terrain's road for this link, or straight across without terrain.
        private List<Vector3> RoadPoints(string from, string to)
        {
            var path = _terrain?.Roads.FirstOrDefault(r => r.From == from && r.To == to);
            return path == null
                ? new List<Vector3> { _tiles[from].Centre + Vector3.up * 0.02f, _tiles[to].Centre + Vector3.up * 0.02f }
                : TerrainBuilder.PathPoints(path.Cells, CellTop, 0.02f);
        }

        private static (Vector3 At, Vector3 Dir) Along(IReadOnlyList<Vector3> points, IReadOnlyList<float> legs, float distance)
        {
            for (var k = 0; k < legs.Count; k++)
            {
                if (distance <= legs[k] || k == legs.Count - 1)
                    return (Vector3.Lerp(points[k], points[k + 1], legs[k] < 1e-4f ? 0f : distance / legs[k]), points[k + 1] - points[k]);
                distance -= legs[k];
            }
            return (points[0], Vector3.forward);
        }

        private void FrameAndDress(Campaign campaign, IReadOnlyList<Road> roads)
        {
            var centres = _tiles.Values.Select(t => t.Centre).ToArray();
            var mustSee = MustSee(RegionCentres(0));
            DioramaCamera.Frame(view, mustSee);
            var bounds = new Bounds(mustSee[0], Vector3.zero);
            foreach (var p in mustSee) bounds.Encapsulate(new Vector3(p.x, 0f, p.z));
            DressAndSize(campaign, roads, centres, bounds);
        }

        private Vector3[] RegionCentres(int region) =>
            _tiles.Where(p => (_regionWorld?.RegionOf(p.Key) ?? 0) == region).Select(p => p.Value.Centre).ToArray();

        // What the fixed camera must keep in frame for one region: its tiles, banners, labels and a margin.
        private List<Vector3> MustSee(IReadOnlyList<Vector3> centres, bool moreSea = false)
        {
            var mustSee = centres
                .SelectMany(c => new[] { -1f, 1f }.SelectMany(sx => new[] { -1f, 1f }.Select(sz => c + new Vector3(sx * tileRadius, 0f, sz * tileRadius))))
                .Concat(centres.Select(c => c + new Vector3(0f, tallestPiece, tileRadius)))
                .Concat(centres.Select(c => c + new Vector3(0f, 1.3f, -tileRadius - 0.3f)))
                .ToList();
            // With terrain, frame a margin too, so a strip of sea beyond the first row and the nearest mountains show.
            if (_terrain != null)
            {
                var min = new Vector3(centres.Min(c => c.x), 0f, centres.Min(c => c.z));
                var max = new Vector3(centres.Max(c => c.x), 0f, centres.Max(c => c.z));
                // A harbour region frames a wider strip of sea beyond its first row.
                if (moreSea) mustSee.Add(new Vector3((min.x + max.x) / 2f, 0f, max.z + 4.6f));
                mustSee.AddRange(new[] { new Vector3(min.x - 2.4f, 0f, max.z + 2.6f), new Vector3(max.x + 2.4f, 0f, max.z + 2.6f), new Vector3(min.x - 2.4f, 0f, min.z - 1.4f), new Vector3(max.x + 2.4f, 0f, min.z - 1.4f) });
            }
            return mustSee;
        }

        // The camera follows the selection between regions: a smooth pan, framing one region as before.
        private void FrameRegion(int region, bool animate)
        {
            _cameraRegion = region;
            var points = MustSee(RegionCentres(region), _terrain != null && RegionLooks.ThemeOf(region) == RegionTheme.Harbour);
            var fromPos = view.transform.position;
            var fromRot = view.transform.rotation;
            DioramaCamera.Frame(view, points);
            SizeLabels(); // each region's framing has its own distance: titles keep their on-screen size
            var focus = new Bounds(points[0], Vector3.zero);
            foreach (var p in points) focus.Encapsulate(p);
            FocusOn(focus.center);
            if (!animate)
            {
                if (_playing == null) PlaceScholar();
                return;
            }
            var toPos = view.transform.position;
            var toRot = view.transform.rotation;
            view.transform.SetPositionAndRotation(fromPos, fromRot);
            if (_panning != null) StopCoroutine(_panning);
            _panning = StartCoroutine(Pan(fromPos, fromRot, toPos, toRot));
        }

        private IEnumerator Pan(Vector3 fromPos, Quaternion fromRot, Vector3 toPos, Quaternion toRot)
        {
            for (var t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                var k = Mathf.SmoothStep(0f, 1f, t / 0.8f);
                view.transform.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, k), Quaternion.Slerp(fromRot, toRot, k));
                yield return null;
            }
            view.transform.SetPositionAndRotation(toPos, toRot);
            _panning = null;
            if (_playing == null) PlaceScholar(); // appears in the new region after the pan; never walks across the sea or a ridge
        }

        private void DressAndSize(Campaign campaign, IReadOnlyList<Road> roads, Vector3[] centres, Bounds bounds)
        {
            var roadLines = roads.Select(r => (_tiles[r.From].Centre, _tiles[r.To].Centre)).ToArray();
            if (_terrain == null) DioramaDressing.Build(set, _world!, bounds, centres, tileRadius, roadLines, campaign.Id);
            else
            {
                var look = set.propKinds.Length == Enum.GetValues(typeof(PropKind)).Length
                    ? WorldLook.Build(_grid!, _terrain, id => _regionWorld?.RegionOf(id) ?? 0, _regionWorld?.Regions.Count ?? 1, _regionWorld?.Ridge(_grid!))
                    : null;
                TerrainBuilder.Build(set, _world!, _grid!, _terrain, CellTop, campaign.Id, look);
                Instantiate(set.dust, new Vector3(bounds.center.x, 0.8f, bounds.center.z), Quaternion.identity, _world);
            }
            SizeLabels();
            FocusOn(bounds.center);
        }

        // Compact labels: about 0.8 of the old em (titles still about 20 px tall) on a shorter plate.
        private void SizeLabels()
        {
            var maxPlate = Mathf.Sqrt(3f) * spacing * 0.92f; // same-row hex centres are sqrt(3) * spacing apart; keep 8% clear
            foreach (var tile in _tiles.Values) tile.Label.SizeFor(view, titleEmPixels * 0.8f, maxPlate);
            foreach (var (_, sign) in _signs) sign.SizeFor(view, titleEmPixels * 0.55f, maxPlate); // smaller: the header already says sample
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
            // The tier building rises once the banner is up, in the same held sequence.
            if (ApplyTiers(animate: true)) yield return new WaitForSeconds(0.8f);
            var lit = MapRules.Roads(_campaign!, now).Where(r => r.Lit && !_roads[(r.From, r.To)].Lit).ToArray();
            foreach (var road in lit) _roads[(road.From, road.To)].SetLit(true, animate: true);
            if (lit.Length > 0) yield return new WaitForSeconds(0.7f);
            foreach (var id in unfogged) _tiles[id].SetState(now[id], animate: true);
            if (unfogged.Length > 0) yield return new WaitForSeconds(0.8f);
            yield return WalkScholar(walk);
            // The student moved to another region during the walk: the scholar appears there once it ends.
            if (_regionWorld != null && ScholarOn != null && _regionWorld.RegionOf(ScholarOn) != _cameraRegion) PlaceScholar();
            // The selection follows the scholar only after a walk; otherwise it stays where the student left it.
            var keep = walk.Tiles.Count < 2 && Selected != null && Selection.IsPlayable(now[Selected]);
            Select(keep ? Selected : ScholarOn != null && Selection.IsPlayable(now[ScholarOn]) ? ScholarOn : Selection.Initial(_campaign!, now, null));
            _playing = null;
            RefreshRevisit();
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
                var road = RoadBetween(tiles[i], tiles[i + 1]);
                if (road != null)
                {
                    // Along the road's own points, which climb with the terrain, from tile top to tile top.
                    var middle = road.Where(p => Flat(p - a.Centre).magnitude > tileRadius + 0.1f && Flat(p - b.Centre).magnitude > tileRadius + 0.1f).ToList();
                    var first = middle.Count > 0 ? middle[0] : b.Centre;
                    var last = middle.Count > 0 ? middle[middle.Count - 1] : a.Centre;
                    points.Add(new Vector3(a.Centre.x, a.Tile.TopY, a.Centre.z) + Flat(first - a.Centre).normalized * 0.8f * tileRadius);
                    points.AddRange(middle.Select(p => p + Vector3.up * 0.01f));
                    points.Add(new Vector3(b.Centre.x, b.Tile.TopY, b.Centre.z) - Flat(b.Centre - last).normalized * 0.8f * tileRadius);
                    continue;
                }
                var dir = Flat(b.Centre - a.Centre).normalized;
                points.Add(new Vector3(a.Centre.x, a.Tile.TopY, a.Centre.z) + dir * 0.8f * tileRadius);
                points.Add(a.Centre + dir * (tileRadius + 0.12f) + Vector3.up * 0.03f);
                points.Add(b.Centre - dir * (tileRadius + 0.12f) + Vector3.up * 0.03f);
                points.Add(new Vector3(b.Centre.x, b.Tile.TopY, b.Centre.z) - dir * 0.8f * tileRadius);
            }
            points.Add(_tiles[tiles[tiles.Count - 1]].StandPoint);
            return OverBridges(points);
        }

        // The bridge deck arches over the river: points on a bridge rise to the deck, so the scholar never sinks into it.
        private List<Vector3> OverBridges(List<Vector3> points)
        {
            if (_terrain == null || _terrain.Bridges.Count == 0 || points.Count < 2) return points;
            var bridges = _terrain.Bridges.Select(CellTop).ToArray();
            var dense = new List<Vector3> { points[0] };
            for (var k = 1; k < points.Count; k++)
            {
                var steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(points[k - 1], points[k]) / 0.2f));
                for (var s = 1; s <= steps; s++) dense.Add(Vector3.Lerp(points[k - 1], points[k], (float)s / steps));
            }
            return dense.Select(p =>
            {
                foreach (var b in bridges)
                {
                    var d = Flat(p - b).magnitude / 0.9f;
                    if (d >= 1f) continue;
                    // shortcut: the deck profile is approximated by eye from the kit's bridge_wood (scaled 1.4, raised 0.06).
                    var deck = b.y + 0.06f + 1.4f * (0.03f + 0.14f * (1f - d * d));
                    if (p.y < deck) p = new Vector3(p.x, deck, p.z);
                }
                return p;
            }).ToList();
        }

        private List<Vector3>? RoadBetween(string a, string b)
        {
            if (_terrain == null) return null;
            if (_terrain.Roads.Any(r => r.From == a && r.To == b)) return RoadPoints(a, b);
            if (!_terrain.Roads.Any(r => r.From == b && r.To == a)) return null;
            var back = RoadPoints(b, a);
            back.Reverse();
            return back;
        }

        private void SnapTo(IReadOnlyDictionary<string, HexState> states)
        {
            _states = states;
            foreach (var pair in _tiles) pair.Value.SetState(states[pair.Key], animate: false);
            foreach (var road in MapRules.Roads(_campaign!, states)) _roads[(road.From, road.To)].SetLit(road.Lit, animate: false);
            ApplyTiers(animate: false);
            RefreshRevisit();
            PlaceScholar();
        }

        // The standing rule for the region the selection is in.
        private void PlaceScholar()
        {
            ScholarOn = _regionWorld != null ? _regionWorld.ScholarTile(_cameraRegion, _attempts) : MapRules.ScholarTile(_campaign!, _attempts);
            if (_scholar == null) return;
            _scholar.gameObject.SetActive(ScholarOn != null);
            if (ScholarOn != null) _scholar.Place(_tiles[ScholarOn].StandPoint);
        }

        // True when any tile's tier changed.
        private bool ApplyTiers(bool animate)
        {
            var tiers = TierRules.Tiers(_campaign!, _attempts);
            var changed = _tiles.Where(p => p.Value.Upgrade != null && p.Value.Upgrade.Current != tiers[p.Key]).ToArray();
            foreach (var pair in changed) pair.Value.SetTier(tiers[pair.Key], animate);
            if (changed.Length > 0) TierVersion++;
            return changed.Length > 0;
        }

        // What comes with a tier, nearest first: a dock on the shore for a tile near the sea, then by biome on the
        // tile's rim, behind and beside the building, never across a road leaving the tile.
        private List<(GameObject, Vector3, Quaternion)> Around(string conceptId)
        {
            var list = new List<(GameObject, Vector3, Quaternion)>();
            if (_terrain == null || _grid == null || set.propKinds.Length < Enum.GetValues(typeof(PropKind)).Length) return list;
            var i = _grid.IndexOf(conceptId);
            var centre = CellTop(i);
            var water = Enumerable.Range(0, _grid.Cells.Count).Where(w => WorldTerrain.IsWater(_terrain.Biomes[w])).OrderBy(w => _grid.Distance(i, w)).ThenBy(w => w).Cast<int?>().FirstOrDefault();
            if (set.dock != null && water is { } w && _grid.Distance(i, w) <= 2)
            {
                // On the shoreline edge between the sea cell and the land cell nearest the tile, pointing out to sea.
                var shore = _grid.Neighbours(w).Where(n => !WorldTerrain.IsWater(_terrain.Biomes[n])).OrderBy(n => _grid.Distance(i, n)).ThenBy(n => n).Cast<int?>().FirstOrDefault();
                var land = CellTop(shore ?? i);
                var sea = CellTop(w);
                var outward = Flat(sea - land).normalized;
                var edge = (land + sea) / 2f;
                list.Add((set.dock, new Vector3(edge.x, TerrainBuilder.WaterY, edge.z) + outward * 0.45f, Quaternion.LookRotation(outward)));
            }
            var roads = _terrain.Roads.Where(r => r.Cells[0] == i || r.Cells[r.Cells.Count - 1] == i)
                .Select(r => Flat(CellTop(r.Cells[0] == i ? r.Cells[1] : r.Cells[r.Cells.Count - 2]) - centre).normalized).ToArray();
            var spots = new[] { 15f, 165f, 55f, 125f, 90f }
                .Select(a => new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad)))
                .Where(d => roads.All(r => Vector3.Angle(r, d) > 40f)).ToArray();
            GameObject Kind(PropKind k) => set.propKinds[(int)k];
            var kinds = _terrain.Biomes[i] switch
            {
                Biome.grassland => new[] { Kind(PropKind.FieldCrops), Kind(PropKind.Fence), Kind(PropKind.Well) },
                Biome.hills => new[] { set.mine ?? Kind(PropKind.Tent), Kind(PropKind.Tent), Kind(PropKind.Well) },
                _ => new[] { Kind(PropKind.Tent), Kind(PropKind.Well), Kind(PropKind.FieldCrops) },
            };
            list.AddRange(kinds.Zip(spots, (prefab, d) => (prefab, centre + d * 1.4f, Quaternion.identity)));
            return list;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
