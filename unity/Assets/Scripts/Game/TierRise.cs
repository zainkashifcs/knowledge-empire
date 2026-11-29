// A tile building rising out of the ground when its tier goes up, or the old one sinking away.
using System.Collections;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class TierRise : MonoBehaviour
    {
        private const float Seconds = 0.7f;

        public static void Rise(GameObject building) => building.AddComponent<TierRise>().StartCoroutine(Move(building.transform, true));

        public static void Sink(GameObject building) => building.AddComponent<TierRise>().StartCoroutine(Move(building.transform, false));

        private static IEnumerator Move(Transform t, bool up)
        {
            var rest = t.position;
            var size = t.localScale;
            for (var time = 0f; time < Seconds; time += Time.deltaTime)
            {
                var k = time / Seconds;
                var eased = up ? 1f - (1f - k) * (1f - k) * (1f - k) : k * k;
                var amount = up ? eased : 1f - eased;
                t.position = rest + Vector3.down * (0.45f * (1f - amount));
                t.localScale = size * Mathf.Lerp(0.4f, 1f, amount);
                yield return null;
            }
            if (!up)
            {
                Destroy(t.gameObject);
                yield break;
            }
            t.position = rest;
            t.localScale = size;
        }
    }
}
