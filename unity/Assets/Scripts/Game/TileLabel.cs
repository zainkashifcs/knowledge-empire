// The words on a tile: its title (or "?" while fogged) and a state icon beside the state word,
// facing the camera, so a state never depends on colour or light alone.
using KnowledgeEmpire.Core;
using TMPro;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class TileLabel : MonoBehaviour
    {
        [SerializeField] private TextMeshPro title = null!;
        [SerializeField] private TextMeshPro stateWord = null!;
        [SerializeField] private MeshRenderer icon = null!;
        [Tooltip("One per HexState, in enum order.")]
        [SerializeField] private Material[] icons = new Material[5];
        [SerializeField] private Transform plate = null!;

        private const float PlateTop = 1.92f; // the compact plate's top edge, in label units
        private const float PlatePadding = 0.8f; // plate width beyond its widest line, in label units

        private static readonly string[] Words = { "Unavailable", "Fogged", "Open", "Contested", "Cleared" };

        public static string Word(HexState state) => Words[(int)state];

        public void Set(string conceptTitle, HexState state) => Set(conceptTitle, state, Word(state), icons[(int)state]);

        /// <summary>As above, with the word and icon given: a cleared tile shows its tier (Camp, Village, Town hall).</summary>
        public void Set(string conceptTitle, HexState state, string word, Material stateIcon)
        {
            title.text = state == HexState.fogged ? "?" : conceptTitle;
            stateWord.text = word;
            icon.sharedMaterial = stateIcon;
            var dim = state == HexState.unavailable || state == HexState.fogged;
            title.alpha = dim ? 0.8f : 1f;
            FitPlate();
        }

        /// <summary>Scales the whole label so its text is `emPixels` tall on a 720-pixel-high screen,
        /// and cuts the title to one line so the plate is at most `maxWorldWidth` wide.</summary>
        public void SizeFor(Camera view, float emPixels, float maxWorldWidth)
        {
            var distance = Vector3.Distance(view.transform.position, transform.position);
            var unitsPer720Pixel = 2f * distance * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) / 720f;
            // A TextMeshPro em is a tenth of its font size in world units.
            var scale = emPixels * unitsPer720Pixel / (0.1f * title.fontSize);
            transform.localScale = Vector3.one * scale;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.overflowMode = TextOverflowModes.Ellipsis;
            title.rectTransform.sizeDelta = new Vector2(maxWorldWidth / scale - PlatePadding, title.rectTransform.sizeDelta.y);
            FitPlate();
        }

        /// <summary>A world sign rather than a tile label: a title and a line of text, no state icon.</summary>
        public void SetSign(string signTitle, string line)
        {
            title.text = signTitle;
            stateWord.text = line;
            icon.gameObject.SetActive(false);
            FitPlate();
        }

        /// <summary>World height of the plate's top edge above the label's origin.</summary>
        public float TopHeight => PlateTop * transform.localScale.y;

        // A compact plate: the title and the state row close together, so the tile and its building show above it.
        private void FitPlate()
        {
            title.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            stateWord.transform.localPosition = new Vector3(stateWord.transform.localPosition.x, 0.55f, 0f);
            plate.localPosition = new Vector3(0f, 1.02f, 0.03f);
            title.ForceMeshUpdate();
            stateWord.ForceMeshUpdate();
            var wordWidth = stateWord.textBounds.size.x;
            // The icon sits just left of the state word; the pair is centred under the title.
            stateWord.transform.localPosition = new Vector3(0.45f, stateWord.transform.localPosition.y, 0f);
            icon.transform.localPosition = new Vector3(0.45f - wordWidth / 2f - 0.55f, stateWord.transform.localPosition.y, 0f);
            var titleWidth = Mathf.Min(title.textBounds.size.x, title.rectTransform.sizeDelta.x);
            var width = Mathf.Max(titleWidth, wordWidth + 1.4f) + PlatePadding;
            plate.localScale = new Vector3(width, PlateTop - 0.12f, 1f);
        }

        private void LateUpdate()
        {
            // Upright and turned toward the camera about Y only, so it never leans back into its own tile.
            var view = Camera.main;
            if (view == null) return;
            var flat = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up);
            if (flat.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(flat);
        }
    }
}
