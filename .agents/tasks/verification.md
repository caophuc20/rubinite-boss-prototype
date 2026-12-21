# Verification: Rubinite-style boss-fight prototype

Iteration: second (review `.agents/tasks/review.json` / `review-doc.md` existed, verdict CHANGES_REQUESTED). Unity 6000.3.2f1, URP 17.3.0, Input System 1.17.0. Unity MCP used.

## How to play
1. Open `Assets/Scenes/BossArena.unity` (index 0 in Build Settings) and press Play.
2. To rebuild the scene: `Tools > Build Boss Arena` (overwrites BossArena.unity; SampleScene untouched; PNG sprites only generated if missing).

## Controls
- WASD / Arrow keys: move
- Space: dodge (0.18 s dash, i-frames, passes through the boss)
- Hold Left Shift: Focus (40% move speed, builds observation; marks above the boss light up)
- J: Strike (lunge toward held direction, or facing if idle)
- R: restart after victory or death

## Loop
Focus fills the meter (2.5 s; 2.0 s in phase 2). When full, 1 weak point (2 in phase 2) glows cyan on the boss for 4.5 s. A Strike that reaches it shatters it: 15 damage, 0.08 s hit-stop, camera shake, shards. A strike with nothing exposed deals 0.25 damage (only if it touches the boss) and leaves 0.45 s recovery. Dodging within 0.22 s of a hit is a perfect dodge: +40% focus (only while the boss is observable), 0.35 s slow-mo, white flash, cyan ring. Getting hit while focusing removes 50% of the meter and cancels focus until Shift is pressed again.
Boss "Carmine Warden" (100 HP): charge dash, radial projectile burst, ground slam, all with red telegraphs aimed at the player's position at telegraph time. Below 50% HP: 1.2 s invulnerable transition, faster attacks, double-wave burst, bigger slam, Charge → Charge → Slam combo.

## Review findings and fixes (this iteration)
1. **[blocking] Camera clamp hid walls and weak points.** `BossArenaBuilder` now gives the camera its own bounds `Rect(-17, -11, 34, 25)`: arena padded by the 1-unit wall on every side plus 3 units on top. View top can reach y = 14, so a boss pinned to the north wall (feet ≈ 8.9, top weak point ≈ 11.1, marks ≈ 12.0) stays on screen and all four walls can be seen.
2. **Token-damage spam.** `PlayerStrike.tokenDamage` 1 → 0.25 (~320 contact strikes, ~4–5 min, to kill the boss without Focus).
3. **Perfect-dodge bonus during phase transition.** `FocusSystem.AddObservation` now returns early when the boss is dead or invulnerable (same `BossObservable` gate as `Update`). Projectiles are left in flight as before; the dodge still gives the flash/slow-mo, just no meter.
4. **Weak points didn't follow the body hop.** Weak points are now children of `Body`; local offsets changed to `(-0.7,0.3) (0.7,0.3) (0,-0.4) (0,0.9)` so world heights are unchanged (verified: world y 4.6/4.6/3.9/5.2 with boss at y = 3, same as before).
5. **No end-to-end keyboard verification.** Attempted; blocked (see below). Still open.

## Files changed this iteration
- `Assets/Scripts/Editor/BossArenaBuilder.cs` (camera bounds; weak points under Body)
- `Assets/Scripts/Player/PlayerStrike.cs` (tokenDamage default)
- `Assets/Scripts/Player/FocusSystem.cs` (AddObservation gate)
- Regenerated `Assets/Scenes/BossArena.unity`
- Unchanged from iteration 1 (full list): Core `GameManager, TimeController, SpriteLibrary, ThreatRegistry, ShapeFX`; Camera `CameraFollow2D, CameraShake`; Player `PlayerInputHandler, PlayerController, PlayerHealth, FocusSystem, PlayerStrike`; Boss `BossHealth, BossController, BossWeakPoints, WeakPoint, AttackTelegraph, BossProjectile`; UI `GameHUD`; Editor `BossArenaBuilder`; `Assets/Art/Placeholders/*.png`; `Assets/Settings/Renderer2D.asset` (CustomAxis sort); `ProjectSettings/EditorBuildSettings.asset`.
- Not touched: `SampleScene.unity`, `InputSystem_Actions.inputactions`, `Library/` (only read for DLL timestamps).

## What was run and the results
1. First `refresh_unity` (force, compile request) was **rejected by the permission gate**. After the parent granted permission, it was re-run and succeeded. `Assembly-CSharp.dll` / `-Editor.dll` were rebuilt (18:47, after the 18:44 edits). `EditorUtility.scriptCompilationFailed = false`. `read_console` errors+warnings: **0**.
2. First `execute_menu_item "Tools/Build Boss Arena"` threw `InvalidOperationException: This cannot be used during play mode` because the editor was already in play mode, presumably someone at the editor (Time.time 73 s). I stopped play mode with `manage_editor stop` and re-ran the menu item. Log: "Built Assets/Scenes/BossArena.unity and added it to Build Settings (index 0)".
3. `execute_code` on the rebuilt scene: camera bounds `(x:-17, y:-11, w:34, h:25)`, `PlayerStrike.tokenDamage = 0.25`, all 4 WeakPoints parented to `Body` at the unchanged world positions, Build Settings has 2 scenes with BossArena first, scene not dirty.
4. Edit-mode positioned screenshot from Main Camera at the north clamp limit (0, 7): `Temp/Screenshots/bossarena_north_clamp_editmode.png`. The north wall, the pillars and the boss render, and the ground is drawn up to the wall. The area above the wall came out white in this capture. That is probably the capture tool's temporary camera clear colour, not the scene camera's dark background, but I couldn't confirm it.
5. **Play mode could not be entered.** I tried four times: `manage_editor play` twice, `EditorApplication.isPlaying = true` once, and `execute_menu_item "Edit/Play Mode/Play"` once after an `if_dirty` refresh. Each time Editor.log shows "Reloading assemblies for play mode" → "Reloading assemblies after forced synchronous recompile" → refresh "Initiated by StopAssetImportingV2(ForceSynchronousImport | ForceDomainReload)" → "Loaded scene 'Temp/__Backupscenes/0.backup'", which means it exited back to edit mode. The console showed no errors, `scriptCompilationFailed` was false, and Enter Play Mode Options were disabled (the default). I couldn't find the cause. I did not change project settings to work around it.
6. Git: `e:/Demo` is not a git repository, so nothing was committed.

## Not verified
- **Runtime after this iteration's changes.** Nothing was checked in play mode: no runtime exceptions, camera clamp behaviour, weak points following the slam hop, or the perfect-dodge gate. Iteration 1 had 0 runtime exceptions on the old code.
- **Review finding 5, the keyboard playthrough.** Nothing was tested with key input (simulated or real): WASD/arrows, Space, Shift, J, R restart, the perfect-dodge flash, or a lunge shattering a weak point. There is also no Game-view screenshot with the HUD.
- To finish it: open BossArena.unity, press Play in the editor, and play one round. Check that the walls are visible, that weak points stay on screen near the north wall and ride the slam hop, and that R restarts. If Play keeps bouncing back to edit mode, check the Console and Editor.log for whatever triggers the forced recompile.
