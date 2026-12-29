# Forest pack village ground and trees: implementation plan

The user wants the village ground and trees replaced with the 16 px TopDownFantasy Forest pack, accepting that its pixel scale is chunkier than the PPU-60 house sheets. Work directly in `e:\Demo` (git main, last commit fa9c1bd). **Do not commit or push.** No restructured workflow: this is one dependent pipeline (atlas, then ground, then nature, then verification), and the FEAT coder contract would require commits, which this task forbids.

Everything below comes from reading `VillageBuilder.cs`, `SceneBuilderCommon.cs`, `VillageArt2Setup.cs`, `.agents/tools/tiles_editor.ps1`, the previous verification docs, and from measuring the pack PNGs with Python/PIL (upscaled copies in `e:\Demo\Temp\forest_inspect\`). `Temp/forest_inspect/insp6.py` holds a working prototype of the autotile mapping. Its output, `autotile_test4x_b.png` (1152x768), shows a T-junction, a cross, a 1-cell grass sliver and a pond with a dirt path on its north shore. It renders cleanly, including the inner corners.

---

## 1. Facts from the codebase

- **Grid:** `Village/GroundGrid` has `cellSize (1,1,0)` and no offset. Cell (i, j) covers x [i, i+1), y [j, j+1). The ground area is `GroundI0=-31, GroundJ0=-21, GroundW=62, GroundH=43`, which gives 2666 cells. The camera clamp is (-31,-21,62,43) and stays unchanged.
- **Painting:** `groundCells` is painted in this order: Grass everywhere, Soil (field i 18..23, j 11..13), Sand (DojoYard -23..-10, -17..-9), Dirt (`BuildPaths`), Cobble (plaza octagon), Pond (i 8..19, j -15..-10), Stream (i 25..27, all j). Later paints win. `BuildGroundTiles` runs **before** `BuildDecor`/`BuildNature`, so every ground paint must happen in `BuildGround`/`BuildPaths`/`BuildPlaza`/`BuildPond`/`BuildStream`.
- **Water colliders (unchanged):**

  | Collider | x | y |
  |---|---|---|
  | Pond W | 8.45..12.95 | -14.55..-9.45 |
  | Pond E | 14.05..19.55 | -14.55..-9.45 |
  | Pond S | 12.95..14.05 | -14.55..-12.6 |
  | Stream | 25.45..27.55 | split at -0.95..0.3 for the bridge |

  The pier is at x 13.5 (`R_Dock_Walk`/`R_Dock_Head`, Ground -55/-54). `R_Bridge` sits at (26.5,-1), scale 1.25, Ground -55.
- **Existing nature (to replace):**
  - `BuildNature`:
    - trees: 26, `rng(1234)`, `TooClose 2.6`, `TreeKinds` (5 PPU-60 sprites, scale 1.3)
    - rocks: 12 (same rng, scale draw `s`)
    - tufts: 16 (`rng 4321`)
    - bushes: 18 (`rng 5678`)
  - `BuildFlowers`: 8 `R_Bush_Flower`.
  - `BuildPond`:
    - 8 reeds (`Grass_TuftA/B`)
    - 4 lily decals (`R_LilyPads`/`R_Lily_Flowers`, Ground -60)
    - 2 `R_Lotus_Plant`
  - `BuildBorder`: side bush rows at x ±30.5, every 1.8 u, sprites `R_Bush_Round`, `R_Bush_A`, `R_Bush_B`, `R_Hedge_Flower`.
  - `BuildDecor`: `GazeboSand` decal (`R_Ground_Sand`) at (22.6,-12.6).
- **Unchanged items:** Field crops (`R_Fern_Small`), fences, walls, buildings, props, lights and NPCs.
- **Helpers:**
  - `Prop()` creates a SortingGroup root.
  - `ArtSprite()` uses `Art(name)` from `artSprites`, so any new prefix merged into `artSprites` works.
  - `Decor()` adds a blocked rect plus a drop shadow.
  - `FootprintCaster`/`DropShadow` are in `SceneBuilderCommon`. `casterCount` feeds the log.
  - `mat` is Sprite-Lit-Default and `GroundLayerId` is the Ground sorting layer.
- **Generated-atlas pattern to copy:** `VillageArt2Setup` follows these steps:
  1. Decode the source with `Texture2D.LoadImage(File.ReadAllBytes)` (no importer change).
  2. Compose a byte-compared PNG under `Assets/Art/Generated/...`.
  3. Run `SettingsOk/ApplySettings/EnsureImport`, which sets `SpriteRect`s on a Multiple sprite import.
  4. Run `EnsureTiles`, which creates or updates `Tile` assets with collider None.
  5. Expose a static `Tiles` dictionary and a menu item.

  The setup is idempotent.
- **Check scripts:** `.agents/tools/tiles_editor.ps1` (compile, builds, facts, shots; log `Temp/mcp_log_tiles.txt`) and `tiles_play.ps1` (walk tests, flood fill, dialogues, dummy, M travel). Both use `art_common.ps1`/`mcp.ps1`, and their facts key on `T_*` tile names.

## 2. Pack measurements

### Tileset

`Tiles/Tileset.png` is 128x240: 16 px tiles in an 8x15 grid. Cell (c,r) covers pixels x=16c..16c+15, y=16r..16r+15, top-down. Tiles are **overlay pieces with alpha**: grass edges are transparent where dirt should show, so they must be composited over a fill.

`Tileset1xPadding.png` (137x256) holds the same tiles at x=1+17c, y=1+17r, with **transparent** 1 px padding that is not extruded. That padding does not help against seams, so it is not used. We extrude in our own atlas instead.

Opaque pixel counts per cell, measured: fills are 256. Edges are 120-250. (4,4), (4,7) and (4,11) are 0 (ring centres). Rows 13-14, columns 0-5 are empty.

| Cells (c,r) | Role |
|---|---|
| (1,1) | light grass FILL (opaque) |
| (0,0) (1,0) (2,0) / (0,1) (2,1) / (0,2) (1,2) (2,2) | light-grass island OUTER set: NW corner, N edge, NE corner / W edge, E edge / SW corner, S edge, SE corner. The grass is inside, with a ragged fringe in the outer ~3-5 px. Transparent pixels show dirt. |
| (3,0) / (4,0) / (3,1) / (4,1) | light grass INNER corners: all grass except a ~3x3 px dirt notch at SE / SW / NE / NW respectively (measured per pixel) |
| (3,2) / (4,2) | double inner corners: notches NW+SE / NE+SW |
| (5,0) (5,1) (5,2) | grass detail fills (light tuft, dark tuft clump, dark patch), opaque |
| (6,0) | dirt FILL (opaque) |
| (7,0) (6,1) (7,1) | dirt with stones (few, many, scattered) |
| (6,2) (7,2) | dirt with cracks |
| (0..2,3..5) | dark-grass island outer set (no inner corners). **Not used.** |
| (3..5,3..5), (3..5,6..8), (6..7,3..4), (6..7,6..7), row 9 | raised ledge ring with rock cliff faces, its inner corners and cliff-foot pieces (grass and dirt versions). **Not used** (see D5). |
| (0..2,10..12) | WATER set, grass outside: rock rim with a grass fringe outside, water inside. NW (0,10), N (1,10), NE (2,10), W (0,11), centre (1,11) opaque water, E (2,11), SW (0,12), S (1,12), SE (2,12). The N rim is a ~9 px rock face, the W/E rims ~4-5 px, the S rim ~4-5 px. The outer fringe is partly transparent and needs grass under it. |
| (3..5,10..12) | the same WATER set with a DIRT fringe outside. The centre (4,11) is a hole. The edge tiles' water areas are opaque: measured 0 transparent px where the grass-set twin has water, and the alpha masks differ by only 2-4 px. Composite over the dirt fill. |
| (6,10) (7,10) (6,13) (6,14) | water fill variants (ripples, sparkle). (1,11) is the plainest and differs from (6,10) by 18 px. |
| (7,14) / (7,13) | lily pad / lily pad with flower (opaque water around) |
| (6..7,11..12) | 2x2 rock island in water. **Not used.** |

### Decorations

`Decorations/Decorations.png` is 256x256. Alpha 8-connected islands were measured; the rects below are top-down, inclusive, with multi-island groups merged. No foreign island intrudes into any rect.

| Atlas sprite | Rect x0..x1 / y0..y1 | Size px (u at PPU 16) | Pivot (px from rect left, px from rect bottom) |
|---|---|---|---|
| F_Bush_Big | 13..47 / 4..30 | 35x27 (2.2x1.7) | bottom-centre |
| F_Bush_BigBare | 15..45 / 35..59 | 31x25 | bottom-centre |
| F_Log_Moss | 75..114 / 0..31 | 40x32 (2.5x2.0) | bottom-centre |
| F_Log_Bare | 75..113 / 32..61 | 39x30 | bottom-centre |
| F_Shrub | 136..151 / 9..22 | 16x14 (1.0x0.9) | bottom-centre |
| F_Shrub_Bare | 136..151 / 41..53 | 16x13 | bottom-centre |
| F_Mush_Pair | 170..182 / 10..22 | 13x13 | bottom-centre |
| F_Mush_Pair2 | 170..182 / 73..85 | 13x13 | bottom-centre |
| F_Mush_Big | 203..215 / 8..21 | 13x14 | bottom-centre |
| F_Mush_Big2 | 203..215 / 71..84 | 13x14 | bottom-centre |
| F_Mush_Tiny (3 islands) | 235..245 / 9..22 | 11x14 | bottom-centre |
| F_Tuft_A | 8..21 / 70..91 | 14x22 (0.9x1.4) | bottom-centre |
| F_Tuft_B | 40..53 / 70..91 | 14x22 | bottom-centre |
| F_Cattail_A | 68..91 / 67..93 | 24x27 (1.5x1.7) | bottom-centre |
| F_Cattail_B | 100..123 / 67..93 | 24x27 | bottom-centre |
| F_Pebbles (3 islands) | 138..149 / 110..119 | 12x10 | bottom-centre |
| F_Rock_A | 169..183 / 109..119 | 15x11 (0.9x0.7) | bottom-centre |
| F_Rock_B | 200..215 / 109..120 | 16x12 | bottom-centre |
| F_Rock_C | 234..245 / 109..118 | 12x10 | bottom-centre |
| F_RockCluster_A | 163..188 / 133..154 | 26x22 (1.6x1.4) | bottom-centre |
| F_RockCluster_B | 194..220 / 133..155 | 27x23 | bottom-centre |
| F_RockCluster_C | 228..249 / 133..153 | 22x21 | bottom-centre |
| F_Tree_Broadleaf (grass skirt) | 11..80 / 143..240 | 70x98 (4.4x6.1) | (34, 7): trunk centre cols 42..47, ground contact row 233 |
| F_Tree_BroadleafBare | 88..157 / 143..236 | 70x94 (4.4x5.9) | (33, 3): trunk cols 119..122, contact row 233 |
| F_Tree_Conifer (grass skirt) | 163..200 / 163..236 | 38x74 (2.4x4.6) | (18.5, 5): trunk cols 179..183, contact row 231 |
| F_Tree_ConiferBare | 211..248 / 163..232 | 38x70 (2.4x4.4) | (18.5, 2): trunk cols 227..231, contact row 230 |

Not used: the duplicate bare variants of mushrooms, tufts and cattails (x 8..123 / 99..123 and x 170..245 / 40..53).

Unity sprite rects are bottom-up: `rect.y = AtlasSize - (slotTop + h)`. Normalized pivot = (px / w, py / h).

## 3. Decisions

- **D1. PPU 16, Point filter.** The Tilemap cell is 1x1 u, so one 16 px pack tile fills one cell at PPU 16, an integer value. Trees are then 4.4-6.1 u tall (broadleaf) and 4.4-4.6 u (conifer), against the 1.2 u player and houses about 4 u tall and 3-6 u wide. They read as big trees, and the chunkier pixels are the user's accepted trade-off. All forest sprites use transform scale 1 (flipX only). Nothing is stretched.
- **D2. One generated atlas, pack files untouched.** The new `Assets/Scripts/Editor/ForestArtSetup.cs` decodes both pack PNGs from bytes and writes `Assets/Art/Generated/Forest/ForestAtlas.png`, 512x512:
  - **Tiles:** composited, 16 px content in 20 px slots with a **2 px edge extrusion** on every side, which prevents seams.
  - **Decorations:** copied with a 2 px transparent gutter.
  - **Import:** PPU 16, Point, Uncompressed, no mipmaps, Clamp, FullRect, extrude 0, alphaIsTransparency, max size 512.
  - **Tile assets:** `Assets/Art/Generated/Forest/Tiles/*.asset`.

  Why: the Tilemap in Chunk mode needs one texture, the grass edges and shores must be composited over their fills anyway, and extruding fixes the bleed that the transparent-padded sheet would cause. The pack `.meta` files are **not modified**. They are Unity defaults (PPU 100, Bilinear, auto-sliced) and nothing references them.
- **D3. Autotile: corner (vertex) mask, cell-based tiles.** The 16 tiles `(1,1)`, the 8 outer pieces, 4 inner, 2 double-inner, plus "no grass" form a complete marching-squares set. For a grass cell, each of its 4 corners is "dirt" if any of the three other cells touching that corner is a dirt kind. Bits: NW=1, NE=2, SW=4, SE=8. World north is j+1, so NW = (i-1, j+1), N = (i, j+1), W = (i-1, j), and so on.

  Grass and dirt cells sharing an edge always agree on that edge's two corners, so the seams are consistent by construction. 1-cell grass slivers (mask 15) render as plain dirt, and their neighbours still match. No normalisation pass is needed. Prototype verified (§1).

  | mask | dirt corners | tile (c,r) | name |
  |---|---|---|---|
  | 0 | none | (1,1), or a detail (§D3a) | F_Grass_c00 / F_Grass_DetA..C |
  | 1 | NW | (4,1) | F_Grass_c01 |
  | 2 | NE | (3,1) | F_Grass_c02 |
  | 3 | NW NE | (1,0) N edge | F_Grass_c03 |
  | 4 | SW | (4,0) | F_Grass_c04 |
  | 5 | NW SW | (0,1) W edge | F_Grass_c05 |
  | 6 | NE SW | (4,2) | F_Grass_c06 |
  | 7 | NW NE SW | (0,0) | F_Grass_c07 |
  | 8 | SE | (3,0) | F_Grass_c08 |
  | 9 | NW SE | (3,2) | F_Grass_c09 |
  | 10 | NE SE | (2,1) E edge | F_Grass_c10 |
  | 11 | NW NE SE | (2,0) | F_Grass_c11 |
  | 12 | SW SE | (1,2) S edge | F_Grass_c12 |
  | 13 | NW SW SE | (0,2) | F_Grass_c13 |
  | 14 | NE SW SE | (2,2) | F_Grass_c14 |
  | 15 | all | dirt fill | F_Dirt_0 |

  - Every c01..c14 tile is composited as dirt fill (6,0) followed by the grass piece. c00 and the details are copied as they are, since they are opaque.
  - Dirt kinds = Dirt, Cobble, Sand, Soil. Keep the `GroundKind` enum and add `static bool IsDirt(GroundKind k)`. Pond, Stream and Grass, and anything outside the area, count as not dirt.
  - **D3a, variants:** the cell hash `h = ((i*73856093) ^ (j*19349663)) & int.MaxValue` stays. Rules:

    | Cells | Rule |
    |---|---|
    | Grass mask-0 | `h % 100 < 12` → detail `F_Grass_Det{A,B,C}[(h/100)%3]` (tiles (5,0) (5,1) (5,2)); otherwise c00. |
    | Path Dirt, Sand (dojo yard, gazebo) | `h % 100 < 10` → `F_Dirt_{1..5}[(h/100)%5]`; otherwise F_Dirt_0. |
    | Cobble (plaza) | `h % 100 < 45` → stony `F_Dirt_{1,2,3}[(h/100)%3]`; otherwise F_Dirt_0. |
    | Soil (field) | `h % 100 < 60` → cracked `F_Dirt_{4,5}[(h/100)%2]`; otherwise F_Dirt_0. |

    Dirt tile cells: `F_Dirt_0` (6,0), `_1` (7,0), `_2` (6,1), `_3` (7,1), `_4` (6,2), `_5` (7,2).
- **D4. Plaza:** the plaza becomes dirt, with a denser stony centre (D3a). It keeps its shape (cobble octagon cells) and its well, benches, lamp posts and tripod. With the corner mask, the octagon's stepped edge gets ragged grass edges and inner corners. The riverside cobble is **not** kept: it is smooth PPU-60 art with no edge or transition tiles toward the pack's dirt and grass, so keeping it would bring back the hard edges this task removes.
- **D5. No raised ledge or cliffs.** The cliff set needs a 2-row face, its own colliders and inner-corner logic. The only free strip is the border, which is already the wall rows (y 20 / -20.6) and the hedge boxes (±31/±21), and it is covered by the camera clamp. A ledge would either eat walkable routes or sit hidden under the border. It adds risk without gameplay value. Documented as not done.
- **D6. Water:** pond and stream use the rock-rim water set.
  - **Centre:** `F_Water_0` = (1,11). Interior cells use `h % 100 < 15` → `F_Water_{1..4}` (= (6,10) (7,10) (6,13) (6,14)).
  - **Rim per cell:** same rules as now. Pond: n/e/s/w rim from the pond rect. Stream: i==25 is W, i==27 is E, i==26 is centre, with no N/S caps because it runs off the map under the border.
  - **Fringe flavour:** a rim cell uses the DIRT-fringe twin `F_ShoreD_*` (cells (3..5,10..12), composited over (6,0)) if any of its outward neighbours is a dirt kind (N rim: (i,j+1); W rim: (i-1,j); a corner checks both of its sides). Otherwise it uses the GRASS-fringe `F_ShoreG_*` ((0..2,10..12) composited over (1,1)).
  - **Where the dirt fringe applies:** the pond's north row i 8..14 (Path_Pond is dirt at j -9) and the stream banks at j -1..0 (the E-W path, under the bridge).
  - **Shore names:** `F_Shore{G|D}_{NW,N,NE,W,E,SW,S,SE}`.
  - **Lily tiles:** `F_Water_Lily` (7,14) at pond cells (18,-11) and (9,-14), `F_Water_LilyFlower` (7,13) at (17,-14) and (15,-14), stream lily at (26,10), flower at (26,-12). They replace the 4 `R_Lily*` decals, all clear of the boats and the pier (x 13..14).
  - **Removed:** the 2 `R_Lotus_Plant` props (the water plants are now tiles plus cattails).
  - **Colliders:** unchanged, because the rims sit inside the colliders' 0.45 u inset. The W/E rims are ~0.3 u, the S rim ~0.3 u, and the N rock face ~0.56 u, so a player stopping at y -9.15 stands on the rim top. The pier and bridge sprites are unchanged and still cover x 13.5 and the stream crossing.
- **D7. Gazebo sand decal → dirt cells.** In `BuildGround`, after the DojoYard line, add `PaintCells(21, 23, -13, -12, GroundKind.Sand)` and delete the `GazeboSand` `R_Ground_Sand` decal in `BuildDecor`. A PPU-60 sand decal on pack grass would clash. Walkability is unaffected (ground has no colliders).
- **D8. Trees: all 26 replaced, seeded positions kept.**
  - **Kind:** `Tree()` still makes exactly one `rng.NextDouble()` draw, so the positions don't change, but maps it to 4 kinds: `kind = min(3, (int)(r*4))`, giving 0 Broadleaf, 1 BroadleafBare, 2 Conifer, 3 ConiferBare.
  - **Flip:** `scaleRng`: keep the scale draw (value unused) and the flip draw.
  - **Canopy rule:** a new static `List<Rect> canopyAvoid`, cleared in `Build()`, holds:
    - every `ArtBuilding` sprite rect (`basePos.x ± size.x/2, basePos.y .. +size.y`, not inflated), added inside `ArtBuilding`;
    - the pond rect, added in `BuildPond`.

    If a broadleaf's canopy rect `(p.x-2.2, p.y+0.8, 4.4, 5.3)` overlaps any canopyAvoid rect, use the conifer of the same flavour (0→2, 1→3). This stops 6 u canopies from covering house fronts, doors and NPCs and the pond.
  - **Placement:** `ArtSprite(t, sprite, Vector2.zero, 1f, flip)`. The atlas pivot is the trunk base, and flipX mirrors around the pivot, so the trunk stays on the root. No `LocalX`. The `TreeKinds` table is replaced by these 4 names.
  - **Treatment:**

    | | Broadleaf | Conifer |
    |---|---|---|
    | DropShadow | (3.4, 1.0) | (2.0, 0.7) |
    | FootprintCaster ellipse at (0, 0.12) | (0.6, 0.3) | (0.5, 0.25) |
    | CircleCollider2D | r 0.28, offset (0, 0.12) | r 0.24, offset (0, 0.12) |

    All are Y-sorted by their Prop root.
- **D9. Nature decoration mapping** (scale 1, flipX for variety, same rng streams and targets, so the positions match the old ones):

  | Item | New sprites | Treatment |
  |---|---|---|
  | Rocks (12, rng 1234) | cycle F_RockCluster_A, F_Rock_A, F_RockCluster_B, F_Rock_B, F_RockCluster_C, F_Rock_C; flip `rocks%2==1`; keep the `s` draw (unused) | Cluster: CircleCollider r 0.55 offset (0,0.3), caster ellipse (1.3,0.5) at (0,0.25), DropShadow (1.5,0.45). Rock: r 0.35 offset (0,0.2), caster (0.8,0.35) at (0,0.18), DropShadow (0.9,0.3). |
  | Tufts (16, rng 4321) | cycle F_Tuft_A, F_Mush_Pair, F_Tuft_B, F_Mush_Big, F_Pebbles, F_Mush_Tiny, F_Mush_Pair2, F_Mush_Big2 | no collider, no caster, no shadow (as before) |
  | Bushes (18, rng 5678) | cycle F_Bush_Big, F_Shrub, F_Bush_BigBare, F_Shrub_Bare | DropShadow (w*0.9, 0.35), no collider (as before) |
  | Logs (new, 3, rng 2468, `TooClose 2.0`, placed **after** the bushes so nothing else shifts) | F_Log_Moss, F_Log_Bare, F_Log_Moss; flip i%2; root name "Log" | BoxCol (1.8,0.4), FootprintCaster rect (1.8,0.4) at (0,0.2), DropShadow (2.4,0.5) |
  | Flowers (8 door beds) | F_Shrub / F_Shrub_Bare alternating | no collider (as before) |
  | Pond reeds (8 same positions) | F_Cattail_A / F_Cattail_B alternating, flip i%3==0 | no collider |
  | Stream cattails (new, 6) | W bank (24.7, 6), (24.7, 12), (24.7, -7), (24.7, -14); E bank (28.3, 9), (28.3, -11). These stay clear of the bridge/path (y -1..1), the bridge lamp (23.8,1.8) and Lookout_East (28.6..29.5 / -5..-4.5). | no collider |
  | Border side bushes | F_Bush_Big / F_Bush_BigBare alternating in `BuildBorder` | `Decor()`, as before (shadow, no collider) |

  Kept on the old sheets: walls, fences, crops (`R_Fern_Small` in the field, which are crops, not wild nature), and all buildings, props, lanterns, banners, racks, boats, pier and bridge.
- **D10. Lighting and sorting are unchanged.** One Tilemap `Village/GroundGrid/GroundTiles`: Ground layer, order -100, Chunk, `mat` (Sprite-Lit-Default), no TilemapCollider. Lights stay 18/5, so all lights still target Ground and the footprint casters still apply to [Ground]. Expected casters: 77 + 3 logs = 80. Report the actual count.
- **D11. The old riverside Tile assets stay in place, unused.** `VillageArt2Setup.EnsureAll()` still runs, because houses and props need its sprites.

## 4. Implementation items

- [ ] **1. Create `ForestArtSetup`** (atlas, sprites, tiles), modelled on `VillageArt2Setup`.
  - **Constants:** `ForestDir = "Assets/Art/TopDownFantasy_Forest_v1/TopDownFantasy-Forest"`, `TilesetPath = ForestDir + "/Tiles/Tileset.png"`, `DecoPath = ForestDir + "/Decorations/Decorations.png"`, `AtlasDir = SceneBuilderCommon.GeneratedDir + "/Forest"`, `AtlasPath = AtlasDir + "/ForestAtlas.png"`, `TileDir = AtlasDir + "/Tiles"`, `PPU = 16`, `Filter = FilterMode.Point`, `AtlasSize = 512`.
  - **Tile list** (§2 table, D3, D6), 47 tiles:
    - F_Grass_c00..c14 and F_Grass_DetA/B/C
    - F_Dirt_0..5
    - F_Water_0..4, F_Water_Lily, F_Water_LilyFlower
    - F_ShoreG_* ×8 and F_ShoreD_* ×8

    Each tile is a list of source cells composited bottom to top with alpha-over, so every result is fully opaque. Log a warning if any tile pixel has alpha < 255.
  - **Layout:**
    - Tiles: slot 20 px, 25 per row, starting at the top-left. Content at slot+2, then extrude the edge rows and columns by 2 px, corners included.
    - Decorations: shelf-pack from y=48 down, with a 2 px gutter, from the §2 rects. Copy only the rect's pixels.
  - **Pivots:** tile sprites pivot (0.5,0.5). Decorations pivot bottom-centre, except the trees, which use the §2 custom pivots.
  - **Pipeline:** write the PNG only if the bytes changed, import with the D2 settings, set the SpriteRects, then create or update a `Tile` per tile sprite (colliderType None).
  - **API:** `public static Dictionary<string,Sprite> EnsureAll()`, which returns every F_ sprite (tiles and decorations), and `public static readonly Dictionary<string,TileBase> Tiles`.
  - **Menu and output:** menu `Tools/Village Art/Rebuild Forest Atlas`. Log `[ForestArtSetup] tiles=47 sprites=<n> atlasChanged=<bool>`.
  - **Preview:** optional, write `Temp/forest_preview/atlas4x.png` (2048 is too big; write it at 3x, 1536 px) for visual inspection.
  - Files: `Assets/Scripts/Editor/ForestArtSetup.cs` (+ .meta generated by Unity), generated `Assets/Art/Generated/Forest/**`.
  - Verify: refresh the editor, compile with 0 errors and 0 warnings, and run the menu item.
    - The log shows tiles=47 and sprites=73 (47 tiles + 26 decorations).
    - A second run reports `atlasChanged=False`.
    - View a ≤1600 px upscale of the atlas (or the preview) and confirm the composites have no transparent holes, the extrusion is correct, and the tree pivots sit at the trunk base.

- [ ] **2. Rebuild the ground tiles** (D3, D3a, D4, D6, D7). Depends on 1.
  - In `VillageBuilder.Build()`, merge `ForestArtSetup.EnsureAll()` into `artSprites` after the sheet-2 merge, and clear `canopyAvoid`.
  - Add `IsDirt` and rewrite `GroundTileName(i, j)` to return the F_ names, using the corner mask for Grass, the variant rules for the dirt kinds, the rim plus fringe flavour for Pond/Stream, and the six fixed lily cells.
  - `BuildGroundTiles` looks the names up in `ForestArtSetup.Tiles`, and its missing-tile warning names `ForestArtSetup.TileDir`.
  - Add the D7 paint in `BuildGround`, and remove the `GazeboSand` decal from `BuildDecor`.
  - Remove the lily decals and lotus props from `BuildPond`.
  - Update the doc comments (summary of BuildGroundTiles, the class summary, the StreamI comment).
  - Files: `Assets/Scripts/Editor/VillageBuilder.cs`.
  - Verify: compile clean, then run `Tools/Build Village`.
    - No missing-tile warning. Log `lights=18 shadowLights=5 homes=11 npcs=10`.
    - Tilemap facts: cells=2666, all tile names start with `F_`, distinct ≈ 35-45, layer Ground, order -100, Sprite-Lit-Default, 0 TilemapCollider2D.
    - An edit-mode close-up at the Path_Dojo / E-W path T-junction (-12.5, -1, ortho 4) shows ragged grass edges with no square inner corners.

- [ ] **3. Swap trees and nature decoration** (D8, D9). Depends on 1 (the sprites) and can follow 2.
  - Add `canopyAvoid` (filled in `ArtBuilding` and `BuildPond`).
  - Rewrite `Tree()` and the TreeKinds table, and the rock/tuft/bush arrays and treatment in `BuildNature`. Add the Log loop after the bushes, plus the warning text.
  - Change `BuildFlowers`, the pond reeds, the stream cattails in `BuildStream`, and the `BuildBorder` bush list.
  - Files: `Assets/Scripts/Editor/VillageBuilder.cs`.
  - Verify: compile clean, then run `Tools/Build Village`.
    - Facts: trees=26, rocks=12, tufts=16, bushes=18, logs=3.
    - `natureOffGrass` is empty (every Nature root's cell tile starts with `F_Grass`).
    - No null sprites, `badCasters=0`, toggle 18/5.
    - Build log `casters` = 80 (or explain the difference).
    - No sprite name from the old tree/bush/rock/tuft/lotus/lily lists remains under `Village/Nature`, `Village/Flowers`, `Village/Pond` or `Village/Border` bushes. Scan the SpriteRenderer sprite names.

- [ ] **4. Write the check scripts.**
  - **`.agents/tools/forest_editor.ps1`:** copy `tiles_editor.ps1`, set the log to `e:/Demo/Temp/mcp_log_forest.txt`, and change the facts:
    - tile families keyed by the `F_` prefix;
    - `natureOffGrass` on `F_Grass`;
    - `collidersOnDirt` on `F_Dirt` (mask-15 grass cells already resolve to `F_Dirt_0`);
    - nature kinds including Log;
    - a scan for the old sprite names.

    Shots (all ≤1920x1080):
    - overview (0,0, ortho 21);
    - T-junction (-12.5,-1, 4);
    - plaza (0,0, 7);
    - pond/pier/shore (14,-12, 6);
    - stream and bridge (26.5,-1, 6);
    - tree cluster next to houses (pick from the overview, e.g. the north lane -15,16, 7);
    - dojo (-16,-12.5, 7);
    - a collider overlay of the overview.
  - **`.agents/tools/forest_play.ps1`:** copy `tiles_play.ps1`, set the log to the same file, and keep the checks:
    - console;
    - walks w1b/w2/w3/w4/w5;
    - Y-sort behind and in front of a house and a **tree** (choose one broadleaf from the facts: stand 1.5 u north of its trunk, so the player is hidden, and 0.6 u south, so the player is in front);
    - flood fill;
    - dialogues;
    - dummy;
    - no-death;
    - M round trip;
    - portal.

    Add two **evening** play-mode shots: dim the Global Light 2D intensity to about 0.35 and colour (0.55,0.6,0.85) at runtime, then screenshot the plaza (0,0) and the forest edge (pick a tree cluster) at 1280x720, then restore the light.
  - The MCP screenshot tool writes to `Assets/Screenshots`: move the files to `Temp/Screenshots` and delete that folder and its .meta.
  - Files: those two scripts.
  - Verify: the editor script runs end to end, writes facts and shots into the log, and every PNG is ≤1920 px.

- [ ] **5. Full verification and report.** Depends on 1-4.
  1. Check that no stray Unity process holds the project. Use MCP if the editor is open; otherwise use batchmode for the builds only.
  2. Compile: 0 errors and 0 warnings.
  3. `Tools/Build Village` and `Tools/Build Boss Arena` run clean, with the arena unchanged (lights 9/4, casters 10). `Village.unity` is `dirty=False` after the build.
  4. Run `forest_editor.ps1` and `forest_play.ps1`. If the first Play after a reload bounces, refresh, wait and retry once. If the user stops Play, mark the check unverified.
  5. View every screenshot (at most about 6 per turn, all ≤1920 px).
  6. Fix any seam, shore misalignment (pier or bridge versus water) or occlusion problem found, then re-run.
  7. Write `e:\Demo\.agents\tasks\verification-village-forest.md` covering:
     - the files changed;
     - the tileset measurement and tile roles (§2);
     - the mask approach (D3);
     - the PPU;
     - the plaza, ledge and water decisions;
     - the tree and decoration lists with counts;
     - the layout changes (only the gazebo dirt patch; lily decals and lotus removed; 3 logs and 6 cattails added);
     - the screenshot table;
     - the counts: tile cells, distinct tiles, histogram, trees by kind, decorations by kind, colliders, casters, lights;
     - what was verified and what was not;
     - an honest note on the 16 px ground and trees next to the PPU-60 houses (texel density about 3.75x coarser, broadleaf canopies taller than the houses).
  - Do not commit.

## 5. Verification checklist (must be proven in verification-village-forest.md)

- [ ] Compile: 0 errors and 0 warnings (project code).
- [ ] Builds clean:
  - Village: `lights=18 shadowLights=5 homes=11 npcs=10`, casters reported.
  - BossArena: lights 9/4, casters 10, unchanged.
- [ ] Tilemap: 2666 cells, all `F_*`, distinct count reported, Ground layer, order -100, lit material, no TilemapCollider2D. Water colliders and hedges match the §1 values exactly.
- [ ] Atlas idempotent (a second run reports no change). The pack PNGs and their .meta files are unchanged (`git status` shows them untracked as before and the bytes are identical).
- [ ] Edit-mode shots: overview, T-junction inner corners, plaza, pond/pier/shore, stream and bridge, tree cluster by houses, dojo, collider overlay.
- [ ] Play-mode evening shots: plaza and forest edge. The light pools and footprint shadows are visible on the pack ground.
- [ ] Play: no exceptions; the w1b/w2/w3/w4/w5 water walks give the same results as before (pond north edge stops at y ≈ -9.15, the pier reaches y ≤ -12.2, the stream stops at x ≈ 25.15 / 27.85, the bridge crosses).
- [ ] Y-sort: the player is hidden behind a house and a tree and drawn in front of the stairs and the trunk.
- [ ] Flood fill from (0,-3) reaches all 10 NPCs, the dummy board, the dummy yard, the portal, the pier head and the east bank. Water stays unreachable.
- [ ] All 10 dialogues open. The dummy takes `ReceiveStrike`. No death in the village. M round trip Village→BossArena→Village lands at FromArena. The portal opens the travel menu.
- [ ] Counts reported: tile cells, distinct tiles, trees (by kind), decorations (by kind), colliders, casters.
- [ ] Nothing unchanged by intent was changed: village name, house mapping, NPCs, dialogue, spawns, camera clamp, boss arena.

## 6. Known gaps and assumptions

- The pack has no license file. It is not referenced in the README credits, so the orchestrator or user may want to add a credit line when committing. This plan does not touch the README.
- The brief mentions "reed water tiles". The tileset only has ripple and lily water tiles, so reeds are cattail decoration sprites placed on the banks.
- The pack's water is rock-rimmed (a sunken pond look) rather than a soft beach. That is the only water style in the pack.
- The dark-grass set, the cliff/ledge sets and the rock-island tile are not used (D5).
