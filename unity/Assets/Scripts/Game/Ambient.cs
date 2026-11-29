// The world's quiet life, in one Update: trees sway a little, windmill sails turn, boats bob, cloud shadows
// drift, the water moves and now and then a bird or two crosses the sky. With Motion.Reduced none of it runs:
// everything holds still, checked every frame so the start screen's switch takes effect at once.
using System.Collections.Generic;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class Ambient : MonoBehaviour
    {
        private readonly List<(Transform T, Quaternion Home, float Phase, Renderer? Seen)> _trees = new();
        private readonly List<(Transform T, Vector3 Home, float Phase)> _boats = new();
        private readonly List<Transform> _sails = new();
        private readonly List<Transform> _birds = new();
        private Material? _clouds;
        private GameObject? _bird;
        private Bounds _area;
        private float _nextBird;
        private Material? _water;
        private float _waterSpeed;
        private bool? _wasReduced;

        /// <summary>The sea and river material, whose motion stops under Reduce motion.</summary>
        public void UseWater(Material water)
        {
            _water = water;
            _waterSpeed = water.GetFloat("_Speed");
            _wasReduced = null;
        }

        public void Init(IEnumerable<Transform> trees, IEnumerable<Transform> boats, IEnumerable<Transform> sails, Material? clouds, GameObject? bird, Bounds area)
        {
            foreach (var t in trees) _trees.Add((t, t.localRotation, Random.value * 6.3f, t.GetComponentInChildren<Renderer>()));
            foreach (var b in boats) _boats.Add((b, b.position, Random.value * 6.3f));
            _sails.AddRange(sails);
            _clouds = clouds;
            _bird = bird;
            _area = area;
            _nextBird = Time.time + 4f;
        }

        private void Update()
        {
            var reduced = Motion.Reduced;
            if (reduced != _wasReduced)
            {
                var wasReduced = _wasReduced == true;
                _wasReduced = reduced;
                if (_water != null) _water.SetFloat("_Speed", reduced ? 0f : _waterSpeed);
                foreach (var b in _birds) if (b != null) b.gameObject.SetActive(!reduced);
                // Chimney smoke and dust motes anywhere in the world stop (and clear) or start again with the switch.
                foreach (var particles in GetComponentsInChildren<ParticleSystem>(true))
                    if (reduced) particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    else if (wasReduced && particles.main.loop) particles.Play(true); // looping ones only: never replay a one-off burst
            }
            if (reduced) return;
            var t = Time.time;
            // Only trees some camera draws (on screen or casting a shadow on it) sway; the rest are left alone.
            foreach (var (tree, rest, phase, seen) in _trees)
                if (seen == null || seen.isVisible) tree.localRotation = rest * Quaternion.Euler(Mathf.Sin(t * 1.3f + phase) * 1.6f, 0f, Mathf.Sin(t * 0.9f + phase * 1.7f) * 1.2f);
            foreach (var (boat, rest, phase) in _boats)
            {
                boat.position = rest + Vector3.up * (Mathf.Sin(t * 1.4f + phase) * 0.03f);
                boat.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.1f + phase) * 3f, boat.localEulerAngles.y, 0f);
            }
            foreach (var sail in _sails) sail.Rotate(0f, 0f, 40f * Time.deltaTime, Space.Self);
            if (_clouds != null) _clouds.mainTextureOffset = new Vector2(t * 0.004f, t * 0.0025f);
            Birds(t);
        }

        // One to three birds fly straight across, high over the land, then are gone.
        private void Birds(float t)
        {
            if (_bird != null && t >= _nextBird)
            {
                _nextBird = t + Random.Range(9f, 16f);
                var z = _area.center.z + Random.Range(-0.5f, 0.5f) * _area.size.z;
                var count = Random.Range(1, 4);
                for (var k = 0; k < count; k++)
                {
                    var b = Instantiate(_bird, new Vector3(_area.min.x - 2f - k * 0.5f, 3.2f + k * 0.15f, z + k * 0.35f), Quaternion.identity, transform);
                    _birds.Add(b.transform);
                }
            }
            for (var k = _birds.Count - 1; k >= 0; k--)
            {
                var b = _birds[k];
                b.position += Vector3.right * (1.8f * Time.deltaTime);
                b.localScale = new Vector3(1f, Mathf.Abs(Mathf.Sin(t * 9f + k)) * 0.7f + 0.3f, 1f);
                if (b.position.x <= _area.max.x + 2f) continue;
                Destroy(b.gameObject);
                _birds.RemoveAt(k);
            }
        }
    }
}
