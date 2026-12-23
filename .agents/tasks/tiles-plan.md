# Tiles plan: finish the Village of Ashvale with the Riverside sheet

Planner output for workflow `wf_9972e7ba209f59bd`. Work directly in `e:\Demo` (no worktree). Do NOT commit or push.
The work is split into three FEATs (files under `e:\Demo\.agents\tasks\task-village-tiles\`); this document is the
detailed reference they point to. Sections 1-6 are decisions and data, section 7 is the ordered checklist.

Measurements below come from `e:\Demo\Temp\TilesPlan\` (planner crops, all <= 1540 px; helper `sheet.ps1` loads the
sheet into C# arrays and has `GridCrop`, `TilePreview`, `[Sh]::Runs/Seam/Avg`). PowerShell gotcha found while measuring:
variables are case-insensitive, so `$A` and `$a` are the same variable. Do pixel loops in C# (Add-Type), not PowerShell.

## 0. Facts about sheet 2 that drive the design

`Assets/Art/House/Pixel Art Riverside Village Tileset.png`, 1536x1024. Its .meta is currently Multiple / PPU 60 /
Bilinear with one auto sprite `..._0` (forced by `VillageArtPostprocessor`, which matches every PNG under `Assets/Art/House/`).

1. **The tiles are not a clean grid.** Opaque cell bounds (alpha > 200, sheet px, top-down, inclusive):
   columns c0 11..102, c1 111..202, c2 213..309, c3 318..400; rows r0 8..102, r1 110..203, r2 213..303, r3 311..403.
   Cells are 83-97 px, gaps 5-12 px. All 16 cells touch through faint pixels, so they form ONE alpha island.
2. **Tiles are not fully opaque**: interior alpha is 221-249, not 255. Used as-is, the dark camera background would
   show through the ground.
3. **Tiles are not seamless.** Mean RGB step across the wrap seam vs. between neighbouring pixels inside the tile:
   grass r1c1 17.8/24.5 vs 5.8, cobble r1c3 23.7/29.6 vs 6.6, dirt r3c2 12.0/21.3 vs 5.4, gravel r3c3 17.0 vs 6.2,
   water r3c0 8.6/9.2 vs 3.6. Every tile needs seam treatment.
4. **Cell contents** (rNcM = row N, column M):
   | cell | content | used as |
   |---|---|---|
   | r0c0 | sandy dirt, grass rim (strongest on the left: grass ratio 1.08 at x 11 -> 0.85 at x 35) | grass->dirt edge band source |
   | r0c1 | grass, flowers, dark soil line at the bottom | Grass B (top 72 rows only) |
   | r0c2, r1c2 | dirt path with sparse grass verges (weak, ratio 0.89 vs 0.81) | not used |
   | r0c3 | grass top, dirt, cobble strip at the bottom | not used |
   | r1c0 | almost uniform light dirt rgb(236,193,130) | Dirt base (paths) |
   | r1c1 | grass rgb(135,153,68) | Grass A |
   | r1c3 | cobblestone rgb(171,142,112) | Cobble base (plaza) |
   | r2c0 | sand (rows 213..229), foam (233..245), water (249..) | Shore N source |
   | r2c1 | water with shore on top and right (convex corner at top-right) | Shore corner source |
   | r2c2, r3c1 | concave shore corners | not used (pond and stream are convex) |
   | r2c3 | NOT a tile: 3 rock objects (318..400, 213..300) | objects (optional) |
   | r3c0 | water rgb(55,125,136), same colour as the water in r2c0 | Water |
   | r3c2 | packed darker sand rgb(204,167,125) | Sand (dojo yard) |
   | r3c3 | brown gravel/soil rgb(173,138,113) | Soil (field) |
5. **Objects overlap and touch.** 112 islands of >= 50 px. Many objects share one island (for example the whole top-right
   block x 1092..1529 y 5..427, the tree group with the bush below it, canoe + big net + covered boat), and several
   separate islands have overlapping bounding boxes (palm+fern vs. palm+rocks; gazebo roof over House-3's right posts;
   long boat vs. small boat). A plain rect slice of the sheet (the sheet-1 method) would show pieces of neighbours.

## 1. Key decisions

| # | Decision | Rationale |
|---|---|---|
| D1 | **A generated, repacked atlas** `Assets/Art/Generated/Riverside/RiversideAtlas.png` (2048x2048, RGBA32) built by a new editor script `VillageArt2Setup.cs` from sheet 2. Objects are copied with a per-pixel ownership mask; tiles are processed (opaque, seamless, padded). Sheet 2's PNG is only read with `File.ReadAllBytes` + `Texture2D.LoadImage`, never edited. | Solves overlapping/touching objects (fact 5), the alpha < 255 tiles (fact 2) and the seams (fact 3) in one deterministic, rebuildable step. Sheet 1 keeps its proven rect slicing. |
| D2 | **Same scale as sheet 1**: atlas imported at PPU 60, `FilterMode.Bilinear` (`VillageArtSetup.PPU` / `.Filter`), Uncompressed, no mips, Clamp, alphaIsTransparency, max 2048, mesh **FullRect**, extrude 0. | Matching texel density and filter. FullRect avoids tight-mesh trimming on tiles. |
| D3 | **Unity Tilemap for the ground**, one `Grid` (cell 1 x 1 u, origin 0,0) with one `Tilemap` "Ground" + `TilemapRenderer` (Chunk mode, sorting layer Ground, order -100, material `SceneBuilderCommon.mat` = Sprite-Lit-Default). Tile assets saved under `Assets/Art/Generated/Riverside/Tiles/`. No TilemapCollider. | 2666 cells in one renderer instead of thousands of GameObjects. All tiles are in one texture, so Chunk mode batches. Lit material + Ground layer means lights and ShadowCaster2D shadows still land on it (casters already target Ground). |
| D4 | **Tile size 60 px = 1.0 u.** Each tile comes from a 72x72 crop inside a cell and is made seamless with an overlap cross-fade (k = 12 px) to 60x60. | 72 px fits inside every cell with a >= 4 px inset (c3 is the narrowest at 83 px). 1 u cells give an integer layout grid. Native texel density (no resampling). |
| D5 | **Seam strategy**: cross-fade on both axes for area tiles; 4 baked flip variants (none, X, Y, XY) per area tile chosen by a cell hash. | Cross-fade makes each tile wrap. Any flip of a wrapped tile next to another flip is still continuous at the seam (mirrored edge columns are identical), so flips add variety without seams. No 90 deg rotation of grass/dirt (painted lighting). |
| D6 | **Soft grass edges by autotile**: Dirt and Cobble get 16 mask variants each (N/E/S/W bit = that neighbour is grass or soil). A grass->dirt band from r0c0 is composited on each grass side. Edges between two paved materials (dirt/cobble/sand/shore) stay hard. Dojo-yard Sand and field Soil have no bands (the fences stand on their edges). | Avoids the hard square-cell look on paths and plaza with a small, deterministic generator. 4-neighbour masks only: a diagonal-only grass neighbour leaves a small notch, which is accepted and documented. |
| D7 | **Shores**: Shore_N from r2c0 (horizontal cross-fade, bottom 12 rows blended into the Water tile), corner from r2c1, both rotated in 90 deg steps for the other sides (8 tiles). | The sheet has only one straight edge and one convex corner. Rotation is acceptable for top-down water/foam. |
| D8 | **Pond becomes a 12 x 6 cell rectangle** x 8..20, y -15..-9 (was a 9 x 5 ellipse at (15,-12)). Water collider = 3 boxes leaving a notch for a **walkable pier** at x 13..14. | Rectangles fit the tile set (convex corners only). The pond grows slightly as allowed. The notch makes the dock walkable without trapping the player. |
| D9 | **Add a stream with the arched bridge**: 3 cells wide at x 25..28 over the full map height, crossed by the E-W path on `R_Bridge` (Ground layer, walkable gap between two stream colliders). A small watchtower stands on the far bank (x 28..30). | "Riverside village"; it sits east of every gameplay spot (shop stall x <= 24.3, field moved to x 18..24), so no route is blocked. |
| D10 | **5 new stilt houses on two new north lanes** (y 14..15) reached by two 1-cell connector paths between the home rows and the Village Head, plus 4 small buildings (gazebo at the pond, long-roof shed at the field, hut with cloth in the SW, tall hut west of the blacksmith) and the small watchtower across the bridge. Named-building mapping from verification-village-art.md is unchanged. | Uses the free band behind the homes without touching paths, plaza, pond access, dojo or portal. |
| D11 | **Two new villagers** with the existing `NPC()` / `DialogueInteractable`: Old Sen (TwoStorey stairs) and Thu the Net-Mender (gazebo). | Brings life to the new areas; same pattern as Lan and Bao. |
| D12 | **Border**: the four `Wall()` hedge rectangles become invisible `BoxCollider2D`s (same sizes); the visible border is sheet-2 stone walls along top and bottom and bush rows along the sides, no shadow casters. | Replaces flat-colour placeholders; colliders unchanged so the bounds behave the same. Casters on ~100 far border props would only cost performance. |
| D13 | **Review fixes**: (1) door/porch lanterns use a new sheet-1 sub-slice `Lantern_Cage` drawn with the unlit material plus a soft glow from the `softShadow` sprite; lamp-post square glow replaced the same way. (2) Opaque door backing quad (order -1 inside the house SortingGroup) behind House A's doorway and behind any new-house opening that measures alpha < 250. (3) `Temp/Screenshots/art_slices.png` is already gone (checked by the planner); just confirm it stays absent. | Removes the placeholder squares; the backing stops the player's arrow showing through. |

## 2. VillageArt2Setup (atlas generator) specification

New file `Assets/Scripts/Editor/VillageArt2Setup.cs` (+ .meta generated by Unity), same structure and style as
`VillageArtSetup.cs` (`#if UNITY_EDITOR`, static class, `EnsureAll()` returning `Dictionary<string, Sprite>`, menu item
`Tools/Village Art/Rebuild Riverside Atlas`, a one-line summary log only when something changed or verbose).

