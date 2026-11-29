// A banner on a pole that rises out of a cleared tile once, then flutters gently.
using System.Collections;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class BannerRaise : MonoBehaviour
    {
        [SerializeField] private Transform riser = null!;
        [SerializeField] private Transform cloth = null!;
        [SerializeField] private float loweredY = -1.3f;
        [SerializeField] private float seconds = 0.9f;

        public bool Rising { get; private set; }

        public void Show(bool animate)
        {
            if (animate) StartCoroutine(Rise());
            else riser.localPosition = Vector3.zero;
        }

        private IEnumerator Rise()
        {
            Rising = true;
            for (var t = 0f; t < seconds; t += Time.deltaTime)
            {
                var k = t / seconds;
                var eased = 1f - (1f - k) * (1f - k) * (1f - k);
                riser.localPosition = new Vector3(0f, Mathf.LerpUnclamped(loweredY, 0f, eased), 0f);
                yield return null;
            }
            riser.localPosition = Vector3.zero;
            Rising = false;
        }

        private void Update()
        {
            var view = Camera.main;
            if (view != null)
            {
                var flat = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up);
                if (flat.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(flat);
            }
            // A gentle sway and ripple; still under Reduce motion.
            cloth.localRotation = Motion.Reduced ? Quaternion.identity : Quaternion.Euler(0f, Mathf.Sin(Time.time * 2.1f) * 8f, Mathf.Sin(Time.time * 3.3f + 1f) * 2.5f);
        }
    }
}
