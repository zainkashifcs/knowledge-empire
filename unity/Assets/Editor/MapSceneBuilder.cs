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
            Wire(map.AddComponent<Bootstrap>(), "map", mapView);
            CaptionCanvas(mapView, pixel, regular, bold);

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

        private static void CaptionCanvas(MapView map, TMP_FontAsset pixel, TMP_FontAsset regular, TMP_FontAsset bold)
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
