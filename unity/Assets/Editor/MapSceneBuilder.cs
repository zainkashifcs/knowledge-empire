// Builds Assets/Scenes/Map.unity: camera with post-processing, warm low key light, cool ambient,
// the Volume (tilt-shift depth of field, bloom, vignette, warm grade), the map object and the caption.
using KnowledgeEmpire.Game;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static KnowledgeEmpire.EditorTools.PlaceholderPrefabs;

namespace KnowledgeEmpire.EditorTools
{
    internal static class MapSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Map.unity";
        private const string ProfilePath = "Assets/Settings/MapVolumeProfile.asset";

        public static void Build(string setPath)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Loaded after NewScene, which unloads assets nothing references and would leave these destroyed.
            var set = AssetDatabase.LoadAssetAtPath<PlaceholderSet>(setPath);
            var pixel = FontAssets.Get(FontAssets.Pixel);
            var regular = FontAssets.Get(FontAssets.Regular);
            var bold = FontAssets.Get(FontAssets.Bold);
            var view = Camera();
            Sun();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.55f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.39f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.2f, 0.25f);
            RenderSettings.skybox = null;
            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Profile();

            var map = new GameObject("Map");
            var mapView = map.AddComponent<MapView>();
            Wire(mapView, "set", set);
            Wire(mapView, "view", view);
            Wire(mapView, "volume", volume);
            // Wide enough that every link shows a stretch of road between its tiles at ground level.
            var layout = new SerializedObject(mapView);
            layout.FindProperty("spacing").floatValue = 1.75f;
            layout.FindProperty("lampSpacing").floatValue = 0.55f;
            layout.ApplyModifiedPropertiesWithoutUndo();
            var input = map.AddComponent<MapInput>();
            Wire(input, "map", mapView);
            Wire(input, "view", view);
            var boot = map.AddComponent<Bootstrap>();
            Wire(boot, "map", mapView);
            var (canvas, caption) = CaptionCanvas(mapView, pixel, regular, bold);
            Wire(boot, "header", Header(canvas, pixel, regular));
            var (problemScreen, problemText) = ProblemScreen(canvas, regular);
            Wire(boot, "problemScreen", problemScreen);
            Wire(boot, "problemText", problemText);
            var loop = map.AddComponent<QuestionLoop>();
            Wire(loop, "boot", boot);
            Wire(loop, "map", mapView);
            Wire(loop, "mapInput", input);
            Wire(loop, "caption", caption);
            Wire(loop, "set", set);
            Wire(loop, "canvas", canvas);
            EventSystem();

            // VS Rival: the rival and its status line exist in the scene but stay idle and hidden in Solo.
            var rival = map.AddComponent<RivalGame>();
            Wire(rival, "boot", boot);
            Wire(rival, "map", mapView);
            Wire(rival, "set", set);
            var (statusBar, statusText) = Banner(canvas, "Rival Status", -12f, 58f, bold, 20f, "Simulated rival");
            var (summary, summaryText) = Banner(canvas, "Rival Summary", -76f, 64f, regular, 17f, null);
            Wire(rival, "statusBar", statusBar);
            Wire(rival, "statusText", statusText);
            Wire(rival, "summary", summary);
            Wire(rival, "summaryText", summaryText);
            // The start screen comes first; the map takes no input until Start.
            input.enabled = false;
            var start = map.AddComponent<StartScreen>();
            Wire(start, "boot", boot);
            Wire(start, "mapInput", input);
            Wire(start, "rival", rival);
            Wire(start, "set", set);
            Wire(start, "canvas", canvas);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static Camera Camera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var view = go.AddComponent<Camera>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.14f, 0.24f, 0.33f);
            view.fieldOfView = DioramaCamera.FieldOfView;
            go.transform.rotation = Quaternion.Euler(DioramaCamera.Pitch, 0f, 0f);
            go.transform.position = new Vector3(0f, 10f, -13f);
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            return view;
        }

        private static void Sun()
        {
            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.85f, 0.66f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.8f;
            // Low, from behind the camera and to the left, so sprites are lit and shadows fall away from view.
            light.transform.rotation = Quaternion.Euler(30f, 32f, 0f);
        }

        private static VolumeProfile Profile()
        {
            AssetDatabase.DeleteAsset(ProfilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            var dof = Add<DepthOfField>(profile);
            dof.mode.Override(DepthOfFieldMode.Bokeh);
            dof.focusDistance.Override(16f);
            dof.focalLength.Override(260f);
            dof.aperture.Override(2.8f);
            dof.bladeCount.Override(6);
            var bloom = Add<Bloom>(profile);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(0.9f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(new Color(1f, 0.88f, 0.7f));
            var vignette = Add<Vignette>(profile);
            vignette.intensity.Override(0.36f);
            vignette.smoothness.Override(0.5f);
            var grade = Add<ColorAdjustments>(profile);
            grade.saturation.Override(12f);
            grade.contrast.Override(8f);
            grade.colorFilter.Override(new Color(1f, 0.95f, 0.87f));
            var white = Add<WhiteBalance>(profile);
            white.temperature.Override(10f);
            Add<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        // Mouse clicks on the panel go through uGUI; keys are read by the panel itself, so the module's
        // own move, submit and cancel actions are cleared and can never act a second time.
        private static void EventSystem()
        {
            var go = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem));
            var module = go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            module.move = null;
            module.submit = null;
            module.cancel = null;
        }

        // A hidden dark strip at the top left: the rival's status line (with a fixed second line) or its summary.
        private static (GameObject Panel, TextMeshProUGUI Text) Banner(Transform canvas, string name, float top, float height,
            TMP_FontAsset font, float size, string? secondLine)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvas, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(18f, top);
            rect.sizeDelta = new Vector2(600f, height);
            panel.GetComponent<Image>().color = new Color(0.07f, 0.06f, 0.05f, 0.82f);
            var text = UiText("Text", panel.transform, font, size, new Vector2(14f, -6f), Color.white);
            text.rectTransform.sizeDelta = new Vector2(572f, height - 8f);
            text.textWrappingMode = TextWrappingModes.Normal;
            if (secondLine != null)
            {
                var second = UiText("Note", panel.transform, FontAssets.Get(FontAssets.Regular), 16f, new Vector2(14f, -32f), new Color(1f, 0.83f, 0.45f));
                second.text = secondLine;
            }
            panel.SetActive(false);
            return (panel, text);
        }

        // Hidden until campaign.json cannot be used; then it covers everything with what is wrong and where the file goes.
        private static (GameObject Screen, TextMeshProUGUI Text) ProblemScreen(Transform canvas, TMP_FontAsset regular)
        {
            var screen = new GameObject("Problem Screen", typeof(RectTransform), typeof(Image));
            screen.transform.SetParent(canvas, false);
            var rect = screen.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            screen.GetComponent<Image>().color = new Color(0.07f, 0.08f, 0.11f, 0.97f);
            var text = UiText("Message", screen.transform, regular, 24f, Vector2.zero, Color.white);
            text.rectTransform.anchorMin = new Vector2(0.1f, 0.1f);
            text.rectTransform.anchorMax = new Vector2(0.9f, 0.9f);
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            screen.SetActive(false);
            return (screen, text);
        }

        private static CampaignHeader Header(Transform canvas, TMP_FontAsset pixel, TMP_FontAsset regular)
        {
            var panel = new GameObject("Campaign Header", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvas, false);
            var rect = panel.GetComponent<RectTransform>();
            // Top right, so the question panel can use the whole left side.
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-18f, -12f);
            rect.sizeDelta = new Vector2(460f, 84f);
            panel.GetComponent<Image>().color = new Color(0.07f, 0.06f, 0.05f, 0.8f);
            var title = UiText("Title", panel.transform, pixel, 22f, new Vector2(14f, -6f), Color.white);
            var source = UiText("Source", panel.transform, regular, 16f, new Vector2(14f, -34f), new Color(0.9f, 0.9f, 0.9f));
            var sample = UiText("Sample", panel.transform, regular, 15f, new Vector2(14f, -56f), new Color(1f, 0.83f, 0.45f));
            sample.text = "This is a sample campaign with placeholder questions.";
            var header = panel.AddComponent<CampaignHeader>();
            Wire(header, "title", title);
            Wire(header, "source", source);
            Wire(header, "sample", sample);
            return header;
        }

        private static (Transform Canvas, GameObject Caption) CaptionCanvas(MapView map, TMP_FontAsset pixel, TMP_FontAsset regular, TMP_FontAsset bold)
        {
            var canvasGo = new GameObject("Caption Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 1f;

            var panel = new GameObject("Caption", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvasGo.transform, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(18f, 18f);
            rect.sizeDelta = new Vector2(600f, 112f);
            panel.GetComponent<Image>().color = new Color(0.07f, 0.06f, 0.05f, 0.8f);

            var title = UiText("Title", panel.transform, pixel, 30f, new Vector2(18f, -10f), Color.white);
            var state = UiText("State", panel.transform, bold, 21f, new Vector2(18f, -48f), new Color(1f, 0.9f, 0.7f));
            var hints = UiText("Hints", panel.transform, regular, 17f, new Vector2(18f, -78f), new Color(0.86f, 0.86f, 0.86f));
            hints.text = "Arrows or WASD: move    Tab: next    Enter or Space: choose    Click a tile: choose";
            var caption = panel.AddComponent<Caption>();
            Wire(caption, "map", map);
            Wire(caption, "title", title);
            Wire(caption, "state", state);
            return (canvasGo.transform, panel);
        }

        private static TextMeshProUGUI UiText(string name, Transform parent, TMP_FontAsset font, float size, Vector2 topLeft, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = topLeft;
            rect.sizeDelta = new Vector2(570f, size + 10f);
            var text = go.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.text = name;
            return text;
        }
    }
}
