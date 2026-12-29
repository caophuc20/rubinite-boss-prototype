# Verification: Lightning Ultimate Form (R)

Repo `e:\Demo`, branch main, HEAD `fa9c1bd` (unchanged). Nothing committed, staged or pushed; `git diff --cached` is empty.
Unity 6000.3.2f1 editor (PID 38632) driven over MCP. Plan: `.agents/tasks/ultimate-plan.md` (followed; deviations listed under Decisions).

## Files

New:
- `Assets/Scripts/Player/PlayerUltimate.cs`: state machine (Idle, Casting, Active, Dissipating), R input, full-mana cost, buffs, cancel paths, events.
- `Assets/Scripts/VFX/UltimateFx.cs`: every visual (VFX1-6, Light2D, trail and hit-bolt pools).
- `Assets/Scripts/VFX/SpriteFramePlayer.cs`: plays a sprite array (fps, loop or one-shot, start frame, alpha fade tail, scaled time).
- `Assets/Scripts/VFX/LightningVfxSet.cs`: ScriptableObject holding the six frame arrays and the material.
- `Assets/Scripts/Editor/LightningVfxPostprocessor.cs`: import settings, scoped to `^Assets/Art/VFX/VFX[1-6]/Frames/[^/]+\.png$`.
- `Assets/Scripts/Editor/LightningVfxSetup.cs`: per-VFX PPU and pivot table, `EnsureAll()`, menu `Tools/Lightning VFX/Rebuild Import`.
- Generated `Assets/Art/VFX/Generated/LightningVfxSet.asset`.
- Tools: `.agents/tools/ultimate_play.ps1` (play checks), `.agents/tools/ultimate_editor.ps1` (edit-mode facts).

Changed (each hook defaults to the old behaviour):
- `PlayerController.cs`: `buffSpeedMultiplier` (normal movement only, not the dash) and `GrantIFrames(seconds)`.
- `PlayerStamina.cs`: `CostMultiplier`, `CurrentDodgeCost`. `CanDodge` and `TryConsumeDodge` use the current cost. `DodgeCost` still returns the serialized 25.
- `PlayerMana.cs`: `RegenPaused`. Summary comment updated.
- `PlayerStrike.cs`: `damageMultiplier`, `hideStreak`, `AimDirection`, `BodyCenter`, and the event `OnStrikeLanded(point, weak)`.
- `PlayerInputHandler.cs`: `Ultimate` action on `<Keyboard>/r` and the event `OnUltimate`.
- `Assets/Scripts/Boss/WeakPoint.cs`: `Shatter(float damageMultiplier = 1f)`. `shatterDamage` stays 15.
- `GameManager.cs`: same-frame guard (`stateChangedFrame`). `Restart()` cancels the form first. Doc comment updated.
- `GameHUD.cs`: "Not enough mana" feedback, cast flash, and the ultimate duration row.
- `SceneBuilderCommon.cs`: BuildPlayer adds an `UltimateFX` child plus PlayerUltimate and UltimateFx. BuildCommonHUD adds the `UltimateRow` (ULT label and bar). The ControlsHint now includes "R Ultimate".
- `.agents/tools/player_editor.ps1`: hint expectation updated to the new string.
- Regenerated `Assets/Scenes/Village.unity`, `BossArena.unity`, `SakuraFalls.unity`.
- `.meta` files of the 30 frame PNGs under `Assets/Art/VFX/VFX*/Frames/`. The whole `Assets/Art/VFX` folder was already untracked.

## VFX import and use

Every frame is imported as a Sprite in Single mode. Settings: FullRect mesh, Point filter, Uncompressed, no mipmaps, Clamp, alphaIsTransparency, custom pivot. Frames are ordered by the number after `frame`. All effects use the material `Sprite-Unlit-Default` (alpha blend), so 2D lights do not dim them.

| VFX | Frames | PPU | Pivot | Use | fps / loop | Placement / sort order |
|---|---|---|---|---|---|---|
| VFX1 | 4 (256x128) | 64 | (0.5,0.5) | **Summon** during the 0.5 s cast | 8, once (0.5 s) | 3 copies under `Player/UltimateFX` at (0,0.7), rotated 0/+60/-60 (a starburst). Order 6, in front of the body |
| VFX2 | 4 (256x128) | 64 | (0.07,0.5) | **Attack slash** in the form. Replaces the thin ThrustStreak, which is hidden | 28, once (0.143 s) | Body centre + aim x 0.6, rotated to the aim. Order 5 |
| VFX3 | 5 (128x256) | 80 | (0.5,0.13) = impact starburst | **Hit bolt** on every strike that lands in the form (weak point or token hit). Visual only | 18, once (0.28 s) | World pool of 3 at the hit point. Order 25 |
| VFX4 | 5 (128x256) | 80 | (0.5,0.08) = bolt tip | **Dissipate**: a bolt strikes the feet as the form ends | 12, once (0.42 s = dissipate) | Under `UltimateFX` at the feet. Order 6 |
| VFX5 | 4 (128x128) | 56 | (0.5,0.5) | **The form**: two counter-rotating rings behind the player | 10, loop | Ring A: scale 1, order -1, +200°/s. Ring B: scale 0.75, alpha 0.7, order -2, -140°/s, start frame 2. Centre (0,0.7), raised with the jump. Both inside the player SortingGroup, behind the body (0) and above the shadow (-40) and water reflection (-39). Fade in 0.15 s; during the dissipate they fade out and shrink to 0.8 |
| VFX6 | 8 (128x128) | 100 | (0.5,0.5) | **Trail** left behind while moving | 16, once (0.5 s), alpha fades over the last 40 % | World pool of 12 under the scene-root `UltimateFxPool`. One spawns every 0.7 u travelled, at feet + (0,0.3), with a random 90° rotation and random flipX. Order -30. When all 12 are busy the oldest is reused. None spawn while standing; spawning stops at dissipate start |

Light2D `UltimateLight` (created at runtime, so it is not in `SceneLighting.lights` and the builder light counts are unchanged): point light, colour (0.45,0.8,1), intensity 1.2, outer 3.2, inner 0.4, shadows off, Perlin flicker ±25 % at speed 14. On cast it pulses 0 -> 3.0 in 0.08 s, then settles to 1.2. On dissipate it fades to 0, then turns off. It only turns on when `SceneLighting.lightsEnabled` is true.

VFX5 world size: 2.29 u across at scale 1 (measured bounds 2.64 in play with the 0.15 s fade/scale settled), around the 1.33 u player.

## Numbers (serialized on PlayerUltimate / UltimateFx)

| Item | Value |
|---|---|
| Cost | Mana must be full (100/100). Activation spends all of it. Otherwise: refused, mana unchanged, mana bar flashes red for 0.35 s, floating "Not enough mana" (throttled to once per 0.4 s) |
| Cast | 0.5 s, rooted (`LockMovement`), i-frames 0.5 s, camera shake 0.3 for 0.3 s, screen flash (0.6,0.9,1,0.45) for 0.3 s, light pulse |
| Form | 10 s, then a 0.42 s dissipate. Buffs stay on during the dissipate |
| Move speed | x1.25: 5 -> 6.25 u/s on land, 4.5 -> 5.625 on water. Dash speed unchanged |
| Damage | x1.5: weak point 15 -> 22.5, token hit 0.25 -> 0.375. Applies to the dummy and the boss |
| Dash cost | x0.5: 25 -> 12.5 |
| Mana regen | Paused from cast start to the end of the form. Potions still add mana |
| HUD | `UltimateRow` (y 15..25 at 1920x1080, under the mana bar at 35..53), cyan (0.35,0.95,1). Full during the cast, drains over the form, hidden otherwise |

## R handling

- The player's `Ultimate` action on R calls `PlayerUltimate.TryActivate()`. GameManager keeps its own restart action.
- During play, GameManager restarts only when `State != Playing`, so R is the ultimate only.
- On the end screen (Won/Lost), `controller.CanAct` is false, so the ultimate refuses silently (no mana hint) and GameManager restarts.
- Same-frame guard: `SetState` records `Time.frameCount`, and the restart requires `frameCount > stateChangedFrame`. One press that activates the form and also coincides with the fight ending does not restart.
- `Restart()` (the inventory reset path) calls `PlayerUltimate.Cancel()` first.
- The end-screen sub text stays "Press R to restart". The controls hint is now `WASD Move  LMB Attack  RMB Dash  Space Jump  Shift Focus  R Ultimate  E Interact  M Map  I Inventory  1/2/3 Items`.

## State machine and cleanup

`Idle -> Casting -> Active -> Dissipating -> Idle`.

`TryActivate` refuses silently (`NotReady`) in these cases:
- already in the form;
- `!CanAct` (not playing, dashing, striking or in recovery, landing lag, dead, a panel open);
- jumping;
- focusing;
- the frame a panel opened or closed;
- `TravelService.IsTraveling`.

It refuses with `NotEnoughMana` when mana is not full.

Cancel paths (idempotent: buffs back to 1 and regen resumed, then `OnEnded(true)`, then UltimateFx hides every renderer, pooled object and the light, and resets `hideStreak`):
- player death;
- `GameManager.OnStateChanged` to Won or Lost;
- travel start;
- `GameManager.Restart()`;
- `OnDisable`.

## Decisions

