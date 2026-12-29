# Verification: Sakura Falls map with a walkable lake

Run on 2026-12-27 in the open Unity 6000.3.2f1 editor, driven over MCP for Unity (127.0.0.1:8080). Nothing was committed or pushed; HEAD is still `fa9c1bd` (same as before the task) and nothing is staged. Raw logs: `e:/Demo/Temp/mcp_log_sakura.txt` (every check below is a line in it).

## Files created / changed

New runtime code (`Assets/Scripts/Water/`):
- `WaterSurface.cs` (lake trigger + excluded island polygons, static registry, `Contains`, `AnyContains`, `RandomPointInside`)
- `WaterFxPool.cs` (pooled ripples and droplets)
- `WaterWalker.cs` (on the player: detection, speed, ripples, splashes, reflection)
- `WaterRippleEmitter.cs`, `DriftingPetals.cs`, `AlphaPulse.cs`

New shaders (`Assets/Art/Generated/Sakura/Shaders/`): `Demo/WaterShimmer`, `Demo/WaterfallStreaks`, `Demo/SpriteAdditive`.

New editor code (`Assets/Scripts/Editor/`):
- `SakuraLayout.cs`: PPU, PixelToWorld, every pixel-space polygon, anchors.
- `SakuraArtSetup.cs`: menus Tools/Sakura/Rebuild Art and Tools/Sakura/Write Measure Crops. It sets the source importer, cuts the occluders, writes the masks and FX sprites, and creates the materials.
- `SakuraFallsBuilder.cs`: menus Tools/Build Sakura Falls and Tools/Sakura/Write Collider Overlay.

Changed code:
- `PlayerController.cs`: `surfaceSpeedMultiplier` (normal move only), `OnDodgeStarted` / `OnDodgeEnded` events.
- `SceneBuilderCommon.cs`: `SakuraFallsScenePath`; Build Settings order [Village, BossArena, SakuraFalls, SampleScene].
- `TravelService.cs`: new map row. `TravelMenuUI.cs`: `ArrivalFor` handles Sakura. `SpawnPoint.cs`: doc comment only.
- `VillageBuilder.cs`: second waystone. The uncommitted forest edits are untouched; the only new hunks are the ones listed under Travel changes.
- `BossArenaBuilder.cs`: the Build log string only (it now says [Village, BossArena, SakuraFalls, SampleScene]). No arena gameplay or layout code changed.

Generated, kept in the tree:
- `Assets/Scenes/SakuraFalls.unity`
- `Assets/Art/Generated/Sakura/**`: 7 `Occ_*.png`, `Sakura_LakeMask/WaterfallMask/LightRays/Ripple/Droplet/Petal/Mist.png`, and `Materials/SakuraShimmer|SakuraWaterfall|SakuraAdditive.mat`
- the `.meta` of `Assets/Art/Sakura Waterfall Lake in Bloom.png` (import settings only; the PNG is still 2,394,975 bytes, SHA256 `02669DAE…BE5F82`)
- rebuilt `Village.unity` and `BossArena.unity`
- `ProjectSettings/EditorBuildSettings.asset`

Verification scripts (`.agents/tools/`):
- `sakura_editor.ps1`: build, facts, overlay, full-map shot.
- `sakura_play.ps1`: Sakura play checks and shots.
- `sakura_travel.ps1`: travel round trips and village regression.

## PPU and map size

- **PPU:** 48. The entrance steps (x 1030-1135) are 105 px = 2.19 u wide, and the plateau steps (x 1434-1520) are 86 px = 1.79 u wide. Both are inside the 1.5-2.5 u target.
- **Map size:** 1671x941 px = 34.81 x 19.60 u, centred on the origin. `PixelToWorld(px) = ((x-835.5)/48, (470.5-y)/48)`.
- **Camera clamp:** camBounds (-17.41, -9.80, 34.81, 19.60), the image bounds.
- **Background:** one sprite on the Ground layer at order -100, Sprite-Lit-Default, Point filter, uncompressed, no mipmaps, max size 2048.

