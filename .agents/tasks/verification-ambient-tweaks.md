# Verification: ambient tweaks (village-only rain, slower and sparser caustics and rain)

User request: "fix rain in village only and can you reduce the frequency of Underwater caustics and rain".
Spec: `admin-plan.md`, "Ambient tweaks" (step 6). Run on 2026-12-29 (07:28-07:40) in the open Unity 6000.3.2f1 editor over MCP (127.0.0.1:8080). Nothing was committed, pushed, staged or reverted. Raw log: `e:/Demo/Temp/mcp_log_ambient_tweaks.txt`.

## What changed

- `Assets/Scripts/VFX/AmbientSpriteLoop.cs`: new serialized `playbackSpeed` (default 1). The frame timer advances by `dt * 1000 * playbackSpeed`, so 0.55 makes each manifest frame last 1/0.55 = 1.82x as long. The waterfall keeps 1.
- `Assets/Scripts/VFX/RainWeather.cs`: new `playbackSpeed` (0.55) passed to every tile, and `tileScale` (1.4). Each tile is scaled by `tileScale` and the grid spacing uses the scaled tile size.
- `Assets/Scripts/Editor/AmbientArtSetup.cs`: new constants `CausticsScale = 1.8`, `CausticsPlaybackSpeed = 0.55`, `RainPlaybackSpeed = 0.55`, `RainTileScale = 1.4` and `RainAlpha = 0.36`.
  - `AddCaustics` gains an optional `scale` parameter (default `CausticsScale`). It sets the localScale to `scale` and `sr.size = rect.size / scale`, so the drawn area is unchanged and only the pattern gets bigger. It also sets the loop's playbackSpeed.
  - `AddRain` sets alpha, playbackSpeed and tileScale on the rain layer.
- `VillageBuilder.cs`: `AddRain(setup, lighting, true)`. `BossArenaBuilder.cs`: `AddRain(..., false)`. `SakuraFallsBuilder.cs`: still `false` (comments only). The `SceneLighting.rainEnabled` tooltip now says the Village is on and the others are off.
- The manifests were not edited. `SceneLighting` logic is unchanged: it already removes the 0.85 dim when rain is off.
- Rebuilt with the `Tools/Build Village`, `Tools/Build Boss Arena` and `Tools/Build Sakura Falls` menus (MCP `execute_menu_item`). Each logged its usual summary with no warnings or errors. The arena log now ends with `rain=off`, and no scene was dirty afterwards.
- New tool scripts: `.agents/tools/ambient_tweaks_editor.ps1` (compile, the 3 builds, scene facts) and `.agents/tools/ambient_tweaks_play.ps1` (play checks and screenshots).
- `verification-admin.md`: the "Ambient tweaks not implemented" note now points here.

## Before / after

| Item | Before | After |
|---|---|---|
| Rain default | Arena on; Village and Sakura off | **Village on**; Arena and Sakura off (available through SetRain and the admin Rain toggle) |
| Global light (rain default) | Arena 0.425 (0.5 x 0.85); Village 0.65 | Arena **0.500** (no dim); Village **0.553** (0.65 x 0.85); Sakura 0.85 |
| Caustics playback | 80 ms/frame, 12.5 fps | playbackSpeed 0.55: 145 ms/frame, 6.9 fps (measured 6.71-6.78) |
| Caustics repeat | 128 px = 2.67 u | x1.8 = **4.80 u** (Sakura lake, village pond and stream) |
| Caustics drawn area / alpha | lake 26.04 x 17.35, pond 11.1 x 5.1, stream 2.1 x 44; alpha 0.2 | unchanged (same masks, same alpha) |
| Rain playback | 60 ms/frame, 16.7 fps | playbackSpeed 0.55: 109 ms/frame, 9.2 fps (measured 9.07-9.39) |
| Rain tile | 4.0 u | **5.6 u** (x1.4), so 1/1.96 = 0.51x the drops per area |
| Rain alpha | 0.42 | **0.36** |
| Rain tiles at ortho 7 (28.4 x 14 view) | 8 x 4 = 32 | 6 x 3 = **18** |
| Waterfall | 75 ms/frame | unchanged (playbackSpeed 1, measured ratio 1.02) |

## Test results

Compile: 0 errors and 0 warnings. The only console line was MCP's own `[WebSocket] ... not initialised` notice during the reload. The console was also empty at the end of the session.

