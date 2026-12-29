# Verification: ambient sprite sheets (waterfall, underwater caustics, rain)

Run on 2026-12-28 (19:58-20:23) in the open Unity 6000.3.2f1 editor over MCP for Unity (127.0.0.1:8080). Nothing was committed, pushed, staged or reverted; HEAD is still `fa9c1bd`. Raw log: `e:/Demo/Temp/mcp_log_ambient.txt` (plus `mcp_log_sakura.txt` and `mcp_log_ultimate.txt` for the regression runs).

## Files

New
- `Assets/Scripts/VFX/AmbientSpriteLoop.cs`: endless loop of a sprite array with a duration per frame (`frameMs`, from the manifest), a `startFrame` offset, and unscaled time by default. Starts by itself in `OnEnable`. `SpriteFramePlayer` was not reused because it only knows a fixed fps and has to be started from code.
- `Assets/Scripts/VFX/RainWeather.cs`: the reusable rain layer (grid of `AmbientSpriteLoop` tiles built at runtime; see Rain).
- `Assets/Scripts/Editor/AmbientArtSetup.cs`: import and slicing of the three sheets from `manifest.json`, menu **Tools/Ambient/Reimport Sheets**, `Load(effect)` (sprites + ms), and the builder helpers `AddRain`, `AddCaustics`, `AddLoop`, `AdditiveMaterial`. The same file holds `AmbientArtPostprocessor` (scoped to `Assets/ambient/<effect>/sprite-sheet.png`).
- `Assets/Art/Generated/Ambient/AmbientAdditive.mat` (`Demo/SpriteAdditive`, created by `AdditiveMaterial()`).
- Tool scripts: `.agents/tools/ambient_common.ps1`, `ambient_before.ps1`, `ambient_editor.ps1`, `ambient_play_sakura.ps1`, `ambient_play_arena.ps1`, `ambient_play_village.ps1`.

Changed
- `Assets/Scripts/Core/SceneLighting.cs`: `rainEnabled`, `rain`, `rainGlobalMultiplier` (0.85), `SetRain(bool)`; `Apply()` activates the rain object and multiplies the lit global intensity while it rains.
- `Assets/Scripts/Editor/SakuraLayout.cs`: `FallsLeft/FallsRight/FallsBaseY` (790 / 867 / 162 px) and `FallsSortY` (150.5 px).
- `Assets/Scripts/Editor/SakuraFallsBuilder.cs`: animated waterfall replaces the `Streaks` object; lake caustics; rain (off).
- `Assets/Scripts/Editor/BossArenaBuilder.cs`: rain (on); log line gains `rain=on`. No gameplay code touched.
- `Assets/Scripts/Editor/VillageBuilder.cs`: `WaterCaustics` for the pond and stream (visual only); rain (off).
- `.meta` of the three `Assets/ambient/*/sprite-sheet.png` (import settings and slices only). The PNG, manifest, recipe and IMPORTING files were only read (sizes unchanged: 43,870 / 29,033 / 282,408 bytes).
- Rebuilt: `Village.unity`, `BossArena.unity`, `SakuraFalls.unity`.

Not touched: `Library/`, `SampleScene.unity`, `InputSystem_Actions.inputactions` (empty `git diff`), all source art, boss gameplay values. `Assets/Screenshots` does not exist.

## Import details

