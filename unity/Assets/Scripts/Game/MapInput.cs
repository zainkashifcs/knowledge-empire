// Keys and clicks for the map, through the Input System: arrows or WASD move the selection,
// Tab and Shift+Tab cycle it, Enter or Space chooses, a click selects and chooses a tile.
using KnowledgeEmpire.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KnowledgeEmpire.Game
{
    public sealed class MapInput : MonoBehaviour
    {
        [SerializeField] private MapView map = null!;
        [SerializeField] private Camera view = null!;

        private void Update()
        {
            var keys = Keyboard.current;
            if (keys != null) ReadKeys(keys);
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) Click(mouse.position.ReadValue());
        }

        /// <summary>Escape on the map: back to the start screen (to load another campaign, or change mode).</summary>
        public event System.Action? MenuRequested;

        /// <summary>J on the map: open the journal.</summary>
        public event System.Action? JournalRequested;

        private void ReadKeys(Keyboard keys)
        {
            if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) map.Move(Direction.Up);
            if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) map.Move(Direction.Down);
            if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) map.Move(Direction.Left);
            if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) map.Move(Direction.Right);
            if (keys.tabKey.wasPressedThisFrame) map.Cycle(keys.shiftKey.isPressed ? -1 : 1);
            if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame) map.Choose();
            if (keys.escapeKey.wasPressedThisFrame) MenuRequested?.Invoke();
            if (keys.jKey.wasPressedThisFrame) JournalRequested?.Invoke();
            if (keys.leftBracketKey.wasPressedThisFrame) map.JumpRegion(-1);
            if (keys.rightBracketKey.wasPressedThisFrame) map.JumpRegion(1);
        }

        private void Click(Vector2 screen)
        {
            if (!Physics.Raycast(view.ScreenPointToRay(screen), out var hit, 500f)) return;
            var tile = hit.collider.GetComponentInParent<HexTile>();
            if (tile != null) map.ChooseTile(tile.ConceptId);
        }
    }
}
