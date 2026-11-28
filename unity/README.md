# Knowledge Empire: Unity student client

A Unity 6 (URP) student client that reads a campaign published by the web app's lecturer mode and plays it offline. It only reads campaigns: it never writes one. `Assets/Scripts/Core` holds the data types and rules, ported from `lib/schema.ts`, `lib/progress.ts` and `lib/hex.ts` with no Unity types in it. `Assets/Scripts/Game` holds the MonoBehaviours.

**Unity version:** 6000.6.9f1. **Open it:** `unity open "<repo>/unity"`, or add the folder in Unity Hub. The scene is `Assets/Scenes/Map.unity`.

**Edit-mode tests from the command line** (close any Editor that has this project open first):

```
unity test "<repo>\unity" --mode EditMode --output "<a folder outside the repo>\editmode.xml" --timeout 900
```

It exits 0 when every test passes and 8 when some fail. The NUnit report is written to `--output`.

**Default campaign:** `Assets/StreamingAssets/campaign.json`, a byte-for-byte copy of `public/fixture-campaign.json`.

**Files on the device** (`Application.persistentDataPath`, on Windows `%USERPROFILE%\AppData\LocalLow\Knowledge Empire team\Knowledge Empire\`):
- `progress-<campaign id>.json`: the attempt log, in the web app's `ProgressSchema` shape. A corrupt file is renamed to `*.corrupt-<time>` and play starts empty.
- `escalations-<campaign id>.json`: written by `ProgressStore.ExportEscalations`, in the same shape as the web page's "Export for your lecturer" file.

**Rule for contributors: no network calls.** No `UnityWebRequest`, `HttpClient`, sockets, analytics, cloud services or Unity Gaming Services packages. The client plays with the wifi off.
