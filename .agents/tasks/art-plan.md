# Implementation Plan: village art swap (Southeast Asian Village tileset)

Scope: replace the placeholder village buildings/props in `Tools/Build Village` with sprites sliced from
`Assets/Art/House/Southeast Asian Village Pixel Tileset.png`, add 6 villager homes and 2 ambient NPCs, and keep every
existing gameplay piece. Work directly in `e:\Demo`. Do not commit or push. Do not touch `Library/`, `SampleScene.unity`,
`InputSystem_Actions.inputactions`, PNGs under `Assets/Art/Boss/` or `Assets/Art/Training Dummy 2D Pixel Art/`, or the
boss arena's gameplay. Village name stays "Village of Ashvale".

Measurement crops used for this plan (not deliverables): `e:/Demo/Temp/ArtPlan/row1.png`, `row2.png`, `gatefence.png`,
`tripodlantern.png`. All sheet coordinates below are **PNG pixels, top-down (y=0 is the top row), inclusive**.

## Measured facts (alpha > 10, 8-connected islands)

- Sheet 1536x1024, 74 raw islands. Most objects are one island, but several share a grass strip and touch:
  watchtower + short fence (x 12..293), cooking tripod + market stall (1154..1406), the two grass tufts (148..323),
  the two rock clumps (332..573), crate stack + jar (896..1030), and in row 5 palm + leafy tree + garden fence + ground patch
  (704..1524). Banners/flags are already connected to their object (no detached bits needed merging).
  Consequence: pure island slicing cannot separate these. **Decision:** slice with a table of named, disjoint *seed rects*
  (below); each sprite rect = tight alpha bounding box of the opaque pixels inside its seed. Islands are still computed and
  used to validate coverage (every island with >= 50 px must have >= 95% of its pixels inside some seed; otherwise log a
  warning naming the island bbox). This is deterministic and reproducible and splits touching objects at measured
  low-density columns.
- Bottom of every row-1 house = y 321; row-2 houses y 588..590; row-3 props y 761..767; row 4 y 851..868; row 5 y 993..1006.
- Deck/post spans (opaque runs at the deck row, used for colliders): A 73..414, B 502..915, C 954..1278, D 1308..1500,
  E 16..277, F 309..582, G 614..800, hut 824..1059, pavilion posts 1099..1509.
- Stair foot centres (from the gridded crops): A 243, B 694, C 1130, D 1435, E 170, F 470, G 752; hut woven door 967;
  pavilion table 1300.
- Banner gate posts at x ~316 and ~418 (inner opening 326..408 = 82 px), crossbar y ~640. Lantern cap of the
  lantern/banner post at (1445, 645).

## Key decisions