## Collision polygons and approach

Approach: all point lists are measured in source pixels in `SakuraLayout` and converted by `PixelToWorld`. The measurements came from downscaled and cropped JPEGs; the source PNG was never viewed directly. The fit was checked against the collider overlay JPEG, and the outlines follow the painted edges within about 10 px.

| Collider | Type | Points |
|---|---|---|
| Bound_Walkable: the inner rock-wall edge around lake, islands, banks, steps, path, plateau | closed EdgeCollider2D | 91 |
| Bound_Image | EdgeCollider2D | 5 |
| WaterfallColumn, TopRightCliff, BigTreeTrunk, Lantern, TreeLeftTrunk, TreeBottomLeftTrunk | PolygonCollider2D | 6, 12, 9, 4, 4, 4 |
| Rock_TopMid, Rock_BottomRight, Cliff_PlateauW, Cliff_PlateauE | PolygonCollider2D | 6, 8, 12, 8 |
| Face_NorthWest, Face_StepsWest, Face_StepsEast (plateau faces, open at the steps x 1434-1520) | open EdgeCollider2D | 6, 7, 6 |
| Lake | PolygonCollider2D trigger | 87 |
| Island_TopLeft, Island_Ledge, Island_Petals, Island_Lower (excluded from the lake) | trigger | 8, 7, 8, 7 |

The builder log reports colliders=15 solid and lakeIslands=4. The whole lake surface is walkable: it is a trigger, not a solid collider.

## Occluder list

All occluders are on the Default layer with Sprite-Lit-Default, spriteSortPoint Pivot, PPU 48 and Point filter. Each pivot is the ground point.

Cutting rules:
- Tree cuts keep only warm (blossom/trunk) pixels plus a 1 px ring.
- Occ_BigTree also keeps every pixel inside its trunk polygon.
- Open-water pixels are never cut, so the shimmer and ripples are never hidden by a cut.

| Occluder | Size px | Ground point px → world |
|---|---|---|
| Occ_BigTree | 520x432 | (1470,428) → (13.22, 0.89) |
| Occ_TreeBottomLeft | 355x285 | (135,818) → (-14.59, -7.24) |
| Occ_TreeLeft | 187x135 | (152,500) → (-14.24, -0.61) |
| Occ_TopRightCliff | 224x187 | (1060,280) → (4.68, 3.97) |
| Occ_BottomRim | 1671x73 | (835,941) → (-0.01, -9.80) |
| Occ_Lantern | 62x110 | (1294,430) → (9.55, 0.84) |
| Occ_WaterfallTop | 88x150 | (828,150) → (-0.16, 6.68) |

## Water-walking design

`WaterWalker` sits on the player. Each frame it polls `WaterSurface.AnyContains(feet)`, which is true inside the lake trigger and false inside the excluded islands. It sets `OnWater` and `PlayerController.surfaceSpeedMultiplier`. On land the multiplier is 1, nothing spawns, and the reflection and shadow blend back.

**Ripples:** pooled and unlit, on the Ground layer at order -80. The rate scales with speed: one ripple every 0.35 s at slow speed down to every 0.12 s at full speed, and one every 0.9 s while standing. Each ripple lives 1.1 s, grows from 0.5x to 1.6x scale, starts at alpha 0.45 and is tinted (0.85, 0.95, 1).

**Splashes (droplets):** fake height arc with vz 2.2-3.2 and gravity 12. Each droplet lands with a 0.25-scale ripple.

| Trigger | Droplets |
|---|---|
| Footstep (every 0.6 u travelled) | 3 |
| Dodge start | 8 |
| Dodge end | 6 |
| Strike (J), 0.7 u ahead | 5 |

**Reflection:** a child named `Reflection` with y scale -1. It copies every SpriteRenderer under `Visual` each LateUpdate, drawn unlit at order -39. Settings: alpha 0.32, tint (0.6, 0.8, 1), wobble amplitude 0.04 at 3.5 Hz with offset 0.03. On water the drop shadow fades to alpha 0.12. The blend time is 0.15 s.

