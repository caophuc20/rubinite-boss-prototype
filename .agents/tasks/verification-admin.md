# Verification: Admin / Debug Control Panel (F1)

First iteration (no `admin-review.json` existed). Work is in `e:/Demo` on main, uncommitted. Nothing was committed or pushed.

## Files

New:
- `Assets/Scripts/Core/AdminCheats.cs`: static cheat settings. Every getter is gated by `AdminPanel.Enabled`. `ResetAll()` restores the defaults. A `SubsystemRegistration` reset runs on play start or launch. A `sceneLoaded` handler clears Noclip.
- `Assets/Scripts/UI/AdminPanel.cs`: the panel. It owns `AdminPanel.Enabled`, the code-defined InputActions and the rows/tabs data, and applies noclip.
- `Assets/Scripts/UI/AdminDebugOverlay.cs`: the FPS line, the position/state readout and the collider outlines (pooled LineRenderers built from `Collider2D.GetShapes`).
- `.agents/tools/admin_play.ps1`: the play-mode verification script.

Modified. These are small hooks, and every default is unchanged:
- `Player/PlayerHealth.cs`: `TryDamage` early-out now also checks `AdminCheats.GodMode`.
- `Player/PlayerStamina.cs`: `TryConsumeDodge` returns true without spending when `InfiniteStamina` is on.
- `Player/PlayerMana.cs`: `TrySpend` returns true without spending when `InfiniteMana` is on. The amount must still be affordable.
- `Player/PlayerController.cs`: normal move speed is multiplied by `AdminCheats.MoveSpeedMultiplier`. The dash is not affected.
- `Player/PlayerStrike.cs`: weak-point and token damage are multiplied by `AdminCheats.DamageMultiplier`.
- `Player/PlayerUltimate.cs`: new `FormDuration` property (the admin override, or the serialized `formDuration`). It is used for the Active phase length and `FormRemaining01`.
- `Core/TimeController.cs`: `CurrentTarget()` and `SlowMo` multiply their non-zero targets by `AdminCheats.TimeScale`. Pause and hit-stop stay 0.
- `Boss/BossHealth.cs`: new `AdminSetHealth01(float)`. It fires OnChanged, fires OnPhase2 once at or below the threshold, and fires OnDied at 0, which is the normal victory path. It is a no-op when the boss is dead or the round is over.
- `Boss/BossController.cs`: new `Frozen` property (reads `AdminCheats.FreezeBoss`) and `HoldFrozen()`. The brain holds in Idle at the top of the loop and inside the idle loop. `FixedUpdate` zeroes the velocity when frozen and not charging.
- `Items/Inventory.cs`: new `Clear()`.
- `Editor/SceneBuilderCommon.cs`: `BuildAdminPanel` and `BuildAdminOverlay` are called in `BuildCommonHUD` after the inventory, so all 3 scenes get them. `HudRefs.admin` and `HudRefs.adminOverlay` were added. `ControlsHint` now ends with `  F1 Admin`.
- `README.md`: F1 row in the controls table, plus a new "Admin panel" section.
- Scenes rebuilt with the 3 builders: `Village.unity`, `BossArena.unity`, `SakuraFalls.unity`.

Not touched: `Library/`, `SampleScene.unity`, `InputSystem_Actions.inputactions`, source art, boss gameplay defaults. `git status` shows no change to the protected files.

## Key bindings

All bindings are code-defined InputActions polled with `WasPressedThisFrame`.

| Key | Action | Conflict check |
|---|---|---|
| F1 | Open or close the panel | No other `<Keyboard>/f1` in the project. |
| Esc | Close | The Esc actions of the inventory, travel menu and dialogue only act while their own panel is open, and those panels cannot be open at the same time as this one. |
| W/S, Up/Down | Select a row (wraps; skips readouts and greyed rows) | Player movement is blocked by InputGate. |
| A/D, Left/Right | Change the value of the selected row (cycles values, flips toggles) | Blocked by the gate. |
| E, Enter, Numpad Enter | Apply the selected row (runs the action, or flips / steps the value) | `PlayerInteractor` is gated. In the test, E did not open dialogue next to an NPC. |
| PageUp / PageDown | Previous / next tab (wraps) | Unused elsewhere. |
| 1-6 (and numpad) | Jump to tab 1-6 | Inventory quick-use returns at `!CanOpen` while the gate is held. In the test, pressing 1 left the Healing Draught count at 3. |

The panel ignores input on the frame it opens. `InputGate.LastChangeFrame` stops the open/close key from leaking into gameplay.

## Entry list and hook points

