// A raised hex tile. Each state has its own child "look" (a base with a cap, or nothing), and exactly
// one is shown; an unavailable tile's look is empty and its rubble piece stands on the ground.
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class HexTile : MonoBehaviour
    {
        [Tooltip("One per HexState, in enum order: unavailable, fogged, open, contested, cleared. Empty entries show nothing.")]
        [SerializeField] private GameObject?[] looks = new GameObject?[5];
        [SerializeField] private float height = 0.35f;
        [SerializeField] private float sunkHeight = 0f;

        private HexState _state = HexState.open;

        public string ConceptId { get; private set; } = "";

        /// <summary>World height of the tile's top surface, where things stand.</summary>
        public float TopY => transform.position.y + (_state == HexState.unavailable ? sunkHeight : height);

        public void Bind(string conceptId) => ConceptId = conceptId;

        public void SetState(HexState state)
        {
            _state = state;
            for (var i = 0; i < looks.Length; i++)
                if (looks[i] != null) looks[i]!.SetActive(i == (int)state);
        }
    }
}
