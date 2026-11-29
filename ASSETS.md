# Third-party assets

Every file in this repository that was not written by the team is listed here. No asset from any commercial game is used.

## Original work (not third-party)

- **Blender placeholder kit.** Low-poly models with pixel textures, modelled from scratch for this project in Blender 5.3. Source: `unity/ArtSource/placeholders.blend`. Exports (FBX plus PNG): `unity/Assets/Placeholders/Models/` — `hex_tile_base`, `hex_tile_cleared_top`, `hex_tile_rubble`, `banner_pole`, `contested_marker`, `lamp_post`, `road_segment`, `tree_conifer`, `tree_round`, `rock_small`, `rock_large`, `signpost`, `table_island`. The kit's `fog_puff` model is not used (the sprite fog is kept).
- **Blender night-2 kit.** Original models made for this project. Source: `unity/ArtSource/placeholders-night2.blend` (exports in `unity/ArtSource/night2/`). Copied into `unity/Assets/Placeholders/Models/` by `Night2Builder.BuildTerrain`: `bridge_wood` (FBX plus PNG), used for the river crossings; by `Night2Builder.BuildProps`: `tree_birch`, `tree_palm`, `tree_dead`, `rock_snowy`, `bush`, `flowers_patch`, `reeds`, `cactus`, `field_crops`, `fence_segment`, `tent_small`, `well`, `windmill`, `windmill_sails`, `lighthouse`, `boat_small`, `ruin_pillar`, `ruin_arch` (the props); by `Night2Builder.BuildTiers`: `tier1_camp`, `tier2_village`, `tier3_town_hall`, `dock_small`, `mine_entrance` (tile upgrades).
- **Code-drawn placeholder art.** This includes the night-2 terrain textures (`terrain-*.png`, 32 px, drawn by `Night2Builder.BuildTerrain`) the water and parchment fog shaders, and the bird, cloud-shadow and smoke textures (`life-*.png`), and the tier icons (`icon-tier-*.png`). Textures, the scholar sprite sheet, generated meshes, materials and every prefab are made by the scripts in `unity/Assets/Editor/` and live in `unity/Assets/Placeholders/`.

## Third-party

| Name | Author | Source | Licence | Where it sits |
| --- | --- | --- | --- | --- |
| Atkinson Hyperlegible Regular and Bold (`AtkinsonHyperlegible-Regular.ttf`, `AtkinsonHyperlegible-Bold.ttf`) | Braille Institute of America, Inc. | https://github.com/google/fonts/tree/main/ofl/atkinsonhyperlegible | SIL Open Font License 1.1 | `unity/Assets/Fonts/AtkinsonHyperlegible/`, licence in `OFL.txt` beside it |
| Pixelify Sans (variable weight; saved as `PixelifySans-VariableWeight.ttf`, upstream name `PixelifySans[wght].ttf`) | The Pixelify Sans Project Authors (https://github.com/eifetx/Pixelify-Sans) | https://github.com/google/fonts/tree/main/ofl/pixelifysans | SIL Open Font License 1.1 | `unity/Assets/Fonts/PixelifySans/`, licence in `OFL.txt` beside it |
| TextMesh Pro Essential Resources (TMP shaders, TMP Settings, default style sheet, line-breaking tables) | Unity Technologies | `TMP Essential Resources.unitypackage` inside the `com.unity.ugui` 2.6.0 package (imported by the placeholder builder) | Unity Companion License | `unity/Assets/TextMesh Pro/`, licence in `LICENSE (Unity Companion License).md` beside it |
| Liberation Sans (`LiberationSans.ttf` and its TMP font assets, TextMesh Pro's default fallback font) | Google Corporation (digitized data); Red Hat, Inc. | Comes with the TextMesh Pro Essential Resources above | SIL Open Font License 1.1 | `unity/Assets/TextMesh Pro/Fonts/` and `unity/Assets/TextMesh Pro/Resources/Fonts & Materials/`, licence in `LiberationSans - OFL.txt` beside it |

The TextMesh Pro font assets `PixelifySans-VariableWeight SDF.asset`, `AtkinsonHyperlegible-Regular SDF.asset` and `AtkinsonHyperlegible-Bold SDF.asset` are generated from the fonts above by the builder and fall under the same licences.