1. Logic and visuals are split into PlayerUltimate and UltimateFx, the same pattern as the existing PlayerController / PlayerAnimator / WaterWalker.
2. A SpriteFramePlayer component plays the frames instead of Animator clips, because pooled one-shots and phase-offset loops restart cheaply this way. The frames live in a single generated `LightningVfxSet.asset`.
3. Import uses a scoped postprocessor plus `EnsureAll()`, the same pattern as PlayerSprite*.
4. The material is Sprite-Unlit-Default with alpha blend. The art has semi-transparent halos, and additive blending would wash out on the bright ground.
5. The light is created at runtime, outside `SceneLighting.lights`. Builder counts are unchanged (Village 19, Arena 9, Sakura 4).
6. The rings, summon, slash, dissipate bolt and light live under `Player/UltimateFX`, not under `Visual`. This leaves the WaterWalker reflection and the PlayerHealth blink list untouched.
7. The trail and hit bolts are world objects in a scene-root pool (not DontDestroyOnLoad), so they die with the scene.
8. Buffs are multiplier hooks that default to 1. No serialized gameplay value changed, and no boss values changed.
9. Buffs last through the 0.42 s dissipate ("dissipate effect, then buffs end"). The trail stops, and the HUD bar reaches 0, at dissipate start.
10. Activation is also refused while focusing (Shift held), in addition to the brief's list. Only the mana refusal gives feedback.
11. Mana potions still work during the form; only passive regen pauses.
12. Timers use scaled time: pause and hit-stop freeze the form.
13. VFX5 is a full ring in the art. "Spinning around at the back" is therefore two counter-rotating rings fully behind the body, not an ellipse orbit. Screenshots read well, so the y-squash option (`ringSquash`) stays at 1.
14. VFX3 bolts appear on every landed strike in the form, as a visual only. They deal no extra damage.
15. Frames use the FullRect mesh type, so the sprite rotations (summon, slash, trail) keep the whole cell.
16. While the player is being disabled or destroyed, UltimateFx only disables renderers instead of calling SetActive, which Unity does not allow during deactivation.

## Verified (commands run, results)

Logs: `e:\Demo\Temp\mcp_log_ultimate.txt` (the final play run is copied to `e:\Demo\Temp\ult\ultimate_play_final.txt`), `mcp_log_player.txt`, `mcp_log_strike.txt`, `mcp_log_sakura.txt`, `mcp_log_inventory.txt`.

**Compile:** `art_common.ps1 Compile` -> console "Retrieved 0 log entries" (0 errors, 0 warnings). The types PlayerUltimate, UltimateFx and LightningVfxSetup all resolve. During the later compile in `player_editor.ps1`, the console showed one MCP plugin message ("[WebSocket] Unexpected receive error"). It comes from the MCP bridge, not from project code.

**VFX import:**
- `Tools/Lightning VFX/Rebuild Import` was run twice. Both runs logged `[LightningVfxSetup] reimported=0 VFX1=4 VFX2=4 VFX3=5 VFX4=5 VFX5=4 VFX6=8`. The first run already showed 0 because Unity reimported the frames through the new postprocessor while compiling it.
- Edit-mode check: summon=4 slash=4 strike=5 dissipate=5 aura=4 trail=8; material Sprite-Unlit-Default; aura PPU 56; strike pivot (64.00, 33.28) px; slash pivot (17.92, 64.00); aura bounds 2.29 u; filter Point; mips 1; VFX4 frame3 Single / Uncompressed / Clamp.
- SHA-256 of all 53 source files under `Assets/Art/VFX` (PNG, PSD, GIF) is identical before and after (`Temp/ult/vfx_hash_before.txt` vs `vfx_hash_after.txt`).

**Builders:** `player_editor.ps1 -SkipShots` (rebuilds Village, Boss Arena and Sakura Falls in that order):
- Village: `lights=19 shadowLights=5 casters=80 homes=11 npcs=10 portals=2`.
- Arena: `lights=9 shadowLights=4 casters=10`.
- Sakura: `lights=4 shadowLights=0 casters=2 colliders=15 occluders=7 lakeIslands=4`.
- Console was empty after each build, and no scene was dirty. Build Settings order: PASS.
- Player facts: PASS in all 3 scenes, including the new hint text.
- Hint fit: PASS. The hint text box is (804.8, 8, 1085x22) at the 1920x1080 reference; the focus bar is at y 51..69.

**Edit-mode ultimate facts:** `ultimate_editor.ps1` -> PASS in all 3 scenes. Covered: refs wired, empty `UltimateFX` child, `hud.ultimate` set, `UltimateRow` inactive and below Flash, ultimate bar (112,15,220x10) disjoint from the mana bar (112,35,220x18), VFX set counts.

**Play mode:** `ultimate_play.ps1`, final run 17:14. 33 PASS, 0 FAIL, no exceptions. All presses went through the real R / LMB / RMB / Space / Shift bindings via the PreUpdate `InputState.Change` driver.
- (a) R at mana 70: state Idle, dMana 0.000, one NotEnoughMana refusal, one "Not enough mana" text, mana fill RGBA(1,0.2,0.2), no cast.
- (b) R at full mana: state Casting, mana 0, i-frames True, 3 VFX1 summons active (order 6), light on (cast pulse intensity 2.3-2.6). Holding move during the cast gives velocity (0,0) with canAct False.
- (b) Active after 0.5 s: ring A order -1 and ring B order -2 against the body at 0, all in the same SortingGroup; material Sprite-Unlit-Default; light on (intensity about 1.3, shadows off). Ring A rotated by about 50° in 0.25 s. Mana stayed 0 for 2 s (regen paused).
- (c) Standing 2 s in the form: trailSpawned=0, activeTrail=0.
- (c) Moving: path 15.63 u, trailSpawned 22, expected 22.3; speed 6.250. The pool stayed at 15 children (12 trail + 3 bolts) over 15.3 s with at most 5 trail sparks active. The second form in the refusal / frame-time drive brought total spawned trail to 38-46 without any new instantiation.
- (d) Dash in the form: stamina 100.0 -> 87.5 (current cost 12.5, base 25).
- (d) Dojo weak point: `22.5(weak)`. The VFX2 slash was active with the aim rotation and ThrustStreak was disabled. A VFX3 HitBolt was at the weak point (distance 0.00). Body hit `0.375` with a VFX3 bolt active.
- (d) HUD: UltimateRow active, fill 0.219 -> 0.179 in 0.4 s, colour (0.35,0.95,1).
- (e) At about 11.4 s: Dissipating, VFX4 active, buffs still 1.25. About 0.42 s later: Idle, all FX off, light off, ended=1, cancelled=0. Afterwards: speed 5.000, dash 100 -> 75, weak point `15(weak)` with no bolt, mana regenerating (3.99 -> 17.12), hideStreak False, UltimateRow inactive.
- (f) Refusals: mid-air (jumping=True), during a dash (dodging=True), inventory open, Shift focusing (IsFocusing True, R performed), and already in the form (mana re-filled to 100 stayed 100, LastActivationFrame unchanged). Result: 1 cast total (the intended one), 0 mana refusals, no hint text. `Cancel()` turned all FX off and set the buffs back to 1.
- (g) Sakura lake in the form: onWater True, ripples max 23-25, 6 trail sparks, speed 5.625 (surface 0.9 x buff 1.25). Travelling to the arena by the M list mid-form cancelled the form during the fade. In the arena: one `UltimateFxPool` root, one UltimateFx, all inactive, state Idle, buffs 1.
- (h) Arena, R during the fight: Casting, GameManager Playing, no reload (sinceLoad 4.43 -> 5.53, same GameManager instance). Boss weak point in the form: damage `22.5`. Death mid-form: dead, Lost, all FX off, buffs 1. R on the end screen restarted only: LastActivationFrame unchanged, mana_potion 3 -> 2 (inventory reset), one pool, new player Idle.
- (h2) `GameManager.Restart()` mid-form: clean reload, one pool, all off, Idle, mana full, regen not paused.
- (h3) In one frame, R activated the form and then the boss died (Won): no restart (sinceLoad kept counting, same GameManager), and the form was cancelled with all FX off. The next R press restarted.
- (i) Frame time in the village editor play mode: idle 5.49 ms (547 frames) vs form + moving 6.77 ms (443 frames). An earlier run measured 4.77 ms in both cases, so the difference is within editor noise.
- Console was empty in every scene and at the end. The input setting was restored, Play was stopped, the scene was not dirty, and `Assets/Screenshots` does not exist (all captures are in `Temp/Screenshots`).

**Regressions (no FAIL lines):**
- `strike_play.ps1`: 8 PASS (weak 15, token 0.25, dash 25, no movement on strike, Sakura splash, boss 15).
- `sakura_play.ps1 -SkipShots`: 20 PASS, including the 30 s pool run and FX on/off timing. In the first attempt Play stopped by itself at 16:43-16:44, during the (p) lake walk and again during `sakura_travel`. The cause was not ours to see: no error was logged, and play ended outside the scripts. Rerunning both scripts passed fully.
- `sakura_travel.ps1`: 31 PASS.
- `inventory_play.ps1 -SkipShots`: 67 PASS.
- `player_play.ps1`: 27 PASS (including the arena death and R restart).

**Protected files:**
- SHA-256 is unchanged for BossController.cs, BossHealth.cs, BossWeakPoints.cs, SampleScene.unity and InputSystem_Actions.inputactions.
- `git diff --stat` of the .inputactions and SampleScene files is empty.
- `Library/` was not touched by hand.

