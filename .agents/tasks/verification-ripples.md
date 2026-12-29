# Water surface ripples: verification

User request: "update water surface ripples with the new folder". The procedural ellipse ring under the player is
replaced by the pixel-art animation in `Assets/Art/water-surface-ripples/`. Nothing was committed.

## Files changed

- `Assets/Scripts/Editor/AmbientArtSetup.cs`: the ambient importer also covers `Assets/Art/water-surface-ripples/`.
  The new members are `Ripples`, `ArtDir` and `EffectDir()`. The sheet is in `Effects`, so `Tools/Ambient/Reimport Sheets` and the postprocessor include it.
- `Assets/Scripts/Water/WaterFxPool.cs`: new fields `rippleFrames`, `rippleFrameMs` and `animFadeStart`, and new members `RippleAnimLength` and `SpawnRing()`.
- `Assets/Scripts/Water/WaterWalker.cs`: new spawn rates and scales, plus `stepRippleStartScale` and `stepRippleEndScale`.
- `Assets/Scripts/Water/WaterRippleEmitter.cs`: new scale, alpha and colour defaults.
- `Assets/Scripts/Editor/SakuraFallsBuilder.cs`: `BuildWaterFx` loads the clip into the pool and falls back to the generated ring if the sheet is missing.
- Generated: the PNG `.meta` of the sheet and the rebuilt `Assets/Scenes/SakuraFalls.unity`, `Village.unity` and `BossArena.unity`.
- New helpers: `.agents/tools/ripples_play.ps1` and `.agents/tools/ripples_travel.ps1`.
- The source files `sprite-sheet.png`, `manifest.json`, `recipe.json` and `IMPORTING.md` were not modified.

## Import

