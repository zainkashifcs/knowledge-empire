# Night 2 research: hex diorama techniques

Written 2026-11-29. Time spent: about 15 minutes (estimate, inside the 28-minute box). Firecrawl: did NOT work (the MCP server timed out on connect). I used WebSearch and WebFetch instead. Nothing was downloaded.

Tags: [TUT] = tutorial or reference article, [STUDIO] = said by the developers themselves, [SNIPPET] = only seen in a search-result summary, page not opened (treat as weaker). "no source found" means I looked and found nothing.

## 1. How hex strategy games build terrain

- [TUT] Elevation is an integer per cell. Edge type comes from the difference between neighbours: 0 is flat, exactly 1 is a slope, 2 or more is a cliff. https://catlikecoding.com/unity/tutorials/hex-map/part-3/
- [TUT] Terraces: 2 terraces per slope gives 5 interpolation steps, with horizontal step 1/5 and vertical step 1/3. Colour is lerped along the same steps. The author's elevation step is 5 units and he suggests smaller for a real game. https://catlikecoding.com/unity/tutorials/hex-map/part-3/
- [TUT] Each cell is a solid inner hexagon (75% of the radius) plus a blend band (25%). Neighbour colours blend only across that band, using bridge quads and corner triangles. https://catlikecoding.com/unity/tutorials/hex-map/part-2/
- [TUT] Irregularity: perturb vertices in XZ from a tiling noise texture sampled at world position times 0.003. Strength is about 4, so displacement reaches about 5.7 units. Give each cell one vertical offset (about 1.5 units) instead of per-vertex height, so cells stay flat. Keep cliff boundary vertices unperturbed to avoid cracks. https://catlikecoding.com/unity/tutorials/hex-map/part-4/
- [TUT] Rivers run cell to cell, not along edges, because edges already carry slopes and cliffs. Each cell stores incoming and outgoing flags plus a direction, and an outgoing river is rejected if the neighbour is higher. https://catlikecoding.com/unity/tutorials/hex-map/part-6/
- [TUT] Water: each cell has an integer water level, and it is underwater when that is above its elevation. A shore mesh stores distance-to-shore in V (0 water side, 1 land side), which drives foam. https://catlikecoding.com/unity/tutorials/hex-map/part-8/
- [TUT] Features (trees, houses, farms) are separate prefabs, not terrain mesh. Levels 0 to 3 for urban, farm and plant; a seeded 256x256 hash grid (each value covers 4x4 units) picks position, variant and rotation so edits do not reshuffle them. https://catlikecoding.com/unity/tutorials/hex-map/part-9/
- [TUT] Biome from two noise maps (elevation, moisture, each 0 to 1) used as a lookup; for example e below 0.1 is ocean, 0.1 to 0.12 beach. Terraces by quantising: e = round(e*n)/n. The page says to retune per project. https://www.redblobgames.com/maps/terrain-from-noise/
- [TUT] Hex maths: axial (q,r) with s = -q-r, six neighbour offsets, 1 + 3N(N+1) hexes within N rings, and a hash table keyed on (q,r) for arbitrary shapes. Pointy-top pixel position from doubled coords: x = (sqrt3/2)*col*size, y = 1.5*row*size. https://www.redblobgames.com/grids/hexagons/
- [STUDIO] Humankind's terrain lead wanted plausible, stylised, coherent terrain, with flatland, hills and mountains clearly distinct in shape. https://www.gamewatcher.com/humankind-terrain-second-developer-diary
- [STUDIO] Dorfromantik: tiles are basic shapes finished by vertex editing in Blender, with up to five vertex-colour channels, and biome colour sets applied in Unity so one model serves several biomes. https://80.lv/articles/how-dorfromantik-expands-its-cozy-world-through-minimalist-design
- [STUDIO] Civ VI art director: different silhouettes read better, and art must stay legible zoomed out. https://www.gamedeveloper.com/art/making-i-civilization-vi-i-both-playable-and-beautiful
- Civ V, Civ VII, Old World, Songs of Conquest: no usable terrain-assembly source found.