**Screenshots** (the summon, standing, trail, attack and Sakura shots are 1280x720 close-up JPEGs from a temporary camera, which renders world only. The HUD shot is the Game view at 1296x408):
- `e:\Demo\.agents\tasks\ultimate\ult_summon.jpg`: VFX1 starburst on the player (the "Not enough mana" text from step (a) is still fading).
- `e:\Demo\.agents\tasks\ultimate\ult_form_standing.jpg`: VFX5 rings behind the player.
- `e:\Demo\.agents\tasks\ultimate\ult_moving_trail.jpg`: VFX6 sparks left behind while running.
- `e:\Demo\.agents\tasks\ultimate\ult_attack_dojo.jpg`: VFX2 slash toward the dummy weak point, the VFX3 bolt striking, and "WEAK POINT 22.5".
- `e:\Demo\.agents\tasks\ultimate\ult_hud_bar.jpg`: HUD with the cyan ULT bar under MANA and the new controls hint.
- `e:\Demo\.agents\tasks\ultimate\ult_sakura_lake.jpg`: the form on the lake with ripples.

## Not verified

- No physical keyboard or mouse pass: every input went through the Input System state driver.
- HUD fit was checked numerically at the 1920x1080 reference only. The HUD screenshot is from the 1296x408 Game view, not a 16:9 window.
- Frame time was measured in editor play mode only, not in a player build.
- To keep the lane clear for the trail and speed measurement, the play script disables `NPCWander` and moves the NPCs near the lane. This is a test-only setup, after a wandering villager blocked one run.
- The README controls section is out of date (it does not list R Ultimate and older controls). It was not edited.

## Update: transform / de-transform sequence (VFX3 + VFX6 + VFX4 ring) and a single VFX5 ring

Nothing committed or staged. This section supersedes the VFX1 summon, the single VFX4 dissipate bolt and the two-ring (A/B) aura described above.

### What changed

- `Assets/Scripts/VFX/SpriteFramePlayer.cs`: `Play(..., bool reversed = false)` plays the same sprite array from the last frame to the first. New read-only `CurrentFrame` (index into the array) and `Reversed`. Existing callers are unchanged.
- `Assets/Scripts/VFX/UltimateFx.cs`:
  - VFX1 is no longer used: the three `Summon_*` objects and their fields are gone. The VFX1 import and the `summon` array in `LightningVfxSet` are untouched.
  - The `DissipateBolt` object (one VFX4 at the feet) is gone.
  - New under `Player/UltimateFX`: `SummonStrike` (VFX3, order 7, local (0, 0.05), so the impact starburst lands on the feet) and `Burst_0..2` (VFX6, order 6, centred at the body (0, 0.7), scale 1.8, rotated 0/120/240). The three rotated copies are there because one VFX6 frame only holds one or two small sparks; with three copies the burst fills the area around the player.
  - New in the world pool `UltimateFxPool`: `RingBolt_0..4` (VFX4, order 0, `spriteSortPoint = Pivot`). Because the VFX4 pivot is the bolt tip, each bolt Y-sorts against the player's SortingGroup (order 0, sorted by the feet) by the ground point it strikes. Bolts in front of the player draw over it, and bolts behind draw behind it.
  - VFX5 is now **one ring** (`AuraRing`). Ring B and its fields are removed.
- `Assets/Scripts/Player/PlayerUltimate.cs`: `castDuration` 0.5 -> **0.75 s** and `dissipateDuration` 0.42 -> **0.75 s**, both still serialized. Nothing else changed: the cast still roots the player and grants i-frames for `castDuration`; the dissipate still does not root; the buffs still last until the dissipate ends.
- The three scenes were rebuilt (`player_editor.ps1 -SkipShots`) because the serialized defaults changed. Builder counts are unchanged.
- Tools: new `.agents/tools/ultimate_seq.ps1` (sequence log and screenshots) and `.agents/tools/ultimate_seq_cancel.ps1` (scene change mid-cast and mid-dissipate). `ultimate_play.ps1` was updated for the new object names, the single ring, the 20-object pool and the longer cast. The (f) "already in form" step moved from 4.3 s to 4.45 s, and the steps after it moved with it.

### Sequence and timings (serialized on UltimateFx / PlayerUltimate)

Transform (cast, 0.75 s, rooted, i-frames, camera shake, HUD flash and light pulse as before):
1. t = 0: `SummonStrike` plays **VFX3 forward** at 16 fps (frames 0..4, 0.31 s). The bolt falls onto the player, and the impact starburst (frame 2) lands at the feet around t = 0.13.
2. t = `burstAt` 0.25 (VFX3 on its spark frame 4, after the impact): `Burst_0..2` play **VFX6 forward** at 16 fps (0.5 s, until the cast ends). The ring starts at alpha 0 and fades in over `auraFadeIn` 0.35 s. The VFX4 ring of bolts starts at the same moment.
3. t = 0.75: the form is Active (buffs on), and the ring is at full alpha.

De-transform (dissipate, 0.75 s, light fades 1.2 -> 0, buffs on until the end):
1. t = 0: `Burst_0..2` play **VFX6 reversed** (frames 7..0, 0.5 s). The ring fades out and shrinks to 0.8 over exactly this 0.5 s. The VFX4 ring of bolts starts at the same moment.
2. t = `dissipateStrikeAt` 0.42: `SummonStrike` plays **VFX3 reversed** (frames 4..0, 0.31 s). The sparks pull together into the starburst, then the bolt pulls back up. It ends at about 0.74 s.
3. t = 0.75: Idle, and every object is hidden.

### VFX4 ring parameters

- `ringBoltCount` 5, evenly spaced on an ellipse with `ringBoltRadius` 1.6 u and `ringBoltSquash` 0.5 (so 1.6 u to the sides and 0.8 u in front and behind).
- A random start angle per sequence, plus ±15° jitter per bolt (`ringBoltJitterDeg`).
- `ringBoltStagger` 0.05 s between bolts (the whole ring takes 0.2 s).
- 14 fps (0.36 s per bolt), `ringBoltScale` 0.7 (1.12 x 2.24 u), random tilt ±8° (`ringBoltTiltDeg`) and random flipX.
- Positions are taken from the player's feet when each bolt spawns, and the bolts stay in the world after that.

### Reverse decision for VFX4

`dissipateRingReverse` = true. On the de-transform the surrounding bolts play VFX4 **backwards**: they start from the faint lingering frames, flare into the full bolt, and end on frame 1 (the short bolt at the top), so they read as pulling back up into the sky. This matches the reversed VFX3 and makes the whole de-transform the transform played backwards. The transform ring plays forward.

### Single VFX5 ring

- `ringCenterY` **1.0** above the feet. `ringScale` **0.5**, which is 1.15 u across, so the ring spans about y 0.43..1.57 and its bottom edge sits at the waist.
- Measured in play: AABB y 0.34..1.66 and width 1.33. The AABB of the rotated square cell is larger than the visible ring.
- Order -1, behind the body (0), in the same SortingGroup. Spins at +200°/s (measured 170° -> 220° in 0.25 s). `ringSquash` 1.
- The player sprite stands about 1.34 u tall (measured on the screenshot: 138 px/u, feet to head about 185 px), so the ring sits around the chest, back and head and does not reach the feet.
- The first try was centre 0.9 / scale 0.4. On the screenshot it was almost fully hidden behind the body, so I changed it to 1.0 / 0.5.
- `body.bounds` reports the whole 5.33 u sprite cell (y -2.0..3.33), so it could not give the visible height. I measured the height from the screenshot instead.

### Test log (`ultimate_seq.ps1`, Village, real R press; times are seconds from the press; copy in `Temp/ult/ultimate_seq_final.txt`)

```
0.03 ult>Casting; VFX3 SummonStrike start reversed=False frame=0 local=(0,0.05) order=7
0.26 VFX6 Burst start reversed=False frame=0 copies=3 scale=1.8 size=2.30 strikeFrame=4
0.26 VFX4 RingBolt_0 off=(0.61,-0.74) ellipseR=1.00 ang=-67 rotZ=-5 flipX=True order=0 sortPoint=Pivot front
0.31 VFX4 RingBolt_1 off=(1.59,-0.07) ang=-5 front     0.32 VFX3 SummonStrike end frames=0,1,2,3,4
0.36 VFX4 RingBolt_2 off=(0.60,0.74) ang=68 behind     0.41 RingBolt_3 off=(-1.11,0.58) ang=134 behind
0.49 VFX4 RingBolt_4 off=(-1.29,-0.47) ang=-144 front
0.76 ult>Active; VFX6 Burst end frames=0(a0.00),1(a0.19),2(a0.36),3(a0.55),4(a0.72),5(a0.90),6(a1.00),7(a1.00)   [aN = ring alpha]
3.76 ult>Dissipating; VFX6 Burst start reversed=True frame=7
3.76-4.00 VFX4 RingBolt_0..4 start reversed=True frame=4, ellipseR=1.00, 3 front / 2 behind
4.18 VFX3 SummonStrike start reversed=True frame=4
4.26 VFX6 Burst end frames=7(a1.00),6(a0.87),5(a0.75),4(a0.62),3(a0.49),2(a0.37),1(a0.25),0(a0.12) ringAlpha=0.00
4.50 VFX3 SummonStrike end frames=4,3,2,1,0
4.52 ult>Idle fxOn=none light=False
PASS after the de-transform: fxOn=none light=False vfx1SpriteFrames=0 ended=1 cancelled=0 poolChildren=20 fxChildren=7
```

