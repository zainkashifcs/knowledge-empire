// The bundled default campaign (a copy of public/fixture-campaign.json), loaded once for tests.
using System.IO;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using UnityEngine;

namespace KnowledgeEmpire.Tests
{
    internal static class SampleCampaign
    {
        private static Campaign? _loaded;

        // interface; queue, stack, uset build on interface; deque on queue and stack; list on deque; sset on uset.
        public static Campaign Load()
        {
            if (_loaded != null) return _loaded;
            var result = CampaignLoader.LoadFile(Path.Combine(Application.streamingAssetsPath, "campaign.json"));
            Assert.IsNotNull(result.Campaign, string.Join("; ", result.Problems));
            return _loaded = result.Campaign!;
        }

        public static Attempt Right(string conceptId) => ProgressFixtures.Attempt($"{conceptId}-q", conceptId, true);

        public static Attempt Wrong(string conceptId) => ProgressFixtures.Attempt($"{conceptId}-q", conceptId, false);
    }
}
