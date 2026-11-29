// Proves scripts/unity-secrets-check.mjs catches each rule, over files in a temporary folder.
import { mkdir, mkdtemp, rm, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { afterAll, beforeAll, describe, expect, it } from "vitest";
import { NARRATION_VOICE } from "@/lib/narration";
import { ALLOWED, RULES, brokenRules, scan, secretRules } from "@/scripts/unity-secrets-check.mjs";

// Built here so that no key-shaped text sits in the repository.
const FAKE_KEY = `sk_${"a1b2".repeat(8)}`;
const ENV = { ELEVENLABS_VOICE_ID: " env-voice-id-for-test ", ELEVENLABS_API_KEY: "env-api-key-for-test" };
const rules = [...RULES, ...secretRules(ENV)];
const broken = (text: string, path = "unity/Assets/Scripts/Game/Voice.cs") => brokenRules(path, text, rules);

describe("brokenRules", () => {
  it("catches each rule on its own", () => {
    expect(broken("// voiced by ElevenLabs")).toEqual(["names ElevenLabs"]);
    expect(broken("ELEVENLABS")).toEqual(["names ElevenLabs"]);
    expect(broken('request.SetRequestHeader("XI-API-KEY", key);')).toEqual(["xi-api-key header"]);
    expect(broken("https://api.elevenlabs.io/v1/text-to-speech")).toEqual(["names ElevenLabs", "ElevenLabs API address"]);
    expect(broken(`var key = "${FAKE_KEY}";`)).toEqual(["text shaped like an ElevenLabs key"]);
    expect(broken("sk_short")).toEqual([]);
    expect(broken(`voice: ${NARRATION_VOICE.id}`)).toEqual(["the default voice id"]);
    expect(broken("var request = UnityWebRequest.Get(url);")).toEqual(["UnityWebRequest"]);
    expect(broken("new HttpClient()")).toEqual(["HttpClient"]);
    expect(broken("using System.Net.Sockets;")).toEqual(["System.Net"]);
    expect(broken("voice = env-voice-id-for-test")).toEqual(["the value of ELEVENLABS_VOICE_ID"]);
    expect(broken("key = env-api-key-for-test")).toEqual(["the value of ELEVENLABS_API_KEY"]);
    expect(broken("AudioSource.PlayClipAtPoint(clip, position); // com.unity.modules.unitywebrequest")).toEqual([]);
  });

  it("adds no rule for a secret that is absent or blank", () => {
    expect(secretRules({})).toEqual([]);
    expect(secretRules({ ELEVENLABS_VOICE_ID: "  ", ELEVENLABS_API_KEY: "" })).toEqual([]);
  });

  it("excuses only the documented text, only in its own file", () => {
    const sentence = "**Rule for contributors: no network calls.** No `UnityWebRequest`, `HttpClient`, sockets, analytics.";
    expect(broken(sentence, "unity/README.md")).toEqual([]);
    expect(broken(sentence, "unity/Assets/Notes.md")).toEqual(["UnityWebRequest", "HttpClient"]);
    expect(broken(`${sentence}\nUse UnityWebRequest for the leaderboard.`, "unity/README.md")).toEqual(["UnityWebRequest"]);
    expect(broken("The lecturer screen alone uses `UnityWebRequest` (in `LecturerClient.cs`).", "unity/README.md")).toEqual([]);
    expect(Object.keys(ALLOWED)).toEqual(["unity/README.md", "unity/Assets/Scripts/Game/LecturerClient.cs"]);
  });

  it("lets only the lecturer client name UnityWebRequest, and holds it to every other rule", () => {
    const client = "unity/Assets/Scripts/Game/LecturerClient.cs";
    const code = "using var request = UnityWebRequest.Post(url, form); // UnityWebRequest.Result";
    expect(broken(code, client)).toEqual([]);
    expect(broken(code, "unity/Assets/Scripts/Game/MapView.cs")).toEqual(["UnityWebRequest"]);
    expect(broken(code, "unity/Assets/Scripts/Game/Lecturer.cs")).toEqual(["UnityWebRequest"]);
    expect(broken(`${code}\nnew HttpClient(); using System.Net;`, client)).toEqual(["HttpClient", "System.Net"]);
    expect(broken(`${code}\n// read aloud by ElevenLabs, key ${FAKE_KEY}`, client)).toEqual(["names ElevenLabs", "text shaped like an ElevenLabs key"]);
  });

  it("excuses no occurrence of the provider's name anywhere, quoted or not", () => {
    const loader = "unity/Assets/Scripts/Core/CampaignLoader.cs";
    expect(broken('(string)provider! == "elevenlabs"', loader)).toEqual(["names ElevenLabs"]);
    expect(broken('f.Add("narration.provider", "must be \\"elevenlabs\\"");', loader)).toEqual(["names ElevenLabs"]);
    expect(broken('provider = "elevenlabs"', "unity/Assets/Tests/EditMode/CampaignLoaderTests.cs")).toEqual(["names ElevenLabs"]);
    expect(broken("Read aloud by ElevenLabs.", "unity/README.md")).toEqual(["names ElevenLabs"]);
  });
});

describe("scan", () => {
  let root = "";
  const files = {
    "unity/Assets/Clean.cs": "public class Clean {}",
    "unity/Assets/Net.cs": "using System.Net;\nvar c = new HttpClient();",
    "unity/Assets/Key.txt": `token ${FAKE_KEY} voice env-voice-id-for-test`,
    "unity/Assets/Clip.wav": Buffer.concat([Buffer.from([82, 73, 70, 70, 0, 0]), Buffer.from("api.elevenlabs.io UnityWebRequest")]),
  };

  beforeAll(async () => {
    root = await mkdtemp(join(tmpdir(), "ke-unity-check-"));
    for (const [path, content] of Object.entries(files)) {
      await mkdir(dirname(join(root, path)), { recursive: true });
      await writeFile(join(root, path), content);
    }
  });
  afterAll(() => rm(root, { recursive: true, force: true }));

  it("reports path and rule for every text file, skips binaries, and never repeats what matched", async () => {
    const found = await scan(root, Object.keys(files), ENV);
    expect(found).toEqual([
      { path: "unity/Assets/Net.cs", rule: "HttpClient" },
      { path: "unity/Assets/Net.cs", rule: "System.Net" },
      { path: "unity/Assets/Key.txt", rule: "text shaped like an ElevenLabs key" },
      { path: "unity/Assets/Key.txt", rule: "the value of ELEVENLABS_VOICE_ID" },
    ]);
    const report = JSON.stringify(found);
    expect(report).not.toContain(FAKE_KEY);
    expect(report).not.toContain("env-voice-id-for-test");
    expect(report).not.toContain("env-api-key-for-test");
  });
});
