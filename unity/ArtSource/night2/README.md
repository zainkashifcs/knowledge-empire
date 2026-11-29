# Night 2 Blender kit

25 original low-poly models with pixel textures, modelled from scratch in Blender 5.3 with Python. Source: `../placeholders-night2.blend` (textures packed; the generator scripts are saved inside it as text blocks named `night2_*.py`). No generator, asset library or third-party asset was used.

Each model is one mesh, one material and one PNG, all sharing the model's name. `contact-sheet.png` shows the whole set from a 38 degree downward camera, on the side the Unity camera sees.

This is the second, detailed pass. The first pass had the same names, origins and footprints with about a third of the geometry, so a prefab built on the first pass keeps working. Three textures grew from 32 to 64 px: `tier1_camp`, `tier2_village` and `dock_small`; `lighthouse` grew too, which moves its lamp block in UV space (see its note).

## Conventions

- Metres, scale 1, flat shaded, about 16 texels per metre, closest filtering. Same FBX export arguments as the first kit.
- Building walls with painted doors, windows and timber framing are whole-wall pictures at about twice that density.
- Origin at bottom centre on the ground, except where the table says otherwise.
- **Front faces Blender +Y.** With the first kit's export and import settings a Blender point (x, y, z) should land at Unity (-x, z, -y), so the front faces Unity -Z, toward a camera that looks along +Z. This was worked out from the export settings and `DioramaCamera`, not checked in Unity: if a door faces away from the camera, turn the prefab 180 degrees about Y.
- Unity positions in the notes below use that same mapping.
- Palette is the first kit's, plus straw, canvas, a muted water blue, snow and cactus green. Navy and gold trim appear only on `tier3_town_hall`. No crimson anywhere.
- Lantern panes on several models use the `lamp_post` glow colours `#FFE08A` and `#FFF6C8`, so the same emission mask works on them.

## Models

Size is width x depth x height (Blender X x Y x Z). Limits were 400 triangles for buildings and 300 for props.

