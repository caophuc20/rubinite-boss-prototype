# Verification: village task

## FEAT-001: shared refactor (arena behaviour unchanged)

Driven through MCP for Unity 3.4.16 (HTTP 127.0.0.1:8080) with `e:/Demo/.agents/tools/mcp.ps1` and `e:/Demo/.agents/tools/feat001_play_tests.ps1`.

1. **Compile:** `refresh_unity` (if_dirty, compile requested); `isCompiling`/`isUpdating` false; `read_console` error+warning returned **0 entries** after each compile and at the end.
2. **Tools/Build Boss Arena:** logged `[BossArenaBuilder] Built Assets/Scenes/BossArena.unity and updated Build Settings ([Village, BossArena, SampleScene], existing scenes only).`, no errors, scene not dirty. The Boss has a `BossFocusTarget` (health, weak points, 4 marks) and 4 `WeakPoint`s; `GameHUD.bossBarRoot` = `BossBar`; `GameManager.mode` = `BossArena`. Build Settings = `[BossArena, SampleScene]` (Village not built yet).
3. **Play mode:**
   - Player 30.6 units from the boss: `FocusSystem.CurrentTarget` is the boss.
   - `AddObservation(1)` exposed 1 weak point; `Shatter()` took `BossHealth` from 100 to 85.
   - A real `PlayerStrike` lunge into the boss: 85 to 84.75 (token 0.25).
   - `InputGate.Acquire` made `CanAct` false; `Release` restored it.
   - `TimeController.SetPaused(true)` held `Time.timeScale` at 0 across about 700 frames; `SetPaused(false)` returned it to 1.
   - From `GameState.Lost`, a simulated R press (Game view focused) reloaded the arena into `Playing` with 5/5 HP.
   - Damage to 45 set `IsPhase2`.
   - Console: 0 errors.
4. **Unverified (re-test later; repeated in FEAT-002 acceptance):**
   - Phase 2 + `AddObservation(1)` exposes **2** weak points.
   - `TakeDamage(999)` reaches **VICTORY**.

   The user was working in the editor and toggling Play (the stack trace shows `PlayModeButtons.OnPlayButtonValueChanged`), so these two steps ran after play mode had exited.
5. No screenshots were taken; `Assets/Screenshots` never existed.

User decisions applied in FEAT-001:
- `SceneBuilderCommon.UpdateBuildSettings()` writes `[Village, BossArena, SampleScene]` (existing files only).
- Village mode sets `PlayerHealth.Invulnerable`; there is no respawn flow.

## FEAT-002: interaction, dialogue, travel, banner + arena portal

Driven through MCP for Unity 3.4.16 with `e:/Demo/.agents/tools/feat002_play_tests.ps1` (log `Temp/mcp_log2.txt`). Screenshots are in `e:/Demo/Temp/Screenshots` (`feat002_banner-3.png`, `feat002_travel_menu-3.png`, `feat002_victory-3.png`).

1. **Compile:** `refresh_unity` and the compile request finished, `read_console` error+warning returned **0 entries** after each compile and at the end.
2. **Tools/Build Boss Arena:** the success log appeared with no errors and the scene was not dirty afterwards. The hierarchy has Portal, SpawnPoints (Default (0,-5), FromVillage (0,-6.8)), InteractPrompt, HUD/MapBanner, HUD/DialoguePanel, HUD/TravelMenu, and Flash is the last HUD child. The HUD hint equals `SceneBuilderCommon.ControlsHint` ("... J Strike · E Interact · M Map"). Build Settings = `[BossArena, SampleScene]` because Village.unity does not exist yet.
3. **Play mode:**
   - On entry the banner shows "Scarlet Arena" (alpha 0.75, then 0.98).
   - With the player at (0,-7.5), `PlayerInteractor.Current` is the portal and the prompt reads "[E] Travel".
   - `TryInteract()` during the fight (Playing, boss Idle) opens the travel list directly. There is no confirm view and no warning line. While it is open, `InputGate.IsBlocked` and `TimeController.IsPaused` are true and `Time.timeScale` stays 0. `Close()` brings back timeScale 1 and `CanAct`.
   - The list shows "Scarlet Arena (Boss) (you are here)" and a greyed "Village of Ashvale" (not loadable yet). `Confirm()` does nothing.
   - Real keys (queued Input System events, Game view focused): M opens the list, Esc closes it, M opens it again, M closes it.
   - After 2 damage (HP 3), `TravelService.Travel("BossArena","FromVillage")` fades, reloads the arena and places the player at (0,-6.80) with HP 5/5. The banner shows again, the fader ends at alpha 0 and input is unblocked.
   - The boss fight keeps running (states Recover, Idle, Telegraph, Execute, ...).
   - Items carried over from FEAT-001 are now verified: in phase 2, `AddObservation(1)` exposes **2** weak points, and `TakeDamage(999)` reaches **VICTORY** with the end panel.
   - Console: 0 errors/warnings. Play mode was stopped.