- **VFX1 never used:** every frame, the script checked all renderers under `UltimateFX` and in the pool against the VFX1 sprites and found 0 hits.
- `fxChildren` = 7: AuraRing, SummonStrike, Burst_0..2, Slash, UltimateLight. The form duration was shortened to 3 s for this run only, at runtime.

**Cleanup (`ultimate_seq_cancel.ps1`):**
- Travel from the village mid-cast (Burst, AuraRing and RingBolts on): cancelled during the fade. Sakura: one pool, all off, Idle, buffs 1. PASS.
- `Cancel()` mid-dissipate: all off. PASS.
- Travel from Sakura mid-dissipate: Arena, one pool, one UltimateFx, all off. PASS.
- Console empty.

**Regression (`ultimate_play.ps1`, 17:47-17:49): 33 PASS, 0 FAIL, console empty in every scene.** It covers:
- the mana refusal and the activation (SummonStrike active, mana 0, i-frames, light);
- the single ring (order -1, same SortingGroup, rotating);
- regen paused;
- the trail (22 spawned for 15.63 u, expected 22.3; speed 6.25; none while standing);
- the pool bounded at 20 (12 trail + 3 hit bolts + 5 ring bolts);
- dash 12.5, weak point 22.5, body 0.375, the VFX2 slash and the VFX3 hit bolt;
- the HUD bar;
- the dissipate (reversed Burst on), then the clean end, then normal values (5.0, 25, 15, regen back);
- the refusals;
- Sakura lake 5.625 and travel cleanup;
- the arena: ultimate without reload, 22.5, death cancel, R restart only, Restart() mid-form, the same-frame guard.

**Compile and build:**
- Compile: 0 errors and 0 warnings from project code. The only console line was the MCP plugin's "[WebSocket] Unexpected receive error", as in earlier runs.
- Builders: Village `lights=19 shadowLights=5 casters=80 homes=11 npcs=10 portals=2`, Arena `lights=9 shadowLights=4 casters=10`, Sakura `lights=4 shadowLights=0 casters=2 colliders=15 occluders=7 lakeIslands=4`. Console empty after each build.
- Player facts and hint fit: PASS in all 3 scenes. `ultimate_editor.ps1`: PASS in all 3 scenes (cast=0.75, diss=0.75).
- The VFX import was not rerun: no import setting changed.

### Screenshots (1280x720 JPEG, temporary world-only camera, in `e:\Demo\.agents\tasks\ultimate\`)

- `ult_tf_vfx3.jpg`: the VFX3 bolt striking down onto the player (transform, t = 0.13).
- `ult_tf_burst_ring.jpg`: the VFX6 burst around the player, VFX4 bolts striking around (front ones over the player, back ones behind), and the ring fading in.
- `ult_form_standing.jpg`: the single ring around the back and head while standing.
- `ult_moving_trail.jpg`: the ring while running, with VFX6 trail sparks behind.
- `ult_detf_vfx6.jpg`: the de-transform with the reversed VFX6 and the reversed VFX4 ring.
- `ult_detf_vfx3.jpg`: the reversed VFX3 (starburst pulling back into the bolt).

### Not verified

- No physical keyboard pass: every input came through the Input System state driver.
- The ring is thin at scale 0.5 (that is how the art looks). It reads clearly in front of the dirt path and less clearly over grass. No HUD or Game-view screenshot was retaken; the HUD did not change.
- The `strike_play`, `sakura_play`, `inventory_play` and `player_play` regressions were not rerun. Their code paths were not touched, except the new optional `reversed` argument on SpriteFramePlayer, which defaults to the old behaviour.
- With the 0.75 s cast, R activation now roots the player 0.25 s longer than before. This follows from the requested sequence length.

## Update: VFX2 movement trace in the form, VFX1 on perfect dodge

Nothing committed or staged. This section supersedes the VFX6 trail rows above (VFX6 now appears only in the transform burst and the reversed de-transform burst, both unchanged).

### What changed

- `Assets/Scripts/VFX/UltimateFx.cs`: the world trail pool now plays **VFX2** (`vfx.slash`) instead of VFX6. Each streak is placed with the VFX2 pivot (left end, (0.07,0.5)) just behind the player and rotated to point **opposite to the movement**, so it runs back along the path. The direction is the last per-frame movement delta. A random flipY varies the zigzag. Spacing is still distance-based, none spawn while standing, and steps longer than `teleportDistance` (2 u) are ignored. Objects keep the names `Trail_0..5` and the `TrailSpawned` / `ActiveTrailCount` API.
- `Assets/Scripts/VFX/SpriteFramePlayer.cs`: new `unscaledTime` field (default false, so existing users are unchanged).
- New `Assets/Scripts/VFX/PerfectDodgeFx.cs`: subscribes to `PlayerController.OnPerfectDodge` and plays VFX1 (`vfx.summon`) from a pool of 2 under a new `Player/PerfectDodgeFX` child. Works in and out of the form (it does not depend on PlayerUltimate). Hidden on disable.
- `Assets/Scripts/Editor/SceneBuilderCommon.cs` (BuildPlayer): adds the `PerfectDodgeFX` child and the `PerfectDodgeFx` component (vfx set, controller, fxRoot). The 3 scenes were rebuilt (`player_editor.ps1 -SkipShots`); builder counts unchanged (Village lights=19 shadowLights=5 casters=80 homes=11 npcs=10 portals=2, Arena lights=9 shadowLights=4 casters=10, Sakura lights=4 shadowLights=0 casters=2 colliders=15 occluders=7 lakeIslands=4), console empty, no dirty scene.
- PlayerController, FocusSystem, TimeController and GameHUD are unchanged: the white flash, the 0.35 s slow-mo at 0.3, the +40 % focus and the cyan ring all stay.
- The VFX2 attack slash in the form is kept as it was. In the screenshots the trace sits low behind the player and fades in 0.33 s, while the slash is at the body toward the aim, so they do not read as the same thing.
- Tools: new `.agents/tools/dodgefx_play.ps1`. `ultimate_play.ps1` and `ultimate_seq.ps1` now compute the expected pool size (`trailPool + strikeBoltPool + ringBoltCount`) instead of the hard-coded 20 / 12.

### Trail parameters (serialized on UltimateFx)

| Field | Value | Note |
|---|---|---|
| `trailSpacing` | 1.0 u (was 0.7) | one streak per 1 u travelled, about 6 per second at 6.25 u/s |
| `trailScale` | 0.55 | the visible streak is about 1.75 u long, so consecutive streaks overlap a little |
| `trailFps` / frames | 12 fps x 4 = 0.33 s | `trailFadeTail` 0.5 (alpha fades over the second half) |
| `trailAlpha` | 0.85 | |
| `trailYOffset` / `trailBackOffset` | 0.35 / 0.15 u | start of the streak: lower body, slightly behind |
| `trailOrder` | -30, Default layer, world pool | always below the player SortingGroup (0), so the trace is behind the player in every direction (including moving up, where it runs down from the feet); above the Ground layer (water ripples at -80, petals at -85) |
| `trailPool` | 6 (was 12) | at most 3 active in practice; round robin reuses the oldest |

The first try was scale 0.45. On the screenshot the streaks were short with gaps between them, so I raised it to 0.55.

### Perfect-dodge VFX decisions (serialized on PerfectDodgeFx)

- VFX1, 4 frames at 10 fps (0.4 s), fade over the last 35 %, scale 0.6 (2.4 u wide), centred at (0, 0.7) above the feet, order 8 inside the player SortingGroup (in front of the body at 0), material Sprite-Unlit-Default. It follows the player during the dash.
- Rotated to the dodge direction (`controller.Facing`, which TryDodge sets to the dash direction). For a leftward dodge the sprite is mirrored (flipX) instead of turned upside down.
- **Time mode: unscaled.** The slow-mo runs at timeScale 0.3 for 0.35 s real time. On scaled time the 4 frames would last 1.33 s real time and look nearly frozen; on unscaled time they play in 0.4 s real time, all during the slow-mo (measured: frames 0,1,2,3 at 0.02 / 0.10 / 0.21 / 0.30 s, every one at timeScale 0.3).
- **The cyan ring is kept.** VFX1 is a thin horizontal bolt; the expanding cyan ring is the clear "perfect" timing cue, and the two read well together on the screenshot (bolt across the body, ring around it).
- Pool of 2, so a second perfect dodge (cooldown 1 s) never cuts the first one short.

### Test results

- Compile: console 0 errors, 0 warnings (after each change). One earlier compile showed only the MCP plugin's "[WebSocket] Unexpected receive error".
- Edit mode, all 3 scenes: `PerfectDodgeFx` present and wired (vfx set with 4 VFX1 frames, controller, empty `PerfectDodgeFX` child), trailScale 0.55, trailPool 6, spacing 1: PASS x3. `ultimate_editor.ps1`: PASS x3. `player_editor.ps1` facts and hint fit: PASS x3.
- `dodgefx_play.ps1` (Village, real RMB / R through the input driver; log copy `Temp/ult/dodgefx_final.txt`): 10 PASS, 0 FAIL, console empty.
  - Normal dodge: 1 dodge, 0 perfect events, VFX1 played 0, no burst active.
  - Perfect dodge outside the form (telegraph circle on the player, hit in 0.15 s, RMB dash right): 1 perfect event, VFX1 played, 4 frames advanced during the slow-mo (see above), rotZ 0, width 2.40, then inactive.
  - In the form: standing 1 s spawned 0. Right: 5 streaks, rotZ 180. Left: 7, rotZ 0. Up: 7, rotZ 270. Down: 8, rotZ 90. Max rotation error 0.0°, mean gap 1.00 u in every direction, streak tip pointing back along the path. The right run was cut short by an obstacle after about 5 u, so it has fewer streaks.
  - Perfect dodge in the form (dash up): VFX1 played, rotZ 90, 4 frames during the slow-mo, form buffs unaffected.
  - Two forms over 27 s (the second with 10 s of back-and-forth): pool max 14 children (6 trail + 3 hit bolts + 5 ring bolts), active trail max 3, 89 streaks spawned, **0 frames with a VFX6 sprite in the world pool**, 0 trail objects showing a non-VFX2 sprite, clean end (all off, Idle).
