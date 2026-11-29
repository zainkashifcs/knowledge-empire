# Free CC0 asset packs for the hex diorama (verified from the authors' own pages)

Researched 2026-11-29. Firecrawl MCP failed to connect (CONNECT_TIMEOUT), so this used WebFetch only. Nothing was downloaded. "Page says" lines come from the author's own page as returned by WebFetch.

## 1. KayKit Medieval Hexagon Pack (Kay Lousberg) - CC0, scriptable via GitHub

- Page: https://kaylousberg.itch.io/kaykit-medieval-hexagon
- Licence (page says): "Free for personal and commercial use, no attribution required. (CC0 Licensed)", named as Creative Commons Zero v1.0 Universal. Licence page: https://creativecommons.org/publicdomain/zero/1.0/
- GitHub mirror (author org): https://github.com/KayKit-Game-Assets/KayKit-Medieval-Hexagon-Pack-1.0
  - README says: "Licensed under CC0 1.0 Universal, see LICENSE.txt for more information." Repo holds `LICENSE.txt`, `README.md`, `addons/kaykit_medieval_hexagon_pack/`. (Licence file itself not opened; the README line is the evidence. The raw URL `.../main/LICENSE` 404s because the file is `LICENSE.txt`.)
  - Scriptable: yes. `git clone https://github.com/KayKit-Game-Assets/KayKit-Medieval-Hexagon-Pack-1.0` or GitHub's zip archive of the repo. No sign-in.
  - Caveat: the README does not say which itch tier the repo corresponds to. The repo tree shows buildings in 4 colours plus neutral, so it looks like the free tier content, but the free/extra split is NOT confirmed. The README says units are in "the extra version", and the repo tree showed none.
- itch.io: "Name your own price", free tier 33 MB (Extra 53 MB, Source 61 MB). "Download Now" goes through a purchase/click-through page: not scriptable.
- Formats: FBX and GLTF per README (the itch page also lists OBJ; the GitHub tree listing showed FBX only in the first 100k characters, no .gltf seen, so check after cloning). Textures: one gradient atlas `hexagons_medieval.png`, 1024x1024, downsamples to 128x128 per README.
- Contents (GitHub tree, partial listing): about 60 tiles (5 base incl. `hex_grass`, `hex_water`; 10 coast; 30 river; 15 road), about 68 decoration (42 nature incl. `tree_single_A`; 26 props like `barrel`), about 93 buildings (blue/green/red/yellow plus 21 neutral). itch page: 200+ pieces, blacksmith, church, tavern, windmill, barracks, trees, rocks, hills, mountains, clouds. Two folders: `fbx(unity)` and `fbx`. Bridge, well, lighthouse, boats, fences, crops: not confirmed in the data I read.
- Blockers for an unattended script: none via GitHub. itch route needs a click-through.

## 2. Kenney (kenney.nl) - all CC0, page download needs resolving