4. **Fix made during verification:** the map banner was invisible on the first Play because the load hitch used up its unscaled timer. It now advances with a per-frame step capped at 0.05 s.
5. **Not tested in FEAT-002:** dialogue (no NPCs in the arena), travelling to the Village, and the Village portal. These are FEAT-003 checks.

## FEAT-003: dummy art, dojo, Village scene

Driven through MCP for Unity 3.4.16 with `e:/Demo/.agents/tools/feat003_play_tests.ps1` and `feat003_play_tests2.ps1` (log `Temp/mcp_log3.txt`). Screenshots are in `e:/Demo/Temp/Screenshots` (`feat003_plaza.png`, `feat003_ysort_behind2.png`, `feat003_ysort_front.png`, `feat003_dummy_weakpoints.png`, `feat003_dojo_damage_number.png`, `feat003_travel_menu.png`).

1. **Compile and menus:** `read_console` error+warning returned 0 entries after the compile, after each menu and after every play session (only MCP's own WebSocket notice appeared once).
   - `Tools/Training Dummy/Rebuild Import and Animations` logged `pivot=(39,4) PPU=26 sheetsReimported=3 Idle:1 (0.125s, loop) Hit:7 (0.5s) Breaking:9 (0.75s)`. A second run reimported 0 sheets.
   - `Tools/Build Village` logged `[VillageBuilder] Built Assets/Scenes/Village.unity (Build Settings index 0).`, then `Tools/Build Boss Arena` logged its success line. Neither scene was dirty afterwards.
   - Build Settings = `[Village, BossArena, SampleScene]`, all enabled.
2. **Dummy import:** IDLE 1, HIT 7, BREAKING 9 sprites; PPU 26, Point, Uncompressed RGBA32, no mipmaps, Clamp; every rect 80x48 with pivot (39,4) px. Clips: Idle 1 frame loop, Hit 0.5 s once, Breaking 0.75 s once. `Dummy.controller` has Idle (default), Hit, Breaking, no parameters, no transitions. No file in `Assets/Art/Boss` changed.
3. **Hierarchy:** 4 buildings with world-space signs, 6 NPCs with `DialogueInteractable`, 30 trees, 12 rocks, the dummy with 2 weak points, the readout board, the portal, spawn points `Default` (0,-3) and `FromArena` (0,-15.5), and a HUD with no boss bar or end panel. `GameManager.mode` = Village; the camera has no boss, look-ahead 1.
4. **Village play:**
   - The banner reads "Village of Ashvale".
   - `TryDamage(5)` returns false and HP stays 5/5 (the player cannot die).
   - The camera stays inside its bounds at both map corners.
   - The player is drawn partly behind the Blacksmith when above its base and in front of it when below.
5. **NPCs:** for all 6, `PlayerInteractor.Current` is the NPC, the prompt reads "[E] Talk", and `TryInteract()` opens the dialogue with the right name while `CanAct` is false. Brann shows the FORGE menu and Mira the SHOP menu, each with its "coming soon" footer. Real keys at Brann: E opens, E advances, Esc closes.
6. **Dummy:**
   - Focus targets the dummy and `AddObservation(1)` exposes 1 weak point. Both weak-point cores sit on the art (close-up screenshot).
   - Shatter: readout "Last: 15 (WEAK)", Hits 1, and a "WEAK POINT 15" damage number appears.
   - A token hit takes the total to 15.25 and plays Hit, then Idle. A real `PlayerStrike` lunge adds 0.25 more (DPS 3.10 = window sum / 5).
   - At 100 damage the dummy plays Breaking and `CanBeStruck` is false. It is back to Idle about 2.75 s later (game time) with its damage reset.
   - E on the board ("[E] Reset stats") zeroes the readout. It also resets by itself 6 s after the last hit.
7. **Travel round trip:**
   - Village, M, Scarlet Arena: player lands at (0,-6.80) with HP 5/5.
   - After taking 2 damage in the arena, the arena portal takes the player back to the Village at (0,-15.50) with HP 5/5.
   - Mid fight, M plus Confirm travels at once with no confirm step or warning, back to (0,-15.50) with HP 5/5.
   - Real M opens the list (paused) and real Esc closes it.

**License (Training Dummy 2D Pixel Art, `License.txt`):** the asset may be used in any personal or commercial game. It must not be resold or redistributed as a game asset on its own, only as part of a project. Credit is not required but is appreciated. It may be modified. It may not be turned into an NFT.

**Choices and limits:**
- The forge glow is static.
- NPCs have small name labels.
- The token "0.25" is hard to read during the 0.08 s white flash.
- Keyboard checks use queued Input System events. All other checks call the same methods the keys call.

## Integration: whole checklist on both scenes (fixer, iteration 1)

Driven through MCP for Unity 3.4.16 with `e:/Demo/.agents/tools/integ_editor.ps1`, `integ_play.ps1` and `integ_play2.ps1` (log `e:/Demo/Temp/mcp_log_integ.txt`). Screenshots are in `e:/Demo/Temp/Screenshots`: `integ_village_entry.png`, `integ_arena_arrival.png`, `integ_arena_you_died.png`, `integ_arena_victory_travel.png`, `integ_dojo_after_round_trip.png`. `Assets/Screenshots` and `Assets/Screenshots.meta` were deleted afterwards and the asset database refreshed.

The editor was in play mode when this step started (Village, player idle at (0,-15.5), Unity unfocused for 10+ s). I stopped it before running the checks.

No cross-FEAT seam needed a code change. Every check below passed on the first run except the portal step of the arena-direct session (see item 7).

| # | Checklist item | Result and evidence |
|---|---|---|
| 1 | Compile clean | `refresh_unity` (if_dirty, compile requested), isCompiling/isUpdating false, `read_console` error+warning = **0 entries** after the compile, after the menus, after each play session and at the end. |
| 2 | Builders and Build Settings | `Tools/Training Dummy/Rebuild Import and Animations`: `pivot=(39,4) PPU=26 sheetsReimported=0 Idle:1 (0.125s, loop) Hit:7 (0.5s) Breaking:9 (0.75s)`. `Tools/Build Village`: `[VillageBuilder] Built Assets/Scenes/Village.unity (Build Settings index 0).` `Tools/Build Boss Arena`: its usual success line. Neither scene was dirty afterwards. Build Settings = `[Village, BossArena, SampleScene]`, all enabled. The plan's checklist says `[BossArena, Village, SampleScene]`; the user decision (game starts in the Village) overrides it. |
| 3 | Village hierarchy | GameManager mode Village, SceneEntry title "Village of Ashvale", camera `boss` null, lookAhead 1, bounds (-31,-21,62,43). Buildings VillageHead (0,10), Blacksmith (-17,4), Shop (17,4), Dojo (-16,-10.5). Six NPCs: Elder Hollis, Brann the Smith [FORGE], Mira the Merchant [SHOP], Master Ren, Farmer Tomo, Little Mei. Dummy at (-16,-13.5) with 2 weak points, readout board, portal to BossArena/FromVillage at (0,-17.5), spawns Default (0,-3) and FromArena (0,-15.5). HUD has no boss bar and no end panel. Grass covers 60 x 40. |
| 4 | Village play | Started in the Village (build index 0) at Default (0,-3). The banner reads "Village of Ashvale" and the HUD shows "FOCUS  (no target)" away from the dojo (`integ_village_entry.png`). Camera clamping and Y-sort were verified in FEAT-003 and not repeated. |
| 5 | Interaction | Each NPC was checked in FEAT-003. New cross-panel checks with real keys: with Brann's dialogue open, M does **not** open the travel menu and does not pause, and Esc then closes only the dialogue. With the travel menu opened by M next to Brann, E travels and does **not** start Brann's dialogue. |
| 6 | Dummy after a round trip | After Village → arena → Village, `FocusTargets.All` holds exactly 1 target (the dummy), and `AddObservation(1)` exposes 1 weak point. Shatter gives readout "Last: 15 (WEAK), Total 15, Hits 1, DPS 3.00" (`integ_dojo_after_round_trip.png`). The rest of the dummy behaviour was verified in FEAT-003. |
| 7 | Travel | Village M (real) → E (real) → arena at (0,-6.80), HP 5/5, banner "Scarlet Arena". Arena victory screen, M (real) → Village preselected → Enter (real) → Village at (0,-15.50), HP 5/5, invulnerable again (`integ_arena_victory_travel.png`). Village portal → `TryInteract` → list with Scarlet Arena preselected → arena at (0,-6.80). Arena played directly: the list shows Village selectable. The arena portal took the player to the Village at (0,-15.50) with HP 5/5. In the first arena-direct run the boss hit the test player (HP 3) and pushed it off the portal before `TryInteract`. That was a test artefact; the rerun with the player invulnerable passed. |
| 8 | No village death; R | Village `TryDamage(5)` returns false, HP 5/5, state Playing. Real R in the village does nothing (no reload; `timeSinceLevelLoad` kept growing). In the arena: 5 hits → `Lost`, "YOU DIED" panel (`integ_arena_you_died.png`). Real R reloads the arena into Playing with the player at Default (0,-5), HP 5/5, boss 100. |
| 9 | Controls hint | Both scenes' `HUD/ControlsHint` equals `SceneBuilderCommon.ControlsHint` ("... J Strike  ·  E Interact  ·  M Map"). |
| 10 | Arena regression | Boss states cycled Idle, Telegraph, Execute, Recover, Recover, Idle, Telegraph, Telegraph. Focus targets the boss from the FromVillage spawn 7.9 units away; FEAT-001 checked 30.6 units. `AddObservation(1)` exposes 1 weak point and Shatter takes the boss from 100 to 85. A real `PlayerStrike` lunge takes it from 85 to 84.75 (token 0.25). Phase 2 (HP 45, after the transition) exposes **2**. `TakeDamage(999)` reaches VICTORY. |

Registry and state checks after every scene change: `FocusTargets.All` = 1 in each scene (the boss only in the arena, the dummy only in the village). `Interactable.All` = 1 in the arena and 8 in the village (6 NPCs, board, portal). There are 2 spawn points per scene and at most 1 `TravelFader`. InputGate is clear, `Time.timeScale` is 1 and nothing is paused. The arena after an R restart shows the same counts.

## Key decisions

- **Start scene and build order.** The game starts in the Village. Build Settings are `[Village (0), BossArena (1), SampleScene (2)]`, written by `SceneBuilderCommon.UpdateBuildSettings()`. Both scenes still play when opened directly.
  - The fixer brief said "BossArena stays index 0". That wording predates the user decision recorded in `village-plan.md` decision 1, so the user decision was kept.
- **Arena travel rule.** M works at any time, including mid boss fight and on the end screen. The menu pauses the game while it is open. Choosing a destination travels at once, with no confirm step and no warning line. Portals open the same menu.
  - The fixer brief said "confirm + pause + warning line". The user decision in plan decision 2 overrides it, and FEAT-002 implemented the user's version. I did not change the behaviour.
- **Targets.** Strikes go through `IStrikeTarget` (`BossHealth`, `TrainingDummy`). Focus goes through `IFocusTarget` (`BossFocusTarget`, `TrainingDummy`), with the `FocusTargets` registry. The boss's observe range is infinite, so arena focus works at any distance.
- **Dummy art.** PPU 26 (the dummy is 1.5 units tall), Point filter, pivot (39,4) px.
- **No death in the village.** In Village mode `PlayerHealth.Invulnerable` is set, so there is no respawn flow.
- **Input and pause.** `InputGate` blocks player actions while a panel is open. `TimeController.SetPaused` is the only pause, and it is used by the travel menu only.

## Unverified

- No human keyboard play-test. Keys were queued as Input System events with the Game view focused, or the same methods were called directly.
- Village camera clamping, Y-sort and the per-NPC dialogue were checked in FEAT-003 only, not re-run here.
- A standalone player build was not made. The build index 0 = Village was checked through Build Settings and `buildIndex` in play mode.
- On the arena end screen the travel menu box is drawn over the end panel, so "VICTORY / Press R to restart" shows faintly behind the rows. The rows stay readable. I left this as is because changing panel opacity or order changes what the player sees.

## Future work

- Currency and inventory, shop purchases and blacksmith upgrades (the menus show "coming soon" footers).
- Saving player state (HP, upgrades) across scene loads. Today every load rebuilds the player with full HP.
- Enemies or hazards in the village, if the village should ever allow damage.