| Tab | Entry | Hook |
|---|---|---|
| PLAYER | God mode | `AdminCheats.GodMode` in `PlayerHealth.TryDamage`. Every damage source goes through it, so death is also blocked in the arena. |
| | Infinite stamina | `PlayerStamina.TryConsumeDodge`. Turning it on calls `Fill()`. |
| | Infinite mana | `PlayerMana.TrySpend`. Turning it on calls `Add(Max)`. |
| | Refill HP / Stamina / Mana | `Heal(Max)`, `Fill()`, `Add(Max)`. Does nothing when the player is dead. |
| | Move speed 0.5/0.75/1/1.5/2/3x | `PlayerController.FixedUpdate` speed product. |
| | Damage 0.5/1/2/5/10x | `PlayerStrike` (`Shatter` and token `ReceiveStrike`). |
| | Noclip (this scene) | `PlayerController.bodyCollider.enabled = false`. The panel remembers the collider and restores it when the toggle goes off, on Reset all, and in `OnDisable` / `OnDestroy`. The flag is cleared on scene load. |
| | Teleport to spawn | `SpawnPoint.Find(Default)`, then the rb position and transform, then `CameraFollow2D.SnapToTarget()`. |
| | Reset all cheats | `AdminCheats.ResetAll()` plus a noclip restore. |
| ULTIMATE | State (readout) | `PlayerUltimate.State`. |
| | Fill mana and activate | Closes the panel. On the first frame after the gate change, it calls `mana.Add(Max)` and then `TryActivate()`. If the activation is refused, a "Ultimate refused" float appears. |
| | End the form now | `PlayerUltimate.Cancel()`. |
| | Duration override Off/5/10/20/30/60 s | `AdminCheats.UltimateDurationOverride`, read through `PlayerUltimate.FormDuration`. |
| INVENTORY | Slots used (readout) | |
| | Add 1 of each item | `Inventory.Add(id, 1)` only while `Count(id) < maxStack`. |
| | Reset to starting set | `Inventory.ResetToStartingSet()`. |
| | Clear inventory | `Inventory.Clear()` (new). |
| BOSS | HP readout, Set HP 100/50/10%, Force phase 2, Kill boss, Freeze boss AI, Expose all weak points | `BossHealth.AdminSetHealth01`, `AdminCheats.FreezeBoss` (read in `BossController`), and `BossWeakPoints.Expose(all, FocusSystem.exposeDuration)`. Outside the arena the rows are greyed, skipped and show "(arena only)". In the arena, a greyed row shows "(already phase 2)" or "(boss defeated)". |
| WORLD | Travel to Scarlet Arena / Village of Ashvale / Sakura Falls | Closes the panel, then `TravelService.Travel(scene, Default)`. The current map is greyed with "(you are here)". |
| | Time scale 0.25/0.5/1/2 | `AdminCheats.TimeScale`, applied through `TimeController`. |
| | Pause game | `TimeController.SetPaused`. Closing the panel always unpauses. |
| | Lights / Shadows / Rain (this scene) | `SceneLighting.SetLights` / `SetShadows` / `SetRain`. The Rain row is greyed when the scene has no rain layer. |
| | Restart scene | `GameManager.Restart()` (existing behaviour: ends the form, resets the inventory and time, reloads the scene). Without a GameManager it calls `SceneManager.LoadScene`. |
| DEBUG | FPS / frame time | `AdminDebugOverlay`, top-left at x 20..500, clear of the arena boss bar. |
| | Show colliders | LineRenderers refreshed every 0.25 s for colliders near the camera, capped at 1500. Green is solid, yellow is trigger, cyan is the player. Colliders that a composite uses are skipped. |
| | Position / state readout | Position, speed, HP/STA/MANA, dashing/jumping/i-frames/cannot act, ultimate state, collider on/off, gate, timeScale, scene and GameState. |

Each overlay stays visible after the panel closes while its toggle is on.

Layout: the panel is a 700 x 820 box at 1920x1080 reference, anchored middle-right, 20 px from the edge, at alpha 0.85. It has the title `ADMIN PANEL (F1)` (34 px, gold), a tab strip (18 px, current tab in gold), 12 rows of label plus value (24 px, the selected row in gold with `>`), a feedback line, and a two-line help text (18 px). Text uses LegacyRuntime.ttf through `MakeText`, with no raycast targets and no EventSystem.

## Persistence and reset