1. **PPU = 60 for the whole sheet** (one shared value, sizes stay consistent). House A becomes 453/60 = 7.55 u wide and
   5.15 u tall, B 7.68 u, pavilion 7.30 u, C 5.62 u, the row-2 houses 3.5-4.8 u; stairs are ~1.5 u tall (player 1.2 u),
   the banner gate 2.47 u tall next to the 1.5 u dummy. PPU 77.14 (1 texel = 1 screen px at 1080p) makes A 5.87 u and the
   doors ~0.65 u, too small next to the player; PPU 50 makes A 9 u, over the 6-8 u target. Doors in this art are squat
   (A's opening is ~0.83 u tall at PPU 60); accepted and documented.
2. **Filter: Bilinear is the default; Point is tested in the experiment (step 3).** At PPU 60 and ortho 7 a texel is
   77.14/60 = 1.29 screen px, a non-integer ratio, so Point filtering duplicates every 3rd-4th row/column unevenly and
   shimmers when the camera moves, and the soft AI-shaded art has no hard pixel grid to preserve. Point is kept only if the
   side-by-side screenshots show it clearly cleaner. Compression Uncompressed, no mipmaps, Clamp, alphaIsTransparency,
   maxTextureSize 2048, sprite mesh Tight, extrude 1.
3. **Pivot: bottom-centre of each tight rect** (normalized (0.5, 0)), i.e. the lowest opaque row = the base of the grass
   strip for houses. All horizontal offsets (colliders, stairs, lanterns, trunks) are stored as *sheet x pixels* in the
   builder and converted with `(px - rectCentreX) / PPU` (flipX negates), so they follow the measured rects exactly.
4. **Collider/caster from the art base:** each building root (SortingGroup, at the pivot) gets a `BoxCollider2D` spanning
   the deck/post span, from the pivot line upward by a depth (default 1.4 u; dojo hall 2.4 u so it meets the yard's north
   fence). The front edge sits exactly on the pivot line, so any position the player can reach in front of a house has
   y < pivot and draws over it, and any position behind the collider (y > pivot + depth) is behind the house and hidden
   by the roof. `FootprintCaster` = the same span, centre (dx, 0.35), size (span, 0.7), rectangle. Drop shadow
   = `DropShadow(t, (spriteWidth + 0.6, 1.2))`.
5. **Mapping:** Village Head = house A; Shop = open pavilion (+ the small thatched market stall); Blacksmith = the
   ground-level hut with the big pot (+ water wheel, crates, existing forge and anvil); Dojo = banner gate (entrance) +
   fence sprites around the yard + house B as the dojo hall (its round woven discs read as training targets). Villager
   homes: C, D, E, F, G and E flipped (6 extra). Watchtower = lookout prop near the portal (not a home).
6. **Dojo entrance moves to the north fence** (gate at (-12.1, -8)), reached by a new north-south path from the main
   east-west path. A front-facing gate sprite on the east side would contradict the 3/4 view. The old east path
   (`Path_Dojo` x -9..0, y -13..-11) and the east-fence gap are removed.
7. **Fences:** horizontal runs tile `Fence_Section` (dojo) or `Fence_Garden` (field) at scale 0.6 (~1.05 u tall,
   chest height for the 1.2 u player); vertical runs (west/east sides) are `Fence_Post` sprites every 0.7 u (posts only;
   side rails would be foreshortened in 3/4 view). Colliders stay one box per run, 0.3 thick, as in the current `Fence()`.
8. **No new shadow lights.** Shadow lights stay Forge, PlazaW, PlazaE, Dojo, Portal (5). Lights 11 -> 14 (3 new
   non-shadow house lanterns). Placeholder window glows are removed (the art's windows are dark openings).
9. **Signs** are the existing world labels, moved to just above each door/stairs (under the eave), and the dojo label sits
   on the gate crossbar. No separate sign-post sprite.
10. **Bounds unchanged:** `Bounds (-30,-20,60,40)`, camera clamp `(-31,-21,62,43)`. Everything fits (highest roof: A at
    15.15).
11. **No workflow restructure:** the work is one import script plus one builder rewrite with a strict dependency, so it
    runs in the existing build loop.

## Sprite table (seed rects, sheet px top-down, inclusive; final rect = tight alpha bbox inside the seed)

| Sprite name | Seed x | Seed y | Use |
|---|---|---|---|
| House_A | 12..474 | 0..330 | Village Head |
| House_B | 476..946 | 0..330 | Dojo hall |
| House_C | 946..1292 | 55..330 | home (NE) |
| House_D | 1293..1530 | 80..330 | home (NW) |
| House_E | 2..299 | 338..596 | home (NW), and flipped (SE) |
| House_F | 300..596 | 338..596 | home (NW) |
| House_G | 597..815 | 360..596 | home (NE) |
| Hut_Pot | 816..1085 | 375..596 | Blacksmith |
| Pavilion | 1086..1532 | 352..596 | Shop |
| Watchtower | 6..177 | 598..772 | lookout near portal |
| Fence_Short | 178..296 | 598..772 | spare (not placed) |
| Gate_Banner | 297..452 | 598..772 | dojo gate |
| Fence_Section | 455..626 | 598..772 | dojo fence runs |
| Fence_Post | 468..490 | 655..772 | vertical fence runs (sub-slice inside Fence_Section; the only allowed seed overlap) |
| Rack_Fish | 627..805 | 598..772 | pond |
| Rack_Cloth | 812..988 | 598..772 | NW homes |
| Frame_Net | 989..1148 | 598..772 | pond |
| Tripod_Pot | 1149..1253 | 598..772 | plaza |
| Stall_Market | 1254..1410 | 598..772 | extra shop stall |
| Post_Lantern | 1411..1530 | 598..772 | the 4 lamp posts |
| Boat_Large | 4..306 | 773..869 | pond |
| Boat_Small | 307..476 | 773..869 | pond shore |
| Basket | 477..570 | 773..869 | decor |
| Basket_Fish | 572..662 | 773..869 | decor |
| Pot_Large | 664..752 | 773..869 | decor |
| Pot_Medium | 758..834 | 773..869 | decor |
| Pot_Small | 836..886 | 773..869 | decor |
| Crates_Stack | 888..975 | 773..869 | blacksmith |
| Pot_Jar | 976..1040 | 773..869 | decor |
| Crate_Long | 1041..1140 | 773..869 | decor |
| Bench | 1141..1253 | 773..869 | plaza |
| WaterWheel | 1254..1367 | 773..869 | blacksmith |
| Rack_Net | 1368..1530 | 773..869 | spare (not placed) |
| Bush_Rocks | 4..146 | 870..1015 | rocks (seeded) |
| Grass_TuftA | 147..235 | 870..1015 | reeds / tufts |
| Grass_TuftB | 236..327 | 870..1015 | reeds / tufts |
| Rocks_ShrubA | 328..472 | 870..1015 | rocks (seeded) |
| Rocks_ShrubB | 473..574 | 870..1015 | rocks (seeded) |
| Grass_Rock | 575..700 | 870..1015 | tufts |
| Tree_Palm | 701..864 | 870..1015 | trees (seeded) |
| Tree_Leafy | 865..1009 | 870..1015 | trees (seeded) |
| Fence_Garden | 1010..1178 | 870..1015 | field fence runs |
| Ground_Patch | 1179..1530 | 870..1015 | dirt patch under the market stall (Ground layer) |

Unity rect conversion: `rect = (x0, 1024 - 1 - y1, x1 - x0 + 1, y1 - y0 + 1)` from the tight bbox.

## Building table (world positions; px = sheet x)

| Building | Sprite | Base (pivot) | Flip | Collider span px / depth | Stair/door px -> NPC at landing | Sign y | Lantern |
|---|---|---|---|---|---|---|---|
| VillageHead | House_A | (0, 10) | no | 73..414 / 1.4 | 243 -> Elder Hollis (stairX, 9.65) | 2.9 | Light_DoorVillageHead |
| Blacksmith | Hut_Pot | (-17, 4) | no | 824..1059 / 1.4 | 967 -> Brann (stairX, 3.65) | 2.3 | Light_DoorBlacksmith |
| Shop | Pavilion | (17, 4) | no | 1099..1509 / 1.4 | 1300 -> Mira (stairX, 3.65), radius 1.8 | 2.3 | Light_ShopStall |
| DojoHall | House_B | (-18.5, -10.6) | no | 502..915 / 2.4 | 694 -> Master Ren (stairX, -10.95) | none | Light_DoorDojo |
| Home_NW1 | House_E | (-9.5, 9.4) | no | 16..277 / 1.4 | 170 | - | - |
| Home_NW2 | House_F | (-16.5, 9.4) | no | 309..582 / 1.4 | 470 -> Grandma Lan (new) | - | Light_DoorHomeNW |
| Home_NW3 | House_D | (-23, 9.4) | no | 1308..1500 / 1.4 | 1435 | - | - |
| Home_NE1 | House_C | (9.5, 9.4) | no | 954..1278 / 1.4 | 1130 | - | Light_DoorHomeNE |
| Home_NE2 | House_G | (15.5, 9.4) | no | 614..800 / 1.4 | 752 | - | - |
| Home_SE | House_E | (7.5, -7.4) | yes | 16..277 / 1.4 | 170 -> Fisher Bao (new) | - | Light_DoorHomeSE |

`stairX = base.x + sign * (px - rectCentreX) / 60` (sign = -1 when flipped). Approximate results: A +0.0, hut +0.29,
pavilion -0.12, B -0.27 (Ren at about (-18.77, -10.95)), E +0.32 (flipped -0.32), F +0.37, D +0.41, C +0.20, G +0.74.
Signs: "VILLAGE HEAD", "BLACKSMITH", "GENERAL SHOP" at local (stairX offset, sign y); "DOJO" on the gate at
local (opening centre, 2.2). Homes get no sign.
Door lantern (homes and the four main buildings): small unlit warm quad (0.22 x 0.26, `UnlitShape`, order 2) hung on the
porch post beside the stair top at local (stairOffset + 0.55, deckHeight + 0.15) where deckHeight = (bottomRow - deckRowY)/60:
row-1 houses deck y 225 (1.6 u), row-2 houses y 500 (1.48 u); the hut lantern goes beside the door at (doorOffset + 0.65, 1.6),
the pavilion lantern hangs under the eave at (tableOffset + 1.4, 1.9). Its Light2D (non-shadow, colour (1, 0.75, 0.4),
intensity 0.8, outer 4, inner 0.3, flicker 0.08/4; dojo hall 0.6/3; shop 0.9/4.5) sits on the ground in front of the stairs
at local (stairOffset, -0.4).

## Other placements

- Dojo gate: `Gate_Banner` at (-12.1, -8.0), scale 1. Post colliders: two `CircleCollider2D` r 0.18 at local
  ((316 - cx)/60, 0.1) and ((418 - cx)/60, 0.1); opening ~1.34 u clear (player radius 0.3). North fence runs:
  x -23 .. (left post - 0.2) and (right post + 0.2) .. -9. South run y -17, west run x -23 and east run x -9 are continuous.
- Paths (ground layer, `PathRect` keeps registering inflated blocked rects):
  `Path_EastWest` unchanged; `Path_NorthSouth` x -1.2..1.2, y -19..9.9 (reaches A's stairs);
  `Path_Blacksmith` x -17.5..-15.9, y 1.2..4.0; `Path_Shop` x 16.1..17.7, y 1.2..4.0;
  `Path_Dojo` (new) x -13.0..-11.4, y -8.0..-1.2; `Path_Pond` unchanged;
  `Path_NorthWest` (new) x -24.0..-1.2, y 7.6..8.8; `Path_NorthEast` (new) x 1.2..17.0, y 7.6..8.8.
- Lamp posts: `Post_Lantern` sprite (scale 1) replaces the post/cap shapes; unlit lantern glow at the cap,
  local ((1445 - cx)/60, (bottom - 645)/60) ~ (-0.4, 2.03); light keeps local (lanternX, 0.35) and its old values.
  Positions: PlazaW (-4.6, 2.0), PlazaE (4.6, -2.0), PathWest (-9, 1.8), PathSouth moved to (2.4, -10.5) so the sprite
  stays off the path. No colliders, not added to blocked lists.
- Blacksmith props: Forge (-12.6, 4.3) and Anvil (-14.2, 2.7) kept as they are (forge glow, flicker light);
  `WaterWheel` (-20.4, 4.0) box collider 1.4 x 0.4; `Crates_Stack` (-19.9, 2.4) box 1.2 x 0.4; `Basket` (-18.6, 2.3) circle r 0.3.
- Shop props: placeholder Counter removed. `Stall_Market` (23.0, 4.0) box over its posts (2.2 x 0.4); `Ground_Patch`
  on the Ground layer at (23.0, 3.4), scale 0.7, order -94; `Pot_Large` (12.7, 4.3) circle r 0.4; `Basket_Fish` (21.0, 2.6) circle r 0.3.
- Plaza: well kept (placeholder, no well in the sheet); `Bench` at (3.6, -3.4) and (-3.6, 3.4), box 1.5 x 0.3;
  `Tripod_Pot` at (-3.4, -3.4), circle r 0.3 (no light).
- Pond: `Boat_Large` on the water at (15.0, -13.0), no collider (pond collider blocks); `Boat_Small` beached at
  (19.8, -10.6), box 2.2 x 0.4; `Rack_Fish` (21.8, -9.0) box 2.4 x 0.3; `Frame_Net` (8.4, -13.6) box 2.2 x 0.3.
  The 8 placeholder reeds become `Grass_TuftA/B` (alternating) at scale 0.45 on the same ellipse.
- Homes decor: `Rack_Cloth` (-27.0, 10.2) scale 0.8, box 2.0 x 0.3; `Pot_Medium` (-12.9, 9.6), `Pot_Small` (-13.4, 9.3),
  `Basket` (13.0, 9.6), `Pot_Jar` (10.3, -7.2), `Basket_Fish` (4.7, -7.2), each circle r 0.25.
- Dojo yard decor: `Crate_Long` (-21.6, -15.8) box 1.4 x 0.3; `Pot_Large` (-10.2, -9.3) circle r 0.4.
- Watchtower (6.5, -16.2), box collider over its posts (2.2 x 0.6), caster same span.
- Every building/prop registers `blockedRects.Add(Inflate(spriteRectInWorld, 1f))` (decor: 0.5) so seeded trees/rocks avoid them.
- Trees (same seed 1234, 30, same `RandomPoint` ranges): `Tree_Palm` when `rng.NextDouble() < 0.5` else `Tree_Leafy`
  (the draw the old code used for dark/light canopy, so RNG consumption order is unchanged), scale 1.3 + 0.2*next double.
  Trunk collider r 0.3 and caster (0.5 x 0.25 ellipse) at the trunk x: palm px 787, leafy px 937 (converted with the scale).
  Positions will differ from before where new houses/paths block them; documented.
- Rocks (12, same loop): sprite cycles `Rocks_ShrubA`, `Rocks_ShrubB`, `Bush_Rocks`; scale 0.45..0.6 (existing `s` remapped);
  circle r 0.4*scale/0.5 at (0, 0.2), caster ellipse as before.
- Grass tufts: 16 extra `Grass_TuftA/B/Grass_Rock` at scale 0.45 after the rocks, separate `System.Random(4321)`, no colliders.
- NPCs: Elder, Brann, Mira, Ren at the landings above. Farmer Tomo's wander home moves to (-6.0, -4.5), radius 3.0
  (the old spot overlaps Home_SE). Little Mei stays (11, -9.5). New `DialogueInteractable` villagers (same `NPC()` helper):
  Grandma Lan at Home_NW2's landing (lines: about weaving, the lanterns, the Warden's smoke), Fisher Bao at Home_SE's
  landing (lines: about the pond, the boats, the waystone). Total 8 dialogue NPCs. Flower beds move beside the new landings
  (keep 8 beds: (+-1.4, 9.5) at A, (-15.0, 3.5) and (-18.4, 3.5) at the hut, (15.4, 3.5) and (18.6, 3.5) at the pavilion,
  (-14.2, -7.4) and (-10.0, -7.4) beside the gate).

## Steps

- [ ] 1. Create `VillageArtSetup` (editor): seed table, island validation, slicing, pivots, import settings.
      `public static class VillageArtSetup` with `SheetPath`, `PPU = 60f`, `Filter` (const, `FilterMode.Bilinear`),
      `Dictionary<string, Sprite> EnsureAll()` (idempotent: returns sprites by name and reimports only when settings or
      rects differ; same pattern as `BossSpriteSetup.EnsureSliced` with `SpriteDataProviderFactories`,
      `ISpriteEditorDataProvider.SetSpriteRects`, `ISpriteNameFileIdDataProvider`, keeping existing spriteIDs by name),
      `float PxToLocalX(string sprite, float sheetPx)` and `float RowToLocalY(string sprite, float sheetRowTopDown)`, and a menu
      item `Tools/Village Art/Rebuild Import` that calls `EnsureAll` and logs the sprite count, PPU, filter and any island
      coverage warnings. Read pixels with `Texture2D.LoadImage(File.ReadAllBytes(SheetPath))` like `BossSpriteSetup.MeasurePivot`
      (the texture stays non-readable). Remove the two stale auto sprites (`..._0`, `..._1`) by replacing the rect list.
      Add `VillageArtPostprocessor : AssetPostprocessor` that enforces the importer settings (Sprite, Multiple, PPU 60,
      `VillageArtSetup.Filter`, Uncompressed, no mipmaps, Clamp, alphaIsTransparency, max size 2048) for PNGs under
      `Assets/Art/House/` only, following `DummySpritePostprocessor.cs`.
      Files: `Assets/Scripts/Editor/VillageArtSetup.cs`, `Assets/Scripts/Editor/VillageArtPostprocessor.cs`
      (the PNG `.meta` is rewritten by the importer).
      Verify: MCP `refresh_unity` compile -> console 0 errors / 0 warnings; run `Tools/Village Art/Rebuild Import`;
      `execute_code` lists the sprites in the sheet: 43 sprites, names exactly as the table, each pivot (0.5, 0),
      `ti.spritePixelsPerUnit == 60`, filter Bilinear, Uncompressed, mips off, no coverage warning in the console. Running the
      menu a second time logs 0 reimports.

- [ ] 2. Add art helpers to `VillageBuilder` and call `VillageArtSetup.EnsureAll()` at the start of `Build()`
      (after `Init()`). Helpers: `ArtSprite(Transform parent, string name, Vector2 localPos, float scale = 1, bool flip = false,
      int order = 0)` (SpriteRenderer child with Sprite-Lit `mat`, Default layer; flip via `flipX`),
      `ArtGround(...)` (Ground layer variant), `LocalX(spriteName, px, flip, scale)` and a `BuildingArt` struct
      `{ sprite, spanMinPx, spanMaxPx, stairPx, deckRowPx, depth }` plus `Transform ArtBuilding(Transform parent, string name,
      Vector2 basePos, BuildingArt a, bool flip, string signText, float signY)` that creates the Prop root, the sprite, the
      base collider and caster from the span (decision 4), the drop shadow, the sign label and the blocked rect, and returns
      the stair landing world position. Leave the old `Building()` in place until step 4 so this step compiles on its own.
      Files: `Assets/Scripts/Editor/VillageBuilder.cs`
      Verify: compile with 0 errors / 0 warnings (MCP `refresh_unity` + `read_console`), then run `Tools/Build Village`:
      the scene still builds with the old layout (no visual change yet) and the console shows the builder log line.

- [ ] 3. Filter experiment (depends on 1-2). Temporarily place House_A, Gate_Banner and Tree_Palm next to the player and the
      dummy in a throwaway scene or via `execute_code` in the built village (at (0,-6)), and take two 1920x1080 shots from a
      temporary ortho-7 camera (`Shot` pattern in `.agents/tools/lighting_editor.ps1`), one with `filterMode` Bilinear and one
      with Point (change only `TextureImporter.filterMode`, reimport), plus a 3x zoom crop of each. Look at both next to the
      dummy and boss pixel art. Keep Bilinear unless Point is clearly cleaner (no uneven doubled rows on the thatch and posts);
      set `VillageArtSetup.Filter` to the winner, rerun `Tools/Village Art/Rebuild Import`, and remove the temporary objects
      without saving the scene.
      Files: `Assets/Scripts/Editor/VillageArtSetup.cs` (only if Point wins); screenshots to `e:/Demo/Temp/Screenshots/art_filter_bilinear.png`, `art_filter_point.png`.
      Verify: both PNGs exist and were viewed; the importer reports the chosen filter; `Village.unity` is not dirty afterwards.

- [ ] 4. Rebuild the village layout with the art (depends on 2-3). In `VillageBuilder.cs`:
      replace `BuildVillageHead`, `BuildBlacksmith`, `BuildShop`, `BuildDojo` with `ArtBuilding` calls per the building table
      (keep forge, anvil and their light/colliders; remove the placeholder counter, windows, chimneys, banners, emblem,
      stripes); add `BuildHomes` (6 homes + door lanterns for NW2, NE1, SE) and `BuildDecor` (all props in "Other
      placements"); switch `LampPost` to the `Post_Lantern` sprite; rewrite `Fence()` to tile `Fence_Section`/`Fence_Garden`
      horizontally and `Fence_Post` vertically at scale 0.6 with the same collider logic; add the dojo gate and split the
      north fence; update `BuildPaths` (new/changed paths); update `BuildNPCs` (landing positions, Mira radius 1.8, Tomo home and
      radius, Grandma Lan, Fisher Bao, blocked circles); switch `Tree()`, rocks and reeds to sprites and add the grass tufts;
      move the flower beds; delete the unused `Building()`/`DoorLantern()` placeholders. Keep the dummy, readout board,
      portal, spawns, HUD, lighting finish, Build Settings and the log line (add `homes=` and `npcs=` counts to it).
      Files: `Assets/Scripts/Editor/VillageBuilder.cs`; rebuilt `Assets/Scenes/Village.unity`.
      Verify: compile 0 errors / 0 warnings; `Tools/Build Village` logs `lights=14 shadowLights=5`, no
      `Placed only` warning (30 trees, 12 rocks); `Tools/Build Boss Arena` still builds with `lights=9 shadowLights=4 casters=10`;
      both scenes not dirty afterwards; `execute_code` facts: 8 `DialogueInteractable`, 1 `TrainingDummy`, 1 `PortalInteractable`,
      2 spawn points, `badCasters=0` (reuse `$common` from `lighting_editor.ps1`), no SpriteRenderer under `Village/Buildings`
      using the placeholder Square sprite except the forge/anvil/well/lantern glows.

- [ ] 5. Edit-mode screenshots (depends on 4). Write `e:/Demo/.agents/tools/art_editor.ps1` from `lighting_editor.ps1`
      (compile, build both scenes, facts, `Shot`). Shots into `e:/Demo/Temp/Screenshots/`: `art_overview.png` (centre (0,0),
      ortho 21, full village), `art_plaza_head.png` (0, 6, 6), `art_shop.png` (19, 4, 5), `art_blacksmith.png` (-16, 4, 5),
      `art_dojo.png` (-16, -12, 6), `art_homes_nw.png` (-16, 10, 6), `art_homes_ne.png` (12, 10, 6), `art_pond.png` (14, -12, 6).
      Look at each: scale vs NPCs/dummy, colliders' gizmo-free fit (draw debug outlines if needed by temporarily adding
      LineRenderers in the shot `pre` code and destroying them in `post`), lanterns on porch posts, signs above doors,
      nothing on the paths. Fix positions in the builder and rebuild if anything is off. If the MCP screenshot tool is used
      instead, move its files from `Assets/Screenshots` to `Temp/Screenshots` and delete that folder and its `.meta`.
      Files: `e:/Demo/.agents/tools/art_editor.ps1`
      Verify: all 8 PNGs exist and were viewed; `Assets/Screenshots` does not exist; `Village.unity` not dirty.

- [ ] 6. Play-mode checks (depends on 4). Write `e:/Demo/.agents/tools/art_play.ps1` from `integ_play.ps1`/`lighting_play.ps1`
      (enter play in Village, wait until `isCompiling`/`isUpdating` are false, retry once after ~5 s if play bounces back;
      if play is stopped externally or a call is rejected, mark the check unverified instead of working around it). Checks:
      (a) console has no exceptions after 5 s;
      (b) Y-sort: teleport the player (`rb.position`) to behind House_A (0, 12.5) and in front of its stairs (0, 9.6);
          game-camera screenshots `art_play_behind.png` (player hidden by the house) and `art_play_front.png` (player drawn over);
          same for Home_NE1 (stairX, 11.5)/(stairX, 9.0);
      (c) every one of the 8 NPCs: place the player 0.9 below the NPC, `PlayerInteractor.TryInteract()` returns true and
          `DialogueUI.IsOpen` with the right speaker name; close it before the next;
      (d) dummy: `ReceiveStrike`/strike path from `lighting_play.ps1` still reduces its HP and flashes;
      (e) reachability: grid flood fill from DefaultSpawn (0,-3) at 0.25 u steps over the bounds using
          `Physics2D.OverlapCircle(p, 0.3f)` against non-trigger colliders not on the player; report reachable = true for a
          point within 0.7 u of each NPC, the board, the dummy (yard reached through the gate) and the portal, and false for
          the centre of each building collider;
      (f) walking into a house: set the player at (0, 9.3) and push `rb.linearVelocity = (0, 4)` for 0.5 s; final y < 10.0
          (blocked by A's base);
      (g) portal/M round trip: `TravelMenuUI.OpenList("BossArena","FromVillage")` -> arena loads; travel back -> player at
          the FromArena spawn in the village; `PlayerHealth.TryDamage` in the village still false (no death).
      Files: `e:/Demo/.agents/tools/art_play.ps1`; log `e:/Demo/Temp/mcp_log_art.txt`.
      Verify: every check has a log line with the expected result; failures are fixed in the builder and steps 4-6 rerun.
      If MCP is unreachable, run the builders in batchmode (`Unity.exe -batchmode -projectPath e:\Demo -executeMethod
      VillageBuilder.Build -quit -logFile e:/Demo/Temp/batch_village.log`, then `BossArenaBuilder`'s build method) and render
      the edit-mode shots in batchmode to a RenderTexture; mark the play-mode checks unverified.

- [ ] 7. Write `e:/Demo/.agents/tasks/verification-village-art.md` (depends on 1-6): files created/changed; slicing approach
      (seed table + island validation, why pure islands fail); sprite list with names and final rects; PPU 60 and the filter
      choice with the screenshot evidence; mapping table (building -> sprite, base position, flip); added homes and NPCs;
      collider/caster approach and depths; light table (14 lights, 5 shadow); paths changed; screenshots list with a one-line
      observation each; what was verified (log lines) and what was not (e.g. no human play-test, tree positions changed from
      the old seeded layout).
      Files: `e:/Demo/.agents/tasks/verification-village-art.md`
      Verify: the file covers every heading the task lists; `git -C e:/Demo status --short` shows only the intended files
      (scripts, the House PNG `.meta`, `Village.unity`, `BossArena.unity` if its rebuild rewrote it, the tools and the doc),
      nothing under `Library/`, `Assets/Art/Boss/`, the dummy art folder, `SampleScene.unity` or the input actions.

## Gaps and assumptions

- The sheet has no forge, well or anvil; those stay placeholders (forge and anvil required by the task; well kept as is).
- `Fence_Short` and `Rack_Net` are sliced but not placed (spares).
- Seeded trees/rocks keep the seed and draw order, but the new blocked zones move some of them; the exact old positions
  cannot all be kept.
- Stair-foot pixel positions were read from gridded crops (+-5 px, +-0.1 u); the implementer should confirm them in the
  step-5 screenshots and adjust the `stairPx` values if an NPC does not stand on the stair foot.