- `ultimate_play.ps1` (log `Temp/ult/ultimate_play_vfx2trail.txt`): 33 PASS, 0 FAIL, console empty in all 3 scenes. Trail: path 15.63 u, 15 spawned, expected 15.6. Sakura lake in form: ripples max 25, 4 streaks, speed 5.625. Travel mid-form, death, R restart, Restart() and the same-frame guard all pass.
- `ultimate_seq.ps1` + `ultimate_seq_cancel.ps1` (log `Temp/ult/ultimate_seq_vfx2trail.txt`): 10 PASS, 0 FAIL. The sequence is unchanged, VFX1 never appears under `UltimateFX` or in the pool, pool 14 after the end; mid-cast travel, mid-dissipate Cancel() and mid-dissipate travel leave nothing behind.

### Screenshots (1280x720 JPEG, temporary world-only camera, in `e:\Demo\.agents\tasks\ultimate\`)

- `ult_trace_right.jpg`: walking right in the form, two VFX2 streaks trailing to the left at hip height, behind the player.
- `ult_trace_up.jpg`: walking up in the form, vertical VFX2 streaks below the player.
- `perfect_dodge_vfx1.jpg`: perfect dodge outside the form, mid-dash: VFX1 bolt across the body, the cyan ring and the red telegraph.

### Not verified

- A perfect dodge was played only in the Village (against a script-spawned telegraph). In the arena and Sakura only the edit-mode wiring and the absence of exceptions were checked. The component is the same in all 3 scenes, and the arena boss telegraphs use the same `ThreatRegistry` path.
- No physical keyboard or mouse pass.
- `strike_play`, `sakura_play`, `inventory_play` and `player_play` were not rerun. Their code paths are unchanged apart from the new `PerfectDodgeFX` child on the player, which is not under `Visual` (the water reflection and the hit blink only use `Visual`).
- During a pause opened right after a perfect dodge, the VFX1 burst keeps playing for up to 0.4 s (unscaled time). I accepted this.

## Update: small VFX2 sparks under the feet, bigger and brighter ring, VFX1 only in the form

Nothing committed or staged. This section supersedes the trail table and the perfect-dodge "in and out of the form" decision of the previous section.

### What changed

- `Assets/Scripts/VFX/UltimateFx.cs`
  - **Trail (VFX2):** each spark is centred on the feet. The VFX2 import pivot (0.07,0.5) is unchanged (the attack slash uses it); in code, the transform is shifted back by the rotated sprite centre (`sprite.bounds.center`), so the visual centre lands on the feet. The spark is small and flat, along the movement (tip pointing back), and foreshortened for up/down moves (3/4 view). Live sparks **follow the feet** for their short life (stored per-spark offset, applied in LateUpdate), so they crackle under the player instead of being left behind along the path. A small random offset (�0.1 x, �0.04 y) and random flipY make consecutive sparks differ.
  - **Ring (VFX5):** bigger, centre raised, and an additive glow copy `AuraRingGlow` (child of `AuraRing`, so it shares the spin, scale, fade and visibility; the frame and alpha are copied every LateUpdate).
- `Assets/Scripts/VFX/PerfectDodgeFx.cs`: new `ultimate` field (GetComponent fallback). VFX1 plays only when `PlayerUltimate.State` is Active or Dissipating.
- `Assets/Scripts/VFX/LightningVfxSet.cs`: new `additiveMaterial`. `Assets/Scripts/Editor/LightningVfxSetup.cs` creates `Assets/Art/VFX/Generated/LightningAdditive.mat` (shader `Demo/SpriteAdditive`, Blend One One, already in the project for Sakura) and assigns it. No texture import changed.
- `Assets/Scripts/Editor/SceneBuilderCommon.cs`: wires `PerfectDodgeFx.ultimate`. The 3 scenes were rebuilt (`player_editor.ps1 -SkipShots`, twice: after the first change and after adding `trailJitter`). Builder counts unchanged: Village lights=19 shadowLights=5 casters=80 homes=11 npcs=10 portals=2, Arena lights=9 shadowLights=4 casters=10, Sakura lights=4 shadowLights=0 casters=2 colliders=15 occluders=7 lakeIslands=4.
- Tools: `dodgefx_play.ps1` now expects no VFX1 outside the form, detects spark spawns from `TrailSpawned` (sparks move now), checks every live spark's centre against the feet every frame, and checks the visible length. Its perfect-dodge screenshot is taken in the form. `ultimate_play.ps1` and `ultimate_seq.ps1` needed no change (the ring check is `order < body order`; the glow is not a direct child of `UltimateFX`, so `fxChildren` stays 7).

### Before / after (serialized on UltimateFx)

| Field | Before | After |
|---|---|---|
| `trailScale` | 0.55 (uniform) | 0.19 length, x `trailThickness` 0.6 = 0.114 height |
| visible spark length | about 1.75 u | 0.61 u left/right, 0.30 u up/down (`trailGroundSquash` 0.5); cell 0.76 x 0.23 u |
| placement | start 0.35 u above the feet, 0.15 u behind, left in the world | centre on the feet (`trailYOffset` 0) + jitter �0.1/�0.04 (`trailJitter`), follows the feet |
| `trailSpacing` | 1.0 u | 0.5 u (about 12 per second at 6.25 u/s) |
| `trailFps` | 12 (0.33 s) | 14 (0.29 s), fade over the second half (`trailFadeTail` 0.5) |
| `trailPool` | 6 | 8 (max 5 active measured, round robin) |
| `trailOrder` | -30 | -30 (Default layer: under the player SortingGroup 0, above the ground layers, water ripples -80, petals -85) |
| `trailBackOffset` | 0.15 | removed |
| `ringScale` | 0.5 (1.15 u visible ring) | 0.65 (+30 %, 1.49 u) |
| `ringCenterY` | 1.0 | 1.1, so the visible ring spans about y 0.36..1.84 (hips to above the head); before 0.43..1.57 |
| measured ring AABB (rotated cell) | y 0.34..1.66, width 1.33 | y 0.24..1.96, width 1.72 |
| `ringAlpha` | 1 | 1 (already at max) |
| brightness | none | `AuraRingGlow`: additive copy, alpha `ringGlowAlpha` 0.6, scale x `ringGlowScale` 1.06 |
| `ringOrder` | -1 | -2; glow at -1 (`ringGlowOrder`), body 0 |

### Decisions

- **Sparks follow the feet.** With static sparks, the screenshot still showed a line of sparks trailing behind the player while running (each one stays for 0.29 s while the player moves about 1.8 u). Moving the live sparks with the feet keeps them all under the player, which is what was asked.
- **Oriented along the movement** rather than random rotations: on the screenshot the flat zigzag reads as a ground spark; up/down moves give a short vertical spark under the feet.
- **Brightness via an additive copy.** SpriteRenderer colour cannot go above 1 (vertex colour) and `Sprite-Unlit-Default` has no HDR tint. The existing `Demo/SpriteAdditive` shader adds 60 % of the ring frame on top of it, so the cyan bolts move toward white and get a slight halo. The Light2D was left unchanged (1.2) because it only lights the lit sprites around the player, not the unlit ring.
- **VFX1 in Active and Dissipating.** These are the states in which the form buffs apply and the strike slash already shows. Casting is rooted with i-frames, so a dodge cannot happen there anyway. Outside the form, the white flash, the 0.35 s slow-mo at 0.3, the +40 % focus and the cyan ring are unchanged (PlayerController, FocusSystem, TimeController not touched).

### Test results

