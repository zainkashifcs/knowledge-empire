// A road from a prerequisite to the concept that builds on it, made of a segment repeated end to end.
// Unlit it is a dull path, so the "builds on" structure always shows; lit, it glows and its lamps come on.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class RoadView : MonoBehaviour
    {
        [Tooltip("One segment, running from its origin toward local +Z.")]
        [SerializeField] private MeshRenderer strip = null!;
        [SerializeField] private float segmentLength = 1f;
        [SerializeField] private Material dark = null!;
        [SerializeField] private Material lit = null!;

        private readonly List<MeshRenderer> _pieces = new();
        private GameObject[] _lamps = new GameObject[0];

        public bool Lit { get; private set; }

        /// <summary>Lays whole segments along each leg of `points`, stretched slightly so they meet both ends; legs climb with the terrain.</summary>
        public void Lay(IReadOnlyList<Vector3> points)
        {
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var scale = strip.transform.localScale;
            _pieces.Clear();
            for (var leg = 0; leg + 1 < points.Count; leg++)
            {
                var from = points[leg];
                var to = points[leg + 1];
                var length = Vector3.Distance(from, to);
                if (length < 1e-3f) continue;
                var rotation = Quaternion.LookRotation(to - from, Vector3.up);
                var count = Mathf.Max(1, Mathf.RoundToInt(length / segmentLength));
                var stretch = length / (count * segmentLength);
                for (var i = 0; i < count; i++)
                {
                    var piece = _pieces.Count == 0 ? strip : Instantiate(strip, transform);
                    piece.transform.SetPositionAndRotation(from + (to - from).normalized * (i * segmentLength * stretch), rotation);
                    piece.transform.localScale = new Vector3(scale.x, scale.y, scale.z * stretch);
                    _pieces.Add(piece);
                }
            }
        }

        public void AddLamps(GameObject[] lamps) => _lamps = lamps;

        public void SetLit(bool on, bool animate)
        {
            Lit = on;
            StopAllCoroutines();
            if (on && animate) StartCoroutine(LightUp());
            else Apply(on, _lamps.Length);
        }

        // The lamps come on one after another, from the cleared tile outward.
        private IEnumerator LightUp()
        {
            for (var i = 0; i <= _lamps.Length; i++)
            {
                Apply(true, i);
                yield return new WaitForSeconds(0.12f);
            }
        }

        private void Apply(bool on, int lampsOn)
        {
            foreach (var piece in _pieces) piece.sharedMaterial = on ? lit : dark;
            for (var i = 0; i < _lamps.Length; i++) _lamps[i].SetActive(on && i < lampsOn);
        }
    }
}