## 2. Fog of war and unexplored land

- [STUDIO] Civ VI moved its UI and fog toward parchment maps, nautical instruments and compasses, which let the team hide unexplored areas more precisely than Civ V's clouds. https://wccftech.com/civilization-vi-interview-with-sarah-darney-and-brian-busatti/
- [SNIPPET] Unexplored area described as blank parchment with longitude and latitude lines; fog is a map-style drawing rather than darkened terrain. https://christiantoday.com/news/civilization-6-release-date-news-game-to-launch-this-fall-with-exquisite-art-style-distinct-from-predecessors
- How Civ VI renders it (shader or mesh): no source found.
- [TUT] Visibility texture: RGBA32, one texel per cell, point filter, clamp. R is visible (255 or 0), the terrain index goes in A. Pushed to the GPU once per frame (SetPixels32 then Apply), exposed globally as `_HexCellData`. https://catlikecoding.com/unity/tutorials/hex-map/part-20/
- [TUT] Shader lookup: each mesh stores a cell index in texcoord2; the vertex stage turns it into UV (row = floor(index/width), plus half-texel offset). Hidden cells are dimmed with lerp(0.25, 1, visibility). https://catlikecoding.com/unity/tutorials/hex-map/part-20/
- [TUT] Explored is a separate permanent flag in G; unexplored terrain goes matte black and blends into the background colour. The tutorial applies changes instantly, with no animated transition. https://catlikecoding.com/unity/tutorials/hex-map/part-21/
- [SNIPPET] Full-map fog from a RenderTexture: a camera draws feathered soft circles for revealed areas; the feather gives the soft edge. https://discussions.unity.com/t/cheap-way-in-making-fog-of-war-718249/718249
- [TUT] Blur a mask in URP with a custom renderer feature that blurs horizontally in one pass and vertically in another. https://docs.unity3d.com/Manual/urp/renderer-features/create-custom-renderer-feature.html
- Dissolve with burn edge is a noise-through-threshold effect; the edge is a band just above the threshold, with an emissive colour and a thickness parameter. [SNIPPET] https://www.github.com/daniel-ilett/dissolve-urp and https://gamedeveloper.com/design/unity-shader-graph-quick-tutorial---dissolve-shader
- No source found for a single full-map fog plane write-up combining mask, blur and burn edge. The recipe below is my own assembly of the pieces above.
- Recipe in words (recommendation): inputs are a low-res mask (one texel per hex, or the RenderTexture), a tiling noise texture, `_Reveal` (0 to 1 per cell), `_EdgeWidth` (about 0.05), and an HDR `_EdgeColor`. Sample the mask bilinearly (the blur), add noise*0.3 to break the shape, then clip where (mask - noise) < threshold. Where the value sits within `_EdgeWidth` above the threshold, add `_EdgeColor` to emission. Animate by raising each hex's mask texel from 0 to 1 over about 1 s. Use alpha clip, which avoids transparency sorting on a flat plane.

## 3. Showing a tile as improved or upgraded

This section is thin.

- [STUDIO] Dorfromantik adds small placement animations and sound that must not disrupt the calm atmosphere; no tier system. https://www.gamedeveloper.com/disciplines/sparking-joy-through-tile-placement-in-idyllic-village-builder-i-dorfromantik-i-
- [STUDIO] Dorfromantik judges assets by silhouette from the top-down view and checks palettes in grayscale: readability through value, then mood through hue. https://80.lv/articles/how-dorfromantik-expands-its-cozy-world-through-minimalist-design
- [TUT] Catlike's levels 0 to 3 upgrade by adding buildings and raising size: level 1 is a unit cube, a level 3 high-rise scales up to about 3.5 x 3 x 2. Farms are 0.1 tall, so tiers differ in height as well as count. https://catlikecoding.com/unity/tutorials/hex-map/part-9/
- [STUDIO] Old World shows a pillaged icon on pillaged permanent improvements, a state marked with an icon. https://mohawkgames.com/?p=3668 (patch notes, [SNIPPET])
- [SNIPPET] Civ VII: a town becomes a city by player choice and a gold cost; the look changes as buildings are placed. https://kotaku.com/civ-7-civilization-vii-how-to-upgrade-towns-cities-1851769615
- Civ VI districts and improvements, Humankind outposts to cities: no source found.
- [STANDARD] Do not rely on colour alone; add a text label, symbol, pattern or shape. https://gameaccessibilityguidelines.com/ensure-no-essential-information-is-conveyed-by-a-colour-alone/

