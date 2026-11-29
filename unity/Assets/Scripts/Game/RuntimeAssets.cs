// Meshes, materials and textures made at runtime for one world: destroyed with it, so rebuilding the world
// for another campaign never leaks the old one (destroying a GameObject does not free assets made with `new`).
using System.Collections.Generic;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class RuntimeAssets : MonoBehaviour
    {
        private readonly List<Object> _owned = new();

        /// <summary>Registers `asset` with the RuntimeAssets on `under` or its parents (added to `under` if none).</summary>
        /// <summary>Small props skip the shadow pass: their shadows are a few pixels, the pass draws them once per cascade.</summary>
        public static void NoShadows(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public static T Track<T>(Transform under, T asset) where T : Object
        {
            var owner = under.GetComponentInParent<RuntimeAssets>() ?? under.gameObject.AddComponent<RuntimeAssets>();
            owner._owned.Add(asset);
            return asset;
        }

        private void OnDestroy()
        {
            foreach (var asset in _owned) if (asset != null) Destroy(asset);
            _owned.Clear();
        }
    }
}
