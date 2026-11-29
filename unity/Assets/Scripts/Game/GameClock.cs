// The time attempts are stamped with and revisits are judged against. In the Editor a hook can move it
// (to check the Town hall without waiting); a build always uses the real clock.
using System;

namespace KnowledgeEmpire.Game
{
    public static class GameClock
    {
#if UNITY_EDITOR
        /// <summary>Editor only: set by EditorHooks.SetNow; null is the real clock.</summary>
        public static DateTimeOffset? Override;
#endif

        public static DateTimeOffset Now
        {
            get
            {
#if UNITY_EDITOR
                if (Override is { } set) return set;
#endif
                return DateTimeOffset.UtcNow;
            }
        }

        public static string Stamp() => Now.UtcDateTime.ToString("o");
    }
}
