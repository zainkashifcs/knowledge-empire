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

        /// <summary>Lays whole segments from `from` to `to`, stretched slightly so they meet both ends.</summary>
        public void Lay(Vector3 from, Vector3 to)
        {
            var length = Vector3.Distance(from, to);
            transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
            var count = Mathf.Max(1, Mathf.RoundToInt(length / segmentLength));
            var stretch = length / (count * segmentLength);
            var scale = strip.transform.localScale;
            _pieces.Clear();
            for (var i = 0; i < count; i++)
            {
                var piece = i == 0 ? strip : Instantiate(strip, transform);
                piece.transform.localPosition = new Vector3(0f, 0f, i * segmentLength * stretch);
                piece.transform.localRotation = Quaternion.identity;
                piece.transform.localScale = new Vector3(scale.x, scale.y, scale.z * stretch);
                _pieces.Add(piece);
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
