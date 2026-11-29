// A gentle scale pulse, so the selection cursor is easy to spot.
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class Pulse : MonoBehaviour
    {
        [SerializeField] private float amount = 0.05f;
        [SerializeField] private float speed = 3f;

        private void Update()
        {
            var s = 1f + Mathf.Sin(Time.time * speed) * amount;
            transform.localScale = new Vector3(s, 1f, s);
        }
    }
}