All three sheets: Sprite (Multiple), Point, Uncompressed, no mipmaps, Clamp, alpha is transparency, Full Rect meshes (needed for tiled drawing), extrude 0, no fallback physics shape. One rect per manifest frame (`sheet.x/y/width/height`, converted from top-down to Unity's bottom-up rects), named `<effect>_NN`. The pivot is the manifest's canvas `pivot`. `trimmed_pivot` is relative to `trim_bounds` and differs on some rain frames (frame 0 has (62,64)), so it is not used; the sheets hold whole canvases (profile trim "none"). Before this task Unity had auto-sliced the rain sheet into hundreds of fragments; that slicing is replaced.

| Sheet | Frames | Frame | Pivot (top-down) | ms | Tier | PPU | Result |
|---|---|---|---|---|---|---|---|
| waterfall | 16 | 48x96 | (24, 88) | 75 | lit | 48 | PASS, 0 mismatches |
| rain | 24 | 128x128 | (64, 64) | 60 | strict | 32 | PASS, 0 mismatches |
| underwater-caustics | 24 | 128x128 | (64, 64) | 80 | lit | 48 | PASS, 0 mismatches |

PPU 48 is the Sakura background's PPU, so a sheet pixel is a painted pixel. Rain at PPU 32 gives 4 u tiles. The check (`ambient_editor.ps1`) compares every frame's rect, pivot and ms with the IMPORTING.md grid. The second run reported `changed=0` (idempotent).

## Waterfall (Sakura Falls)

- Measured on a 3x crop (`Temp/Screenshots/ambient_measure_waterfall.jpg`): the painted falling water spans x 790-867 from the image top; the foam band is y ~125-170 (x ~757-897); the water meets the lake at y ~162.
- The sheet's water body is 34 px wide (frame x 7-40, centred on the pivot) and 88 px tall above the pivot.
- **Placement:** `Waterfall/AnimatedFalls` holds two instances side by side (`Falls_0`, `Falls_1`) at px x 809.25 and 847.75, pivot at y 162. Scale (1.13, 1.86): the two bodies cover x 790-867, and the column reaches 2 px above the image top. Start frames 0 and 8 (half a loop apart), so the halves never change in step.
- **Dark pool line:** the sheet's last rows under the pivot are a dark pool line (rows 92-95 are nearly black). Stretched, they showed as a dark bar on the painted foam (first try). A `FallsClip` SpriteMask (square, custom range Default -1..1) clips the falls at the pivot line. The bar is gone in the final shot.
- **Lighting:** lit (`Sprite-Lit-Default`, like the background), tint (0.8, 0.82, 1) to pull the sheet's cyan toward the painting's blue-violet. Play-mode brightness is close to the painted column. It is still a little more saturated, which reads as "moving water".
- **Sorting:** Default layer, inside a SortingGroup whose sort point is px y 150.5. That is just south of `Occ_WaterfallTop`'s ground point (150), so the animation draws over that painted cut. The player's feet never get north of ~152 beside the column (the column collider stops the player at world y 6.41 = px 162.8), so the player stays in front.
- **Replaced:** the old `Streaks` object (WaterfallStreaks shader) is no longer built (`streaks=False` in all scenes). `SakuraWaterfall.mat`, the shader and `Sakura_WaterfallMask.png` are still generated by SakuraArtSetup but unused.
- **Kept unchanged:** Mist particles, RippleEmitter, Light_Waterfall, `Occ_WaterfallTop`, and the WaterfallColumn collider (blocking probe b4 still stops at y 6.41). The mist and the base ripples sit on the sheet's foam and look fine.

## Underwater caustics

- **Sakura lake:** `Water/LakeCaustics` is one tiled SpriteRenderer (Tiled, Continuous) of 26.04 x 17.35 u over the lake polygon's bounds. Tiles are 128 px = 2.67 u.
  - Material: additive `AmbientAdditive.mat` (unlit `Demo/SpriteAdditive`), alpha 0.2, Ground order -88. That is above the shimmer (-90) and below the drifting petals (-85) and the ripples (-80).
  - Mask: `Water/LakeCausticsMask` is a SpriteMask with `Sakura_LakeMask` (the shimmer's own mask), alpha cutoff 0.2, custom range Ground -89..-88.
  - Why one tiled renderer, not a grid with staggered start frames: the caustic frames are close to seamless at the edges (mean edge alpha difference 26 vs 11 between neighbouring columns). Different frames side by side would have drawn a visible grid. With one renderer the cells continue across tiles.
- **Alpha tuning:** 0.35 at first. The lines dominated and hid the painting, so it was lowered to 0.2. Petals, islands and the reflection stay readable.
- **Shimmer:** kept alongside at its existing intensity 0.1. The caustics give the cell pattern, and the shimmer gives the slow soft highlights that the caustics lack. Together they read better than either alone in the lake shots.
- **Clipping:** the wide shot shows caustics only on open water; there are none on grass, rocks or the islands.
- **Village pond and stream (done):** `Village/Pond/Caustics` (11.1 x 5.1 u) and `Village/Stream/Caustics` (2.1 x 44 u) use the same tiled renderer at alpha 0.2, Ground -90, which is over the water tiles (-100) and under the pier and bridge (-55).
  - Each is clipped by square SpriteMasks on exactly the water-collider rects (custom range Ground -91..-90): the pond's 3 boxes and the stream's 2 boxes. The shore band and the pier notch therefore stay clear.
  - No colliders were added; village reachability is unchanged (29184/29184, pond and stream unreachable).

## Rain

- **`RainWeather`:** builds a grid of `AmbientSpriteLoop` tiles at runtime, sized to the camera view plus a 1 u margin. At ortho 7 that is 8 x 4 = 32 tiles of 4 u covering 32 x 16 u for a 28.4 x 14 u view. Start frames are staggered (`(x*7 + y*13) % 24`). The grid is rebuilt when the ortho size or aspect changes.
- **Placement:** the builders put it on a `Rain` child of the **Main Camera** (local z 10, so world z 0). It follows the camera and its shake. It is drawn in front of the world (Default layer, order 650, above the falling petals at 500) and behind the HUD, which is a screen-space overlay canvas.
- **Look:** unlit (strict tier), tint (0.85, 0.9, 1) at alpha 0.42 (0.5 at first, lowered slightly for readability). Telegraph rings, projectiles, weak points and the portal stay clear in the arena shots.
- **Light:** while it rains, `SceneLighting` multiplies the lit global intensity by 0.85 (arena 0.5 → 0.425, village 0.65 → 0.553, Sakura 0.85 → 0.723).
- **Not done:** no ground splash. It was not trivial with the sheet as is.
- **Where it is on:** Boss Arena **on** (`rainEnabled = true`). Village and Sakura Falls **off** by default (the Rain object is built but inactive).
- **How to toggle:**
  - `SceneLighting.Instance.SetRain(true/false)` at runtime, or the `Rain Enabled` checkbox on the scene's `Lighting` object in play mode.
  - To change a scene's default, change the `on` argument of `AmbientArtSetup.AddRain(setup, lighting, on)` in that scene's builder and rebuild.
  - Activating the `Main Camera/Rain` object directly also works, but skips the light dimming.
- **Time mode:** every ambient loop (waterfall, caustics, rain) runs on unscaled time, like LightFlicker. They keep animating under the travel-menu pause and hit-stop. Set `unscaledTime = false` on `AmbientSpriteLoop` / `RainWeather` to freeze them with the game.

## Builds and counts

- **Builders:** all three ran clean (console empty apart from MCP's own WebSocket notice before the builds), and no scene was dirty afterwards.

| Builder | Log | Change |
|---|---|---|
| Village | `lights=19 shadowLights=5 casters=80 homes=11 npcs=10 portals=2 artSprites=254` | unchanged; +2 AmbientSpriteLoops, +5 SpriteMasks, Rain (inactive) |
| BossArena | `lights=9 shadowLights=4 casters=10 rain=on` | lights/casters unchanged; colliders 11 unchanged; Rain (active) |
| SakuraFalls | `ppu=48 size=34.81x19.60 lights=4 shadowLights=0 casters=2 colliders=15 occluders=7 lakeIslands=4` | unchanged; Streaks removed, +3 AmbientSpriteLoops, +2 SpriteMasks, Rain (inactive) |

- **Compile:** 0 errors, 0 warnings.
- **Build Settings:** unchanged, [Village, BossArena, SakuraFalls, SampleScene].

## Screenshots (play mode, `e:/Demo/Temp/Screenshots`, all viewed)

| File | Size | Shows |
|---|---|---|
| ambient_waterfall_before.jpg | 1280x720 | Before: the old scene with the static painted column and streaks |
| ambient_sakura_waterfall.jpg | 1280x720 | After: the animated falls cover the painted column, foam on the lake, mist, player in front |
| ambient_sakura_lake.jpg | 1280x720 | Player on the water with the ripple and reflection, caustics plus shimmer, petals visible |
| ambient_sakura_lake_wide.jpg | 1600x900 | Whole lake: caustics clipped to the water, none on grass, rock or islands |
| ambient_sakura_rain.jpg | 1280x720 | Sakura with SetRain(true) (through the Main Camera) |
| ambient_arena_rain.jpg | 1280x720 | Arena during the fight: rain over the floor, boss telegraph readable |
| ambient_arena_rain_corner.jpg | 1280x720 | Arena with the camera clamped in the south-west corner: rain still covers the view |
| ambient_village_pond.jpg / ambient_village_stream.jpg | 1280x720 | Pond and stream caustics inside the water, under the pier and bridge |
| ambient_village_rain.jpg | 1280x720 | Village with SetRain(true) (generated, not reviewed in detail) |
| ambient_measure_waterfall.jpg | 570x660 | 3x measure crop of the painted column (10 px grid) |

## Verified (play mode, each a PASS line in the log)

**Import:** 16 / 24 / 24 frames with the documented rects, pivots and ms.

**Sakura Falls:**
- The waterfall animates (falls0 samples 0,2,4,6,9,11) and the caustics animate (1,23,1,3,5,8).
- The two falls halves are on different frames (13/5).
- Streaks are gone, while the mist, ripple emitter and column collider are present.
- The caustics are Tiled, `VisibleInsideMask`, with the `Sakura_LakeMask` mask.

**Rain:**
- Rain is off by default in Sakura and in the Village.
- `SetRain(true)` works in both. The coverage contains the camera view, and the global light is dimmed.
- `SetRain(false)` restores the light.
- In the arena, rain is on by default, parented to the camera, and animating.
- It still covers the view with the camera in the south-west corner, and SetRain(false/true) works there.

**Travel-menu pause:** `timeScale` 0 with no exception. The waterfall (5→12) and the rain (22→4) keep advancing, and closing returns timeScale to 1. Checked in Sakura (with rain on), in the arena and in the Village.

**Village:** the pond caustics animate (20,22,0,3,5,7).

**Frame time** (editor, 3 s averages, sampled within one minute):

| Scene | With | Without |
|---|---|---|
| Sakura | 8.00 ms with everything on (waterfall, caustics, rain) | 7.96 ms with those three off |
| Arena | 7.02 ms with rain on | 7.06 ms with rain off |

The ambient layers cost no measurable time. Editor noise is ±1 ms: the old FX-on/off check in the same session read 8.30 / 6.40 ms.

**Existing Sakura checks (`sakura_play.ps1 -SkipShots`):** all PASS.
- Console is empty; HP 5/5 and TryDamage false.
- Flood fill reached 5386 cells; blocking probes b1-b5 pass, including the waterfall column at y 6.41.
- OnWater 7/7; speed 4.5 / 5.0.
- Pool 38/40 and 20/64, total 104.
- Shrine Keeper dialogue opens.
- The reflection and ripples are visible in `ambient_sakura_lake.jpg`.

**Travel (`sakura_travel.ps1`):** all PASS.
- Village: 10/10 dialogues and 29184/29184 reachable cells.
- Round trips T1-T5 arrive at distance 0.00, with an empty console after every arrival.

**Ultimate (`ultimate_play.ps1`):** 17 PASS lines and no FAIL, covering the village form, refusals, Sakura lake form and travel, and the arena fight/death/restart/same-frame guard. The console was empty in every section.

**No exceptions** in any of the 3 scenes: the console was empty at the end of every session.

## Not verified / known gaps

- Real keyboard input was not used for these checks; the travel pause used `TravelMenuUI.OpenList()`.
- Frame times are editor-only, with no player build.
- Lighting was judged from code-camera play shots, not the Game view.
- Caustic tiles repeat every 2.67 u; at alpha 0.2 the repetition is visible on close inspection.
- Rain has no ground splash.
- With the camera aspect forced to 16:9 for the shots, the rain grid rebuilds for that aspect. In the Game view it rebuilds to the Game view's aspect.
- `SakuraWaterfall.mat` / `Sakura_WaterfallMask.png` are still generated but unused (left in place to avoid touching SakuraArtSetup).