Constants: `SheetPath = VillageArtSetup.SheetDir + "/Pixel Art Riverside Village Tileset.png"`,
`AtlasDir = SceneBuilderCommon.GeneratedDir + "/Riverside"`, `AtlasPath = AtlasDir + "/RiversideAtlas.png"`,
`TileDir = AtlasDir + "/Tiles"`, `PPU = VillageArtSetup.PPU`, `Filter = VillageArtSetup.Filter`, `TilePx = 60`,
`Fade = 12`, `AtlasSize = 2048`, `AlphaThreshold = 10`.

### 2.1 Object slicing with ownership masks

Seed = name + one or more disjoint rects (sheet px, top-down, inclusive) + table order (= priority).
1. Decode the sheet, compute 8-connected islands (alpha > 10), as in `VillageArtSetup.ValidateCoverage`.
2. For every island, count its pixels inside each seed's rects. If one seed holds >= 95 % of the island, the WHOLE
   island belongs to that seed (pixels slightly outside the rect included).
3. Otherwise (touching objects), each pixel of the island goes to the first seed in table order whose rects contain it;
   pixels in no seed rect are unassigned.
4. Islands of the tile grid region (x 0..410, y 0..410 — the r2c3 rocks included) are skipped unless a seed claims them.
5. Sprite source rect = bounding box of the assigned pixels. Copy only assigned pixels into the atlas (others transparent).
   Pivot = bottom-centre of that box (`SpriteAlignment.BottomCenter`), same convention as sheet 1.
