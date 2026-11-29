// Editor-only stopwatch lines for the start-up work (world build, fog textures, audio manifests, the start scroll),
// so a long first frame can be traced. Compiled out of players by [Conditional].
using System.Diagnostics;

namespace KnowledgeEmpire.Game
{
    internal static class StartupTiming
    {
        [Conditional("UNITY_EDITOR")]
        public static void Log(string what, Stopwatch watch) =>
            UnityEngine.Debug.Log($"Start-up timing: {what} {watch.Elapsed.TotalMilliseconds:F1} ms (frame {UnityEngine.Time.frameCount})");
    }
}
