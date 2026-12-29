# Admin / Debug Control Panel: Implementation Plan (plus ambient tweaks)

Work directly in `e:/Demo` (main, HEAD fa9c1bd). No worktree. Do not commit or push. Keep the uncommitted work intact.
Protected: `Library/`, `SampleScene.unity`, `InputSystem_Actions.inputactions`, source art, and boss gameplay default values.
Do not change any default gameplay number (all new multipliers default to 1, all new flags to off).

## Decisions (with rationale)

- **Settings live in one static class, `AdminCheats`** (`Assets/Scripts/Core/AdminCheats.cs`). Gameplay code reads it at the
  point of use (like the static `Inventory` / `TravelService`). Because the values are read every time, they persist across
  travel and scene reloads with nothing to re-apply, and toggling a value off restores the normal behaviour at once. No
  serialized field is ever written, so the scenes are never changed.
- **Reset:** `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)] ResetStatics()` restores every default on play-mode
  start / game launch. The arena's R restart and the panel's "Restart scene" reload the scene and keep the cheats (they are
  scene reloads, not game restarts). A "Reset all cheats" entry calls `AdminCheats.ResetAll()`.
- **Enable flag:** `public static bool Enabled = true;` on `AdminPanel`. When false, F1 is ignored, the overlays stay
  hidden, and every `AdminCheats` getter returns its default (`AdminPanel.Enabled && field`), so a release build sets one
  line. Not reset by `ResetStatics` (it is configuration).
- **The panel is built by the scene builders** in `SceneBuilderCommon.BuildCommonHUD` (the pattern of the inventory, travel
  and dialogue panels), so it exists in all 3 scenes and is rebuilt by the 3 `Tools/Build ...` menus.
- **Mutual exclusion uses the existing `InputGate`, with no change to the other panels.** The admin panel opens only if
  `!InputGate.IsBlocked && !TravelService.IsTraveling`, and it holds the gate while open. `InventoryUI.CanOpen`,
  `TravelMenuUI.OpenList`, `PlayerInteractor` (which opens dialogue and portals), `GameManager` R restart and every player
  action (`PlayerController.CanAct`, used by strike, dodge, jump and ultimate) already refuse while the gate is held. The
  `InputGate.LastChangeFrame` guards already stop the F1/E/Esc press from leaking into gameplay on the open/close frame.
- **No forced pause.** A "Pause game" toggle calls `TimeController.SetPaused`. Closing the panel always unpauses (otherwise
  the game would stay frozen with no UI telling the player why).
- **Time scale goes through `TimeController`.** It owns `Time.timeScale` and re-applies its target every frame, so setting
  `Time.timeScale` directly would be overwritten. `CurrentTarget()` multiplies its non-zero results by
  `AdminCheats.TimeScale`. Hit-stop and pause still give 0. `TravelFader`'s `ResetTime()` keeps the admin scale because the
  scale is static, and `Apply` already scales `fixedDeltaTime`.
- **Boss freeze** is `AdminCheats.FreezeBoss`, read by `BossController`. The attack already running finishes. After that
  the brain holds in Idle without moving or choosing attacks, and `FixedUpdate` zeroes the velocity. This avoids touching
  the attack coroutines, so the boss defaults stay untouched. Weak points and damage still work while frozen.