6. Report (Debug.Log, not a warning): seeds, pixels assigned per seed, islands >= 400 px that are less than 95 % assigned
   (unused objects are expected and fine). `Debug.LogWarning` only for a seed with zero pixels.
7. Expose `public static RectInt SourceRect(string name)` (sheet-2 px, top-down) and
   `PxToLocalX(name, sheetPx)` / `RowToLocalY(name, rowTopDown)` with the same formulas as `VillageArtSetup`, but based on
   the source rect (the atlas rect differs). The builder needs these for stilt spans, stairs and trunks.

### 2.2 Seed table (approximate, +-8 px; refine with gridded crops before relying on any value)

All names get the prefix `R_` so they never clash with sheet-1 names. Measure every rect you use with `GridCrop`
(`e:\Demo\Temp\TilesPlan\sheet.ps1`, <= 1600 px output) and correct it; record the final values in the verification doc.
Rects marked * need a second rect or careful priority; the note says which.

Buildings
| Sprite | rect(s) x / y | size u | note |
|---|---|---|---|
| R_House_Large1 | 416..704 / 0..224 | 4.8 x 3.7 | banner pole on the right is a separate seed |
| R_Pole_Banner | 705..752 / 35..224 | 0.8 x 3.2 | |
| R_House_TwoStorey | 755..1091 / 0..242 | 5.6 x 4.0 | hanging net under the deck is part of it |
| R_House_Medium1 * | 1092..1322 / 0..222 | 3.8 x 3.7 | after R_Gazebo in table order; its lower-right posts are lost under the gazebo roof -> sliced as a spare, NOT placed |
| R_House_Small | 1326..1524 / 0..160 | 3.3 x 2.6 | |
| R_Gazebo * | 1234..1346 / 158..285 | 1.9 x 2.1 | before R_House_Medium1 in table order |
| R_Hut_LongRoof | 1350..1529 / 160..285 | 3.0 x 2.0 | check the little gate piece at ~1322..1350 goes to neither (or slice it as R_Gate_Small) |
| R_House_Large2 | 410..716 / 226..412 | 5.1 x 3.1 | |
| R_House_Medium3 | 718..902 / 228..422 | 3.1 x 3.2 | |
| R_Hut_Cloth | 900..1026 / 240..422 | 2.1 x 3.0 | |
| R_Roof_Only | 1026..1162 / 235..330 | 2.3 x 1.6 | spare |
| R_Hut_Tall | 1148..1280 / 238..424 | 2.2 x 3.1 | |
| R_Palm | 1280..1366 / 290..424 | 1.4 x 2.2 | |
| R_Tree_Small | 1366..1450 / 285..424 | 1.4 x 2.3 | |
| R_Watchtower | 1452..1530 / 290..428 | 1.3 x 2.3 | |

Nature, ground decals
| Sprite | rect x / y | note |
|---|---|---|
| R_Tree_Grove * | 8..192 / 408..597 | big broadleaf + 2 small trees, one sprite; bush below is a separate seed (rule 3 splits at y 597/598) |
| R_Palm_Fern | 184..335 / 408..598 | separate island |
| R_Palm_Rocks | 294..458 / 408..598 | separate island |
| R_Bush_Round * | 8..78 / 598..668 | |
| R_Bush_Flower | 148..224 / 600..666 | |
| R_Lotus_Plant | 224..314 / 600..669 | lotus on leaves (shore decoration) |
| R_Bush_Rocks | 314..458 / 598..666 | bush + rocks + flower bush, one sprite |
| R_Ground_Sand | 6..130 / 668..744 | Ground-layer decal |
| R_Bush_A | 136..194 / 670..736 | |
| R_Bush_B | 198..260 / 670..738 | |
| R_LilyPads | 265..336 / 678..740 | Ground-layer decal on water |
| R_Lily_Flowers | 334..424 / 666..754 | Ground-layer decal on water |
| R_Boulders | 426..518 / 672..752 | |
| R_Fern_Small | 84..150 / 600..668 | crop rows for the field |
| R_Hedge_Flower | 12..86 / 964..1006 | low flowering hedge |
| R_Bush_FlowerTree * | 92..234 / 928..1012 | split from R_Wall_Mossy by rect |
| R_Wall_Mossy * | 238..354 / 948..1012 | |
| R_Wall_Boulder | 408..514 / 950..1012 | |
| R_Fence_Palisade | 562..724 / 950..1012 | |
| R_Bush_C | 728..796 / 944..1012 | |
| R_Wall_StoneA | 858..972 / 958..1012 | |
| R_Wall_StoneB | 973..1082 / 958..1012 | |
| R_Wall_StoneC | 1084..1272 / 958..1012 | |
| R_Bridge | 1288..1528 / 945..1014 | Ground-layer, walkable |

