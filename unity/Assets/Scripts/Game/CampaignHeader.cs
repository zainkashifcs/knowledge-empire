// The small header at the top of the screen: campaign title, its source, and a warning for the sample.
using KnowledgeEmpire.Core;
using TMPro;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class CampaignHeader : MonoBehaviour
    {
        /// <summary>The bundled fixture names itself this way (SAMPLE_PUBLISHER in lib/storage.ts); it is never a lecturer's campaign.</summary>
        public const string SamplePublisher = "Sample data";

        [SerializeField] private TextMeshProUGUI title = null!;
        [SerializeField] private TextMeshProUGUI source = null!;
        [SerializeField] private TextMeshProUGUI sample = null!;

        public static bool IsSample(Campaign campaign) => campaign.PublishedBy == SamplePublisher;

        public void Show(Campaign campaign)
        {
            title.text = campaign.Title;
            source.text = $"Source: {campaign.Source.Title}";
            sample.gameObject.SetActive(IsSample(campaign));
            // The panel is pinned top right and grows leftward, so a long title is not cut off at the screen edge.
            var panel = (RectTransform)transform;
            var width = Mathf.Max(title.preferredWidth, source.preferredWidth) + 2f * title.rectTransform.anchoredPosition.x;
            panel.sizeDelta = new Vector2(Mathf.Clamp(width, 460f, 760f), panel.sizeDelta.y);
        }
    }
}
