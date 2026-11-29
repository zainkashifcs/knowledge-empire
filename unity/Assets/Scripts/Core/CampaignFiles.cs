// Campaign files chosen at runtime: which campaign to start with (the saved copy of the last one the player
// chose, if it is still valid, else the bundled one), and which files the in-game list may offer (*.json
// directly inside the campaigns folder, nothing hidden, nothing outside it).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    public static class CampaignFiles
    {
        /// <summary>The byte copy of the chosen file, kept in the save folder so it loads next launch.</summary>
        public const string SavedCopyName = "campaign-current.json";

        public static CampaignResult Startup(CampaignResult? savedCopy, Func<CampaignResult> bundled) =>
            savedCopy?.Campaign != null ? savedCopy : bundled();

        /// <summary>The files to list, by path: *.json directly inside `folder` or `folder/<name>/campaign.json`, not hidden.</summary>
        public static IReadOnlyList<string> Candidates(string folder, IEnumerable<string> files) =>
            files
                .Where(f => IsInside(folder, f) || IsExportLayout(folder, f))
                .Where(f => string.Equals(Path.GetExtension(f), ".json", StringComparison.OrdinalIgnoreCase))
                .Where(f => !Path.GetFileName(f).StartsWith(".", StringComparison.Ordinal))
                // The build writes "<game>.provenance.json" beside the exe; it is never a campaign.
                .Where(f => !f.EndsWith(".provenance.json", StringComparison.OrdinalIgnoreCase))
                .Select(Path.GetFullPath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(f => Path.GetRelativePath(Path.GetFullPath(folder), f), StringComparer.OrdinalIgnoreCase)
                .ToArray();

        /// <summary>The export layout: `folder/<name>/campaign.json` (an `audio/` folder may sit beside it).</summary>
        public static bool IsExportLayout(string folder, string path)
        {
            if (!string.Equals(Path.GetFileName(path), "campaign.json", StringComparison.OrdinalIgnoreCase)) return false;
            var dir = Path.GetDirectoryName(Path.GetFullPath(path));
            return dir != null && IsInside(folder, dir);
        }

        /// <summary>True when `path` names a file directly inside `folder` (after resolving "..").</summary>
        public static bool IsInside(string folder, string path)
        {
            if (string.IsNullOrWhiteSpace(folder) || string.IsNullOrWhiteSpace(path)) return false;
            try
            {
                var dir = Path.GetDirectoryName(Path.GetFullPath(path));
                return dir != null && string.Equals(dir.TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is PathTooLongException)
            {
                return false;
            }
        }
    }
}