Fences, gates, waterfront, props
| Sprite | rect x / y |
|---|---|
| R_Fence_PicketA / B / C / D | 422..452, 456..516, 518..560, 561..620 / 416..510 |
| R_Fence_Rail | 632..710 / 426..510 |
| R_Gate_Banner2 | 712..830 / 426..544 |
| R_Rack_FishLong | 955..1134 / 436..544 |
| R_Net_Hanging * | 1240..1310 / 434..574 plus 1214..1239 / 550..574 (the pole foot) |
| R_Rack_FishSmall | 1310..1432 / 438..542 |
| R_Frame_Hammock | 1434..1530 / 442..542 |
| R_Dock_Rail * | 452..652 / 515..600 |
| R_Dock_Walk * | 653..724 / 515..672 |
| R_Dock_Head | 566..640 / 600..668 |
| R_Dock_Stairs | 725..815 / 582..670 |
| R_Boardwalk | 832..1138 / 540..634 |
| R_Boat_Covered | 1355..1530 / 538..612 (own island) |
| R_Boat_Canoe * | 1152..1362 / 570..615 |
| R_Net_Big * | 1152..1302 / 603..720 |
| R_Boat_CoveredLarge * | 1303..1528 / 616..712 |
| R_Boat_Long | 848..1062 / 624..680 |
| R_Boat_Small | 1038..1176 / 650..696 |
| R_Barrel_Fish | 903..978 / 752..834 |
| R_Shield_Round | 1156..1206 / 696..746 |
| R_Shield_Woven | 1462..1522 / 718..772 |
| R_Banner_Red | 1205..1258 / 736..826 |
| R_Banner_Cloth | 1260..1306 / 736..826 |
| R_Spears | 1300..1398 / 718..894 (three separate spear islands, one sprite) |
| R_Rack_Weapon | 1400..1458 / 718..892 |
| R_Stall_Baskets | 895..1026 / 830..950 |
| R_Rack_FishVert | 1032..1172 / 830..950 |
| R_Crate_Big | 806..884 / 832..890 |
| R_Basket_ProduceA / B / C | 120..168, 172..218, 222..272 / 810..846 (measure; they are the three filled baskets) |
| R_Sack | 694..740 / 862..930 (measure) |
| R_Pot_Big | 565..636 / 680..754 |
| R_Bench2 | 350..430 / 806..856 (measure) |

Values for small props in this table are the least certain; if a crop shows a different object at a rect, pick the
correct rect for the named object (descriptions win over numbers). Unused objects need no seed.

### 2.3 Tile processing

Tile source crops (sheet px, top-down, inclusive, 72x72 unless noted):
| Tiles | source | processing |
|---|---|---|
| T_GrassA_0..3 | r1c1 x 117..188, y 118..189 | cross-fade X+Y -> 60x60, alpha 255, 4 flips |
| T_GrassB_0..3 | r0c1 x 117..188, y 12..83 | same |
| T_Water_0..3 | r3c0 x 18..89, y 318..389 | same |
| T_Sand_0..3 | r3c2 x 220..291, y 318..389 | same |
| T_Soil_0..3 | r3c3 x 322..393, y 318..389 | same |
| T_Dirt_m00..m15 | base r1c0 x 18..89, y 118..189 | cross-fade, then band on each side whose mask bit is set |
| T_Cobble_m00..m15 | base r1c3 x 322..393, y 118..189 | same |
| T_Shore_N/E/S/W | r2c0 x 17..88, y 213..272 (72 x 60) | cross-fade X only -> 60x60; rows 48..59 lerp into T_Water_0 rows 0..11 (weight 0 -> 1); light band on the top (full < 6 px, 0 at 14 px); alpha 255; E/S/W = rotate 90/180/270 deg clockwise |
| T_Corner_NE/SE/SW/NW | r2c1 x 143..202, y 213..272 (60 x 60) | alpha 255; SE/SW/NW = rotate 90/180/270 deg clockwise |

- Cross-fade (per axis, crop length N + k with N = 60, k = 12): for x < k, `out(x) = lerp(S(N + x), S(x), (x + 0.5) / k)`;
  for k <= x < N, `out(x) = S(x)`. Do X over all 72 rows, then Y on the result. `out(0) ~ S(N)`, the pixel that followed
  `S(N - 1)`, so the tile wraps.
- Band (grass -> dirt): r0c0 columns 11..40 (30 px; column 11 = grass side), rows 18..89 cross-faded along the length to
  60. Rotate it so the grass side faces the grass neighbour. Weight at distance d px from that side: 1 for d < 16, linear
  to 0 at d = 30. Apply in order N, E, S, W. Mask bits: N = 1, E = 2, S = 4, W = 8 (`m05` = N + S).
- Every tile pixel gets alpha 255 (fact 2).
- Atlas layout: tiles first, in 64 x 64 slots from the top-left (16 per row), each 60 x 60 tile with a 2 px border
  extruded from its own edge pixels (bilinear never samples a neighbour). Sprite rect = the inner 60 x 60, pivot centre
  (0.5, 0.5) for tiles. Objects follow below in a shelf packer (sorted by height desc, 2 px transparent gap).
  Atlas size is fixed at 2048 x 2048; log an error if the pack overflows.
