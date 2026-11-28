// The device's attempt log on disk, one file per campaign. Plain System.IO; the directory is passed
// in (Application.persistentDataPath in the game, a temp folder in tests).
using System;
using System.IO;
using System.Text;

namespace KnowledgeEmpire.Core
{
    public sealed class ProgressStore
    {
        // About 200 bytes per answer, so this is tens of thousands of answers.
        private const long MaxBytes = 16 * 1024 * 1024;

        private readonly string _directory;

        public ProgressStore(string directory) => _directory = directory;

        /// <summary>Saved progress, or empty progress. Never throws: a corrupt file is renamed aside.</summary>
        public Progress Load(string campaignId)
        {
            var empty = ProgressRules.EmptyProgress(campaignId);
            var path = PathFor("progress", campaignId);
            if (!File.Exists(path)) return empty;
            Progress? progress;
            try
            {
                progress = new FileInfo(path).Length <= MaxBytes ? ProgressJson.Parse(File.ReadAllText(path)) : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Unreadable right now (locked, permissions): not proven corrupt, so leave it where it is.
                return empty;
            }
            if (progress == null)
            {
                SetAside(path);
                return empty;
            }
            // Only a hash collision in the file name could put another campaign's log here; it is not ours.
            return progress.CampaignId == campaignId ? progress : empty;
        }

        /// <summary>Writes progress-&lt;safe id&gt;.json atomically. Throws if the disk refuses, so callers can tell the student.</summary>
        public void Save(Progress progress) =>
            WriteAtomically(PathFor("progress", progress.CampaignId), ProgressJson.Write(progress, indented: false));

        /// <summary>Writes escalations-&lt;safe id&gt;.json exactly as the web page's "Export for your lecturer" does, and returns its path.</summary>
        public string ExportEscalations(Progress progress)
        {
            var path = PathFor("escalations", progress.CampaignId);
            var report = new EscalationReport(progress.CampaignId, progress.Escalations);
            WriteAtomically(path, ProgressJson.Write(report, indented: true));
            return path;
        }

        private string PathFor(string prefix, string campaignId) => Path.Combine(_directory, SafeFileName.For(prefix, campaignId));

        // A crash mid-write leaves the old file whole: the new text goes to a temp file that then replaces it.
        private void WriteAtomically(string path, string text)
        {
            Directory.CreateDirectory(_directory);
            var temp = path + ".tmp";
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        private static void SetAside(string path)
        {
            try
            {
                File.Move(path, $"{path}.corrupt-{DateTime.UtcNow:yyyyMMddHHmmssfff}");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Could not move it; the next save overwrites it, which is the best left to do.
            }
        }
    }
}