Licence statement (https://kenney.nl/support): "all game assets on the asset pages are public domain licensed (CC0)." Each page below shows "Creative Commons CC0" linking https://creativecommons.org/publicdomain/zero/1.0/.

Download mechanism: every Download button's href is the on-page anchor `#inline-download`, not a file URL. A donation prompt appears with a "Continue without donating..." option. The real zip URL is NOT exposed in the page content I could read. The commonly seen pattern is `https://kenney.nl/media/pages/assets/<slug>/<hash>/kenney_<slug>.zip`, but the `<hash>` is not verified here, so treat the pattern as unconfirmed. Fetching the media directory returned 403. An unattended script would have to parse the live HTML (browser or headless fetch) for the zip href. Alternative: the all-in-1 bundle at https://kenney.itch.io/kenney-game-assets (itch click-through). Formats are not stated on these pages.

| Pack | Page | Files | Notes |
|---|---|---|---|
| Hexagon Kit | https://kenney.nl/assets/hexagon-kit | 70 | CC0 yes. Hex tiles. Contents not itemised on the page. |
| Nature Kit | https://kenney.nl/assets/nature-kit | 330 | CC0 yes. 3D, tags nature/tree/rock/foliage, v1.0 2020. |
| UI Pack - Adventure | https://kenney.nl/assets/ui-pack-adventure | 130 | CC0 yes. Buttons, panels, sliders. No parchment/scroll confirmed. |
| Fantasy Town Kit | https://kenney.nl/assets/fantasy-town-kit | 160 | CC0 yes. Medieval, wall, town, building; has variations. |
| Pirate Kit | https://kenney.nl/assets/pirate-kit | 70 | CC0 yes. Boats, ships, island, tropical, characters, animation. |
| Castle Kit | https://kenney.nl/assets/castle-kit | 75 | CC0 yes. Castle/medieval; has variations. |
| Particle Pack | https://kenney.nl/assets/particle-pack | 80 | CC0 yes. 512x512 tile size, tags particle/shader/vfx. |

Scriptable: not confirmed for any of them (needs the real zip href from the live page).

## 3. Quaternius - CC0 on page, download host not exposed

All three pages show licence "CC0" linking the Creative Commons Zero 1.0 deed. Download buttons link to the on-page anchor `#inline`; the file host is not visible. A "View on itch.io" button exists on the Stylized Nature MegaKit page. Patreon/Discord only matter for the paid Source kits. Treat as NOT scriptable until the real link is found.

- Ultimate Nature Pack: https://quaternius.com/packs/ultimatenature.html - 150 models, FBX/OBJ/Blend, not textured, not animated, June 2019. Page says licence "CC0". Untextured, so weaker fit for the pixel look.
- Medieval Village MegaKit: https://quaternius.com/packs/medievalvillage.html - 44 models, medieval buildings and props, FBX/OBJ/Blend, textured. Page says licence "CC0". Note: the URL I fetched is `medievalvillage`; confirm the page name matches the MegaKit.
- Stylized Nature MegaKit: https://quaternius.com/packs/stylizednaturemegakit.html - 116 models (40 trees, 35 plants/flowers, 27 rocks, grass, bushes), FBX/OBJ/Blend/glTF, textured. Page says "(CC0 License)". Only the Standard (free) tier is a portion of the kit; Pro and Source are paid. The free portion size is not stated, and the free tier's licence may differ from the page's headline CC0: treat the free portion as CC0 per the page but re-check on download.

## 4. Textures

### ambientCG - CC0, API documented
- Licence page: https://docs.ambientcg.com/license/ - "All ambientCG assets are provided under the Creative Commons CC0 1.0 Universal License." (applies to downloadable files and preview renders)
- API docs: https://docs.ambientcg.com/api/ ; v2 endpoint `https://ambientcg.com/api/v2/full_json` with params `q`, `type` (Material, 3DModel, Atlas, HDRI), `sort`, `id`, `limit` (1-250), `offset`, `include` (downloadData, previewData, tagData, statisticsData).
- Download URL: the docs page I read does NOT show the link form. Use `include=downloadData` in the JSON response to get links (unverified). Sign-in: not indicated. Asset IDs for grass, sand, rock, parchment, wood, water were not looked up, so none are listed.
- Scriptable: probably yes via the JSON API, not confirmed end to end.

### Poly Haven - CC0, API documented
- Licence page: https://polyhaven.com/license - "Our assets are all licensed as CC0." The API at api.polyhaven.com has separate API Terms; Poly Haven's own README says building on the live API requires a "Powered by Poly Haven" credit (https://github.com/Poly-Haven/Public-API). Do not ship the credit-free assumption for any tool that calls the API.
- Verified endpoint: `https://api.polyhaven.com/files/{asset_id}` returns the file tree. Verified URL pattern from `rock_boulder_dry`: `https://dl.polyhaven.org/file/ph-assets/Textures/{format}/{resolution}/{id}/{id}_{map}_{resolution}.{ext}`, e.g. `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/rock_boulder_dry/rock_boulder_dry_diff_1k.jpg`. Swagger spec: `api.polyhaven.com/api-docs/swagger.json`.
- Scriptable: yes (direct file URLs, no sign-in seen). Asset IDs for grass/sand/parchment/wood/water not looked up, except `rock_boulder_dry`.

## Not found or not checked
- No parchment/scroll sprite pack with wooden rollers was verified as CC0. Kenney UI Pack - Adventure contents are not itemised on the page. Another Kenney UI pack was not checked.
- Lighthouse, well, fences, crops: not confirmed in any pack above.
- Poly Haven/ambientCG texture IDs were not enumerated (time box).

## Summary table

| Pack | CC0 | Scriptable | URL |
|---|---|---|---|
| KayKit Medieval Hexagon (GitHub mirror) | yes | yes (git clone) | https://github.com/KayKit-Game-Assets/KayKit-Medieval-Hexagon-Pack-1.0 |
| KayKit Medieval Hexagon (itch) | yes | no (click-through) | https://kaylousberg.itch.io/kaykit-medieval-hexagon |
| Kenney Hexagon Kit | yes | unconfirmed (zip href hidden) | https://kenney.nl/assets/hexagon-kit |
| Kenney Nature Kit | yes | unconfirmed | https://kenney.nl/assets/nature-kit |
| Kenney UI Pack Adventure | yes | unconfirmed | https://kenney.nl/assets/ui-pack-adventure |
| Kenney Fantasy Town / Pirate / Castle / Particle | yes | unconfirmed | https://kenney.nl/assets/fantasy-town-kit |
| Quaternius Stylized Nature MegaKit | yes (page) | unconfirmed | https://quaternius.com/packs/stylizednaturemegakit.html |
| Quaternius Ultimate Nature / Medieval Village | yes (page) | unconfirmed | https://quaternius.com/packs/ultimatenature.html |
| ambientCG | yes | probably (JSON API) | https://docs.ambientcg.com/api/ |
| Poly Haven | yes | yes (dl.polyhaven.org) | https://polyhaven.com/license |