Scene facts (edit mode, after the builds):
- Village: rainEnabled True, Rain active. Pond and stream caustics have speed 0.55, scale 1.8 and a 4.80 u tile, and still draw over 11.10 x 5.10 and 2.10 x 44.00.
- Arena and Sakura: rainEnabled False and Rain inactive. Rain speed 0.55, tileScale 1.4, alpha 0.36.
- Sakura LakeCaustics: speed 0.55, scale 1.8, 4.80 u tile, drawn over 26.04 x 17.35. Falls_0 and Falls_1 have speed 1.

Play mode (`ambient_tweaks_play.ps1`, one session per scene, every line PASS):

| Check | Village | Boss Arena | Sakura Falls |
|---|---|---|---|
| Default | rainEnabled True, active, global 0.553 | False, inactive, global **0.500** | False, inactive, global 0.850 |
| Admin Rain toggle (`Open`, WORLD tab, `SelectRow("Rain")`, `Activate`) | ON→[OFF] (global 0.650), then [ON] (0.553) | OFF→[ON] (0.425), then [OFF] (0.500) | OFF→[ON] (0.723), then [OFF] (0.850) |
| Rain while on | 18 tiles, 5.60 u, alpha 0.36, covers the view | same | same |
| Rain rate, shipped / speed 1 | 9.07 / 16.72 fps, **0.542** | 9.32 / 16.57, **0.562** | 9.39 / 16.65, **0.564** |
| Caustics rate, shipped / speed 1 | pond 6.78 / 12.38, **0.548** | (no caustics) | lake 6.71 / 12.40, **0.541** |
| Waterfall rate | | | 13.45 / 13.14, 1.02 (unchanged) |
| Console (errors and warnings) at end | 0 | 0 | 0 |

How the rates were measured: one tile's `CurrentFrame` was sampled 8 times about 0.37 s apart against `Time.unscaledTime` (about 3 s in total). The "speed 1" figure comes from setting `playbackSpeed = 1` on the same loop for one measurement, then restoring it. My first run used `realtimeSinceStartup` and read about 0.77x. The editor idles between MCP calls, and its unscaled clock then catches up in one burst, so I added a warm-up sample and switched to `unscaledTime`. A direct check confirmed the loop itself was right: 5 frames in 0.73 s, which is 6.85 fps.

## Screenshots (play mode, `e:/Demo/Temp/Screenshots`, 1280x720 JPEG, all viewed)

| File | Shows |
|---|---|
| `tweaks_village_rain.jpg` | Village with the new rain at the evening light (0.553 global, warm tint). The paths, NPC name labels, the player, lanterns and houses all read clearly. The streaks are sparser and fainter than before. |
| `tweaks_village_rain_before.jpg` | Same frame with the old look (tile 4 u, alpha 0.42), for comparison: about twice as many streaks. |
| `tweaks_village_pond.jpg` | Pond caustics with the bigger cells. They stay inside the water, under the pier and boats. |
| `tweaks_sakura_lake.jpg` | Sakura lake with the bigger cells, plus the shimmer, petals and player reflection. |
| `tweaks_sakura_lake_wide.jpg` (1600x900) | The whole lake (generated, not reviewed in detail). |
| `tweaks_arena_no_rain.jpg` | The arena with no rain at the default brightness. |

Tuning: I kept the spec values. In the shots, the caustic cells are about 1.8x larger and the pattern no longer reads as a fine grid. The rain is clearly lighter but still visible as rain over the village. I saw no reason to change alpha or scale further, and alternate-tile skipping was not needed.

`Assets/Screenshots` was not created.

## Not verified / notes

- Lighting was judged from code-camera shots in the editor, not from a player build or the Game view.
- The rate figures are editor measurements over about 3 s, so they carry ±0.02 noise on the ratio.
- The admin Rain toggle was driven through the panel's public API (`Open` / `SetTab` / `SelectRow` / `Activate`), not real key presses. The F1 key path itself was checked in `verification-admin.md`.
- Rain still runs on unscaled time and still has no ground splash (unchanged).
- Changing `tileScale` at runtime takes effect on the next `RainWeather.Rebuild()`, which happens on enable or on a camera size or aspect change.
- The earlier full regression scripts (`admin_play.ps1`, `sakura_play.ps1`, `ultimate_play.ps1`) were not re-run. Only the ambient and admin-rain checks above were run.
