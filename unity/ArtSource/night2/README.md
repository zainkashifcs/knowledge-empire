# Night 2 Blender kit

25 original low-poly models with pixel textures, modelled from scratch in Blender 5.3 with Python. Source: `../placeholders-night2.blend` (textures packed; the generator scripts are saved inside it as text blocks named `night2_*.py`). No generator, asset library or third-party asset was used.

Each model is one mesh, one material and one PNG, all sharing the model's name. `contact-sheet.png` shows the whole set from a 38 degree downward camera, on the side the Unity camera sees.

## Conventions

- Metres, scale 1, flat shaded, about 16 texels per metre, closest filtering. Same FBX export arguments as the first kit.
- Origin at bottom centre on the ground, except where the table says otherwise.
- **Front faces Blender +Y.** With the first kit's export and import settings a Blender point (x, y, z) should land at Unity (-x, z, -y), so the front faces Unity -Z, toward a camera that looks along +Z. This was worked out from the export settings and `DioramaCamera`, not checked in Unity: if a door faces away from the camera, turn the prefab 180 degrees about Y.
- Unity positions in the notes below use that same mapping.
- Palette is the first kit's, plus straw, canvas, a muted water blue, snow and cactus green. Navy and gold appear only on `tier3_town_hall`. No crimson anywhere.

## Models

Size is width x depth x height (Blender X x Y x Z).

| Model | Size (m) | Triangles | Texture | Intended use | Note |
| --- | --- | --- | --- | --- | --- |
| `tier1_camp` | 0.80 x 0.67 x 0.50 | 106 | 32 | Tier 1 on a concept tile | Ridge tent, campfire ring, two crates |
| `tier2_village` | 1.20 x 0.90 x 0.66 | 136 | 32 | Tier 2 on a concept tile | Three thatched houses with chimneys, a well |
| `tier3_town_hall` | 1.49 x 0.74 x 1.62 | 124 | 64 | Tier 3 on a concept tile | Hall, bell tower with a navy band and gold finial, flagless mast. Mast top at Unity (0.675, 1.27, -0.22) |
| `bridge_wood` | 0.41 x 1.24 x 0.54 | 196 | 32 | River crossing on a road | Runs along Blender Y like `road_segment`. Origin at road level in the middle of the span; deck ends at z = 0.03, piles reach 0.22 m below |
| `bridge_stone` | 0.40 x 1.20 x 0.49 | 140 | 32 | River crossing on a road | Same axis and origin; deck ends at z = 0.02, abutments reach 0.26 m below, open arch underneath |
| `field_crops` | 0.96 x 0.78 x 0.16 | 94 | 32 | Plains beside a village or town | Seven furrows running front to back, wheat and green rows |
| `fence_segment` | 1.00 x 0.06 x 0.25 | 54 | 32 | Field and village edges | Exactly 1 m along X, so segments chain end to end |
| `dock_small` | 0.44 x 0.96 x 0.61 | 94 | 32 | Coast | Runs along Blender Y. Origin at water level in the middle; deck top at 0.09, piles reach 0.25 m below. The two tall mooring posts are at the front (Unity -Z) end |
| `mine_entrance` | 1.04 x 1.26 x 0.56 | 162 | 32 | Hills | Rock mound, timber frame, rails and an ore cart coming out of the front |
| `windmill` | 0.60 x 0.53 x 1.30 | 54 | 32 | Plains | Origin on the tower's axis. Hub at Blender (0, 0.28, 1.0), Unity (0, 1.0, -0.28). About 1.57 m tall with the sails on |
| `windmill_sails` | 1.14 x 0.06 x 1.14 | 76 | 32 | Child of `windmill` | **Origin at the hub.** Put it at the hub position above and spin it about its local Blender Y axis (Unity Z) |
| `well` | 0.36 x 0.27 x 0.45 | 62 | 32 | Village prop | Stone ring, roofed frame, bucket |
| `tent_small` | 0.40 x 0.52 x 0.40 | 42 | 32 | Camp surroundings | Green-striped ridge tent |
| `lighthouse` | 0.67 x 0.67 x 2.03 | 144 | 32 | Coast | Lamp panes use only texels x 8 to 23, y 8 to 23 of the 32 x 32 PNG (UV 0.25 to 0.75 both ways). That block holds only `#FFE08A` and `#FFF6C8`, the `lamp_post` glow colours, and neither colour appears outside it |
| `boat_small` | 0.67 x 0.66 x 0.15 | 82 | 32 | Coast and rivers | Bow points to Blender -Y (Unity +Z). Sink it about 0.03 m into the water |
| `ruin_pillar` | 0.63 x 0.55 x 0.73 | 60 | 32 | Scatter | Broken fluted column with a fallen drum |
| `ruin_arch` | 0.89 x 0.50 x 0.97 | 110 | 32 | Scatter | Arch with one voussoir missing, fallen block in front |
| `tree_birch` | 0.57 x 0.40 x 1.47 | 90 | 32 | Plains, forest edge | |
| `tree_palm` | 1.12 x 1.12 x 1.26 | 84 | 32 | Coast, desert | Fronds are single-sided, facing up: render two-sided if they are ever seen from below |
| `tree_dead` | 0.71 x 0.14 x 1.13 | 80 | 32 | Swamp, ruins, snow | Branches lie in one plane; turn it about Y for variety |
| `bush` | 0.66 x 0.39 x 0.35 | 60 | 32 | Scatter | |
| `flowers_patch` | 0.63 x 0.56 x 0.23 | 188 | 32 | Scatter on cleared plains | Pink, yellow, lilac and white heads |
| `reeds` | 0.38 x 0.26 x 0.61 | 102 | 32 | River and coast edges | Three cattails |
| `cactus` | 0.51 x 0.17 x 0.73 | 126 | 32 | Desert | |
| `rock_snowy` | 0.99 x 0.69 x 0.58 | 100 | 32 | Snow and mountains | Upward faces are snow |

## Placing the tiers

Each tier fits the top of a pointy-top hex of circumradius 1.0 m. Put the model 0.2 m behind the tile centre (Unity +Z) and the front third of the tile stays free for the label; this was checked in Blender on `hex_tile_base`, on its top at y = 0.025.

The three tiers were compared in greyscale at about 50 px per metre from the 38 degree camera. They read as a low triangle (camp), a cluster of low roofs (village) and a long roof with a tower more than twice as tall (town hall).

## Known limits

- Nothing here has been imported into Unity yet. Scale and world position were checked by importing three of the FBX files back into Blender.
- Door and window pictures are single quads 6 mm in front of the wall; they are a little denser than 16 texels per metre.
- `dock_small` reads as a stack of planks when seen end-on. It reads better turned so its length runs across the view.
- No transparency is used anywhere, so every material can stay opaque.