- Write the PNG only if the encoded bytes differ from the file on disk. Apply importer settings (D2) and sprite rects
  through `ISpriteEditorDataProvider` + `ISpriteNameFileIdDataProvider`, keeping spriteIDs by name (copy the
  `VillageArtSetup.EnsureImport` pattern). Idempotent: a second run must log nothing / `changed=False`.
- Tile assets: one `UnityEngine.Tilemaps.Tile` per tile sprite at `TileDir/<name>.asset` (create if missing, else update
  `sprite` and `colliderType = None`, `SetDirty`). `EnsureAll` also returns `Dictionary<string, TileBase> Tiles`.
- Preview for verification: `Tools/Village Art/Riverside Preview` writes `e:/Demo/Temp/TilesPlan/atlas_preview.png`
  (atlas downscaled to 1024 x 1024) and `tiles_preview.png` (a 10 x 6 tile mosaic: each grass/water/sand/soil variant
  repeated 3x3, a dirt road with all mask cases, the pond rectangle) at <= 1600 px. Never open the 2048 atlas itself.

### 2.4 Sheet-1 additions (`VillageArtSetup.cs`)

Add seed `new Seed("Lantern_Cage", 1483, 1520, 646, 710)` after `Post_Lantern` (a sub-slice like `Fence_Post`; the
hanging cage is at x ~1484..1518, rows 646..708 in the planner crop `s1_lantern.png`). Sprites become 44. The postprocessor
needs no change.

## 3. Ground layout (cell (i, j) covers x [i, i+1), y [j, j+1))

Paint area i -31..30, j -21..21 (covers the camera clamp (-31, -21, 62, 43)). Paint in this order; later wins.
`Bounds` (-30,-20,60,40) and the camera clamp stay unchanged.

| # | Material | cells (i range, j range) | world rect | replaces |
|---|---|---|---|---|
| 1 | Grass (A 70 % / B 30 %, flip by hash `h = (i*73856093) ^ (j*19349663)`, positive) | all | | `Grass` + `Checker` shapes |
| 2 | Soil | 18..23, 11..13 | x 18..24, y 11..14 | Field soil; `FieldPos` -> (21, 12.5), `FieldSize` -> (6, 3) |
| 3 | Sand | -23..-10, -17..-9 | `DojoYard` x -23..-9, y -17..-8 | `FloorMat` and the `Ring` shape (both removed) |
| 4 | Dirt `Path_EastWest` | -30..29, -1..0 | y -1..1 | |
| | Dirt `Path_NorthSouth` | -1..0, -19..9 | x -1..1, y -19..10 | |
| | Dirt `Path_Blacksmith` | -17, 1..3 | x -17..-16, y 1..4 | |
| | Dirt `Path_Shop` | 16, 1..3 | x 16..17 | |
| | Dirt `Path_Dojo` | -13..-12, -8..-2 | x -13..-11 (gate opening centre -12.19) | |
| | Dirt `Path_Pond` | 1..14, -9 | x 1..15, y -9..-8 (reaches the pier) | |
| | Dirt `Path_NorthWest` | -24..-2, 8 | y 8..9 | |
| | Dirt `Path_NorthEast` | 1..16, 8 | x 1..17 | |
| | Dirt `Path_ConnectorW` (new) | -6, 9..13 | x -6..-5, y 9..14 | |
| | Dirt `Path_ConnectorE` (new) | 5, 9..13 | x 5..6 | |
| | Dirt `Path_NorthLaneW` (new) | -24..-6, 14 | y 14..15 | |
| | Dirt `Path_NorthLaneE` (new) | 5..16, 14 | x 5..17 | |
| | Dirt `Path_SouthWest` (new) | -8..-2, -16 | x -8..-1, y -16..-15 | |
| 5 | Cobble plaza (octagon) | cells with centre c = (i+0.5, j+0.5): abs(cx) <= 6, abs(cy) <= 6, abs(cx)+abs(cy) <= 8.5 | | `PlazaStone`, `PlazaInner` |
| 6 | Pond: Shore/Corner ring + Water | 8..19, -15..-10; ring = border cells | x 8..20, y -15..-9 | Pond `Shore/Water/Shine` shapes, capsule collider |
| 7 | Stream: Shore_W / Water / Shore_E | i 25 / 26 / 27, j -21..21 | x 25..28 | (new) |

- After painting, pick Dirt/Cobble mask tiles from the final grid: bit set where that 4-neighbour is Grass or Soil
  (outside the paint area counts as the same material). Water ring tiles are fixed by position (corners at the 4 corners).
- Each path still adds `Inflate(rect, 1)` to `blockedRects` (trees/rocks), using its new world rect. Add blocked rects for
  the stream (x 24..29, y -21..21), the octagon plaza (keep the `blockedCircles (0,0,7)`), the new pond rect inflated 1,
  and the 3 u strip south of the pond (as today).
- Walkability does not depend on path visuals (paths have no colliders); only colliders move: the pond, the stream and
  the new buildings.

### Colliders for water (D8, D9)

- Pond (child "Collider" of `Pond`, 3 `BoxCollider2D`s, world): West x 8.45..12.95, y -14.55..-9.45; East x 14.05..19.55,
  y -14.55..-9.45; South x 12.95..14.05, y -14.55..-12.6. The gap x 12.95..14.05, y -12.6..-9.45 is the pier.
  0.45 inset = the sand + foam band of the shore tiles (~0.5 u), so the player can step on the sand but not the water.
