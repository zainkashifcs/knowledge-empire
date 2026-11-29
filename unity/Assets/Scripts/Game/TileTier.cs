// The upgrade pieces on one tile: the tier building (camp, village, town hall) 0.55 m behind the centre so the
// label's side stays clear, the surroundings that come with it (one at Camp, three from Village), chimney
// smoke from Village, and the small "ready to revisit" pennant. A change rises with a puff of dust; with
// Motion.Reduced it swaps at once and nothing smokes.
using System;
using System.Collections.Generic;
using System.Linq;
using KnowledgeEmpire.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KnowledgeEmpire.Game
{
    internal sealed class TileTier
    {
        // Chimney tops in each building's local space, by eye.
        private static readonly Vector3[] Chimneys = { Vector3.zero, new(0.22f, 0.78f, 0.08f), new(-0.42f, 0.98f, 0.18f) };
        private readonly PlaceholderSet _set;
        private readonly Transform _parent;
        private readonly Func<Vector3> _top;
        private readonly IReadOnlyList<(GameObject Prefab, Vector3 At, Quaternion Turn)> _around;
        private readonly List<GameObject> _extras = new();
        private GameObject? _building;
        private GameObject? _pennant;

        public TileTier(PlaceholderSet set, Transform parent, Func<Vector3> top, IReadOnlyList<(GameObject, Vector3, Quaternion)> around)
        {
            _set = set;
            _parent = parent;
            _top = top;
            _around = around;
        }

        public Tier Current { get; private set; }

        /// <summary>The top of the town hall's mast (from the modeller's note), where the banner flies; null below Town hall.</summary>
        public Vector3? MastTop => Current == Tier.townHall ? _top() + new Vector3(0f, 0f, 0.55f) + new Vector3(0.675f, 1.27f, -0.17f) : null;

        public void Set(Tier tier, bool animate)
        {
            if (tier == Current) return;
            Current = tier;
            var moving = animate && !Motion.Reduced;
            if (_building != null)
            {
                if (moving) TierRise.Sink(_building);
                else Object.Destroy(_building);
                _building = null;
            }
            foreach (var extra in _extras) Object.Destroy(extra);
            _extras.Clear();
            if (tier == Tier.none || _set.tierBuildings.Length < 3) return;
            var at = _top() + new Vector3(0f, 0f, 0.55f); // further back than the kit note's 0.2 m: our label stands in front of the tile and would hide it
            _building = Object.Instantiate(_set.tierBuildings[(int)tier - 1], at, Quaternion.identity, _parent);
            foreach (var (prefab, place, turn) in _around.Take(tier == Tier.camp ? 1 : 3)) _extras.Add(Object.Instantiate(prefab, place, turn, _parent));
            if (tier >= Tier.village && _set.chimneySmoke != null && !Motion.Reduced)
                Object.Instantiate(_set.chimneySmoke, _building.transform.TransformPoint(Chimneys[(int)tier - 1]), _set.chimneySmoke.transform.rotation, _building.transform);
            if (!moving) return;
            TierRise.Rise(_building);
            if (_set.chimneySmoke == null) return;
            var dust = Object.Instantiate(_set.chimneySmoke, at, _set.chimneySmoke.transform.rotation, _parent);
            var main = dust.GetComponent<ParticleSystem>().main;
            main.loop = false;
            Object.Destroy(dust, 2.5f);
        }

        public void SetRevisit(bool ready)
        {
            if (ready && _pennant == null && _set.revisitMarker != null)
                _pennant = Object.Instantiate(_set.revisitMarker, _top() + new Vector3(0.62f, 0f, 0.38f), Quaternion.identity, _parent);
            if (ready || _pennant == null) return;
            Object.Destroy(_pennant);
            _pennant = null;
        }
    }
}