| Setting | Value |
|---|---|
| Frames | 16, named `water-surface-ripples_00..15`, 56x36 px each, from the manifest rects (top-down y converted to Unity's bottom-up) |
| Pivot | Manifest canvas pivot (28,19) from the top-left. Unity reports `sprite.pivot` = (28,17) px from the bottom-left, which is the same point |
| Duration | 75 ms per frame, read from the manifest |
| Importer | Sprite Multiple, Point filter, uncompressed, no mipmaps, clamp, alpha is transparency, Full Rect mesh, no extrude |
| PPU | 32 |

`EnsureAll` logged: `changed=1 waterfall=16f/75ms rain=24f/60ms underwater-caustics=24f/80ms water-surface-ripples=16f/75ms`.

**PPU 32:** one frame is 1.75 x 1.13 u, and the visible ring (about 40 px) is 1.25 u wide at scale 1. One sheet pixel is 1.5 times a Sakura background pixel (the background is at PPU 48). At PPU 48 the ring would be 0.83 u, which is smaller than the 1.33 u character.

## Once vs loop

I viewed the sheet at 3x on dark blue. The 16 frames show one steady ring that wobbles and loops seamlessly. They do not show a ring growing from a point.

Each pooled ripple therefore plays the 16 frames **once** (1.2 s), then returns to the pool. On top of the animation:
- A gentle grow (ease-out) gives the sense of spreading: 1.15x to 1.35x for the walking and standing ripples.
- Alpha fades in over the first 8 % of the pass, holds, then fades linearly from 50 % of the pass (`animFadeStart` 0.5).

The old full-life linear fade made the pixel ring look washed out in the first screenshot, so it isn't used for animated ripples. The `life` arguments are now only used by the static-ring fallback.

**Colour:** white tint (the sheet is already blue), unlit (`Sprite-Unlit-Default`, the pool's existing material). The sheet's tier is "lit", but unlit reads clearly on the dark blue lake under the scene's lighting (global light 0.85, tint (1, 0.95, 0.97)). Sorting is unchanged: Ground layer, order -80, above the water and below the player.

## Spawn parameters

| | Before | After |
|---|---|---|
| Moving interval, slow to full speed | 0.35 s to 0.12 s | **0.5 s to 0.28 s** |
| Standing interval | 0.9 s | 0.9 s |
| Life | 1.1 s | 1.2 s (one pass of the frames) |
| Scale | 0.5x to 1.6x | 1.15x to 1.35x (ring about 1.45 u to 1.7 u wide) |
| Alpha | 0.45, tint (0.85, 0.95, 1) | 0.75, white |
| Step ripple (every 0.6 u) | 0.2x to 0.7x, alpha 0.36 | 0.7x to 0.85x, alpha 0.45 |
| Dodge, jump, landing, strike splash | start 0.5x to `rippleEndScale` x 1.0-1.5 | start 1.15x to 1.35x x 1.0-1.5 (up to about 2.5 u for a dodge), same code |
| Pool | 40 ripples + 64 droplets | unchanged |

**Why the moving rate was lowered:** at the old 0.12 s with 1.2 s ripples, the walking screenshot showed one continuous streak behind the player. At 0.28 s it shows separate rings.

## Where the new sprite is used

| Ripple source | Sprite |
|---|---|
| WaterWalker: moving, standing and step ripples | Animated sheet |
| Dodge start/end, jump start/landing and strike splash ripples (`Splash()` → `SpawnRipple`) | Animated sheet |
| Waterfall-base `WaterRippleEmitter` | Animated sheet (scale 0.9x to 1.4x, alpha 0.55, every 0.4 s, jitter 0.5) |
| Droplet landing rings | Unchanged: the generated `Sakura_Ripple` ring via the new `SpawnRing`. The droplets are also unchanged |
| Fallback when the sheet is missing | `rippleFrames` stays empty, the builder logs a warning, and every ripple uses `Sakura_Ripple` as before |

Only Sakura Falls has a `WaterFxPool`. The Village and Boss Arena have no ripple pool.

## Rebuild

I rebuilt BossArena, Village and SakuraFalls with all three builders, then rebuilt SakuraFalls again after retuning. The builders logged `Built ...` for each scene. The console showed 0 errors and 0 warnings after compiling and after building.

**Scene(s) Have Been Modified dialog:** on the first build, Unity showed this dialog because SakuraFalls.unity had unsaved editor changes from before this task. On the user's instruction, those unsaved changes were to be discarded ("Don't Save"), with no backup. The dialog had already closed when I came to answer it, and I did not see which button was used. The rebuild then replaced SakuraFalls.unity in any case, so any unsaved editor changes in it were discarded. No backup exists.

## Verified (play mode, Sakura Falls unless noted)

Log: `e:/Demo/Temp/mcp_log_ripples.txt`. The table shows the second run, after retuning.

| Check | Result |
|---|---|
| Compile | 0 errors, 0 warnings |
| Import | 16 frames, pivot (28,19), 75 ms |
| Animation advances, then returns to the pool | PASS. An instance at the feet stepped f04 → f07 → f10/f14, then was reused for a new f00-f03 ripple |
| Standing spawn rate | PASS. A young ripple (frames 0-2) was at the feet in 12 of 45 polls 200 ms apart, which matches the 0.9 s interval. 4-5 ripples were active at once |
| Pool bounded over a 30 s lake walk with dodges | PASS. Max 37/40 active (40/40 before retuning, the oldest recycled), TotalInstantiated = children = 104 |
| No ripples on grass | PASS. `OnWater=False`, 0 ripples within 3 u after walking on the bank |
| Waterfall-base ripples use the new sprite | PASS. 3 emitter ripples, all `water-surface-ripples_*` |
| Reflection on water | PASS. Active, sprite `Idle_9`, alpha 0.32 |
| Caustics toggle | PASS. Off → 0 active, on → 1/1 |
| Ultimate on the lake | PASS. State Active, OnWater, 17 trail sparks and 18 animated ripples while moving, speed 5.625 |
| Travel round trip | PASS. Sakura → Village → BossArena → Sakura, 0 console entries after each arrival, animated ripples at the feet again on return (TotalInstantiated 104) |
| Exceptions | 0 errors and 0 warnings in all 3 scenes during the travel run, and in Sakura during the ripple runs |

## Screenshots

In-game camera, play mode, 1280x720 JPEG, in `e:/Demo/Temp/Screenshots/`.

| File | Shows |
|---|---|
| `ripples_lake_idle.jpg` (109 KB) | Player standing on the lake: one pixel ring around the feet, about 1.6 u wide, reflection below |
| `ripples_lake_move.jpg` (107 KB) | Walking right: separate rings trailing behind, step droplets, reflection |
| `ripples_waterfall.jpg` (153 KB) | Waterfall base: emitter ripples under the foam and the player's ripple at the right |

## Not verified

- `ultimate_play.ps1` and `sakura_travel.ps1` didn't complete. In both, play mode exited on its own after about 50-60 s, before the Sakura and Arena phases. In `ultimate_play.ps1` it happened after the `ult_hud_bar` Game-view screenshot step, which was "NOT WRITTEN". In `sakura_travel.ps1` it happened after the 40 s reachability flood fill.
- Before play exited, the Village ultimate phases (a)-(e) passed with 0 console entries. One run logged an MCP WebSocket warning.
- The Sakura lake ultimate and the travel round trip were covered instead by the shorter `ripples_travel.ps1` above. The rest of those two scripts (Village dialogues, Arena fight and restart) wasn't rerun and isn't related to this change.
- The jump-landing and strike splash ripples weren't checked separately. They use the same `SpawnRipple` path as the dodge splash, which was covered in the 30 s walk.
- Screenshots were taken with the scene's default lighting. I didn't make a separately dimmed evening variant.