- Stream: North x 25.45..27.55, y 0.3..22; South x 25.45..27.55, y -22..-0.95. Gap y -0.95..0.3 = the bridge deck.

## 4. Buildings, NPCs and the waterfront (FEAT-003)

### 4.1 New buildings (`BuildingArt` entries; span/stair/deck px are sheet-2 px and MUST be measured from crops)

Add an `atlas2` flag (or a name-prefix check `R_`) so `LocalX/LocalY` route to `VillageArt2Setup.PxToLocalX/RowToLocalY`.
Approximate values to start from: Large1 span 448..690, stair 560, deck row 150; TwoStorey span 770..1085, stair 1015,
deck 175; Large2 span 418..705, stair 572, deck 375; Medium3 span 728..895, stair 787, deck 380; House_Small span
1330..1505, stair 1415, deck 140. Collider depth 1.4 u (same `ArtBuilding()` path, so footprint caster, drop shadow and
blocked rect come for free).

| Building | Sprite | Base (pivot) | Lantern / light | NPC |
|---|---|---|---|---|
| Home_N1 | R_House_TwoStorey | (-9.0, 15.4) | `Light_DoorHomeN1` (non-shadow) | Old Sen at its landing |
| Home_N2 | R_House_Large1 | (-16.0, 15.4) | - | - |
| Home_N3 | R_House_Medium3 | (-22.5, 15.4) | - | - |
| Home_N4 | R_House_Large2 | (9.0, 15.4) | `Light_DoorHomeN4` (non-shadow) | - |
| Home_N5 | R_House_Small | (14.5, 15.4) | - | - |
| R_Pole_Banner | decor | (-12.3, 15.5) beside Home_N1 (keep off the lane) | | |
| FieldShed | R_Hut_LongRoof | (21.0, 15.6) | - | - |
| NetHut | R_Gazebo | (22.6, -12.0), collider 1.6 x 1.0 | `Light_Gazebo` (non-shadow) | Thu the Net-Mender at (22.6, -12.4) |
| ClothHut | R_Hut_Cloth | (-6.4, -14.6) | - | - |
| TallHut | R_Hut_Tall | (-26.5, 3.0) | - | - |
| Lookout_East | R_Watchtower | (29.0, -5.0), box 1.0 x 0.5 | - | - |

`homes` count becomes 11 (6 old + 5 new). Old buildings, their positions and the named mapping are unchanged. Check in
the collider overlay that no new collider touches a path cell and that the 1-cell connectors stay clear: Home_NW1
collider ends at x -7.40, Village Head starts at -2.83, Home_NE1 starts at 6.77.

NPC dialogue (3 lines each, plain style like Lan/Bao):
- Old Sen: "These north houses are the oldest in Ashvale. My grandfather raised this one on twelve stilts." /
  "When the river floods, the whole village climbs up here and waits it out." / "Brann says the Warden's fire can melt
  steel. I say: then don't let it touch you."
- Thu the Net-Mender: "Mind the nets, they're drying. I mend every one by hand." / "Bao brings in the fish, I keep the
  nets whole. Fair trade." / "Cross the bridge to the east bank if you want a quiet view of the river."
Little Mei moves from (11, -9.5) (now pond sand) to (11.6, -8.4) at the east end of the pond path.
`npcs` = 10.

### 4.2 Waterfront

| Item | Sprite | Pos | Layer / collider |
|---|---|---|---|
| Pier walkway | R_Dock_Walk | base (13.5, -11.5) | Ground layer, order -55, no collider |
| Pier head | R_Dock_Head | base (13.5, -12.6) | Ground, -55, none |
| Boat west of pier | R_Boat_Long | (11.0, -11.2) | Default, Y-sorted, no collider (inside the water box) |
| Boat east of pier | R_Boat_Covered | (16.2, -12.0) | same |
| Boat south-west | R_Boat_Small | (11.0, -13.6) | same |
| Beached boat | sheet-1 `Boat_Small` | moved to (7.0, -11.6) | keeps its 2.2 x 0.4 box |
| Sheet-1 `Boat_Large` | | removed | |
| Sheet-1 `Rack_Fish` | | moved to (22.6, -8.4) | box 2.4 x 0.3 |
| Sheet-1 `Frame_Net` | | removed (replaced by sheet-2 nets) | |
| Long fish rack | R_Rack_FishLong | (22.6, -15.2) | box 2.6 x 0.3 + caster |
| Big net | R_Net_Big | (22.6, -18.2) | box 2.0 x 0.3 |
| Hanging net | R_Net_Hanging | (3.0, -11.2) (south of the pond path, west shore area) | box 1.0 x 0.3 |
| Lily pads / flowers | R_LilyPads, R_Lily_Flowers | (18.6, -10.3), (18.2, -13.9), (9.3, -14.1), (15.4, -14.0) | Ground, order -60 |
| Reeds | sheet-1 tufts (existing loop) | 8 points just outside the water boxes on the shore ring, not on the pier or the path | as today |
| Sand patch | R_Ground_Sand | under the gazebo (22.6, -12.6) | Ground, -70 |

Check: the east strip x 20..25.4 keeps >= 1.4 u passages beside each rack and the gazebo (racks at x 21.3..23.9).

### 4.3 Stream crossing and east bank

- `R_Bridge` at base (26.5, -1.0), uniform scale 1.25 (about 4.8 x 1.27 u), Ground layer order -55. Light: lamp post
  `LampPost_Bridge` at (23.8, 1.8) (non-shadow, existing `LampPost()`).