**Speed:** `waterSpeedMultiplier` 0.9 (serialized). Measured velocity is 4.50 u/s on water and 5.00 u/s on land.

**Pool (`WaterFxPool`):** 40 ripples and 64 droplets, prewarmed in Awake. When the pool is full, the oldest active item is recycled. TotalInstantiated is always 104.

**Other water FX:**
- `WaterRippleEmitter` at the waterfall base: one ripple every 0.4 s, jitter 0.5, scale 0.6 → 2.0, life 1.4 s, alpha 0.35.
- `DriftingPetals`: 14 petals on the water at 0.05-0.15 u/s, living 10-18 s with a 1.5 s fade.

**Known limitation:** the reflection is not masked at the shore.

## Shaders, particles and lights

Shaders (all Blend One One, ZWrite Off):
- **WaterShimmer** (`SakuraShimmer.mat`): masked by `Sakura_LakeMask`. Settings: _Intensity 0.1 (lowered from 0.16 so the painted petals stay visible), _Scale 0.6, _Speed 0.25, _Distort 0.15, _Sharpness 8, colour (0.8, 0.95, 1). It is drawn on the Ground layer at order -90.
- **WaterfallStreaks** (`SakuraWaterfall.mat`): masked by `Sakura_WaterfallMask`, with the pivot at the waterfall base. Settings: _Intensity 0.35, _Columns 24, _Speed 1.6.
- **SpriteAdditive** (`SakuraAdditive.mat`): used for the `Sakura_LightRays` overlay, with `AlphaPulse` 0.25-0.5.

Particles:
- **Mist** at the waterfall base: 12/s, life 0.8-1.4 s, size 0.3-0.7, alpha 0.35, max 30, `Sakura_Mist` sprite.
- **FallingPetals**: a box over the whole map, 3.5/s, life 8-12 s, max 40 (34 alive in the petals shot), size 0.22-0.34, Default order 500, `Sakura_Petal` sprite.

Lights (none cast shadows):

| Light | Colour | Intensity | Outer radius | Notes |
|---|---|---|---|---|
| Global | (1, 0.95, 0.97) | 0.85 | | |
| Light_Lantern | (1, 0.8, 0.5) | 1.0 | 4 | inner 0.4, LightFlicker 0.15 / 6 |
| Light_Waterfall | (0.6, 0.85, 1) | 0.8 | 6 | |
| Light_Rays | (1, 0.95, 0.8) | 0.5 | 7 | |
| Light_Portal | | 0.8 | 3.5 | |

SceneLighting is present. The log reports lights=4, shadowLights=0, casters=2 (the player and NPC footprints).

## SceneMode choice

`SceneMode.Village` is reused, so no new enum value was added. Village mode already gives the peaceful behaviour: no boss, the player is invulnerable, and R does not restart. In play: HP 5/5, `TryDamage(5)` = false, mode=Village.

## Travel changes

- **Map table:** `TravelService.maps` gains `MapInfo("SakuraFalls", "Sakura Falls", "Sakura Falls")` as the 3rd row. The banner title is "Sakura Falls".
- **`TravelMenuUI.ArrivalFor`:**
  - Village → `FromSakura` when the current scene is SakuraFalls, otherwise `FromArena`;
  - BossArena → `FromVillage`;
  - SakuraFalls → `FromVillage`.
- **Sakura Falls waystone:** "TO VILLAGE" at px (1085,900) → (5.20, -8.95). Arrival spawns `FromVillage` and `Default` are at px (1085,824) → (5.20, -7.36).
- **Village waystone:** "TO SAKURA FALLS" at **(-4.5, -17.8)**, 4.5 u west of the arena waystone at (0, -17.5). Its light is 0.9 intensity, radius 4, with no shadows. The arrival spawn `FromSakura` is at **(-4.5, -15.9)**. Tree/rock exclusion circles were added: r 3 around the portal and r 2 around the spawn. No solid collider lies within 1.4 u of either point. The edit-mode shot shows both signs readable, and the ClothHut and Path_SouthWest are clear.
- **Village tree changes:** the village still has 26 trees, but the new exclusion circle shifted the seeded placement:
  - removed: (-4.48,-18.44), which stood on the new portal spot, plus (-28.36,15.68) and (-23.63,2.60);
  - added: (-28.11,14.06), (-28.03,-10.76) and (19.02,9.10).
