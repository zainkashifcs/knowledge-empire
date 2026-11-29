# Knowledge Empire: Unity student client

A Unity 6 (URP) student client that reads a campaign published by the web app's lecturer mode and plays it offline. It only reads campaigns: it never writes one. `Assets/Scripts/Core` holds the data types and rules, ported from `lib/schema.ts`, `lib/progress.ts` and `lib/hex.ts` with no Unity types in it. `Assets/Scripts/Game` holds the MonoBehaviours.

**Unity version:** 6000.6.9f1. **Open it:** `unity open "<repo>/unity"`, or add the folder in Unity Hub. The scene is `Assets/Scenes/Map.unity`.

**Edit-mode tests from the command line** (close any Editor that has this project open first):

```
unity test "<repo>\unity" --mode EditMode --output "<a folder outside the repo>\editmode.xml" --timeout 900
```

It exits 0 when every test passes and 8 when some fail. The NUnit report is written to `--output`.

**Default campaign:** `Assets/StreamingAssets/campaign.json`, a byte-for-byte copy of `public/fixture-campaign.json`.

**Windows build** (close the Editor first): `unity build unity --target StandaloneWindows64 --execute-method KnowledgeEmpire.EditorTools.PlayerBuild.BuildWindows --output "<repo>\unity\Builds\Windows\Knowledge Empire.exe"`. It lands in `unity/Builds/Windows/` (git-ignored) and opens a resizable 1280x720 window; Alt+Enter toggles fullscreen. To play a lecturer's campaign, replace `Builds/Windows/Knowledge Empire_Data/StreamingAssets/campaign.json`; a file that cannot be used gets a full-screen message saying what is wrong and where the file goes. The player's log is `Player.log` in the save folder below.

**WebGL build** (Editor closed; about 9 minutes, 18 MB): `unity build unity --target WebGL --execute-method KnowledgeEmpire.EditorTools.PlayerBuild.BuildWebGL --output "<repo>\unity\Builds\WebGL"`. Serve `unity/Builds/WebGL/` from any plain static file server (no special headers: Gzip with the built-in decompression fallback, no threads), for example a few lines of Node `http` on `http://127.0.0.1:3222/`. What differs: the campaign is embedded at build time (copied from `StreamingAssets/campaign.json` into a temporary Resources file), so a new campaign means a rebuild; progress, the rival file and the escalation file live in the browser's IndexedDB (the page syncs it on every write), so the escalation file cannot be handed over from the browser yet. Unity warns that URP's FSR upscaling shader is unsupported on WebGL and that post-processing passes may not run.

**Files on the device** (`Application.persistentDataPath`, on Windows `%USERPROFILE%\AppData\LocalLow\Knowledge Empire team\Knowledge Empire\`):
- `progress-<campaign id>.json`: the attempt log, in the web app's `ProgressSchema` shape. A corrupt file is renamed to `*.corrupt-<time>` and play starts empty.
- `escalations-<campaign id>.json`: written by `ProgressStore.ExportEscalations`, in the same shape as the web page's "Export for your lecturer" file.

**Placeholders and the scene are generated.** Every texture, material, mesh and prefab in `Assets/Placeholders/`, the font assets and `Assets/Scenes/Map.unity` come from `Assets/Editor/PlaceholderBuilder.cs`. Rebuild with the menu *Knowledge Empire > Rebuild Placeholders and Scene*, or `unity command script eval --project-path unity -- --code 'return KnowledgeEmpire.EditorTools.PlaceholderBuilder.BuildAll();' --timeout 300000`. Game code gets art only through `Assets/Placeholders/PlaceholderSet.asset`; swap a prefab there. The modelled pieces come from the Blender kit in `Assets/Placeholders/Models/` (source `ArtSource/placeholders.blend`); their import settings are fixed by `Assets/Editor/KitImportSettings.cs`.

**Do not run `BuildAll` on a shared branch.** It regenerates every placeholder asset and the scene, overwriting anyone else's edits. Later additions have their own builder entries in `Assets/Editor/Night2Builder.cs`, each creating only its own assets and making additive edits to `PlaceholderSet.asset` and `Map.unity`. The world fog: menu *Knowledge Empire > Night 2 > Build World Fog*, or `unity command script eval --project-path unity -- --code 'return KnowledgeEmpire.EditorTools.Night2Builder.BuildFog();' --timeout 120000`.

**World fog:** one parchment plane (`Game/WorldFog.cs`, shader `Assets/Placeholders/Shaders/ParchmentFog.shader`) covers the whole world, drawn as an old map with ink hex outlines and glyphs (`Game/FogInk.cs`). Which hex cells are revealed comes from `Core/WorldGrid.cs` (`WorldGrid` and `FogRules`): an open tile reveals its own cell and the ring around it, and a cleared tile reveals two rings. A reveal burns back outward after a clear's banner rises. Props on land that is still hidden are switched off. Fogged tiles keep their "?" and "Fogged" labels above the parchment.

**Start screen:** "Solo Campaign" (the default) or "VS Rival" with Easy / Medium / Hard, then Start; "Continue VS Rival (<difficulty>)" appears when a rival game is saved. "Reduce motion" (off by default, kept in PlayerPrefs, `Game/Motion.cs`) makes the fog reveal instant and stops the grain drifting. Up/Down or Left/Right move, Enter or Space choose; the mouse works too. Solo is the product as specified: no timers or scores. VS Rival is an opt-in exception: a simulated rival (a timer and dice in `Core/RivalSim.cs`, never a person) claims tiles from the far side of the map on active play time. It never changes the student's tiles. Its game is saved as `rival-<campaign id>.json` (version, difficulty, seed, elapsed seconds) beside the progress file; Solo never writes it.

**Controls:** on the map, arrows or WASD move the selection, Tab / Shift+Tab cycle playable tiles, Enter or Space open the tile's question, a click selects and opens. In the question panel, Up/Down or W/S move the focus (thick outline), 1-4 pick an option, Enter or Space press, Escape goes back to the map; the mouse works too. A wrong answer shows only why the chosen option fails, then "Was that your thinking?"; "No, something else" writes `escalations-<campaign id>.json` beside the progress file.

**Editor-only hooks** (`KnowledgeEmpire.Game.EditorHooks`, not in builds), for `unity command script eval`: `UseSaveFolder(path)` and `UseCampaign(path)` before Play mode (kept until the Editor closes; `""` resets); in Play mode `AnswerSelected(true|false)`, `ResetProgress()` (also ends a rival game and deletes its file), `SetRivalElapsed(seconds)`, `DescribeRival()`, `Move("Right")`, `Cycle(1)`, `Choose()`, `Describe()`.

**Rule for contributors: no network calls.** No `UnityWebRequest`, `HttpClient`, sockets, analytics, cloud services or Unity Gaming Services packages. The client plays with the wifi off.