- East bank strip x 28..30: E-W path continues (cells 28..29), Lookout_East watchtower.

### 4.4 Dressing (balanced; nothing on path cells, plaza octagon interior, pond, stream)

- Border (D12): `BuildGround` creates the 4 hedge colliders without sprites (new local helper `BorderCollider(name, pos, size)`;
  do NOT change `SceneBuilderCommon.Wall`, the arena uses it). Top row at y 20.0 and bottom row at y -20.6: repeat
  R_Wall_StoneA/B/C, R_Wall_Mossy, R_Wall_Boulder (cycling, small random flip by index) edge to edge from x -30.6 to
  24.8 and 28.2 to 30.6 (gap for the stream). Sides at x -30.5 and 30.5: R_Bush_Round / R_Bush_A / R_Bush_B /
  R_Hedge_Flower every 1.8 u. Drop shadows yes, colliders none (the invisible boxes block), casters none.
- Trees: `Tree()` picks from 5 kinds by the existing rng draw: sheet-1 Tree_Palm, Tree_Leafy, and R_Tree_Grove
  (scale 1.0), R_Palm (scale 1.3), R_Tree_Small (scale 1.3); trunk px measured per sprite. Keep seed 1234. Targets: trees
  26, rocks 12 (add R_Boulders to the rock sprites), tufts 16, plus a new pass of 18 bushes/ferns (R_Bush_*, R_Fern_Small,
  R_Lotus_Plant on the pond shore) with its own rng seed 5678. If the build logs "Placed only", lower that target to
  the placed number (no warnings allowed) and note it.
- Field: the 24 `Crop` circles become R_Fern_Small sprites (scale 0.5, Y-sorted, no collider) in 3 rows x 6.
  `Fence_Garden` around it stays.
- Flowers: each of the 8 flower beds (currently 5 circles each) becomes one R_Bush_Flower at scale 0.5 (no collider).
- Shop: R_Stall_Baskets at (13.2, 2.0) (box 1.8 x 0.3 + caster), R_Basket_ProduceA/B/C at (19.4, 2.3), (19.9, 1.9),
  (11.4, 2.2) (circle r 0.25), R_Sack x2 at (21.8, 2.2), (22.3, 2.5) (circle r 0.25).
- Dojo: R_Spears at (-22.0, -12.0) (inside the west fence, box 1.2 x 0.3), R_Shield_Round at (-22.2, -14.2) (clear of
  the existing Crate_Long at (-21.6, -15.8)), R_Banner_Red
  at (-13.7, -7.9) and (-10.5, -7.9) (pole circle r 0.12) flanking the gate, outside the gate opening.
- Blacksmith: R_Rack_Weapon at (-13.4, 5.8) (box 0.8 x 0.3), R_Shield_Woven at (-11.3, 3.6) (circle 0.25),
  R_Crate_Big at (-20.8, 5.6) (box 1.0 x 0.3).
- Homes: R_Fence_PicketA..D, R_Fence_Rail as 6 short garden fences beside the north-lane houses (non-solid, decor), R_Pot_Big
  and R_Barrel_Fish beside the Home_N1 / Home_N4 stairs, off the lane (circle 0.3). No new plaza bench (the plaza already
  has two benches and the tripod; R_Bench2 is sliced as a spare).
- Small buildings (FieldShed, NetHut, ClothHut, TallHut, Lookout_East) go through `ArtBuilding()` with measured spans but
  not `Home()`, so `homes` counts only the 11 houses.
- Every new solid prop goes through `Decor()` + `BoxCol/CircleCol` (blocked rect included). Add a `FootprintCaster`
  only to props wider than 1.5 u that stand near a shadow light (forge, plaza, dojo, portal).

### 4.5 Review fixes

1. `HouseLantern()`: replace the yellow `UnlitShape(sqr)` with `ArtSprite("Lantern_Cage")` at the same position,
   scale so it is about 0.45 u tall, `sharedMaterial = unlitMat`, plus `UnlitShape("Glow", softShadow, warm alpha 0.45,
   0.9 x 0.9 u, order -1)`. In `LampPost()` replace the square "Lantern" glow with the same soft glow over the cage.
2. New helper `DoorBacking(Transform building, string sprite, RectInt px, bool flip)`: an opaque `Shape(sqr)` in the
   average colour of the opaque pixels of that rect, order -1, covering the rect. Apply to House A's door opening
   (measure: the dark opening above the stair top, around px 225..262, rows ~150..215; take pixels with alpha < 250).
   Run the same alpha check on each new house's door/window openings and add backings where alpha < 250.
3. Confirm `e:\Demo\Temp\Screenshots\art_slices.png` is absent (it is now); do not create oversized images.

## 5. Lighting and shadows

- Lights: 14 today + `Light_DoorHomeN1`, `Light_DoorHomeN4`, `Light_Gazebo`, `Light_Bridge` = 18, shadow lights stay 5.
- The tilemap uses `mat` (Sprite-Lit-Default) on the Ground layer; every `FootprintCaster` applies to Ground, so shadows
  fall on tiles. Verify with an evening screenshot near the plaza lamps and the forge, and an edit-mode overview with
  `SceneLighting` off (seams check).

## 6. Verification (FEATs record evidence in their `findings`; the integration fixer writes the final doc)

