// Where the start screen looks for campaign files a lecturer has handed over: Documents\Knowledge Empire\campaigns
// (created on first use) and the folder beside the game's exe. Only reads directory listings; nothing leaves the device.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public static class CampaignFolder
    {
        public static string Documents()
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(EditorHooks.CampaignFolderOverride)) return EditorHooks.CampaignFolderOverride;
#endif
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Knowledge Empire", "campaigns");
            try { Directory.CreateDirectory(folder); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogError($"The campaigns folder could not be created: {e.Message}"); }
            return folder;
        }

        public static IReadOnlyList<string> Folders()
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(EditorHooks.CampaignFolderOverride)) return new[] { EditorHooks.CampaignFolderOverride };
#endif
            var besideExe = Path.GetDirectoryName(Application.dataPath) ?? "";
            return new[] { Documents(), besideExe }.Where(f => f != "").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        public static IReadOnlyList<string> List() => Folders().SelectMany(f => CampaignFiles.Candidates(f, Files(f))).ToArray();

        private static IEnumerable<string> Files(string folder)
        {
            // Both layouts: name.json directly inside, and name/campaign.json (an export folder; its audio is read later).
            try
            {
                if (!Directory.Exists(folder)) return new string[0];
                var exports = Directory.GetDirectories(folder).Select(d => Path.Combine(d, "campaign.json")).Where(File.Exists);
                return Directory.GetFiles(folder, "*.json", SearchOption.TopDirectoryOnly).Concat(exports).ToArray();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return new string[0]; }
        }
    }
}
