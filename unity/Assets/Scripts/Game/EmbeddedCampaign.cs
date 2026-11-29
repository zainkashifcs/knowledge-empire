// On WebGL, System.IO cannot read StreamingAssets (that would take a web request, and this client makes
// none), so the WebGL build embeds campaign.json as a Resources TextAsset at build time (PlayerBuild.BuildWebGL).
// Everywhere else this returns null and the campaign is read from StreamingAssets as before.
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public static class EmbeddedCampaign
    {
        /// <summary>The Resources name the build script writes the campaign under.</summary>
        public const string ResourceName = "EmbeddedCampaign";

        public static CampaignResult? Load()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var asset = Resources.Load<TextAsset>(ResourceName);
            return asset == null
                ? new CampaignResult(null, new[] { "this WebGL build has no embedded campaign; rebuild it with PlayerBuild.BuildWebGL" })
                : CampaignLoader.Parse(asset.text);
#else
            return null;
#endif
        }
    }
}