## 4. Scroll and parchment UI

- [TUT] RectMask2D is the light option for a rectangular reveal; animating the mask's height (or the content position) under it gives an unroll. Official masking tutorial: https://learn.unity.com/tutorial/ui-masking (the unroll itself is my inference from the Scroll Rect and mask docs; no source found for a scroll-specific tutorial).
- Rollers moving apart: parent two roller images to the mask's top and bottom edges and animate them with the same value (recommendation; no source found).
- 9-slice: no page read in time. Unity's page is https://docs.unity.com/en-us/engine/6000.0/manual/unity2d/sprite/9-slice/9-slicing (not read; confirm the Sliced image type there).
- [STANDARD] WCAG 1.4.3: 4.5:1 for normal text, 3:1 for large text (18 pt, or 14 pt bold), no rounding. https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html
- [STANDARD] WCAG gives no separate ratio for textured backgrounds; text is measured against whatever it sits on, and failure F83 covers background images with insufficient contrast. Same page.
- [STANDARD] Thin fonts can render fainter after anti-aliasing, so use heavier weights or more than the minimum contrast. Same page.
- Game Accessibility Guidelines contrast page: the URL I tried returned 404; no source found for its wording.
- Solid inner panel and low-contrast texture behind text: my recommendation, backed only by the WCAG measurement rule above.

## 5. Do this tonight (recommendations)

1. Store the world in axial (q,r) in a dictionary, and use rings (1+3N(N+1)) to place about 150 decoration hexes around the 7 concept hexes. Leans on Red Blob hexagons: https://www.redblobgames.com/grids/hexagons/
2. Use at most elevation steps 0, 1, 2; slope when delta is 1, cliff otherwise. Skip terraces unless time allows. Leans on https://catlikecoding.com/unity/tutorials/hex-map/part-3/
3. Give decorative hexes a per-cell height offset (about 10% of the step) from a seeded hash, not per-vertex noise. Leans on https://catlikecoding.com/unity/tutorials/hex-map/part-4/
4. Pick biome with elevation plus moisture noise thresholds from Red Blob, then retune by eye. https://www.redblobgames.com/maps/terrain-from-noise/
5. Scatter trees and rocks with a seeded hash keyed by hex coordinates so they never reshuffle. https://catlikecoding.com/unity/tutorials/hex-map/part-9/
6. Keep one 256x1 or small texture with one texel per hex (point filter, clamp) for state: R cleared, G seen. Drive the fog shader from it. https://catlikecoding.com/unity/tutorials/hex-map/part-20/
7. Dim unseen hexes to 0.25 first, as a safe fallback, then add the dissolve plane if time remains. https://catlikecoding.com/unity/tutorials/hex-map/part-20/
8. Build the burn edge as noise threshold plus an HDR emissive band, animated about 1 s when a hex clears. https://www.github.com/daniel-ilett/dissolve-urp
9. Mark cleared state by a shape change (taller building, banner) plus a label, not a colour shift alone. Leans on https://gameaccessibilityguidelines.com/ensure-no-essential-information-is-conveyed-by-a-colour-alone/ and the silhouette check at https://80.lv/articles/how-dorfromantik-expands-its-cozy-world-through-minimalist-design
10. Put question text on a solid inner panel at 4.5:1 or better, with the parchment texture only on the frame. Leans on https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html

See also `research-packs.md` in this folder for the CC0 asset-pack list.
