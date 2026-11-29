// The "Reduce motion" setting, chosen on the start screen and kept with PlayerPrefs (default off).
// Anything that animates reads Motion.Reduced and shows its end state at once when it is on.
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public static class Motion
    {
        private const string Key = "KnowledgeEmpire.ReduceMotion";

        public static bool Reduced
        {
            get => PlayerPrefs.GetInt(Key, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }
    }
}