- **Village build log:** `lights=19 shadowLights=5 casters=80 homes=11 npcs=10 portals=2 artSprites=254`. Lights went from 18 to 19 (the new portal light); shadowLights and casters are unchanged.
- **No confirm step:** interacting with a waystone opens the travel list with its destination preselected, and Confirm travels immediately.

## BossArena rebuild note

Tools/Build Boss Arena was rerun because the travel menu rows are baked from `TravelService.Maps.Count`. The log reads `lights=9 shadowLights=4 casters=10`, unchanged. The HUD TravelMenu now has Row_0..Row_2. The `BossArena.unity` diff adds `m_Name: Row_2` / `m_Text: Sakura Falls`, so it is not fileID-only churn. It was kept, not checked out. Boss gameplay code was not touched.

The BossArenaBuilder log string used to say "[Village, BossArena, SampleScene]" because that text was hard-coded. The integration pass corrected the string to the real order, [Village, BossArena, SakuraFalls, SampleScene]. The Build Settings were already correct.

## Builds

All three builders logged `Built` with 0 errors and 0 warnings, and each scene was not dirty after its build. The compile console was empty apart from the MCP package's own "WebSocket is not initialised" warning. Build Settings = **[Village, BossArena, SakuraFalls, SampleScene]** (PASS). Every Tools/Sakura/Rebuild Art run after the first reports changed=0.

| Builder | Log |
|---|---|
| Village | `lights=19 shadowLights=5 casters=80 npcs=10 portals=2` |
| BossArena | `lights=9 shadowLights=4 casters=10` (log text now lists SakuraFalls in the Build Settings order) |
| SakuraFalls | `ppu=48 size=34.81x19.60 lights=4 shadowLights=0 casters=2 colliders=15 occluders=7 lakeIslands=4` |

## Screenshots

All screenshots are in `e:/Demo/Temp/Screenshots`, all are JPEG, and all were viewed. The play shots were rendered by a temporary code camera, so no `Assets/Screenshots` folder was created; it and its .meta do not exist.

| File | Size | Shows |
|---|---|---|
| sakura_full.jpg | 1600x900, 304 KB | Edit-mode full map (ortho 9.9), regenerated and re-viewed in the integration pass |
| sakura_colliders.jpg | 1280x721, 237 KB | Collider overlay on the image (+ _left 840x941 160 KB, _right 841x941 177 KB, _zoom_br 642x682 80 KB) |
| sakura_cuts.jpg | 1280x419, 76 KB | Occluder cut contact sheet |
| sakura_play_lake_idle.jpg | 1280x720, 79 KB | Player standing on the lake: idle ripple + reflection |
| sakura_play_lake_move.jpg | 1280x720, 75 KB | Moving on water: ripple wake + droplets |
| sakura_play_lake_dodge.jpg | 1280x720, 121 KB | Dodge splash |
| sakura_play_behind_tree.jpg | 1280x720, 148 KB | Player under the Occ_BigTree canopy: head and upper body hidden by the blossoms, feet, ripple and reflection visible on the water |
| sakura_play_front_trunk.jpg | 1280x720, 129 KB | Player drawn in front of the trunk |
| sakura_play_waterfall.jpg | 1280x720, 130 KB | Waterfall base with foam/mist and streaks |
| sakura_play_petals.jpg | 1280x720, 175 KB | Falling petals over the lake |
| sakura_village_south.jpg | 1600x900, 180 KB | Village south edge: both waystones and signs, ClothHut, Path_SouthWest |

