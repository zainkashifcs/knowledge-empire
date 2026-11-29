// Read aloud: plays the recorded clips for a queue of texts (found by the hash of each text in the region's audio
// manifest), one after another with the same gap, and stops the moment it is told to. WAV files are read with
// System.IO and checked by Core's WavFile; a missing or bad clip is skipped. While a clip plays the scholar shows a
// talking cue (a speech mark that pulses with the sound, and a gentle bob); with Reduce motion the mark is still.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    /// <summary>The start screen's "Read aloud" and volume settings, kept with PlayerPrefs.</summary>
    public static class ReadAloudSettings
    {
        private const string EnabledKey = "KnowledgeEmpire.ReadAloud";
        private const string VolumeKey = "KnowledgeEmpire.ReadAloudVolume";
        public const int VolumeSteps = 5;

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(EnabledKey, 1) == 1;
            set { PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>1 to 5.</summary>
        public static int Volume
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, 4), 1, VolumeSteps);
            set { PlayerPrefs.SetInt(VolumeKey, Mathf.Clamp(value, 1, VolumeSteps)); PlayerPrefs.Save(); }
        }
    }

    public sealed class ReadAloud : MonoBehaviour
    {
        private const float Gap = 0.3f;
        private readonly Dictionary<string, AudioClip?> _clips = new();
        private readonly float[] _level = new float[128];
        private AudioSource _source = null!;
        private Bootstrap _boot = null!;
        private GameObject? _cuePrefab;
        private GameObject? _cue;
        private Transform? _bobbing;
        private Renderer[] _model = new Renderer[0];
        private Scholar? _scholar;
        private float _bobBase;
        private Coroutine? _playing;

        public bool Playing => _playing != null;

#if UNITY_EDITOR
        /// <summary>Editor only: the file names played, in order, for checks.</summary>
        public static readonly List<string> Played = new();
#endif

        public void Init(Bootstrap boot, GameObject? cuePrefab)
        {
            _boot = boot;
            _cuePrefab = cuePrefab;
            // Even 2D playback needs a listener. The generated map camera has none.
            var view = Camera.main;
            if (view != null && !view.TryGetComponent<AudioListener>(out _))
                view.gameObject.AddComponent<AudioListener>();

            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
        }

        public bool HasAudio(int region) => _boot.RegionClips.Count > region && _boot.RegionClips[region].Count > 0;

        public void Play(int region, IReadOnlyList<string> texts)
        {
            Stop();
            if (!ReadAloudSettings.Enabled || !HasAudio(region)) return;
            _playing = StartCoroutine(Run(_boot.RegionClips[region], texts));
        }

        public void Stop()
        {
            if (_playing != null) StopCoroutine(_playing);
            _playing = null;
            if (_source != null) _source.Stop();
            Talking(false);
        }

        private IEnumerator Run(IReadOnlyDictionary<string, string> clips, IReadOnlyList<string> texts)
        {
            foreach (var text in texts)
            {
                if (!clips.TryGetValue(NarrationText.Hash(text), out var path)) continue;
                var clip = Load(path);
                if (clip == null) continue;
                _source.volume = ReadAloudSettings.Volume / (float)ReadAloudSettings.VolumeSteps;
                _source.clip = clip;
                _source.Play();
#if UNITY_EDITOR
                Played.Add(Path.GetFileName(path));
                Debug.Log($"Read aloud played: {Path.GetFileName(path)}");
#endif
                Talking(true);
                while (_source.isPlaying) yield return null;
                Talking(false);
                yield return new WaitForSeconds(Gap);
            }
            _playing = null;
        }

        // Untrusted files: size-capped, header-checked by WavFile; anything wrong is skipped with one log line.
        private AudioClip? Load(string path)
        {
            if (_clips.TryGetValue(path, out var cached)) return cached;
            AudioClip? clip = null;
            try
            {
                var info = new FileInfo(path);
                var wav = info.Exists && info.Length <= WavFile.MaxBytes ? WavFile.Parse(File.ReadAllBytes(path)) : null;
                if (wav != null)
                {
                    clip = AudioClip.Create(Path.GetFileNameWithoutExtension(path), wav.Samples.Length / wav.Channels, wav.Channels, wav.SampleRate, false);
                    clip.SetData(wav.Samples, 0);
                }
            }
            catch (System.Exception e) when (e is IOException || e is System.UnauthorizedAccessException) { }
            if (clip == null) Debug.Log($"Read aloud skipped a clip it could not use: {Path.GetFileName(path)}");
            _clips[path] = clip;
            return clip;
        }

        private void Talking(bool on)
        {
            var scholar = FindAnyObjectByType<Scholar>();
            if (on && _cue == null && _cuePrefab != null && scholar != null) _cue = Instantiate(_cuePrefab);
            if (_cue != null) _cue.SetActive(on && scholar != null && scholar.gameObject.activeInHierarchy);
            if (on && scholar != null && _bobbing == null)
            {
                _scholar = scholar;
                _bobbing = scholar.transform;
                _bobBase = _bobbing.position.y;
                _model = scholar.GetComponentsInChildren<Renderer>();
            }
            if (!on && _bobbing != null)
            {
                _bobbing.position = new Vector3(_bobbing.position.x, _bobBase, _bobbing.position.z);
                _bobbing = null;
            }
        }

        private void LateUpdate()
        {
            if (_cue == null || !_cue.activeSelf || _bobbing == null) return;
            var reduced = Motion.Reduced;
            var level = 0f;
            if (!reduced)
            {
                _source.GetOutputData(_level, 0);
                foreach (var s in _level) level = Mathf.Max(level, Mathf.Abs(s));
                // Only while standing: the 3D model's own walk animation must not be fought.
                if (_scholar != null && !_scholar.Walking)
                    _bobbing.position = new Vector3(_bobbing.position.x, _bobBase + Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 0.04f, _bobbing.position.z);
            }
            _cue.transform.position = new Vector3(_bobbing.position.x, TopOfModel() + 0.28f, _bobbing.position.z);
            _cue.transform.localScale = Vector3.one * (reduced ? 1f : 0.9f + 0.5f * Mathf.Clamp01(level * 2f));
            var view = Camera.main;
            if (view != null) _cue.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(view.transform.forward, Vector3.up));
        }

        // The highest point of the scholar's model (the cone hat included), so the speech mark sits clear above it.
        private float TopOfModel()
        {
            var top = _bobbing!.position.y + 1f;
            var any = false;
            foreach (var r in _model)
            {
                if (r == null || !r.enabled || r.gameObject.name == "TalkingCue(Clone)") continue;
                top = any ? Mathf.Max(top, r.bounds.max.y) : r.bounds.max.y;
                any = true;
            }
            return top;
        }

        private void OnDisable() => Stop();
    }
}