- **Noclip** disables `PlayerController.bodyCollider` (the player's solid collider). It is a per-scene state:
  `AdminCheats.Noclip` is cleared on `SceneManager.sceneLoaded`, and the new scene's player has its serialized, enabled
  collider. The panel restores the collider when the toggle goes off and in `OnDisable` / `OnDestroy`. Side effect: boss
  hits that need the collider also miss while noclip is on (document it).
- **Ultimate "Fill mana and activate"** closes the panel, fills the mana, and calls `PlayerUltimate.TryActivate()` on a later
  frame. `TryActivate` needs `CanAct` (gate free) and `InputGate.LastChangeFrame != Time.frameCount`, so the panel waits
  until `Time.frameCount > InputGate.LastChangeFrame`. "End the form now" calls the existing `Cancel()`.
- **Collider overlay** uses pooled `LineRenderer`s, refreshed every 0.25 s (unscaled). Shapes come from
  `Collider2D.GetShapes(PhysicsShapeGroup2D)` through the group's `localToWorldMatrix`, which covers box, circle, capsule,
  polygon, edge, composite and tilemap colliders with one code path. The line material is the builders' unlit material,
  wired as a serialized field so no `Shader.Find` is needed in a build. Colors: green solid, yellow trigger, cyan player.
  The pool is capped at 1500 renderers.

## Key bindings (all code-defined `InputAction`s polled with `WasPressedThisFrame`, the pattern in `InventoryUI` / `TravelMenuUI`)

| Key | Action | Conflict check |
|---|---|---|
| F1 | Toggle the panel | Unused: no `<Keyboard>/f1` in any script. The gameplay actions are code-defined in `PlayerInputHandler`, and `InputSystem_Actions.inputactions` is not used for gameplay (its matches for "f1" are GUIDs). |
| Esc | Close the panel | The Esc actions in `InventoryUI` / `TravelMenuUI` / `DialogueUI` only act while their own panel is open, which cannot happen at the same time. |
| W/S, Up/Down | Move the selection (wraps, skips greyed rows) | Movement is blocked by the gate. |
| A/D, Left/Right | Change the value or cycle the option of the selected row | Blocked by the gate. |
| E, Enter, Numpad Enter | Activate the selected row (toggle or run the action) | `PlayerInteractor` is blocked by the gate, so E never opens dialogue. |
| PageUp / PageDown | Previous / next tab (wraps) | Unused anywhere. |
| 1-6 | Jump straight to tab 1-6 | `InventoryUI` quick-use 1/2/3 calls `QuickUse`, which returns at `!CanOpen` (the gate is held), so no item is used and no message appears. Verify this in play mode. |

Q is not used for tabs because a Q/E pair would collide with E activating.

## Panel content

Tabs: PLAYER, ULTIMATE, INVENTORY, BOSS, WORLD, DEBUG. Every row shows its current value, e.g. `God mode   [ON]`,
`Move speed   < 1.5x >`.

- **PLAYER:** God mode; Infinite stamina; Infinite mana; Refill HP/Stamina/Mana (`health.Heal(Max)`, `stamina.Fill()`,
  `mana.Add(Max)`; does nothing when dead); Move speed (0.5, 0.75, 1, 1.5, 2, 3x); Damage (0.5, 1, 2, 5, 10x); Noclip;
  Teleport to spawn; Reset all cheats.
- **ULTIMATE:** State readout (Idle/Casting/Active/Dissipating); Fill mana and activate; End the form now; Duration override
  (Off, 5, 10, 20, 30, 60 s).
- **INVENTORY:** Add 1 of each item; Reset to the starting set; Clear inventory; a line with the slot count.
- **BOSS** (rows greyed out and skipped, with "(arena only)", when there is no `BossHealth`): HP readout; Set HP 100% / 50%
  / 10%; Force phase 2; Kill boss; Freeze AI; Expose all weak points.
- **WORLD:** Travel to Village / Boss Arena / Sakura Falls (rows from `TravelService.Maps`, the current scene greyed out);
  Time scale (0.25, 0.5, 1, 2); Pause game; Lights; Shadows; Rain; Restart scene.
- **DEBUG:** FPS / frame-time overlay; Collider overlay; Position/state readout.

Layout: a right-side box anchored to the middle right, 640 x 820 at 1920x1080 reference, 20 px from the edge.
`PanelColor`-style dark background at alpha about 0.85. It contains the title `ADMIN PANEL (F1)` (Gold, 34), a tab strip
(22, with the current tab in Gold), up to 12 row Texts (24, the selected row in Gold with a `>` prefix), a feedback line,
and the help line `[W/S] Select  [A/D] Change  [E] Apply  [PgUp/PgDn/1-6] Tab  [Esc/F1] Close` (18). Use LegacyRuntime.ttf
via `MakeText`, with no EventSystem and no raycast targets. The overlays use the top-left corner below the scene's top UI:
FPS at (20, -20), and the readout under it. The overlay root stays active when the panel is closed.

## Hooks per system (minimal, defaults unchanged)

| System | Hook |
|---|---|
| `PlayerHealth.TryDamage` | Add `AdminCheats.GodMode` to the early-out (`if (Invulnerable \|\| AdminCheats.GodMode \|\| ...) return false;`). The village's `Invulnerable` is left alone. |
| `PlayerStamina.TryConsumeDodge` | When `AdminCheats.InfiniteStamina`, return true without spending (and without checking `CanDodge`). The panel calls `Fill()` when the toggle goes on. |
| `PlayerMana.TrySpend` | When `AdminCheats.InfiniteMana` and `amount <= Max`, return true without spending (the ultimate's full-bar cost leaves the bar full). The panel calls `Add(Max)` when the toggle goes on. |
| `PlayerController` move speed (line ~195) | Multiply by `AdminCheats.MoveSpeedMultiplier`. The dodge is not affected. |
| `PlayerStrike` | `best.Shatter(damageMultiplier * AdminCheats.DamageMultiplier)` and `tokenDamage * damageMultiplier * AdminCheats.DamageMultiplier`. |
| `PlayerUltimate` | Add `float FormDuration => AdminCheats.UltimateDurationOverride > 0 ? override : formDuration` and use it in the Casting -> Active transition and in `FormRemaining01`. The serialized `formDuration` is never written. |
| `TimeController.CurrentTarget` | Multiply the slow-mo and normal targets by `AdminCheats.TimeScale`. |
| `BossHealth` | New `public void AdminSetHealth01(float f)`: clamp, set `Current`, fire `OnChanged`; fire `OnPhase2` once if at or below the threshold and alive; fire `OnDied` at 0. It ignores `Invulnerable` but respects `GameManager.State != Playing` (no-op after the end). "Kill" = `AdminSetHealth01(0)`, which takes the normal victory path through `GameManager.HandleBossDied`. "Force phase 2" = `AdminSetHealth01(min(current01, phase2Threshold))`. Raising HP after phase 2 does not undo phase 2 (document it; restart the scene to reset). |
| `BossController` | Add `bool Frozen => AdminCheats.FreezeBoss`. In `Brain()`, at the top of the `while (true)` loop and inside the idle loop, while frozen: `desiredVelocity = 0`, `Locomotion(false)`, `yield return null` (do not advance `t`). `FixedUpdate`: zero velocity when frozen and not charging. |
| `BossWeakPoints` | Existing `Expose(points.Length, focus.exposeDuration)` (use the player's `FocusSystem.exposeDuration`, fallback 4.5). |
| `Inventory` | New `public static void Clear()` (clear the stacks, `OnChanged`). "Add 1 of each": for each `ItemDatabase.All`, `Add(id, 1)` only when `Count(id) < def.maxStack`, so no extra stack is created. |
| `TravelService` | `Travel(map.scene, SpawnPoint.DefaultId)` after closing the panel (its fader takes the gate itself). |
| `SpawnPoint` / `CameraFollow2D` | Teleport: `SpawnPoint.Find(DefaultId)`, set `rb.position` and the transform, then `FindFirstObjectByType<CameraFollow2D>()?.SnapToTarget()`. |
| `SceneLighting` | Existing `SetLights` / `SetShadows` / `SetRain`. These are per-scene state that returns to the scene default on load (document it). Greyed out when `Instance == null`. |
| `GameManager` | Restart scene = `GameManager.Instance.Restart()` (cancels the form, resets the inventory, resets the time); without a GameManager, `SceneManager.LoadScene(active)`. |

## Ambient tweaks (EXTRA USER REQUEST, separate item 6)

1. **Rain only in the Village:** `VillageBuilder.cs:172` changes to `AddRain(setup, lighting, true)`. `BossArenaBuilder.cs:59`
   changes to `false`. `SakuraFallsBuilder.cs:89` stays `false`. Update the comments. `SceneLighting` already removes the
   0.85 dim when rain is off, so the arena global intensity returns to 0.5. The village goes from 0.65 to 0.553 while it
   rains.
2. **Slower animation:** `AmbientSpriteLoop` gets `[Tooltip] public float playbackSpeed = 1f;` (the advance is
   `dt * 1000 * playbackSpeed`). The waterfall keeps 1. `AddCaustics` sets `0.55`. `RainWeather` gets
   `public float playbackSpeed = 0.55f` and passes it to each tile. `AddRain` sets it explicitly. The manifests are not
   edited.
3. **Less dense caustics:** `AddCaustics(..., float scale = CausticsScale)` with `public const float CausticsScale = 1.8f`
   sets `go.transform.localScale = scale` and `sr.size = rect.size / scale`, so the world coverage is unchanged and the
   repeat goes from 2.67 u to 4.8 u. The masks are separate objects and are unaffected. This applies to the Sakura lake and
   the village pond and stream.
4. **Fewer rain drops:** `RainWeather` gets `public float tileScale = 1.4f`. Tiles are scaled by it, and the grid uses
   `bounds.size * tileScale`, so the drops per area are 1/1.96, about half. `AddRain` sets tile alpha 0.42 -> 0.36 and
   `tileScale` 1.4.
5. Before/after numbers go in the report: caustics ms x1 -> x1.82 per frame (speed 0.55), repeat 2.67 -> 4.8 u; rain speed
   0.55, tile 4 -> 5.6 u, density 0.51x, alpha 0.42 -> 0.36, tiles at ortho 7: 32 -> about 6x3 = 18.

## Implementation steps (in order)

- [ ] 1. **Core settings and gameplay hooks.** Create `AdminCheats` with these defaults: `GodMode`, `InfiniteStamina`,
      `InfiniteMana`, `Noclip`, `FreezeBoss` false; `MoveSpeedMultiplier`, `DamageMultiplier`, `TimeScale` 1;
      `UltimateDurationOverride` 0; `ShowFps`, `ShowColliders`, `ShowReadout` false. It also has `ResetAll()`, a
      `SubsystemRegistration` reset, and a `sceneLoaded` handler that clears `Noclip`. Getters are gated by
      `AdminPanel.Enabled`. Add `AdminPanel.Enabled` as part of step 2's file, or create the `AdminPanel` class stub now so
      it compiles. Apply every hook from the table (PlayerHealth, PlayerStamina, PlayerMana, PlayerController, PlayerStrike,
      PlayerUltimate, TimeController, BossHealth, BossController, Inventory).
      Files: `Assets/Scripts/Core/AdminCheats.cs` (new), `Assets/Scripts/UI/AdminPanel.cs` (stub), and the 10 scripts above.
      Verify: refresh Unity via MCP (`refresh_unity`, then `read_console` errors+warnings), 0 errors and 0 warnings. Existing
      play checks are unchanged with all cheats off (run `.agents/tools/inventory_play.ps1` or `ultimate_play.ps1` as a
      smoke test).

- [ ] 2. **AdminPanel UI logic.** Implement the panel in `AdminPanel.cs`. It has a static `Instance` and `IsOpen`, and its
      InputActions are created in `Awake`, enabled in `OnEnable`, disabled in `OnDisable` (closing first), and disposed in
      `OnDestroy`. `Open()` follows the guards above, then `InputGate.Acquire(this)` and records `openedFrame`. `Close()`
      unpauses if it paused, then `InputGate.Release(this)`. Rows are a data list per tab
      (label, value getter, change(int dir), activate, enabled-predicate). The player refs are found lazily
      (`FindFirstObjectByType<PlayerController>` and its components). Noclip apply/restore remembers the collider it
      disabled. The pending ultimate activation is described above. The panel ignores input on `openedFrame`. All timing
      uses unscaled time, and the text is refreshed every frame while open.
      Files: `Assets/Scripts/UI/AdminPanel.cs`.
      Verify: compile clean (0/0).

- [ ] 3. **Debug overlays.** Create `AdminDebugOverlay`: the FPS line (smoothed unscaled dt, `fps / ms`), the readout (player
      position, velocity, HP/STA/MANA, dodging/jumping/airborne, ultimate state, gate blocked, time scale, scene), and the
      collider LineRenderer pool. The serialized `lineMaterial` is wired by the builder. Each overlay shows only when its
      flag is on, independent of the panel.
      Files: `Assets/Scripts/UI/AdminDebugOverlay.cs` (new).
      Verify: compile clean.

- [ ] 4. **Builder wiring and README.** In `SceneBuilderCommon.BuildCommonHUD`, add `BuildAdminPanel(root, pCtrl)` after the
      inventory and before the flash, following `BuildInventoryPanel` (root stays active, box toggles). Wire the Texts, and
      wire the overlay with `lineMaterial = unlitMat`. Add the refs to `HudRefs` if the builders need them. Measure the
      controls hint with `"  F1 Admin"` appended (`Text.preferredWidth` at 20 px against the 1400 px rect). Append it only
      if it fits with 40 px spare, and record the decision. Update `README.md`'s controls table with
      `| F1 | Admin / debug panel (testing) |` and add a short "Admin panel" section: tabs, keys, persistence, and how to
      disable it with `AdminPanel.Enabled = false`.
      Files: `Assets/Scripts/Editor/SceneBuilderCommon.cs`, `README.md`.
      Verify: run `Tools/Build Village`, `Tools/Build Boss Arena` and `Tools/Build Sakura Falls` via MCP `execute_menu_item`.
      Each logs its usual summary with no errors. Console 0/0. Each scene has `HUD/AdminPanel` with the box inactive.

- [ ] 5. **Play-mode verification of the admin panel.** Write `.agents/tools/admin_play.ps1` (based on `mcp.ps1` /
      `inventory_play.ps1`), driving it through `execute_code` and queued key events where practical. Check the following:
      - F1 opens and closes; Esc closes.
      - F1 is refused while the inventory, travel menu or dialogue is open, and I/M/E/1 do nothing while the panel is open.
        `InputGate.IsBlocked` is true and the player does not move or strike.
      - God mode: in the arena, `TryDamage(1)` leaves HP unchanged; with god mode off, it lowers HP.
      - Infinite stamina: 6 dashes in a row succeed, and with it off the stamina drops again.
      - Infinite mana: the ultimate leaves mana full.
      - Speed x2: the measured velocity is 10 u/s, and with it off 5.
      - Damage x2: dummy token / weak-point damage doubles (DamageTestReadout or the `OnStruck` amount).
      - Noclip: the player is moved through a wall collider by input or rb velocity and the collider is disabled; toggling
        off restores it; after travel the collider is enabled and `Noclip` is false.
      - Ultimate: activate reaches Casting then Active; end returns to Idle; a duration override of 5 s is respected.
      - Inventory: add 1 of each, reset and clear give the expected counts.
      - Boss: 50% gives phase 2; 10%; kill gives `GameState.Won` and the victory panel; freeze stops the boss moving and
        attacking for 5 s, and unfreezing resumes it; expose sets `AnyExposed` true.
      - Travel to each map works.
      - Time scale 0.5: `Time.timeScale` is 0.5, and it stays 0.5 after travel.
      - Pause toggle works, and closing the panel unpauses.
      - Lights, shadows and rain toggles work.
      - Restart scene works.
      - The FPS, collider and readout overlays appear.
      - Cheats persist across travel; noclip does not.
      - There are no exceptions in any of the 3 scenes.
      Take screenshots: the panel open in the arena (BOSS tab), the panel open in the village, and the collider overlay. Save
      them as JPEG <=1600x900 and move them from `Assets/Screenshots` to `Temp/Screenshots`, deleting that folder and its
      .meta. Follow the image rules (check size before viewing, at most ~6 views per turn).
      Files: `.agents/tools/admin_play.ps1`.

- [ ] 6. **EXTRA USER REQUEST: ambient tweaks (rain only in the Village, slower and less dense caustics and rain).** Apply
      the "Ambient tweaks" section.
      Files: `Assets/Scripts/VFX/AmbientSpriteLoop.cs`, `Assets/Scripts/VFX/RainWeather.cs`,
      `Assets/Scripts/Editor/AmbientArtSetup.cs`, `Assets/Scripts/Editor/VillageBuilder.cs`,
      `Assets/Scripts/Editor/BossArenaBuilder.cs`, `Assets/Scripts/Editor/SakuraFallsBuilder.cs` (comment only).
      Verify:
      - Compile 0/0, then rebuild all 3 scenes (steps 4 and 6 can share one rebuild if 6 is done before 5).
      - Play mode: in the Village, `SceneLighting.rainEnabled` is true, the rain is active, and the global intensity is about
        0.553. In the arena the rain is inactive and the global intensity is 0.5. In Sakura the rain is inactive.
      - Caustics loops have `playbackSpeed` 0.55 and localScale 1.8; the measured frame advance rate is about 0.55x the
        manifest rate.
      - The rain tile count and size match the expected numbers.
      - Screenshots (JPEG <=1600x900): the village with rain at evening lighting (check readability), the Sakura lake
        caustics, and the village pond caustics.
      - The waterfall is unchanged (`playbackSpeed` 1).

- [ ] 7. **Report.** Write `e:/Demo/.agents/tasks/verification-admin.md` with these sections: files; key bindings with
      conflict checks; the entry list with the hook point of each; persistence and reset; scene-change cleanup; the enable
      flag; the controls-hint decision; verified (with numbers); not verified. Add a separate section "Ambient tweaks (extra
      request)" with the before/after table and screenshots.
      Verify: the file exists and every entry in the TASK list appears in it as verified or as not verified with a reason.

## Notes for the implementer

- Known issue: the first Play after an assembly reload may bounce; refresh, wait, and retry once. If the user stops Play or
  rejects a call, mark the check unverified instead of working around it.
- Use MCP at HTTP 127.0.0.1:8080 (helpers in `.agents/tools/`). Use batchmode only after confirming no Unity process has the
  project open.
- `FocusSystem` reads input itself: confirm that it also respects `InputGate` (otherwise Shift focus would fill while the
  panel is open). If it does not, add `if (InputGate.IsBlocked)` to its focus check. That is a 1-line hook; record it.
