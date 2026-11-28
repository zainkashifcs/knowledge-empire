// Loads the bundled campaign and this device's progress, then logs every hex's state.
using System.IO;
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class Bootstrap : MonoBehaviour
    {
        private void Start()
        {
            // shortcut: WebGL cannot read StreamingAssets with System.IO.File; the WebGL build (M4) needs its own loader.
            var result = CampaignLoader.LoadFile(Path.Combine(Application.streamingAssetsPath, "campaign.json"));
            if (result.Campaign == null)
            {
                foreach (var problem in result.Problems) Debug.LogError($"campaign.json: {problem}");
                return;
            }
            var campaign = result.Campaign;
            var progress = new ProgressStore(Application.persistentDataPath).Load(campaign.Id);
            var states = ProgressRules.HexStates(campaign, progress.Attempts);
            foreach (var concept in campaign.Concepts) Debug.Log($"{concept.Id}: {states[concept.Id]}");
        }
    }
}