## Performance

Average frame time over 3 s in the editor, with the player on the lake. The FX roots are Water, WaterFX, Waterfall and Ambient.

| Run | FX on | FX off | FX cost |
|---|---|---|---|
| Integration pass (18:13) | 5.43 ms (775 frames) | 4.92 ms (866 frames) | ~0.5 ms |
| After the FEAT-003 rebuild | 5.32 ms (810 frames) | 4.81 ms (887 frames) | ~0.5 ms |
| FEAT-002 runs | 6.37 / 5.04 / 6.77 ms | 5.57 / 4.60 / 5.47 ms | ~0.4-1.3 ms |

## Cross-FEAT integration pass (2026-12-27 18:09-18:15)

The whole chain was rerun in one session in the open editor. Every result is logged in `mcp_log_sakura.txt` under `==== convergence builds`, `sakura editor run 18:10:24`, `sakura play run 18:11:04` and `sakura travel run 18:13:52`.

1. **Refresh and compile:** 0 errors and 0 warnings from project code. The only console entry was the MCP package's own "WebSocket is not initialised" warning.
2. **Builds:** Tools/Build Village, then Tools/Build Boss Arena, then Tools/Build Sakura Falls last.
   - All three logged `Built` with the counts in the Builds table.
   - The console was empty after each build, and no scene was dirty afterwards.
   - Each HUD TravelMenu has 3 rows.
   - Build Settings = [Village, BossArena, SakuraFalls, SampleScene] (PASS).
   - The art rerun reported changed=0.
3. **`sakura_editor.ps1`:** scene facts identical to the table above. The overlay and full-map JPEGs were rewritten.
4. **`sakura_play.ps1` (with shots):** every check was PASS:
   - console empty;
   - HP 5/5 and TryDamage false;
   - flood fill reached 5386 cells, all targets OK;
   - blocking probes b1-b5;
   - OnWater 7/7;
   - speed 4.5 / 5.0;
   - pool 37/40 and 19/64, total 104;
   - Shrine Keeper dialogue;
   - 34 falling petals alive.
   
   All 7 play shots were regenerated. Lake idle, lake move, behind tree, waterfall and petals were viewed again, together with the full map.
5. **`sakura_travel.ps1`:** T1-T5 were all PASS, with distance 0.00 to each spawn and an empty console after every arrival. Village regression was PASS: 10/10 dialogues, 29184/29184 reachable cells, pond and stream still unreachable.
6. **Seam fixed:** the BossArenaBuilder log string now names SakuraFalls in the Build Settings order. No other seam was found:
   - the arrival ids match on both sides (Village `FromSakura` and Sakura `FromVillage`, for both the portal and M);
   - every scene bakes 3 menu rows;
   - the "you are here" row is skipped in all three scenes.
7. **Hygiene:**
   - HEAD is still `fa9c1bd` and nothing is staged.
   - SampleScene, the input actions and the tracked PNGs have no diff.
   - The Sakura PNG hash and size are unchanged.
   - `Assets/Screenshots` is absent.
   - The BossArena.unity diff still carries `Row_2` / `Sakura Falls`, so it was kept.

## Verified

All checks were run in play mode over MCP; each one is a PASS line in the log. The Sakura checks come from `sakura_play.ps1 -SkipShots`, rerun after the scene rebuild. The travel and village checks come from `sakura_travel.ps1`, run twice; the second run was all PASS.

**No exceptions:** the console stayed empty in every scene and after each arrival.

**Reachability (flood fill from the entrance spawn, 0.25 u grid, r 0.3):** reachableCells=5386. Every target is reached within 0.25 u:
- lake centre and far shore;
- the waterfall foam;
- all 4 islands;
- the plateau steps and plateau top;
- the lantern front and the Shrine Keeper;
- the bottom-right path, the bottom-left bank and the portal.

The 2913 free cells that are not reached lie inside rock bands or outside the boundary loop. They are not playable space.

