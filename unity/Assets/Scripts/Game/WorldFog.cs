// The world-wide fog: one parchment plane over the whole world, revealed per hex cell from FogRules.
// It follows the states the map is showing, so a reveal plays with the clear sequence after the question
// panel closes: the parchment burns back from each newly explored tile outward. Props on unexplored land
// are hidden so nothing pokes through the old map. With Motion.Reduced the reveal is instant and still.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class WorldFog : MonoBehaviour
    {
        private const float Height = 0.41f;      // just above the tile tops and caps, below banners, sprites and labels
        private const float StartDelay = 1.0f;   // after the banner rises, as the map's own clear sequence does
        private const float StepDelay = 0.12f;   // per hex step outward from the revealing tile
        private const float BurnSeconds = 0.6f;

        [SerializeField] private Bootstrap boot = null!;
        [SerializeField] private MapView map = null!;
        [SerializeField] private PlaceholderSet set = null!;

        private WorldGrid? _grid;
        private Material? _material;
        private Texture2D? _mask;
        private float[] _value = new float[0];
        private float[] _start = new float[0];
        private bool[] _explored = new bool[0];
        private IReadOnlyDictionary<string, HexState>? _shown;
        private int _minColumn, _minRow, _columns, _rows;
        private MapLayout? _layout;
        private GameObject? _plane;
        private Texture2D? _ink;
        private int _tiersShown = -1;
        private bool[] _capped = new bool[0];

        public WorldGrid? Grid => _grid;

        private IEnumerator Start()
        {
            while (boot.Campaign == null || map.States.Count == 0) yield return null;
            if (set.worldFog == null) yield break;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Build(boot.Campaign);
            StartupTiming.Log("fog textures and plane", watch);
        }

        private void Build(Campaign campaign)
        {
            _grid = map.Grid ?? WorldGrid.Build(campaign, map.Spacing);
            _layout = map.Layout ?? HexLayout.LayoutMap(campaign.Concepts, map.Spacing);
            var cells = _grid.Cells;
            _minColumn = cells.Min(c => c.Column);
            _minRow = cells.Min(c => c.Row);
            _columns = cells.Max(c => c.Column) - _minColumn + 1;
            _rows = cells.Max(c => c.Row) - _minRow + 1;
            var minX = cells.Min(c => c.X) - 2 * _grid.HalfWidth;
            var maxX = cells.Max(c => c.X) + 2 * _grid.HalfWidth;
            var minY = cells.Min(c => c.Y) - _grid.Spacing;
            var maxY = cells.Max(c => c.Y) + _grid.Spacing;

            var plane = Instantiate(set.worldFog!, transform);
            _plane = plane;
            // With terrain the plane floats above the tallest peak and the shader projects it down onto the land.
            var height = map.Terrain == null ? Height : map.WorldTop + 0.12f;
            plane.transform.SetPositionAndRotation(ToWorld((minX + maxX) / 2, (minY + maxY) / 2, height), Quaternion.Euler(90f, 0f, 0f));
            plane.transform.localScale = new Vector3((float)(maxX - minX), (float)(maxY - minY), 1f);
            _material = plane.GetComponentInChildren<Renderer>().material;

            _mask = new Texture2D(_columns, _rows, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            // Plane UV (x right, y away from the camera, i.e. up the rows) to mask texel centres.
            var dx = maxX - minX;
            var dy = maxY - minY;
            _material.SetTexture("_Mask", _mask);
            _material.SetVector("_MaskST", new Vector4(
                (float)(dx / _grid.HalfWidth / _columns),
                (float)(-dy / _grid.RowHeight / _rows),
                (float)(((minX - _grid.HalfWidth) / _grid.HalfWidth - _minColumn + 0.5) / _columns),
                (float)(((maxY - _grid.Spacing) / _grid.RowHeight - _minRow + 0.5) / _rows)));
            _material.SetVector("_TexelSize", new Vector4(1f / _columns, 1f / _rows, 0f, 0f));
            _ink = FogInk.Draw(_grid, map.Terrain, minX, maxX, minY, maxY);
            _material.SetTexture("_Ink", _ink);
            var corner = ToWorld(minX, maxY, 0f);
            _material.SetVector("_PlaneRect", new Vector4(corner.x, corner.z, (float)dx, (float)dy));
            _material.SetFloat("_GroundY", map.Terrain == null ? height : TerrainBuilder.Step);
            if (Motion.Reduced) _material.SetFloat("_GrainSpeed", 0f);

            _value = new float[cells.Count];
            _start = Enumerable.Repeat(float.NaN, cells.Count).ToArray();
            _explored = new bool[cells.Count];
            Follow(animate: false);
        }

        private Vector3 ToWorld(double x, double y, float height) =>
            new((float)(x - _layout!.Width / 2), height, (float)(_layout.Height / 2 - y));

        private void Update()
        {
            if (_grid == null) return;
            // Another campaign was loaded: the map built a new grid, so the parchment is rebuilt for it.
            if (map.Grid != null && !ReferenceEquals(map.Grid, _grid) && boot.Campaign != null)
            {
                Teardown();
                Build(boot.Campaign);
                return;
            }
            if (!ReferenceEquals(map.States, _shown) || map.TierVersion != _tiersShown) Follow(animate: true);
            Animate();
        }

        private void Teardown()
        {
            if (_plane != null) Destroy(_plane);
            if (_material != null) Destroy(_material);
            if (_mask != null) Destroy(_mask);
            if (_ink != null) Destroy(_ink);
            _shown = null;
        }

        // Newly explored cells start burning after the banner, one hex step later per ring outward.
        private void Follow(bool animate)
        {
            _shown = map.States;
            _tiersShown = map.TierVersion;
            var now = FogRules.ExploredFrom(_grid!, map.States, map.States.Keys.ToDictionary(id => id, map.TierOf));
            // Explored never shrinks in play; it can only after progress is reset, and then the map starts over.
            if (Enumerable.Range(0, now.Count).Any(i => _explored[i] && !now[i]))
            {
                _explored = new bool[now.Count];
                _value = new float[now.Count];
                _start = Enumerable.Repeat(float.NaN, now.Count).ToArray();
                animate = false;
            }
            // A fogged or unavailable tile keeps a fully opaque cap, so its silhouette never shows through the soft edge.
            _capped = _grid!.Cells.Select(c => c.ConceptId != null && map.States.TryGetValue(c.ConceptId, out var s) && !Selection.IsPlayable(s)).ToArray();
            var sources = Enumerable.Range(0, now.Count).Where(i => now[i] && !_explored[i] && _grid!.Cells[i].ConceptId != null).ToArray();
            for (var i = 0; i < now.Count; i++)
            {
                if (!now[i] || _explored[i]) continue;
                _explored[i] = true;
                if (!animate || Motion.Reduced || sources.Length == 0) _value[i] = 1f;
                else _start[i] = Time.time + StartDelay + StepDelay * sources.Min(s => _grid!.Distance(i, s));
            }
            WriteMask();
        }

        private void Animate()
        {
            var changed = false;
            for (var i = 0; i < _value.Length; i++)
            {
                if (float.IsNaN(_start[i]) || _value[i] >= 1f) continue;
                _value[i] = Mathf.Clamp01((Time.time - _start[i]) / BurnSeconds);
                changed = true;
            }
            if (changed) WriteMask();
        }

        // One texel per doubled-width coordinate; texels off the lattice take the mean of their row neighbours.
        private void WriteMask()
        {
            var pixels = new Color32[_columns * _rows];
            for (var r = 0; r < _rows; r++)
                for (var c = 0; c < _columns; c++)
                {
                    var value = ValueAt(_minColumn + c, _minRow + r)
                        ?? ((ValueAt(_minColumn + c - 1, _minRow + r) ?? 0f) + (ValueAt(_minColumn + c + 1, _minRow + r) ?? 0f)) / 2f;
                    var cap = Capped(_minColumn + c, _minRow + r) || Capped(_minColumn + c - 1, _minRow + r) || Capped(_minColumn + c + 1, _minRow + r);
                    pixels[r * _columns + c] = new Color32((byte)(value * 255), cap ? (byte)255 : (byte)0, 0, 255);
                }
            _mask!.SetPixels32(pixels);
            _mask.Apply();
            HideUnexploredProps();
        }

        private bool Capped(int column, int row) => _grid!.TryGetIndex(column, row, out var i) && i < _capped.Length && _capped[i];

        private float? ValueAt(int column, int row) => _grid!.TryGetIndex(column, row, out var i) ? _value[i] : (float?)null;

        // Trees, rocks and signposts on unexplored land would poke through the parchment.
        private void HideUnexploredProps()
        {
            var names = set.props.Concat(set.propKinds).Where(p => p != null).Select(p => p.name + "(Clone)").ToHashSet();
            foreach (Transform child in map.transform.Find("World") ?? map.transform)
            {
                if (!names.Contains(child.name)) continue;
                var cell = CellAt(child.position);
                child.gameObject.SetActive(cell < 0 || _value[cell] > 0.5f);
            }
        }

        private int CellAt(Vector3 world)
        {
            var x = world.x + _layout!.Width / 2;
            var y = _layout.Height / 2 - world.z;
            var row = (int)System.Math.Round((y - _grid!.Spacing) / _grid.RowHeight);
            var column = (int)System.Math.Round((x - _grid.HalfWidth) / _grid.HalfWidth);
            foreach (var c in new[] { column, column - 1, column + 1 })
                if (_grid.TryGetIndex(c, row, out var index)) return index;
            return -1;
        }
    }
}