| Model | Size (m) | Triangles | Texture | Intended use | Note |
| --- | --- | --- | --- | --- | --- |
| `tier1_camp` | 0.87 x 0.89 x 0.50 | 384 | 64 | Tier 1 on a concept tile | Ridge tent with flaps and guy ropes, stone-ringed fire with a tripod and pot, crates, barrel, sack, log seat, stump with an axe, bedroll |
| `tier2_village` | 1.20 x 0.92 x 0.67 | 350 | 64 | Tier 2 on a concept tile | Three timber-framed thatched houses with chimneys, a well, haystack, fence, lantern, barrel, flagstones |
| `tier3_town_hall` | 1.49 x 0.84 x 1.65 | 380 | 64 | Tier 3 on a concept tile | Hall with porch, dormers, buttresses and chimney; clock tower with an open belfry and bell, navy band, gold finial; flagless mast. Mast top at Unity (0.675, 1.27, -0.17) |
| `bridge_wood` | 0.45 x 1.29 x 0.54 | 260 | 32 | River crossing on a road | Runs along Blender Y like `road_segment`. Origin at road level in the middle of the span; deck ends at z = 0.03, piles reach 0.22 m below. Braced rails, a lantern at each end |
| `bridge_stone` | 0.54 x 1.24 x 0.51 | 284 | 32 | River crossing on a road | Same axis and origin; deck ends at z = 0.02, abutments reach 0.26 m below, open arch underneath. End pillars, piers, keystones |
| `field_crops` | 1.02 x 0.78 x 0.48 | 190 | 32 | Plains beside a village or town | Seven furrows running front to back, wheat and green rows, a scarecrow (the 0.48 m), two sheaves |
| `fence_segment` | 1.01 x 0.08 x 0.26 | 80 | 32 | Field and village edges | Rails are exactly 1 m along X, so segments chain end to end |
| `dock_small` | 0.46 x 0.97 x 0.75 | 284 | 64 | Coast | Runs along Blender Y. Origin at water level in the middle; deck top at 0.09, piles reach 0.25 m below. Separate planks, ladder, crate, barrel, rope, lantern. The two tall mooring posts are at the front (Unity -Z) end |
| `mine_entrance` | 1.04 x 1.26 x 0.56 | 286 | 32 | Hills | Rock mound, timber frame with a lantern, rails on sleepers, ore cart, pickaxe, ore pile |
| `windmill` | 0.74 x 0.83 x 1.30 | 240 | 32 | Plains | Origin on the tower's axis. Hub at Blender (0, 0.28, 1.0), Unity (0, 1.0, -0.28). Gallery with a railing below the sweep of the sails, tail pole at the back. About 1.57 m tall with the sails on |
| `windmill_sails` | 1.14 x 0.07 x 1.14 | 184 | 32 | Child of `windmill` | **Origin at the hub.** Put it at the hub position above and spin it about its local Blender Y axis (Unity Z) |
| `well` | 0.42 x 0.33 x 0.45 | 140 | 32 | Village prop | Stone ring, roofed frame, crank, bucket on a rope, step |
| `tent_small` | 0.61 x 0.68 x 0.42 | 126 | 32 | Camp surroundings | Green-striped ridge tent with ropes, bedroll, crate, sack |
| `lighthouse` | 0.96 x 0.73 x 2.03 | 316 | 64 | Coast | Counted as a building. Gallery railing and a keeper's hut. Lamp panes use only texels x 8 to 23, y 8 to 23 of the 64 x 64 PNG (UV 0.125 to 0.375 both ways, measured from the bottom left). That block holds only the two glow colours, and neither appears outside it |
| `boat_small` | 0.85 x 0.70 x 0.20 | 232 | 32 | Coast and rivers | Bow points to Blender -Y (Unity +Z). Gunwale, stem post, oars in oarlocks. Sink it about 0.03 m into the water |
| `ruin_pillar` | 0.96 x 0.67 x 0.75 | 160 | 32 | Scatter | Broken fluted column, a second stump, fallen drum, rubble, ivy |
| `ruin_arch` | 1.04 x 0.59 x 0.97 | 230 | 32 | Scatter | Arch with one voussoir missing on a cracked slab, rubble, ivy |
| `tree_birch` | 0.71 x 0.44 x 1.48 | 164 | 32 | Plains, forest edge | |
| `tree_palm` | 1.18 x 1.18 x 1.33 | 168 | 32 | Coast, desert | Fronds are single-sided, facing up: render two-sided if they are ever seen from below |
| `tree_dead` | 0.71 x 0.46 x 1.13 | 154 | 32 | Swamp, ruins, snow | Roots and a hollow |
| `bush` | 0.69 x 0.51 x 0.41 | 184 | 32 | Scatter | Lilac berries |
| `flowers_patch` | 0.71 x 0.57 x 0.24 | 246 | 32 | Scatter on cleared plains | Pink, yellow, lilac and white heads. Leaves are single-sided |
| `reeds` | 0.66 x 0.48 x 0.62 | 174 | 32 | River and coast edges | Three cattails, lily pads at z = 0 to 0.012. Blades are single-sided |
| `cactus` | 0.63 x 0.63 x 0.73 | 254 | 32 | Desert | Sits on its own disc of sand, with a pup, a barrel cactus and a stone |
| `rock_snowy` | 1.07 x 0.74 x 0.59 | 148 | 32 | Snow and mountains | Upward faces are snow; a drift and two ice shards |

## Placing the tiers

Each tier fits the top of a pointy-top hex of circumradius 1.0 m. Put the model 0.2 m behind the tile centre (Unity +Z) and the front third of the tile stays free for the label. The first pass was checked this way in Blender on `hex_tile_base`, on its top at y = 0.025; the detailed pass keeps depth at or under 0.92 m but was not re-checked on the tile.

The three tiers were compared again in greyscale at about 50 px per metre from the 38 degree camera. They still read as a low triangle (camp), a cluster of low roofs (village) and a long roof with a tower more than twice as tall (town hall).

## Known limits

- Nothing here has been imported into Unity yet. For the first pass, scale and world position were checked by importing three of the FBX files back into Blender; the detailed pass uses the same export code and was not re-imported.
- Much of the added detail (ropes, railings, oarlocks) is thinner than a pixel at 100 px per tile. It is there for close shots.
- `dock_small` still reads best turned so its length runs across the view.
- No transparency is used anywhere, so every material can stay opaque.