Tooling: copy `.agents/tools/art_editor.ps1` / `art_play.ps1` to `tiles_editor.ps1` / `tiles_play.ps1` (log
`e:/Demo/Temp/mcp_log_tiles.txt`, shots `tiles_*.png` in `e:/Demo/Temp/Screenshots/`, 1920x1080 edit mode, 1280x720 play).
Unity 6000.3.2f1 is open on this project and MCP answers on http://127.0.0.1:8080/mcp. Batchmode only if the editor is
closed (exe `C:\Program Files\Unity\Hub\Editor\6000.3.2f1\Editor\Unity.exe`).

Required evidence:
1. Compile: 0 errors, 0 warnings (`read_console` after refresh).
2. `Tools/Build Village` and `Tools/Build Boss Arena` both log `Built`; scenes not dirty afterwards; BossArena facts
   unchanged (`lights=9 shadowLights=4 casters=10`).
3. Village facts: tilemap cell count, renderer count, GameObject count, caster count (`badCasters=0`), lights/shadow
   lights (18/5), homes 11, npcs 10, dialogue 10, dummies 1, portals 1, spawns 2, `nullSprites=[]`, no SpriteRenderer
   using the `Square`/`Circle` placeholder sprite under Village/Ground, Plaza, Pond, Paths, Field, Flowers.
4. Edit-mode shots (all viewed): overview (ortho 21), overview lighting off (seams), overview colliders, plaza, pond +
   pier + boats, north-lane houses W and E, dojo, shop, blacksmith, portal area, bridge + stream, tiles close-up at
   ortho 4 (seams), evening close-up of shadows on cobble/dirt near a shadow light.
5. Play mode: no console exceptions; walking into the pond from the north at x 10 stops at y ~ -9.15 (box top -9.45 +
   0.3); walking down the pier reaches y <= -12.2; walking into the stream at y 5 stops at x ~ 25.15; walking east along
   y -0.3 crosses the bridge to x >= 28.5; player hidden behind House A and Home_N1, drawn in front of their stairs; flood
   fill from (0,-3) reaches every NPC (10), the board, the dummy yard, the portal and the east bank (r 0.3, 0.25 grid);
   every NPC dialogue opens with the right speaker; dummy `ReceiveStrike(5)` updates the readout; M travel round trip
   (OpenList + Confirm both ways) returns to the FromArena spawn; `tryDamage` false in the village.
6. Images: never open anything with a side > 2000 px; at most ~6 images per turn. Move any `Assets/Screenshots` output to
   `Temp/Screenshots` and delete that folder + .meta.

Final doc: `e:\Demo\.agents\tasks\verification-village-tiles.md` (files changed, slicing/seed table actually used,
tile list and seam method, mapping table of new buildings with collider bounds, counts, screenshots table, checks,
limitations).

## 7. Ordered implementation checklist

- [ ] 1. (FEAT-001) Add `Lantern_Cage` to the sheet-1 seed table.
      Files: `Assets/Scripts/Editor/VillageArtSetup.cs`
      Verify: compile 0/0; `Tools/Village Art/Rebuild Import` logs `seeds=44 coverageWarnings=0`.
- [ ] 2. (FEAT-001) Create `VillageArt2Setup.cs` per section 2 (ownership-mask slicing, tile processing, atlas pack,
      import, Tile assets, preview menu). Refine the seed rects from crops.
      Files: `Assets/Scripts/Editor/VillageArt2Setup.cs`, generated `Assets/Art/Generated/Riverside/**`
      Verify: compile 0/0; `Tools/Village Art/Rebuild Riverside Atlas` twice -> second run reports no change; view
      `atlas_preview.png` and `tiles_preview.png` (<= 1600 px) and confirm objects are clean (no neighbour fragments) and
      the tile mosaic shows no visible seams.
- [ ] 3. (FEAT-001) Call `VillageArt2Setup.EnsureAll()` from `VillageBuilder.Build()` and merge its sprites into
      `artSprites`; route `LocalX/LocalY` for `R_` names. No layout change yet.
      Files: `Assets/Scripts/Editor/VillageBuilder.cs`
      Verify: `Tools/Build Village` builds with the same counts as before (`lights=14 shadowLights=5 casters=67 homes=6 npcs=8`).
- [ ] 4. (FEAT-002) Ground tilemap and water per section 3: Grid + Tilemap + renderer, painting, masks, pond/stream
      colliders, bridge sprite, field moved, placeholder ground shapes removed, border hedges become invisible colliders.
      Files: `Assets/Scripts/Editor/VillageBuilder.cs`
      Verify: build both scenes; overview / lighting-off / colliders / pond / bridge shots; play: pond, pier, stream and
      bridge walk tests; flood fill reaches all 8 NPCs, board, portal.
- [ ] 5. (FEAT-003) Buildings, NPCs, waterfront props, dressing, border walls, review fixes per section 4.
      Files: `Assets/Scripts/Editor/VillageBuilder.cs`
      Verify: build; facts (homes 11, npcs 10, lights 18/5, badCasters 0); house/shop/dojo/blacksmith/portal shots;
      play Y-sort behind/in front of Home_N1; all 10 dialogues open.
- [ ] 6. (Integration fixer) Full verification of section 6 and the final doc.
      Files: `.agents/tools/tiles_editor.ps1`, `.agents/tools/tiles_play.ps1`, `.agents/tasks/verification-village-tiles.md`
      Verify: every item of section 6 has logged evidence.
