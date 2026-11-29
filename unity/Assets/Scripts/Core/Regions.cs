// Regions: every valid campaign is a region of one world. Region 1 is the bundled campaign; the others follow in
// campaign-id order (duplicate ids ignored, first wins). Regions sit side by side on the tiles' hex lattice with a
// six-hex gap holding a mountain ridge, joined by one road from the last tile row of one to the first tile of the
// next. Concept and question ids of regions 2+ carry a prefix ("r2/"), so one merged campaign drives the map while
// progress stays per campaign. Region n+1 unlocks once every playable tile of region n is at least Camp.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    public sealed record Region(int Index, Campaign Campaign, string Prefix, string? Source);

    public sealed class RegionWorld
    {
        public const int GapColumns = 12;
        public const string SamplePublisher = "Sample data";

        private readonly Dictionary<string, int> _regionOf;
        private readonly Dictionary<string, int> _questionRegion;

        private RegionWorld(IReadOnlyList<Region> regions, Campaign merged, MapLayout layout, IReadOnlyList<(string From, string To)> links, IReadOnlyList<(int Low, int High)> gaps)
        {
            Regions = regions;
            Merged = merged;
            Layout = layout;
            Links = links;
            Gaps = gaps;
            _regionOf = regions.SelectMany(r => r.Campaign.Concepts.Select(c => (Id: r.Prefix + c.Id, r.Index))).ToDictionary(p => p.Id, p => p.Index);
            _questionRegion = regions.SelectMany(r => r.Campaign.Questions.Select(q => (Id: r.Prefix + q.Id, r.Index))).ToDictionary(p => p.Id, p => p.Index);
        }

        public IReadOnlyList<Region> Regions { get; }
        /// <summary>All regions' concepts and questions (prefixed for regions 2+), in region order. Id and title are region 1's.</summary>
        public Campaign Merged { get; }
        public MapLayout Layout { get; }
        /// <summary>One road per neighbouring pair: region n's last-placed tile to region n+1's first tile.</summary>
        public IReadOnlyList<(string From, string To)> Links { get; }
        /// <summary>The doubled-column span strictly between neighbouring regions' tiles.</summary>
        public IReadOnlyList<(int Low, int High)> Gaps { get; }

        public static bool IsSample(Campaign campaign) => campaign.PublishedBy == SamplePublisher;

        public static string PrefixFor(int index) => index == 0 ? "" : $"r{index + 1}/";

        public static IReadOnlyList<(Campaign Campaign, string? Source)> Order(Campaign bundled, IEnumerable<(Campaign Campaign, string? Source)> others)
        {
            var seen = new HashSet<string> { bundled.Id };
            var ordered = new List<(Campaign, string?)> { (bundled, null) };
            foreach (var o in others.Select((o, i) => (o, i)).OrderBy(p => p.o.Campaign.Id, StringComparer.Ordinal).ThenBy(p => p.i).Select(p => p.o))
                if (seen.Add(o.Campaign.Id)) ordered.Add(o);
            return ordered;
        }

        public static RegionWorld Build(IReadOnlyList<(Campaign Campaign, string? Source)> ordered, double spacing)
        {
            var regions = ordered.Select((o, i) => new Region(i, o.Campaign, PrefixFor(i), o.Source)).ToArray();
            if (regions.Length == 1)
            {
                var only = regions[0].Campaign;
                return new RegionWorld(regions, only, HexLayout.LayoutMap(only.Concepts, spacing), new (string, string)[0], new (int, int)[0]);
            }
            var half = Math.Sqrt(3) * spacing / 2;
            var centres = new Dictionary<string, HexPoint>();
            var rows = new List<IReadOnlyList<string>>();
            var links = new List<(string, string)>();
            var gaps = new List<(int, int)>();
            var height = 0.0;
            var previousMax = 0;
            string? lastTile = null;
            foreach (var region in regions)
            {
                var layout = HexLayout.LayoutMap(region.Campaign.Concepts, spacing);
                var columns = layout.Centres.ToDictionary(p => p.Key, p => (int)Math.Round((p.Value.X - half) / half));
                var shift = 0;
                if (region.Index > 0)
                {
                    shift = previousMax + GapColumns - columns.Values.Min();
                    if (shift % 2 != 0) shift++; // keeps each tile's column parity, so it stays on the lattice
                    gaps.Add((previousMax, previousMax + shift - previousMax + columns.Values.Min()));
                    links.Add((lastTile!, region.Prefix + layout.Rows[0][0]));
                }
                foreach (var p in layout.Centres) centres[region.Prefix + p.Key] = new HexPoint(half + (columns[p.Key] + shift) * half, p.Value.Y);
                rows.AddRange(layout.Rows.Select(r => (IReadOnlyList<string>)r.Select(id => region.Prefix + id).ToArray()));
                previousMax = columns.Values.Max() + shift;
                height = Math.Max(height, layout.Height);
                var lastRow = layout.Rows[layout.Rows.Count - 1];
                lastTile = region.Prefix + lastRow[lastRow.Count - 1];
            }
            var merged = regions[0].Campaign with
            {
                Concepts = regions.SelectMany(r => r.Campaign.Concepts.Select(c => c with { Id = r.Prefix + c.Id, BuildsOn = c.BuildsOn.Select(b => r.Prefix + b).ToArray() })).ToArray(),
                Questions = regions.SelectMany(r => r.Campaign.Questions.Select(q => q with { Id = r.Prefix + q.Id, ConceptId = r.Prefix + q.ConceptId })).ToArray(),
                Narration = null,
            };
            var layoutAll = new MapLayout(rows, centres, previousMax * half + 2 * half, height);
            return new RegionWorld(regions, merged, layoutAll, links, gaps.Select(g => (g.Item1, g.Item2)).ToArray());
        }

        /// <summary>The ridge between neighbouring regions: the three doubled columns at the middle of each gap.</summary>
        public IReadOnlyCollection<int> Ridge(WorldGrid grid)
        {
            var mids = Gaps.Select(g => (g.Low + g.High) / 2).ToArray();
            return Enumerable.Range(0, grid.Cells.Count).Where(i => mids.Any(m => Math.Abs(grid.Cells[i].Column - m) <= 1)).ToArray();
        }

        public int RegionOf(string conceptId) => _regionOf.TryGetValue(conceptId, out var r) ? r : 0;

        /// <summary>The source title of the region a concept belongs to (the merged campaign carries region 1's).</summary>
        public string SourceTitleOf(string conceptId) => Regions[RegionOf(conceptId)].Campaign.Source.Title;

        /// <summary>Where the scholar stands in one region: the standing rule applied to that region's tiles and attempts only.</summary>
        public string? ScholarTile(int region, IReadOnlyList<Attempt> attempts) => MapRules.ScholarTile(RegionCampaign(region), In(region, attempts));

        /// <summary>The scholar's walk inside one region, so it never crosses the sea or a ridge to another.</summary>
        public Walk ScholarWalk(int region, IReadOnlyList<Attempt> before, IReadOnlyList<Attempt> after) =>
            MapRules.ScholarWalk(RegionCampaign(region), In(region, before), In(region, after));

        private Campaign RegionCampaign(int region) => Merged with
        {
            Concepts = Merged.Concepts.Where(c => RegionOf(c.Id) == region).ToArray(),
            Questions = Merged.Questions.Where(q => RegionOf(q.ConceptId) == region).ToArray(),
        };

        private IReadOnlyList<Attempt> In(int region, IReadOnlyList<Attempt> attempts) => attempts.Where(a => _regionOf.TryGetValue(a.ConceptId, out var k) && k == region).ToArray();

        /// <summary>Region n+1 is open once region n is open and none of its tiles is still open or contested.</summary>
        public bool IsUnlocked(int region, IReadOnlyDictionary<string, HexState> states)
        {
            for (var k = 1; k <= region; k++)
                if (Merged.Concepts.Any(c => RegionOf(c.Id) == k - 1 && states.TryGetValue(c.Id, out var s) && (s == HexState.open || s == HexState.contested)))
                    return false;
            return true;
        }

        /// <summary>The states with every tile of a locked region shown fogged (unselectable, title hidden, nothing explored).</summary>
        public IReadOnlyDictionary<string, HexState> Lock(IReadOnlyDictionary<string, HexState> states)
        {
            if (Regions.Count == 1) return states;
            var unlocked = Enumerable.Range(0, Regions.Count).Select(k => IsUnlocked(k, states)).ToArray();
            return states.ToDictionary(p => p.Key, p => unlocked[RegionOf(p.Key)] ? p.Value : HexState.fogged);
        }

        /// <summary>All regions' attempts and escalations under the merged ids, attempts in time order.</summary>
        public Progress Merge(IReadOnlyList<Progress> perRegion)
        {
            var attempts = perRegion.SelectMany((p, k) => p.Attempts.Select(a => a with { QuestionId = Regions[k].Prefix + a.QuestionId, ConceptId = Regions[k].Prefix + a.ConceptId }))
                .Select((a, i) => (a, i)).OrderBy(p => Time(p.a.At)).ThenBy(p => p.i).Select(p => p.a).ToArray();
            var escalations = perRegion.SelectMany((p, k) => p.Escalations.Select(e => e with { QuestionId = Regions[k].Prefix + e.QuestionId })).ToArray();
            return new Progress(Merged.Id, attempts, escalations);
        }

        /// <summary>One region's own progress, with its campaign's ids, from the merged log.</summary>
        public Progress Split(Progress merged, int region)
        {
            var r = Regions[region];
            string Strip(string id) => r.Prefix.Length > 0 && id.StartsWith(r.Prefix, StringComparison.Ordinal) ? id.Substring(r.Prefix.Length) : id;
            var attempts = merged.Attempts.Where(a => (_regionOf.TryGetValue(a.ConceptId, out var k) ? k : PrefixRegion(a.ConceptId)) == region)
                .Select(a => a with { QuestionId = Strip(a.QuestionId), ConceptId = Strip(a.ConceptId) }).ToArray();
            var escalations = merged.Escalations.Where(e => (_questionRegion.TryGetValue(e.QuestionId, out var q) ? q : PrefixRegion(e.QuestionId)) == region)
                .Select(e => e with { QuestionId = Strip(e.QuestionId) }).ToArray();
            return new Progress(r.Campaign.Id, attempts, escalations);
        }

        // A withdrawn question is matched to its region by its prefix.
        private int PrefixRegion(string id) => Regions.Skip(1).Where(r => id.StartsWith(r.Prefix, StringComparison.Ordinal)).Select(r => r.Index).DefaultIfEmpty(0).First();

        /// <summary>"Camps 5 of 12 across 2 regions", or null for a single region.</summary>
        public string? SurveyLine(IReadOnlyDictionary<string, Tier> tiers)
        {
            if (Regions.Count < 2) return null;
            var available = Merged.Concepts.Where(c => Merged.Questions.Count(q => q.ConceptId == c.Id) >= Limits.MinQuestionsPerConcept).Select(c => c.Id).ToArray();
            var camps = available.Count(id => tiers.TryGetValue(id, out var t) && t >= Tier.camp);
            return $"Camps {camps} of {available.Length} across {Regions.Count} regions";
        }

        private static DateTimeOffset Time(string at) =>
            DateTimeOffset.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t : DateTimeOffset.MinValue;
    }
}