- `AdminCheats` is static, so its values persist across travel, the arena's R restart and the panel's Restart scene. They reset on every play-mode start / game launch (`SubsystemRegistration`) and through "Reset all cheats". Values are read at the point of use, so turning a toggle off restores normal behaviour immediately.
- These are per scene and return to the scene default on load: Noclip (flag cleared on `sceneLoaded`; the new player's collider is the serialized, enabled one), Lights, Shadows, Rain, and Pause (closing the panel unpauses).
- The last selected tab is static. The panel Text objects are rebuilt with each scene.
- No serialized field is ever written. `formDuration`, `moveSpeed`, the boss settings and the lighting fields keep their values. The lighting toggles change runtime state only, the same way the existing inspector toggles do.

## Enable flag

`public static bool Enabled = true;` on `AdminPanel` (`Assets/Scripts/UI/AdminPanel.cs`). It is on in all builds. When false, F1 is ignored, an open panel closes, noclip is restored, the overlays hide, and every `AdminCheats` getter returns its default. It is documented in the README "Admin panel" section and in the field's XML doc.

## Controls-hint decision

I measured `Text.preferredWidth` at 20 px with LegacyRuntime: the hint is 1070 px, and 1167 px with `  F1 Admin`, inside a 1400 px rect (233 px spare, more than the 40 px required). It does not overlap the focus bar (y 51..69) or the ULT row (x 70..332). I appended `F1 Admin`; it is visible at the bottom right of the screenshots.

## Verified

Commands and results:
- Compile: MCP `refresh_unity` and then `read_console` (errors and warnings) returned 0 entries after each compile. The only line ever seen was MCP's own `[WebSocket] ... not initialised` notice during the domain reload, which is not project code.
- Builders: `Tools/Build Village`, `Tools/Build Boss Arena` and `Tools/Build Sakura Falls` (MCP `execute_menu_item`) each logged their usual summary with no warnings or errors, for example `[VillageBuilder] Built ... npcs=10 portals=2`, `[BossArenaBuilder] Built ... rain=on` and `[SakuraFallsBuilder] Built ... colliders=15`. Each scene has `HUD/AdminPanel` (box inactive) and `HUD/AdminOverlay`; A0 found both at runtime.
- Play mode: `.agents/tools/admin_play.ps1` ran one session (BossArena → Village → Sakura Falls → BossArena through the panel's travel rows). Full log: `e:/Demo/Temp/mcp_log_admin.txt`; the first run is in `mcp_log_admin_run1.txt`.

Results from the final run:
- **F1 / Esc (real queued key events):** F1 opened the panel (open=True, box=True, gate=True, canAct=False). F1 closed it. In run 1, Esc closed it (open=False, gate=False). In run 2, the first F1 after Play was not delivered (key-injection timing), and the next F1/F1 open/close pair passed.
- **Keys inside the panel:** 6 went to DEBUG. E turned the FPS overlay on and D turned it off. S and W moved the selection 0→1→0. PgDn wrapped 5→0, and PgUp went 0→5→4. 1 went to tab 0 with Healing Draught still 3 (no quick use) and the inventory still closed. I did not open the inventory and M did not open the travel menu. Esc closed with both still closed.
- **Mutual exclusion:** the inventory opened first, then `ap.Open()` returned False. The travel menu opened first, then `ap.Open()` returned False. With the admin panel open first, `inv.Open()`, `tm.OpenList()` and `QuickUse` were all False. With a dialogue open first (Village, NPC_ThuNetMender), `ap.Open()` returned False. With the admin panel open next to the NPC, `TryInteract()` returned False, the prompt target was none, and pressing E did not open dialogue.
- **InputGate blocks the player:** with the panel open, gate=True and canAct=False. `TryJump`, `TryStrikeToward` and `TryActivate` were False. A move input to the right for 0.6 s left the position at (0.00, -9.70) with speed 0.00.
- **God mode (arena, Playing):** with god on, `TryDamage(1)` and `TryDamage(99)` both returned False and HP stayed 4, not dead. With god off, `TryDamage(1)` returned True and HP went to 3. Refill brought HP back to 5.
- **Infinite stamina:** 6 dashes in a row all had `IsDodging=True` and stamina stayed at 100.0. With it off, the next dash dropped stamina to 75.0. In Sakura it was still on after travel (dash with stamina 100).
- **Infinite mana:** after the ultimate cast, the state was Casting and then Active with mana at 100. With it off, a cast left mana at 0.
- **Move speed:** at 2x the measured velocity was (10.00, 0.00), magnitude 10.00 (moveSpeed 5). Back at 1x it was (-5.00, 0.00), magnitude 5.00.
- **Damage (Village training dummy, token strike):** `DamageTestReadout.LastHit` was 0.25 at 1x, 0.5 at 2x, 1.25 at 5x and 2.5 at 10x. Back at 1x it was 0.25 again.
- **Noclip (arena right wall, collider min x 16.00):** off, 1.2 s of moving right stopped at x 15.70. On, the collider was disabled and the player reached x 21.90, through the wall. Off again restored the collider (on). Reset all with noclip on restored the collider. After travelling with noclip on, the Village and Sakura arrivals both had noclip False and the collider on.
- **Teleport to spawn:** the arena gave (0,-5) = Default spawn, with the camera snapped. The village gave (0,-3) = Default spawn.
- **Ultimate:** "Fill mana and activate" closed the panel and the form went to Casting on the next frame, then Active (formDuration 10). "End the form now" returned it to Idle with buffSpeed 1. With a 5 s override, the form was Active at 3.36 s (FormDuration 5, remaining 0.55) and Idle at 7.03 s. Turning the override off restored FormDuration to 10, the serialized value, which was never changed.
- **Inventory:** Clear left 0 stacks. Add 1 of each gave 5 stacks of 1. Ten more presses gave 5 stacks of 9 with "Every item is at its max stack" and no extra stacks. Reset gave the starting set 3/2/2/2/1.
- **Boss:**
  - Frozen for 5 s: state stayed Idle at a fixed position (0.00,-8.94), velocity 0.00, 0 projectiles.
  - Unfrozen: Telegraph, then Recover (moved to y 1.35), Idle, Telegraph.
  - 50% (unfrozen): hp 50, phase 2 True, and the boss entered PhaseTransition (invulnerable).
  - 10%: hp 10. 100%: hp 100 and phase 2 stays True; the Force row is greyed with "(already phase 2)".
  - Expose: 4 weak points exposed for 4.5 s, AnyExposed True.
  - Kill: hp 0, GameState Won, end panel active with the title "VICTORY", boss state Dead.
- **Restart scene (from the victory screen):** the arena reloaded (Playing, boss HP 100), and god mode and freeze stayed on.
- **Time scale:** 0.5 gave `Time.timeScale` 0.5 (fixedDeltaTime 0.01). 0.25, 0.5, 1 and 2 all stepped correctly, and 2 gave timeScale 2. The value persisted across travel: Village arrival at ts 0.5.
- **Pause:** "Pause game" gave timeScale 0 with the panel open. Closing the panel unpaused (IsPaused False, timeScale back to 0.5).
- **Lights / shadows / rain (arena):** lights off gave global intensity 1.000 with 0 of 9 point lights on, and back on gave 0.425 with 9 on. Shadows off gave 0 of 4 shadow lights, and back on gave 4. Rain off made the rain object inactive with global 0.500, and back on made it active with global 0.425. In the Village and Sakura the Rain row shows [OFF] (scene default).
- **Overlays:** the FPS line showed "FPS 273.7 3.7 ms". The readout was visible with position, HP/STA/MANA, state, ultimate state, collider, gate, timeScale and scene. Collider lines: 6 in view in the arena, and many in the Village (screenshot). All three stayed visible with the panel closed.
- **Persistence across travel:** on arrival in the Village, god, infinite stamina, speed 2, time scale 0.5, freeze, FPS and colliders were all still on, while noclip was False. They were still on in Sakura and back in the arena. Reset all returned everything to the defaults (timeScale 1).
- **Travel to each map:** Arena → Village, Village → Sakura Falls and Sakura Falls → Arena all worked through the panel.
- **No exceptions:** `read_console` (errors and warnings) at the end of the session, after all 3 scenes, returned 0 entries. Same result in run 1.

Screenshots (JPEG, 1296x638, the editor Game view size, under 1600x900) are in `e:/Demo/Temp/Screenshots/`:
- `admin_arena_boss.jpg`: panel open in the arena on the BOSS tab, weak points exposed.
- `admin_village_player.jpg`: panel open in the Village on the PLAYER tab.
- `admin_village_boss_tab.jpg`: BOSS tab greyed with "(arena only)".
- `admin_colliders_arena.jpg` and `admin_colliders_village.jpg`: collider outlines with the FPS line and readout.

`Assets/Screenshots` was never created (ScreenCapture wrote straight to Temp).

## Not verified / notes

- **16:9 layout:** I checked the layout only in the editor Game view at 1296x638 (about 2:1). The canvas scales with match 0.5, so the 1920x1080 reference layout was not seen at exactly 16:9. The panel fits with room to spare at this aspect.
- **Freeze and phase 2:** while the boss is frozen, a phase 2 started by Set HP or Force waits until the boss is unfrozen. IsPhase2 is set at once, and the transition animation plays after unfreeze. The test ran the phase-2 checks unfrozen.
- **Noclip side effect:** boss hits that need the player collider (for example the charge contact overlap) also miss while noclip is on. This is documented here; god mode covers the rest.
- **Raising boss HP after phase 2:** this does not undo phase 2. Restart the scene to reset it (documented in the method's XML doc).
- **Ambient tweaks:** `admin-plan.md` step 6 was skipped in this run, then implemented afterwards at the user's request. See `verification-ambient-tweaks.md`. Rain is now on by default in the Village and off in the arena and Sakura, so the Rain row's defaults above (arena [ON], Village [OFF]) are reversed. The admin Rain toggle was re-checked in all 3 scenes there.