- Compile: console 0 errors and 0 warnings from project code after each change (one compile showed only the MCP plugin's "[WebSocket] Unexpected receive error").
- Edit mode: serialized values checked in all 3 scenes (ringScale 0.65, centre 1.1, order -2, glow 0.6, additive material `Demo/SpriteAdditive`, trailScale 0.19, spacing 0.5, pool 8, fps 14, `PerfectDodgeFx.ultimate` set). `player_editor.ps1` facts and hint fit PASS x3, `ultimate_editor.ps1` PASS x3, no dirty scene.
- `dodgefx_play.ps1` (Village): 10 PASS, 0 FAIL, console empty.
  - Normal dodge: no VFX1.
  - Perfect dodge outside the form: 1 perfect event, **VFX1 played 0**, no burst frame seen, state Idle.
  - Standing 1 s in the form: 0 sparks.
  - Right / left / up / down: 10 / 15 / 14 / 15 sparks, rotation error 0.0�, mean gap 0.50 u, **max distance from a live spark centre to the feet 0.098 / 0.087 / 0.101 / 0.097 u** (checked every frame for every live spark), visible length 0.61 / 0.61 / 0.30 / 0.30 u.
  - Perfect dodge in the form (dash up): VFX1 played, 4 frames during the slow-mo, rotZ 90.
  - Two forms over 27 s: pool max 16 (8 + 3 + 5), active sparks max 5, 180 spawned, no VFX6 sprite in the pool, clean end.
- `ultimate_seq.ps1` + `ultimate_seq_cancel.ps1`: all PASS, console empty. Sequence order unchanged; ring order -2 behind body 0, alpha fades 0 -> 1 with the burst and 1 -> 0 on the reversed burst; spins 170� -> 219� in 0.25 s; VFX1 never under `UltimateFX` or in the pool; pool 16 after the end; mid-cast travel, mid-dissipate Cancel() and mid-dissipate travel leave nothing behind.
- `ultimate_play.ps1`: 0 FAIL, console empty in all 3 scenes. Trail: 31 sparks for 15.63 u (expected 31.3), none while standing, pool max 16. Frame time idle 5.02 ms vs form + moving 6.35 ms.

### Screenshots (1280x720 JPEG, temporary world-only camera, in `e:\Demo\.agents\tasks\ultimate\`)

- `ult_trace_right.jpg`: running right in the form, a small VFX2 spark under the feet, nothing behind.
- `ult_trace_up.jpg`: running up in the form, short sparks under the feet.
- `ult_form_standing.jpg`: standing in the form, the bigger and brighter ring around the back and head, bottom at the hips.
- `perfect_dodge_vfx1.jpg`: perfect dodge in the form, VFX1 across the body with the cyan ring and the telegraph.

### Not verified

- No physical keyboard or mouse pass.
- The visible spark length uses the ratio measured earlier (visible streak about 0.8 of the 4 u VFX2 cell), not a pixel scan of the sprite; it matches the screenshot.
- A perfect dodge was tested only in the Village. Arena and Sakura were checked for wiring and for no exceptions.
- `strike_play`, `sakura_play`, `inventory_play` and `player_play` were not rerun; their code paths were not touched.

## Update: pvfx lightning (thunderclap, EMP shock ring, storm field, overcharge aura, volt step trail)

Nothing committed, staged or pushed (HEAD still `fa9c1bd`). The source files in `Assets/Art/lightning/<effect>/` were not modified (last written 2026-12-28 19:39, before this run). Only the 27 `.meta` files are new. The folder is untracked.

### What changed

- `Assets/Scripts/Editor/AmbientArtSetup.cs`: the pvfx importer now also covers `Assets/Art/lightning/<effect>/sprite-sheet.png` for thunderclap, emp-shock-ring, storm-field, volt-step-trail and overcharge-aura (`LightningEffects`, `LightningDir`, `EffectDir`, `IsAmbientSheet`, `Ppu`). It applies the same slicing (one rect per manifest frame, the manifest canvas pivot) and the same settings as the other sheets: Sprite Multiple, Point, Uncompressed, no mipmaps, Clamp, Full Rect. The postprocessor enforces them, and the menu `Tools/Ambient/Reimport Sheets` reruns them.
- `Assets/Scripts/VFX/LightningVfxSet.cs`: new frame arrays and per-frame ms arrays (`thunderclap`, `empRing`, `stormField`, `voltStep`, `overcharge` plus `*Ms`), and `Fps(ms)`, which returns 1000 x frames / total ms.
- `Assets/Scripts/Editor/LightningVfxSetup.cs`: `EnsureAll()` loads the five clips through `AmbientArtSetup.Load` into `LightningVfxSet.asset`.
- `Assets/Scripts/VFX/UltimateFx.cs`: the new effects (below). Each effect plays at the manifest rate through `LightningVfxSet.Fps`. Every sheet has equal frame durations, so each frame lasts exactly its manifest ms.
- `ringGlowAlpha` went from 0.6 to **0.45**. The additive VFX5 glow copy was lowered because the overcharge aura and the storm field now sit around the same area.
- Scenes rebuilt with the 3 builders. Builder counts are unchanged: Village lights=19 shadowLights=5 casters=80 homes=11 npcs=10 portals=2, Arena lights=9 shadowLights=4 casters=10, Sakura lights=4 shadowLights=0 casters=2 colliders=15 occluders=7 lakeIslands=4. The console was empty after each build, no scene was dirty, and no "Scene(s) Have Been Modified" dialog appeared. Unity was not in Play mode at the start of this run, so nothing had to wait.
- Tools:
  - New `.agents/tools/lightning_play.ps1` with three runs: `-Run A` (village timeline, loops, dashes), `-Run B` (20 s soak plus travel mid-form) and `-Run C` (Sakura lake dash).
  - `ultimate_play.ps1`, `ultimate_seq.ps1` and `dodgefx_play.ps1` now read the expected pool size from `ufx.PoolSize`.
  - `player_editor.ps1`: the hint expectation now ends with `  F1 Admin`. The admin panel had already changed the hint, so the facts check failed before this fix; the failure was not caused by this change.

### Import and PPU (all PPU 32 = sheet pixels at 0.75x the player's PPU 24)

| Effect | Frames x ms | Cell | Pivot (manifest, top-left -> Unity px) | World size at scale 1 | Loop |
|---|---|---|---|---|---|
| thunderclap | 11 x 60 (0.66 s) | 128x112 | (64,72) -> (64,40), the ground flash | 4.0 x 3.5 u canvas | once |
| emp-shock-ring | 16 x 60 (0.96 s) | 96x64 | (48,36) -> (48,28), the ellipse centre | 3.0 x 2.0 u (already a flat 3/4 ellipse, no extra squash) | once |
| storm-field | 24 x 60 (1.44 s) | 124x129 | (62,95) -> (62,34), the ground ring centre | 3.88 x 4.03 u canvas, ring about 3.1 u wide | loop |
| volt-step-trail | 13 x 60 (0.78 s) | 64x48 | (32,24) -> (32,24), the centre | 2.0 x 1.5 u canvas, zigzag about 1.25 u | once |
| overcharge-aura | 16 x 65 (1.04 s) | 64x64 | (32,34) -> (32,30), the circle centre | 2.0 x 2.0 u, circle about 1.75 u around the 1.33 u body | loop |

Import check (edit mode): the counts are 11/16/24/13/16, `SettingsOk` is true for all five, and the pivots match the `.unity.json` files (for example, thunderclap 0.357 x 112 = 40 px). The log line was `[LightningVfxSetup] ... thunderclap=11f/60ms emp-shock-ring=16f/60ms storm-field=24f/60ms volt-step-trail=13f/60ms overcharge-aura=16f/65ms`. Every effect uses `Sprite-Unlit-Default`, like the existing lightning VFX. The art has dark outline pixels, which alpha blending keeps.

### Placement, timing and sort orders

| Effect | Where | When | Order |
|---|---|---|---|
| Thunderclap | `UltimateFX/Thunderclap`, local (0,0) at the feet, scale 1 | Once, on the frame the VFX3 `SummonStrike` reaches `castImpactFrame` 2 (the impact starburst): t = 0.129 s after R, before `burstAt` 0.25. Plays 0.66 s. Adds a camera shake of 0.18 for 0.15 s | 8, in front of the body (0), the VFX6 burst (6) and the VFX3 strike (7) |
| EMP shock ring | World pool `EmpRing_0..1`, at the feet | Same frame as the thunderclap (0.129 s). **Also at the start of the de-transform**, played forward | -28 on Default: on the ground, under the player SortingGroup (0), above the spark trail (-30) |
| Storm field | `UltimateFX/StormField`, pivot on the feet. Its local y is offset by the jump height, so the ground ring stays on the ground during a jump | Loops from Active. Fades in over `loopFadeIn` 0.35 s to alpha 0.85, then fades out with the reversed VFX6 (0.5 s, the same curve as the VFX5 ring) | -3, the whole effect behind the VFX5 ring (-2), the glow (-1) and the body (0) |
| Overcharge aura | `UltimateFX/OverchargeAura`, pivot at (0,0.7) on the body centre. Rises with the jump | Same fades as the storm field, to alpha 0.9 | 4, in front of the body, under the slash (5) |
| Volt step trail | World pool `VoltStep_0..9`, at feet + (0,0.15) | Every RMB dash in Active or Dissipating (the same states as the perfect-dodge VFX1): one at the dash start, then one every `voltSpacing` 0.6 u along the path actually travelled, plus one at the end if the last one is at least 0.3 u back. Rotated to the dash direction (`controller.Facing`, which TryDodge sets). A leftward step is mirrored with flipY so it is not upside down | -29 on Default, on the ground under the player |

### Decisions

- **The impact moment is the VFX3 impact frame (0.13 s), not `burstAt` (0.25 s).** The bolt visibly hits the feet on frame 2, and the VFX6 burst and VFX4 ring follow at 0.25 s as before. Triggering on the frame instead of the clock removed a one-frame lag. The first run started the clap at 0.159 s, one frame after the impact frame at 0.142 s; now both happen at 0.129 s.
- **EMP ring on the de-transform:** yes, played forward at the dissipate start, as the reverse sequence's opening counterpart. Played backwards, it would start on the faint debris frames and would not finish inside the 0.75 s dissipate. HideAll cuts it at the end of the dissipate on frame 12 of 16. Frames 12-15 are nearly invisible, so the cut does not show.
- **Storm field behind, overcharge in front.** The storm's ground ring lies 0.8 u below the feet in front and extends behind, and its bolts come down around the player. With the whole effect behind (-3), the screenshot shows nothing covering the body. The front edge of the ring does not overlap the sprite. The overcharge aura's arcs pass beside and over the body. In front (4), they read as wrapping the character, and the arcs cover very little of the body.
- **Storm field vs. the VFX5 ring:** they do not clash. The storm ring sits on the ground (y -1.06..2.97 canvas, wide ring at the feet), and the VFX5 ring sits around the back and head. The busiest area was the overcharge aura's yellow-blue arcs over the VFX5 glow, so only the glow copy was lowered (0.6 -> 0.45). The storm (0.85) and the overcharge (0.9) stay near full alpha.
- **Volt step orientation** uses the dash direction, not the per-frame movement. A dash scraping a wall otherwise produced a step rotated by 164°.
- **Pools:** `PoolSize` = 8 trail + 3 hit bolts + 5 ring bolts + **2 EMP** + **10 volt steps** = **28** objects in `UltimateFxPool`, all round robin. Up to two dashes overlap (0.78 s life against a 0.63 s dash interval), and the measured maximum was 8 active steps.

### Test results

- Compile: 0 errors and 0 warnings from project code. One compile showed only the MCP plugin's "[WebSocket] Unexpected receive error".
- `player_editor.ps1 -SkipShots`: builds, Build Settings, player facts and hint fit PASS x3. `ultimate_editor.ps1`: PASS x3.
- `lightning_play.ps1 -Run A` (Village; log `Temp/ult/lightning_A.txt`): all PASS, console empty.
  - Dash before the form: 1 dash, 0 volt steps.
  - Timeline from the R press:
    - 0.015 Casting.
    - 0.129: VFX3 impact frame 2, THUNDERCLAP start (frame 0, local (0,0), order 8, 4 x 3.5 u) and EMP `EmpRing_0` start (offset from the feet (0,0), order -28, 3 x 2 u), on the same frame.
    - 0.765: Active. Storm (order -3, width 3.88) and overcharge (order 4, local (0,0.7), width 2.0) start at alpha 0.
    - 0.792: thunderclap end, frames 0..10.
    - 1.093: EMP end, frames 0..15.
    - Alphas every 0.1 s: storm/overcharge 0 -> 0.24/0.26 -> 0.49/0.51 -> 0.73/0.77 -> 0.85/0.90 at 0.35 s, then flat.
  - The loops follow the player while walking: max error 0.0000 for both.
  - In-form dashes:

    | Dash | Length | Steps | Distances from the start (u) | Off the path | Rotation (expected) | Max rotation error |
    |---|---|---|---|---|---|---|
    | Right | 2.52 u | 5 | 0.15, 0.62, 1.21, 1.81, 2.52 | 0.000 | 0° (0°) | 0.0° |
    | Up | 2.52 u | 5 | 0.15 ... 2.55 | 0.000 | 90° (90°) | 0.0° |
    | Left | 2.52 u | 5 | 0.15, 0.62, 1.21, 1.81, 2.35 | 0.000 | 180° (180°) | 0.0° |

  - 4.767: Dissipating. `EmpRing_1` starts at the feet. At +0.24 s the alphas are 0.45/0.48, and both reach 0.00 at +0.5 s.
  - 5.525: Idle, fxOn=none. Over the form the storm showed 24/24 frames and looped 3 times; the overcharge showed 16/16 frames and looped 4 times. 2 EMP rings spawned in total, pool 28.
  - A dash after the form: 0 volt steps.
- `-Run B` (log `Temp/ult/lightning_B.txt`): **20 s soak**, 28 dashes, 140 volt steps. Pool children were always 28 (`PoolSize` 28), with at most 8/10 volt steps and 1/2 EMP rings active. The storm looped 14 times and the overcharge 19 times. **Travel mid-form and mid-dash** to Sakura (storm, overcharge and 3 volt steps on): cancelled during the fade. Sakura afterwards: one pool, fxOn=none, 28 children, Idle, buffs 1. PASS, console empty.
- `-Run C` (Sakura lake; log `Temp/ult/lightning_C.txt`): a dash in the form on the water (onWater True), 5 volt steps on the path (0.15 ... 2.30 u, rotation error 0), 7 ripples active at the same time. After the form: all off, pool 28. PASS, console empty.
- Regressions:
  - `ultimate_seq.ps1` + `ultimate_seq_cancel.ps1` (`Temp/ult/ultimate_seq_lightning.txt`): all PASS. The sequence is unchanged, VFX1 never appears, pool 28 at the end, fxChildren 10 (the old 7 plus Thunderclap, StormField and OverchargeAura). Travel mid-cast, Cancel() mid-dissipate and travel mid-dissipate leave nothing behind.
  - `dodgefx_play.ps1` (`Temp/ult/dodgefx_lightning.txt`): 10 PASS. Trace checks unchanged, perfect dodge VFX1 only in the form, pool max 28 over 27 s.
  - `ultimate_play.ps1` (`Temp/ult/ultimate_play_lightning.txt`): **33 PASS, 0 FAIL**, console empty in Village, Sakura Falls and Boss Arena, so no exceptions in any of the 3 scenes. It covers the arena death cancel, the R restart, Restart() mid-form and the same-frame guard.
- Play mode did not exit by itself during any of these runs.

### Screenshots (1280x720 JPEG, temporary world-only camera, in `e:\Demo\.agents\tasks\ultimate\`)

- `ult_tf_thunderclap_emp.jpg`: the transform impact at 0.36 s. The EMP ring expands on the ground around the feet, the thunderclap spikes rise in front of the player, and a VFX4 ring bolt strikes at the right.
- `ult_form_storm.jpg`: standing in the form. The storm field ring is on the ground around the player with a bolt falling at the left, the overcharge arcs wrap the body, and the VFX5 ring is behind the head.
- `ult_dash_volt.jpg`: a dash to the right in the form, with volt steps along the path behind the player.
- `ult_dash_volt_water.jpg`: the same dash on the Sakura lake, with the volt steps over the water and the ripples.

### Not verified

- No physical keyboard or mouse pass: every input went through the Input System state driver.
- Volt steps were checked for right, left and up dashes. Diagonal and down dashes were not logged, although they use the same code.
- A jump during the form was not screenshotted. The storm's ground offset (local y = -jump height) is in code only; it was not measured in play.
- The thunderclap frame sequence in the first run skipped frame 2, because the screenshot taken that frame caused a hitch. The second run showed all 11 frames.
- The look was judged on Village dirt and on the Sakura lake. The Boss Arena floor was checked only for wiring and for no exceptions.

## Update: electrified paralysis on enemies hit in the form (EMP field under their feet)

Nothing was committed, staged or pushed. Unity was not in Play mode at the start of this run, so nothing had to wait. The Village and Boss Arena scenes were rebuilt twice with their builders (the second time after the tint tuning). No "Scene(s) Have Been Modified" dialog appeared. The Sakura Falls builder did not change, so that scene was not rebuilt. The builder counts did not change: Village lights=19 shadowLights=5 casters=80 homes=11 npcs=10 portals=2, Arena lights=9 shadowLights=4 casters=10.

### What changed

- New `Assets/Scripts/Core/Paralyzable.cs`:
  - The `IParalyzable` interface (`IsParalyzed`, `TryParalyze()`) and the `Paralyzable` component on the enemy root. The component holds the status, the timers and every visual.
  - `canParalyze` is an owner gate (`Func<bool>`). The component raises `OnParalyzed` and `OnRecovered`.
  - `End()` is a normal recovery: the immunity starts and the EMP ring plays its fade-out. `Clear()` is a hard reset: everything is hidden at once and there is no immunity.
  - `[DefaultExecutionOrder(-100)]`: a stun starts in the strike's FixedUpdate and ends before every Update of the frame, so the boss, its coroutine and the telegraphs all see the same state within a frame.
  - Any future enemy gets the status by adding the component (plus an optional gate).
- `PlayerStrike`: new event `OnTargetHit(Component, Vector2, bool)`. It fires next to `OnStrikeLanded` with the shattered `WeakPoint` or the struck `IStrikeTarget` component.
- `PlayerUltimate.HandleTargetHit`: in Active or Dissipating (the same states as the VFX3 hit bolt), it calls `target.GetComponentInParent<IParalyzable>()?.TryParalyze()`. It runs after the damage, so a killing blow is refused by the Dead gate. Both token hits and weak-point hits trigger it.
- `AttackTelegraph`: new `Paused` (`Func<bool>`). While it returns true, `hitAt` and `spawnedAt` both shift by `deltaTime`, so the fill and `TimeToHit` hold and `OnHit` never fires. `Contains` returns false, so a frozen telegraph cannot be perfect-dodged.
- `TrainingDummy`: the gate is `!IsBroken`, and `Clear()` runs when the dummy breaks. On the dummy the status is visual only.
- Builders:
  - `BossArenaBuilder` adds `Paralyzable` to `Boss`: fieldScale 1.35, spark box (0,1.1) 1.2x1.9, label at 3.4, light radius 3.
  - `VillageBuilder` adds it to `TrainingDummy`: fieldScale 0.75, spark box (0,0.75) 0.8x1.3, label at 2.4, light radius 2.
  - Both assign `LightningVfxSet` and the body renderer.
- New tool `.agents/tools/para_play.ps1` with three runs:
  - `-Run A`: arena, real `PlayerStrike` hits.
  - `-Run B`: arena, direct `TryParalyze` at chosen moments, plus the admin freeze, phase 2, the soak and death.
  - `-Run C`: dojo dummy.
  - Log: `Temp/mcp_log_para.txt`.

### Hooks changed in BossController

- `Stunned` is `paralysis.IsParalyzed`. `CanBeParalyzed` refuses during PhaseTransition, when Dead, and when the GameManager is not Playing.
- `OnParalyzed`: velocity 0, `rb.constraints = FreezeAll` (pushes cannot move it), `animator.speed = 0`. `OnRecovered`: the constraints are restored and the animator returns to the last requested speed. `PlayLoop`/`PlayOnce` go through `SetAnimSpeed`, which records the speed and keeps 0 while stunned.
- Every brain timer is paused:
  - `WaitForSeconds` was replaced by `Wait(s)`. It does not count paralysed frames and never returns while paralysed. This covers the intro, combo gaps, burst wave gap and tail, slam tail and recover.
  - `Windup` (the charge and burst telegraphs, and the burst lead into Attack1) holds without the jitter.
  - The slam hop loop holds mid-air.
  - The charge loop holds `elapsed` and stays in the loop while stunned.
  - The idle loop and the top-of-loop hold skip turning and moving.
- `FixedUpdate`: when stunned, velocity is zero and the method returns before the charge velocity and the contact-damage overlap. `ChargeThreat.Contains` is false. Wall hits are ignored while stunned. The `TakeHit` flinch and the `returnToIdle` switch are skipped while stunned.
- Every telegraph the boss spawns gets `Paused = () => Stunned`. Projectiles already in flight keep flying, because only the boss is paralysed.
- `Halt()` (death, player defeat) calls `paralysis.Clear()`. `PhaseTransition()` calls `paralysis.End()` at its start.
- Admin "Freeze boss AI" is untouched (`Frozen` still reads `AdminCheats.FreezeBoss`). The two stack: `HoldFrozen` skips the animation while stunned, and when the paralysis ends under the freeze the boss stays held in Idle.

### Numbers (serialized on Paralyzable)

| | Boss | Dummy |
|---|---|---|
| duration / immunity | 1.2 s / 2.5 s | 1.2 s / 2.5 s |
| EMP field | scale 1.35 = 4.05 x 2.70 u, order -28 Default, outside the SortingGroup | scale 0.75 = 2.25 x 1.50 u |
| tint (`_FlashColor` cyan (0.45,0.95,1), `_FlashAmount`) | 0.20..0.40, Perlin flicker at 18 plus brief pops to the max | same |
| sparks (VFX2, scale 0.16, 26 fps, order 15 in the group) | 4 pooled, one every 0.1 s in a 1.2x1.9 box | 4, 0.8x1.3 box |
| Light2D (point, no shadows, respects SceneLighting.lightsEnabled) | 0.7 intensity flickering, radius 3 | radius 2 |
| "PARALYZED" label (DamageNumber, cyan, 0.9 scale) | at +3.4 | at +2.4 |

Each enemy owns a bounded pool of 6 objects: 1 field at the scene root, 4 sparks and 1 light. The field is destroyed in `OnDestroy`, so it goes with the enemy on travel, restart or scene change. `OnDisable` calls `Clear()`.

### Decisions

- **EMP hold method:** frames 0..7 play once, then frames 3..7 loop (the fully expanded, crackling ring) for the rest of the stun. At the end the ring jumps to the sheet's own fade-out frames 8..15 (0.48 s). The first version finished the current loop before the tail, which kept the ring visible about 0.8 s after the stun. I cut that.
- **Phase transition:** the transition starts at its normal point. In Idle that is at once, because the idle loop exits on `pendingPhase2` even while stunned. Mid-attack, the frozen attack resumes, finishes, and then the transition starts. The transition then calls `End()`: the stun stops cleanly, the EMP field fades out, and the 2.5 s immunity starts. New paralysis is refused during the 1.2 s invulnerable transition.
- **Death:** `Halt()` calls `Clear()`: everything is hidden, the tint is reset, and further paralysis is refused.
- **Immunity feedback:** none beyond the normal hit. The damage and the VFX3 hit bolt still play, with no extra spark or field, so a refused paralysis reads as an ordinary hit. A re-hit during the stun deals damage but does not extend it.
- **Tint vs hit flash:** `Paralyzable.LateUpdate` runs after the owner's flash code. When the owner has set `_FlashAmount` 1 (the white hit flash), it restores `_FlashColor` white and leaves it. Otherwise it writes the cyan pulse. On the end, the colour and the amount are restored, unless a white flash is showing.
- **Tint tuning:** after the first screenshot, the range went from 0.25..0.5 to **0.20..0.40**. At 0.5 the dark lit boss art read as a flat cyan silhouette. The sparks went from 0.13 to **0.16**, because at 0.13 they barely showed.

### Test results

- Compile: 0 errors and 0 warnings from project code. The only console entry was the MCP plugin's "[WebSocket] Unexpected receive error" once.
- `para_play.ps1 -Run A` (arena): **7/7 PASS**, console empty.
  - A strike in a telegraph (tth 0.989 at strike) paralysed the boss 0.17 s later, when the token hit landed. Damage was 0.375 (x1.5 form).
  - Field offset from the feet (0.00,0.00), size 4.05x2.70, order -28, not in a SortingGroup. Light on.
  - During the stun: duration 1.211 s, state Telegraph with 0 changes, telegraph `TimeToHit` held at 0.834 (max deviation 0.0000), position deviation 0.0000, animator speed max 0.0, tint 0.20..0.40, the field on in every frame (frames 0..7 then 3..7 looping), 0 new projectiles.
  - The re-hit at +0.7 s was refused (count stayed 1, end time unchanged to 0.003 s) and still dealt damage.
  - 0.1 s after the stun: same state (Telegraph), `TimeToHit` 0.714, so it counts down again from where it held. Animator 1.0, flash 0, flash colour white, field on tail frame 9.
  - At +0.6 s the field was gone and the light was off.
  - A hit during the immunity (1.89 s left) dealt 0.375 with the hit bolt active, and no paralysis.
  - After the 2.5 s immunity the boss was paralysed again.
  - After `Cancel()` of the form, a strike dealt 0.25 with no paralysis.
- `-Run B` (arena; the full pass is from the run before the tint and spark tuning; that code changed only in those two defaults):
  - Mid-charge (velocity 18) the position held to 0.0000 for 1.211 s, in state Execute. 0.15 s after the stun the dash had moved on 2.88 u.
  - Burst stunned at tth 0.16: 0 projectiles during the stun, `TimeToHit` held, then 7 new projectiles after it.
  - Admin freeze plus paralysis: after the stun the boss was still held in Idle with no move and no telegraph, and the animator was running again.
  - Paralysed in Idle then HP set to 45%: PhaseTransition began 0.014 s later and ended the stun (immunity 2.49 s), and a new paralysis was refused.
  - **20 s soak:** 6 paralyses (one every 1.2 + 2.5 s). Paralysis children max 5 (4 sparks + light), one root field, nothing grew.
  - Death: Dead, not paralysed, refused, field and light off, flash 0.
  - Console empty.
  - A rerun after the tuning re-passed burst, freeze, and phase 2. That run saw no charge within 40 s (attacks are random), and Play mode exited by itself (the known issue) before the soak.
- `-Run C` (Village dojo): **3/3 PASS**.
  - The dummy was paralysed by a strike in the form: field (0,0) from the feet, 2.25x1.50 u, order -28, light on, one "PARALYZED" label.
  - Tint 0.20..0.40, the field on for the whole stun. Recovered with field off and flash 0.
  - A strike outside the form did not paralyse it (damage 0.25 accumulated).
  - Console empty.
- Regression `ultimate_play.ps1`: **33 PASS, 0 FAIL**, console empty in Village, Sakura Falls and Boss Arena, so no exceptions in any of the 3 scenes.

### Screenshots (1280x720 JPEG, temporary world-only camera, in `e:\Demo\.agents\tasks\ultimate\`)

- `para_boss.jpg`: the boss paralysed 0.45 s into the stun during a slam telegraph. The red slam circle is frozen half-filled, the boss has the cyan tint and a spark on the staff, and the EMP ring (about 4 u) lies on the ground around its feet. The player in the form is on the left.
- `para_dummy.jpg`: the dojo dummy paralysed, with the cyan tint and the EMP ring (about 2.25 u) under its feet. The player's storm field is on the left. The "PARALYZED" label had already risen above the frame. Its spawn is logged.

### Not verified

- No physical mouse pass. Strikes went through `PlayerStrike.TryStrikeToward`, and the charge, burst, phase and death cases called `TryParalyze` directly at the chosen moment. During one run an unexplained extra strike happened (possibly real mouse input reaching the Game view). `PlayerInputHandler` is now disabled during these runs.
- Travel or restart in the middle of a stun was not run. The field is a scene-root object destroyed with the scene or the enemy, so this is covered by construction only.
- Hitting a stunned boss mid-slam with the real strike was seen only in the screenshot run. The slam `OnHit` never firing during a stun is covered by the telegraph pause, which was measured on the slam, charge and burst telegraphs.
- The weak-point-shatter trigger path (the `WeakPoint` component resolves `IParalyzable` through its parent) was not exercised in play. Only token hits were.
