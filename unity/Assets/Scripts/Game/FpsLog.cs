// Started with the command-line argument -fpslog, the player measures the frame rate for 15 seconds after a
// 3 second warm-up (behind the start screen, with the map drawn) and writes one line to Player.log. No counter on screen.
using System.Linq;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class FpsLog : MonoBehaviour
    {
        private const float Warmup = 3f;
        private const float Window = 15f;
        private float _start = -1f;
        private readonly System.Collections.Generic.List<float> _times = new();
        private float _worstAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfAsked()
        {
            if (!System.Environment.GetCommandLineArgs().Contains("-fpslog")) return;
            var go = new GameObject("FPS log");
            DontDestroyOnLoad(go);
            go.AddComponent<FpsLog>();
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup < Warmup) return;
            if (_start < 0f) { _start = Time.realtimeSinceStartup; return; }
            var elapsed = Time.realtimeSinceStartup - _start;
            if (_times.Count == 0 || Time.unscaledDeltaTime > _times.Max()) _worstAt = elapsed;
            _times.Add(Time.unscaledDeltaTime);
            if (elapsed < Window) return;
            var slow = _times.OrderByDescending(t => t).Take(Mathf.Max(1, _times.Count / 100)).Average();
            Debug.Log($"fpslog: average {_times.Count / elapsed:F1} fps, 1% low {1f / slow:F1} fps, minimum {1f / _times.Max():F1} fps (worst frame at {_worstAt:F1} s) over {elapsed:F1} s at {Screen.width}x{Screen.height} (vSync {QualitySettings.vSyncCount})");
            Destroy(gameObject);
        }
    }
}
