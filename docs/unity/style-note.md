# Style note: the 2.5D pixel diorama look

- Public sources confirm the recipe only qualitatively: pixel sprites on 3D sets, shallow bokeh depth of field that reads as tilt-shift, real lights and shadows on sprites, and low-res tiled textures.
- Almost no source gives numbers (tilt angle, FOV, blur radius, sprite size). Numbers below are marked as recreation values.
- Octopath 1 is the best documented; Octopath 2, Live A Live and DQ3 Remake have thin technical coverage.
- Third-party Unity recreations are labelled as such and are not studio statements.
- Section 10 is a recommendation derived from the sources, not a studio statement.

Written 2026-11-28, about 15 minutes spent (web search plus 8 page reads, no downloads).

## 1. Camera
- Octopath 1 was built in Unreal Engine 4 by Acquire with Square Enix [UE spotlight](https://www.unrealengine.com/spotlights/octopath-traveler-s-hd-2d-art-style-and-story-make-for-a-jrpg-dream-come-true). The same Digital Foundry piece calls it a top-down view in the style of Super NES games [Digital Foundry](https://www.digitalfoundry.net/articles/digitalfoundry-2018-octopath-traveler-a-hybrid-game-for-a-hybrid-console).
- Octopath 1 used a fixed camera [Nintendo Everything](https://nintendoeverything.com/triangle-strategy-devs-on-how-the-game-uses-accurate-hd-2d/). Octopath 2 rotates the camera nearly 90 degrees in some battle effects and 180 in some events [UE interview](https://www.unrealengine.com/developer-interviews/octopath-traveler-ii-builds-a-bigger-bolder-world-in-its-stunning-hd-2d-style).
- Tilt angle, FOV, distance, perspective vs orthographic: not stated in sources. Common recreation values: pitch 30 to 45 degrees, perspective camera, FOV 20 to 30 (long lens). The perspective-vs-ortho point is supported indirectly: the Digital Foundry piece says the depth of field needs real 3D depth underneath, so it is not a flat orthographic image.

## 2. Tilt-shift depth of field
- Digital Foundry describes high quality bokeh depth of field with a shallow focal range per area, sharp at screen centre, with specular points distorted toward back and foreground; it mimics tilt-shift and makes scenes look like miniature models [Digital Foundry](https://www.digitalfoundry.net/articles/digitalfoundry-2018-octopath-traveler-a-hybrid-game-for-a-hybrid-console).
- Focus band placement and blur radius: not stated in sources. Common recreation: focus distance on the player, blur growing with distance on both sides. One Unity recreation sets focus distance to the foreground subject, minimum aperture, and tunes focal length by eye [note.com recreation (third party)](https://note.com/game_shiori/n/n8e3870afb515?hl=en).
- A third-party developer warns the strong blur should be used sparingly unless the world is a miniature [TW0 Cats (third party)](https://tw0catsgames.com/update/2023/11/06/perfecting-unitys_billboard_shader_for_hd2d_01.html).

## 3. Bloom, vignette, grading, grain, aberration
- Octopath 2 players discuss disabling depth of field, bloom and a vignette in the game [Steam thread](https://steamcommunity.com/app/1971650/discussions/0/3777994452130450169/?l=german&ctp=2), so all three exist in the shipped game (forum snippet only).
- Grain and chromatic aberration: no source found.
- Recreation values (third party): bloom intensity 2.5, threshold 0.6; vignette intensity about 0.54, smoothness 1, black; warm grade with temperature +3 and saturation +23 [note.com recreation](https://note.com/game_shiori/n/n8e3870afb515?hl=en). Those are Unity Post Processing Stack v2 units and do not map one-to-one to URP.

## 4. Lighting
- Torches bounce light on nearby objects, rays flood a church, cloud shadows roll over terrain, plus mist, snow and light-shaft effects [Digital Foundry](https://www.digitalfoundry.net/articles/digitalfoundry-2018-octopath-traveler-a-hybrid-game-for-a-hybrid-console).
- Battle effects get a simultaneous point light so characters cast shadows on the environment [UE spotlight](https://www.unrealengine.com/spotlights/octopath-traveler-s-hd-2d-art-style-and-story-make-for-a-jrpg-dream-come-true). Spells and boost points shift the environment hue and flash the room [Digital Foundry](https://www.digitalfoundry.net/articles/digitalfoundry-2018-octopath-traveler-a-hybrid-game-for-a-hybrid-console).
- Acquire said that in Octopath 1 it sometimes had to play tricks with the lighting so characters and background sat together [UE interview](https://www.unrealengine.com/developer-interviews/octopath-traveler-ii-builds-a-bigger-bolder-world-in-its-stunning-hd-2d-style).
- Key light colour and direction: not stated in sources; common recreation is one warm directional light at a low angle plus cool ambient. How sprites receive light: not stated; a third party recreation adds a rim-light sprite shader [note.com recreation](https://note.com/game_shiori/n/n8e3870afb515?hl=en).
- A recreation does god rays as a semi-transparent screen quad with a light-rays shader [note.com recreation](https://note.com/game_shiori/n/n8e3870afb515?hl=en).

## 5. Textures
- Towns are 3D models wrapped in pixelated textures, each acting like a copy-pasted tile, with some shader-driven ice and stone and animated water [Digital Foundry](https://www.digitalfoundry.net/articles/digitalfoundry-2018-octopath-traveler-a-hybrid-game-for-a-hybrid-console).
- Texel density, exact tile size: not stated; common recreation is 16 to 32 texels per world unit with point filtering. One recreation caps texture max size at 512 and switches filtering from bilinear to point [note.com recreation](https://note.com/game_shiori/n/n8e3870afb515?hl=en).
- Triangle Strategy staff say the target was pixel art in both characters and background; reduced photorealistic images were rejected [Nintendo Everything](https://nintendoeverything.com/triangle-strategy-devs-on-how-the-game-uses-accurate-hd-2d/).

## 6. Sprites
- Characters are sprite-based [Digital Foundry](https://www.digitalfoundry.net/articles/digitalfoundry-2018-octopath-traveler-a-hybrid-game-for-a-hybrid-console). Octopath 2 characters use a smaller head-to-body ratio than the first game [UE interview](https://www.unrealengine.com/developer-interviews/octopath-traveler-ii-builds-a-bigger-bolder-world-in-its-stunning-hd-2d-style).
- Triangle Strategy: more realistic proportions mean higher resolution and smaller pixels, which risks looking like illustration rather than pixel art [Nintendo Everything](https://nintendoeverything.com/triangle-strategy-devs-on-how-the-game-uses-accurate-hd-2d/).
- Sprite pixel size, billboard mode, sorting, outlines: not stated in sources. Common recreation: 32 to 64 px tall sprites, upright camera-facing quad, sorted by depth.
- Third-party finding: fully camera-facing billboards give wrong shadow angles when the camera is tilted; a custom projection that keeps everything on the Y axis camera-facing was one workaround [Unity forum](https://discussions.unity.com/t/how-do-games-like-octopath-traveler-handle-the-angle-of-shadows-and-is-this-even-possible-in-unity-urp/246459). Unity's Billboard Renderer goes razor-thin viewed from above, and sprites self-shadow [TW0 Cats](https://tw0catsgames.com/update/2023/11/06/perfecting-unitys_billboard_shader_for_hd2d_01.html).

## 7. Sprite shadows
- Sprites are given a physical value in 3D space so they cast proper perspective-correct shadows, not a dark circle; a low sun gives long silhouettes [Digital Foundry](https://www.digitalfoundry.net/articles/digitalfoundry-2018-octopath-traveler-a-hybrid-game-for-a-hybrid-console).
- Mesh used for the shadow: not stated. Recreation approach: set the sprite renderer to cast shadows two-sided and to receive shadows [note.com recreation](https://note.com/game_shiori/n/n8e3870afb515?hl=en); a decal blob can supplement it [TW0 Cats](https://tw0catsgames.com/update/2023/11/06/perfecting-unitys_billboard_shader_for_hd2d_01.html).

## 8. Particles and ambient motion
- Mist, snow, light shafts, rolling cloud shadows, high-resolution alpha fire and smoke, cloth-simulated flags drawn like old low-res textures [Digital Foundry](https://www.digitalfoundry.net/articles/digitalfoundry-2018-octopath-traveler-a-hybrid-game-for-a-hybrid-console).
- DQ3 Remake: torch flicker in dungeons, dust particles reflecting light, leaves floating down [Dragon Quest Wiki, citing a CNET interview with Hayasaka](https://dragon-quest.org/wiki/Dragon_Quest_III_HD-2D_Remake). I could not open the CNET page itself.
- Octopath 2: slow cloud shadows, scene lighting changes, hovering dust, per a review snippet [HackerNoon](https://hackernoon.com/octopath-traveler-2-switch-review-an-improvement-over-the-previous-game).
- Counts and sizes: not stated. Recreation: slow floating motes, speed 0, about 10 s life, semi-transparent, fading in and out [note.com recreation](https://note.com/game_shiori/n/n8e3870afb515?hl=en).

## 9. Differences between games
- Octopath 1 to 2: backgrounds are almost entirely 3D and the team struggled to make them sit naturally beside the characters; some fields and towns stay medieval like the first game [UE interview](https://www.unrealengine.com/developer-interviews/octopath-traveler-ii-builds-a-bigger-bolder-world-in-its-stunning-hd-2d-style). Day and night is mentioned as new in a retailer-style summary snippet [GoNintendo post](https://www.facebook.com/gonintendo/posts/octopath-traveler-i-ii-switch-vs-switch-2-graphics-comparison/1707586801375252/); no developer detail found on how day/night lighting is built.
- Triangle Strategy: maps rotate 360 degrees, so they had to look good from every angle and the map edges needed design [Nintendo Everything](https://nintendoeverything.com/triangle-strategy-devs-on-how-the-game-uses-accurate-hd-2d/). Artdink was brought in after Acquire judged its demo "accurate" [Nintendo Everything](https://nintendoeverything.com/triangle-strategy-devs-on-how-the-game-uses-accurate-hd-2d/); the producers said the style costs more than expected [Nintendo Life](https://www.nintendolife.com/news/2022/05/triangle-strategy-producers-talk-hd-2d-and-why-other-devs-havent-used-it).
- Live A Live: director Takashi Tokita said the pixel artists drew twice as many movements as expected [My Nintendo News, via Famitsu](https://mynintendonews.com/2022/05/09/live-a-live-remake-team-all-went-over-and-above-our-expectations/). Rendering details: no source found.
- DQ3 Remake: a fully 3D remake was rejected as too detached from the original, so the pixel diorama approach was chosen; goal was sprites looking natural in a "miniature garden" [Dragon Quest Wiki](https://dragon-quest.org/wiki/Dragon_Quest_III_HD-2D_Remake).

## 10. Minimum recipe for Unity 6 URP (recommendation, not a studio statement)
1. Camera: perspective, pitch about 35 to 40, FOV about 25, placed far back; this is a recreation value (sections 1, 2).
2. Sprites: Filter Mode Point, no compression, no mipmaps; pixels per unit 16 to 32 so a placeholder character is about 1.5 to 2 units tall (section 6).
3. Sprite quad: upright, yaw-only face-camera; accept the tilt shadow flaw or use a shadow-caster mesh (sections 6, 7).
4. Ground and wall textures: point filtering, 16 to 32 px tiles, repeating (section 5).
5. Key light: one warm directional light, low angle, soft shadows on; sprite renderers cast and receive shadows (sections 4, 7).
6. Fill lights: one or two warm point lights (torch, lamp) with shadows, plus cool ambient (section 4).
7. Volume, Depth of Field in Bokeh mode: focus on the player, blur widening front and back; keep the in-focus band wide enough for gameplay (section 2).
8. Volume, Bloom: intensity about 0.5 to 1, threshold about 0.9 in URP units (the 2.5 / 0.6 recreation values are from a different pipeline); Vignette intensity 0.3 to 0.5; Color Adjustments: slight saturation lift, warm filter (section 3).
9. Ambient motion: one slow dust-mote particle system and a faint light-shaft quad (section 8).
10. Add a soft blob shadow under each sprite as a fallback if real sprite shadows look wrong (section 7).
