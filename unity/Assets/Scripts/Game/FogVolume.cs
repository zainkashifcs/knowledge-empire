// Soft cloud quads over a fogged tile, drifting slowly. Lift() fades them and removes the fog.
using System.Collections;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class FogVolume : MonoBehaviour
    {
        [SerializeField] private Transform[] puffs = new Transform[0];
        [SerializeField] private float drift = 0.12f;
        [SerializeField] private float liftSeconds = 0.8f;

        private Vector3[] _home = new Vector3[0];
        private MaterialPropertyBlock? _block;
        private float _phase;

        private void Awake()
        {
            _home = System.Array.ConvertAll(puffs, p => p.localPosition);
            _phase = Random.value * 10f;
        }

        private void Update()
        {
            var t = Time.time * 0.25f + _phase;
            for (var i = 0; i < puffs.Length; i++)
                puffs[i].localPosition = _home[i] + new Vector3(Mathf.Sin(t + i * 1.7f), 0f, Mathf.Cos(t * 0.8f + i)) * drift;
            var view = Camera.main;
            if (view == null) return;
            foreach (var puff in puffs) puff.rotation = view.transform.rotation;
        }

        public void Lift() => StartCoroutine(Fade());

        private IEnumerator Fade()
        {
            _block ??= new MaterialPropertyBlock();
            for (var t = 0f; t < liftSeconds; t += Time.deltaTime)
            {
                var k = 1f - t / liftSeconds;
                foreach (var puff in puffs)
                {
                    puff.localScale *= 1f + Time.deltaTime * 0.6f;
                    var r = puff.GetComponent<Renderer>();
                    r.GetPropertyBlock(_block);
                    _block.SetColor("_BaseColor", new Color(0.84f, 0.88f, 0.95f, 0.78f * k));
                    r.SetPropertyBlock(_block);
                }
                transform.position += Vector3.up * Time.deltaTime * 0.6f;
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
