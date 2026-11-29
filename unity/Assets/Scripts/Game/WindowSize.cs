// The Windows player opens as a 1280x720 window on the first run after each new build, and always with -fpslog so
// frame-rate figures stay comparable. Otherwise Unity's saved window size (the student's own resize) is kept.
using System.Linq;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    internal static class WindowSize
    {
        private const string Key = "KnowledgeEmpire.WindowSizedForBuild";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer) return;
            var fpslog = System.Environment.GetCommandLineArgs().Contains("-fpslog");
            if (!fpslog && PlayerPrefs.GetString(Key, "") == Application.buildGUID) return;
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            PlayerPrefs.SetString(Key, Application.buildGUID);
            PlayerPrefs.Save();
        }
    }
}