**Blocking:**
- the left rock wall stops the player at x=-13.46;
- the plateau west face at x=7.25;
- the plateau east foot at y=-3.34;
- the waterfall column at y=6.41.

The control walk up the plateau steps reaches the top (y=0.55).

**Water detection:** OnWater is true at lake centre, west and south-east (multiplier 0.9). It is false at the entrance steps, the bottom bank, the plateau top and Island_Petals (multiplier 1).

**Speed:** 4.500 u/s on water, 5.000 u/s on land.

**No leaks:** during a 30 s lake circle walk with dodges, maxActiveRipples stayed at most 40/40 and maxActiveDroplets 20/64 (integration pass: 37/40 and 19/64). TotalInstantiated = 104 = children = capacity.

**No damage:** HP 5/5 and `TryDamage(5)` = false in Sakura Falls, also after arriving by portal.

**NPC:** the Shrine Keeper dialogue opens with that name.

**Travel round trips (all PASS, distance to spawn 0.00, banner text and mapTitle correct):**

| # | Route | Arrival |
|---|---|---|
| T1 | Village → SakuraFalls via the new waystone (PlayerInteractor → PortalInteractable.Interact, menu preselects SakuraFalls/FromVillage, Confirm) | FromVillage (5.20,-7.36), banner "Sakura Falls" |
| T2 | SakuraFalls → Village via the "TO VILLAGE" waystone | FromSakura (-4.50,-15.90) |
| T3 | Village → SakuraFalls via M (OpenList + Step + Confirm), then back via M | FromVillage, then FromSakura |
| T4 | SakuraFalls → BossArena via M | FromVillage (0,-6.80), boss active (Idle, then Recover), GameManager mode BossArena, state Playing, console empty |
| T5 | BossArena → Village via M | FromArena (0,-15.50) |

In the arena the boss hit the player during the 2 s wait (HP 4/5). That is normal arena behaviour.

**Village regression:**
- Console is empty and `TryDamage(5)` = false.
- All 10 dialogues open with the matching speaker.
- Flood fill: reachableCells=29184 of 29184 free cells. Before this task it was 29189 of 29189; the 5 fewer cells come from the three moved trees.
- Every NPC, both waystones, the spawns FromArena / FromSakura / Default, the pier head and the east bank are reached within 0.25 u.
- The pond centre (2.50) and stream centre (1.50) stay unreachable, so the village water collision is unchanged.

**Hygiene:**
- No commits, no pushes, nothing staged.
- `git diff` is empty for SampleScene.unity, InputSystem_Actions.inputactions and every tracked PNG.
- The Sakura PNG bytes are unchanged.

## Not verified

- Real keyboard input was not tested. Movement, dodge, M, E and the menu Step were all driven by script: the Move value set by reflection, `TryDodge` by reflection, `OpenList` / `Step` / `Confirm`. The real Input System bindings were not pressed.
- Frame times are editor-only. No player build was profiled.
- Lighting was judged from play-mode shots taken by a code camera, not the game view.
- The reflection is not masked at the shore, so it can extend onto the bank for a moment.
- Review gate (`sakura-review.json` / `sakura-review.md`): verdict APPROVED with 6 non-blocking findings, none fixed: reflection overlap banding, reflection not masked at the shore, droplets sorting above occluders, the dodge splash showing only one droplet in the shot, no play shot of the camera clamp, and no real keyboard pass.

## Final state (finalize step)

- HEAD is still `fa9c1bd`, nothing is staged, nothing committed or pushed.
- `Assets/Screenshots` and `Assets/Screenshots.meta` do not exist; all shots are in `e:/Demo/Temp/Screenshots`.
- `git diff` is empty for SampleScene.unity, InputSystem_Actions.inputactions and every tracked PNG.
- The forest work is still present: `Assets/Art/Generated/Forest/` (97 files), `ForestArtSetup.cs`, and the uncommitted `VillageBuilder.cs` forest edits.
- `task-sakura-falls/task.json` status: completed.
