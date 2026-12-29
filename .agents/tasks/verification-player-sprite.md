# Verification: player sprite, mouse controls and jump

Repo `e:\Demo`, branch main, HEAD `fa9c1bd`. Nothing is staged or committed. All earlier uncommitted work is still in place.
Editor: Unity 6000.3.2f1 ("Demo - SakuraFalls"), driven over MCP (HTTP 127.0.0.1:8080).
Logs: `Temp/mcp_log_player.txt` (editor and play checks), `Temp/mcp_log_sakura.txt` and `Temp/mcp_log_inventory.txt` (regression).
Screenshots are in `Temp/Screenshots/`. `Assets/Screenshots` does not exist.

## Files

New:
- `Assets/Scripts/Editor/PlayerSpritePostprocessor.cs`: sets import settings for top-level PNGs in `Assets/Player/` only.
- `Assets/Scripts/Editor/PlayerSpriteSetup.cs`: slicing, pivot measurement, clips and controller. Idempotent. Menu `Tools/Player Sprites/Rebuild Import and Animations`.
- `Assets/Scripts/Player/PlayerAnimator.cs`: picks the Animator state, flips the sprite, and drives the hurt flash, dash afterimages and death pose.
- `Assets/Player/Animations/{Idle,Walk,Run,Dash,JumpRise,JumpAir,JumpFall,Land,Attack,AttackRecover}.anim` and `Player.controller` (generated).
- `.agents/tools/player_editor.ps1`, `player_common.ps1` and `player_play.ps1`.

Changed:
- `PlayerInputHandler.cs`: new bindings, `OnJump`, `AimDirection`, and the cursor is shown.
- `PlayerController.cs`: the jump, dash direction, same-frame gate guard and `visual` field.
- `PlayerStrike.cs`: `TryStrikeToward`, aim at the cursor, `OnStrikeStarted`, `showSpear`, and no strike while jumping.
- `FocusSystem.cs`: no focus while jumping.
- `PlayerHealth.cs`: `TryDamage(int, bool groundOnly = false)`. The squash pose is skipped when a PlayerAnimator is present.
- `HopShadow.cs`: opt-in fade (`fadeMinFactor`, `baseAlpha`). The default is 1, which never touches colour, so the boss is unchanged.
- `WaterWalker.cs`: jump take-off and landing splashes, no move ripples or steps while airborne, and the HopShadow `baseAlpha` blend.
- `BossController.cs`: one argument only (`ph.TryDamage(1, groundOnly: true)` in the Slam OnHit). No boss value changed.
- `SceneBuilderCommon.cs`: the sprite player in `BuildPlayer`, `BuildPlaceholderVisual` as a fallback, the hint text and its rect.
- `GameHUD.cs`: the label now reads `STRIKE (LMB)`.
- `VillageBuilder.cs`: the dojo line now says "Left-click to Strike one".
- `Assets/Player/male_hero_template.png.meta`: reimported by the setup script.
- `Assets/Scenes/{Village,BossArena,SakuraFalls}.unity`: rebuilt.

The PNG itself is untouched: 19751 bytes, last written at 10:10, before this step started. SHA256 `0EBE0DE1…47AE2C`. It is untracked, so `git diff` cannot show it.

## Slicing, mapping, PPU and pivot

The sheet is 1280x1152 with a 128x128 grid (10x9). Only non-empty cells are sliced, counted from the left of each row.
Each rect is `Rect(c*128, (8-row)*128, 128, 128)`. Every cell uses Custom alignment with one shared pivot.
Import: Sprite Multiple, PPU 24, Point filter, uncompressed RGBA32, no mipmaps (mipmapCount 1), Clamp.

| Row | Sprites | Clip(s) | fps | Length | Loop |
|---|---|---|---|---|---|
| 0 | Static_0 | death pose only | - | - | - |
| 1 | Idle_0..9 | Idle | 8 | 1.25 s | yes |
| 2 | Walk_0..9 | Walk | 10 | 1.0 s | yes |
| 3 | Run_0..9 | Run, Dash | 14, 28 | 0.714 s, 0.357 s | yes |
| 4 | Rise_0..5 | JumpRise, plus Land (Rise_0 only) | 36, 10 | 0.167 s, 0.1 s | no |
| 5 | Air_0..3 | JumpAir | 24 | 0.167 s | no |
| 6 | Fall_0..2 | JumpFall | 18 | 0.167 s | no |
| 7 | Attack_0..2 | Attack | 20 | 0.15 s | no |
| 8 | Recover_0..3 | AttackRecover | 16 | 0.25 s | no |

The controller has 10 states, default Idle, and 0 parameters. It is driven by `Animator.Play`.

**Deviation from the plan:** the jump clip rates are 36/24/18 fps instead of 30/16/12. Rise, Air and Fall each now cover about a third of the 0.5 s jump. PlayerAnimator switches between them by jump progress (`riseEnd 0.33`, `fallStart 0.67`), so every frame of each row shows.

Pivot measurement (in code, from the decoded PNG):
- The lowest opaque row over all Idle frames is 48 px above the cell bottom.
- The centre of the opaque span of the bottom 6 rows is x 64.
- The pivot is **(64,48) px**, which matches the expectation, so no warning was logged.

With PPU 24, the visible idle figure (32 px) is **1.33 u** tall. For comparison, NPC capsules are 1.2 u tall and the dummy's sprite bounds are 1.85 u.

## Controls

These are code-defined InputActions. `InputSystem_Actions.inputactions` was not touched.

| Action | Binding |
|---|---|
| Strike | `<Mouse>/leftButton` (J removed) |
| Dash | `<Mouse>/rightButton` (Space removed) |
| Jump | `<Keyboard>/space` (new) |

- **Strike aim:** toward the cursor, using `Camera.main.ScreenToWorldPoint` relative to the body centre (feet + 0.6). If there is no mouse or camera, or the cursor is within 0.1 u, it falls back to the facing.
- **Dash direction:** the movement input wins. When standing still, the dash goes toward the cursor, else the facing. Cost 25, i-frames, perfect dodge and `OnDodgeStarted/Ended` are unchanged.
- **Unchanged:** WASD/arrows, Left Shift Focus, E, M, I/Tab, 1/2/3, R, Esc. Dialogue still advances on E/Space/Enter.
- **Cursor:** `Cursor.visible = true` and lockState None in every scene. No crosshair: the OS cursor is the aim marker.
- **Panels:** strike, dash and jump are refused while InputGate is held, and in the frame the gate changes (`InputGate.LastChangeFrame` guard). No panel uses the mouse and there is no EventSystem, so clicks are neither swallowed nor doubled.
- **Hint:** `WASD Move  LMB Attack  RMB Dash  Space Jump  Shift Focus  E Interact  M Map  I Inventory  1/2/3 Items`, font 20, rect (-30, 8) with height 28.

## Jump design

- **Motion:** `Visual.localPosition.y = 4·0.9·t(1−t)` with t = elapsed / 0.5 s. The root, feet collider and shadow stay on the ground.
- **Movement:** horizontal movement continues at normal speed. There is no stamina cost.
- **Landing:** 0.1 s lag via `LockMovement`, which also acts as the cooldown. `OnJumpLanded` fires.
- **Shadow:** HopShadow on `Player/Shadow` shrinks it to 0.55 scale and fades it to 0.45 alpha at the peak. On water, WaterWalker writes its blend into `hop.baseAlpha`.
- **Refused when:** the player can't act (dashing, striking or in recovery, landing lag, dead, panel open, not Playing), is already jumping or focusing, or a panel opened or closed this frame.
- **Focus:** Focus does not cancel into a jump; release Shift first. While jumping, Focus, Strike (no air attack) and Dash (no air dash) are refused. Interact (E) still works.
- **Airborne:** the player counts as airborne when jumping and the visual height is above 0.2 u, about the middle 0.39 s of the hop.
- **Immunity:** only the boss slam is avoided, through `TryDamage(1, groundOnly: true)`. Projectiles and the charge still hit, so the jump answers the slam but is not a second dodge. The dash i-frames still cover everything.
- **Death mid-air:** the jump ends at once (Visual y back to 0, no landing event).
- **Water:** take-off spawns 4 droplets and a ripple. Landing spawns 8 droplets and a ×1.4 ripple. No move ripples or step splashes while airborne.

## Other decisions

- **FacingIndicator removed:** flipX shows left/right and the cursor shows the aim. `ctrl.facingIndicator` is null, and `SetFacing` already null-checks it.
- **Placeholder spear hidden** (`strike.showSpear = false`): the Attack frames draw the blade. The tip hit detection and the lunge are unchanged.
- **Facing:** `flipX = facing.x < 0`. The last sign is kept while moving purely vertically. A strike calls `SetFacing(aim)`, so the sprite faces the cursor while attacking.
- **Hurt flash:** `_FlashAmount = 1` for 0.1 s of unscaled time on a material instance of `BossSpriteLit.mat` (Demo/SpriteFlashLit). The i-frame blink is unchanged and runs from PlayerHealth on the single body renderer.
- **Dash look:** the Dash clip (Run frames at 28 fps), plus light-blue afterimages every 0.045 s (ShapeFX, order 0, flipX copied).
- **Death pose:** the Animator is disabled, the sprite set to Static_0, rotated ±90° about the feet (falling backward) and tinted 0.75. The root squash is used only for the capsule fallback.
- **Collider unchanged:** CircleCollider2D r 0.3 at the feet. The NPC, door and path checks pass.
- **Fallback:** if the sheet is missing, `BuildPlaceholderVisual` builds the old capsule.

## Verified (commands and results)

### Compile
- `art_common.ps1 Compile` gives a console with 0 errors and 0 warnings from project code. The only entry is MCP's own WebSocket warning.
- `scriptCompilationFailed=False`.

### Import
- Menu `Tools/Player Sprites/Rebuild Import and Animations` logs `pivot=(64,48) PPU=24 sheetsReimported=1 frames Static=1 Idle=10 Walk=10 Run=10 Rise=6 Air=4 Fall=3 Attack=3 Recover=4 (51 sprites)` and every clip length is n/fps.
- A second run logs `sheetsReimported=0`.
- `player_editor.ps1` sprite facts: **PASS** (sprites=51, Idle_0 rect (0,896,128,128), pivot (64,48), PPU 24, Point, mips 1, RGBA32, 10 states, default Idle, 0 params).

### Builds (`player_editor.ps1`)
Village, Boss Arena and Sakura Falls each rebuilt with an empty console and the scene not dirty. The counts match the previous ones:
- `Village lights=19 shadowLights=5 casters=80 homes=11 npcs=10 portals=2`
- `Arena lights=9 shadowLights=4 casters=10`
- `Sakura lights=4 shadowLights=0 casters=2 colliders=15 occluders=7 lakeIslands=4`

Build Settings order: `[Village,BossArena,SakuraFalls,SampleScene]` **PASS**.

### Per-scene facts: PASS ×3
- Visual: SpriteRenderer Idle_0 with Demo/SpriteFlashLit, Animator "Player" set to AlwaysAnimate, local position 0, exactly 1 renderer.
- No FacingIndicator.
- HopShadow 0.9/0.55/0.45 with body = Visual.
- ShadowCaster, FocusAura, SortingGroup, collider r 0.3 present.
- PlayerAnimator references set. `showSpear=False`, blinkRenderers = { body }.
- The hint text matches.
- Sakura only: `WaterWalker.visual` is Visual.

### Hint fit at 1920x1080 reference: PASS ×3
- Hint text rect: x 910..1890, y 8..30.
- FocusBar: x 710..1210, y 51..69.
- FocusLabel: y 75..109.
- ManaBar: y 35..53, x 112..332.

There is no overlap. The CanvasScaler makes every 16:9 resolution identical. The play-mode game-view shots also show the hint on one line, clear of the focus bar.

### Close-up
`Temp/Screenshots/player_edit_closeup.jpg` (1600x900, ortho 2.5) shows the player between Master Ren and the dummy. The texels are crisp, the feet sit on the shadow, and the height falls between the NPC and the dummy.

### Play mode: `player_play.ps1`
This was one session: Village, then Sakura (M, Space confirm), then Arena (M), then death and an R restart. The final run was at 11:29 to 11:32 and logged 0 input retries and 0 lost inputs. The console stayed empty throughout.

Input used the real bindings (see "How input was delivered" below).

**(a) Animator sequence and facing: PASS**
- States in order: `Walk>` (v 2.5, flipX False), `Run<` (v 5.0, flipX True), `Idle`.
- LMB with the cursor right gives `Attack>`, `AttackRecover>`, facing (1,0).
- LMB with the cursor left gives `Attack<`, facing (-0.99,0.16), flipX True.
- RMB standing still with the cursor right gives `Dash>`, facing (1,0).
- Space gives `JumpRise`, `JumpAir`, `JumpFall`, `Land`, `Idle`.

**(d) Jump: PASS**
- Peak 0.899 at 0.26 s, duration about 0.50 s.
- Root y range 0.0000. The shadow did not move.
- Shadow scale minimum 0.55 and alpha minimum 0.45, both back to 1.00 after landing.
- jumps+1, lands+1.

**(d2) Mid-air refusals: PASS**
- LMB, RMB and Shift pressed while airborne: strikes+0, dodges+0, stamina 100 to 100, no focus while airborne.
- Direct calls: `TryStrikeToward` returned False, `TryDodge` did not start a dash, `TryJump` returned False.

**(c) RMB dash ×5: PASS**
- Stamina per dash: 100 to 75, 76.0 to 51.0, 52.0 to 27.0, 27.9 to 2.9. Each dash had i-frames. The small gains between dashes are regen.
- The 5th dash was refused: stamina 3.8, started+0.
- Dash #1, standing still with the cursor left, went left: facing (-1,0).

**(b) Dummy: PASS**
- After focus exposed a weak point, LMB on it dealt **15 (weak)**. LMB on the body dealt **0.25**.

**(g) NPC reach and Y-sort**
- NPC reach: **10/10 PASS** (player 0.9 u below each villager, then `TryInteract` opens the right speaker).
- `player_ysort_behind.jpg`: the player is hidden behind the Village Head house.
- `player_ysort_front.jpg`: the player is in front of it.

**(e) Dialogue: PASS**
- E opens Elder Hollis. Space advances lines 0, 1, 2, 3 and then closes the dialogue.
- jumps+0 throughout, and the maximum visual y while the dialogue was open was 0.
- The next Space after closing jumps (+1).

**(e2) Panels and travel: PASS**
- Inventory open: LMB and RMB gave strikes+0, dodges+0, stamina unchanged.
- Travel menu open: strikes+0, dodges+0.
- Space confirmed travel to SakuraFalls with jumps+0.

**(f) Sakura lake: PASS**
- Moving on water: onWater True, ripples 3 to a maximum of 25.
- Reflection: 898 sampled frames, exactly 1 copy every frame, 0 sprite/flipX mismatches, mirror error 0.0000. The copy sits at −height while the body rises. One renderer means no overlap banding.
- Jump splashes: take-off droplets 0 to 4, landing 1 to 9.
- Dash splash: 1 to 8.
- `player_sakura_reflection.jpg`: reflection frame Idle_6 equals the body frame Idle_6.
- One earlier "landing droplets 0->0 onWater=False" line is the land-side landing from the (e2) travel scene start. It is expected.

**M travel round trip**
- Village to Sakura (Space confirm) and Sakura to Arena (M list) both arrived with an empty console.
- `sakura_travel.ps1` covers the return trips in the regression.

**(h1) Arena: PASS**
- LMB toward the cursor on an exposed boss weak point dealt damage **15**.
- `player_arena_attack_cursor.jpg` was taken on the Attack frame. The yellow ring there is a test marker at the cursor position, because the OS cursor is not captured.

**(h2) Projectile while airborne: PASS**
- HP 5 to 4 with airborne=True at height 0.84.

**(h3) Live boss slam: PASS**
- Slam #1: `TryJump` was called 0.25 s before the slam resolved. At resolve the player was airborne at height 0.90, HP 3 to 3, inside the radius (0.99 / 1.80).
- Slam #2 on the ground: HP 5 to 4. This shows the slam still damages a grounded player.

**(h4) Death and restart: PASS**
- Death: state Dead, sprite Static_0, Animator disabled, rotation z 90, root scale (1,1,1), gm Lost.
- Real R: gm Playing, state Idle, HP 5.

**End state:** play stopped, Village not dirty, `Assets/Screenshots` absent.

### Required screenshots
All are in `Temp/Screenshots`, as JPEG at or below 1600x900:
- `player_village_idle_npc.jpg`
- `player_midjump_shadow.jpg`
- `player_arena_attack_cursor.jpg`
- `player_dash.jpg`
- `player_sakura_reflection.jpg`
- `player_edit_closeup.jpg`
- `player_ysort_behind.jpg` and `player_ysort_front.jpg`

The game-view shots are 1296x408 because that is the size of the editor's Game view.

### Regression
- `sakura_play.ps1 -SkipShots`: 51 PASS, no FAIL, exception or unverified lines.
- `sakura_travel.ps1`: no FAIL lines.
- `inventory_play.ps1 -SkipShots`: 67 PASS, no FAIL lines.

No tool expectations needed editing. The "Space" checks in `inventory_play.ps1` call `TryDodge` through the tool's own dispatcher, not the real key, so they still pass. Their "Space" label now means "dodge"; it is stale wording only.

### Protected files
- `git diff --stat` on `InputSystem_Actions.inputactions`, `SampleScene.unity` and `Library` is empty.
- PNG hash as above.
- The BossController diff is the one argument.
- HEAD is `fa9c1bd`. `git diff --cached` is empty.

## How input was delivered (test harness only)
Events queued from MCP code are dropped intermittently while the editor app is not OS-focused. A probe measured 0/20 delivered with queue plus `InputSystem.Update()` in one run, against 20/20 with `InputState.Change`.

The driver therefore works like this:
- It runs inside the PreUpdate player loop, after the native input update.
- It writes device state with `InputState.Change(device, state, InputUpdateType.Dynamic)`. The actions perform before any MonoBehaviour Update, as with real input.
- It checks every press against `InputSystem.onActionChange` ActionPerformed and re-presses if nothing performed. There were 0 retries in the final run.
- For the session it sets `InputSystem.settings.editorInputBehaviorInPlayMode = AllDeviceInputAlwaysGoesToGameView`, which keyboard events need. This settings object is the in-memory default (asset path empty), so nothing is written to the project. The script restores it to `PointersAndKeyboardsRespectGameViewFocus` at the end, and the restore was confirmed.

## Not verified / known gaps
- **No physical mouse or keyboard pass:** a human click/press in the Game view was not done. All input was simulated device state on the real bindings, as described above.
- **Clicking the Game view to focus it fires one strike.** This is harmless and documented in the plan.
- **The attack frames always draw a horizontal slash.** For up or down aims, the lunge direction shows the aim and the sprite flips to the cursor side.
- **PPU 24 is not texel-exact at 1080p** (3.21 px per texel). This is the same compromise as the dummy.
- **Old tools now out of date (not edited, not part of this regression):**
  - `lighting_editor.ps1` and older scripts look up `FacingIndicator` and the capsule parts.
  - `inventory_editor.ps1` expects the old hint substring "1/2/3 Quick use"; the brief's new hint says "1/2/3 Items".
  - Those checks would now report FAIL for these reasons only.
- **README** still lists the old controls (J and Space dodge). It was not in the plan and was not edited.

## Follow-up: in-place attack (no lunge on LMB)

Request: "remove dash when auto attack". Only `Assets/Scripts/Player/PlayerStrike.cs` changed (plus the new test tool `.agents/tools/strike_play.ps1`). Nothing staged or committed; HEAD still `fa9c1bd`.

### What changed
- The lunge is gone: no `lungeSpeed`, no velocity impulse, no collision piercing (`IgnoreCollision`/`RestoreCollisions` removed, since the player no longer pushes into the target).
- `lungeDuration` was renamed `activeDuration` (0.14 s, `FormerlySerializedAs`, so the scene values carry over). The hitbox is checked every physics step for this window.
- Hitbox: `Physics2D.OverlapCapsuleAll` along the aim, from `tipDistance - tipRadius` (0.15 u) to `attackReach` from the body centre, width `2 * tipRadius` (0.9 u). The player's own colliders are skipped. The nearest exposed weak point wins; else the nearest `IStrikeTarget` gets the token hit at its closest point.
- Visual: a thin streak (`ThrustStreak`, 0.08 u wide) along the reach that fades over the active window. `showSpear` is unchanged (off for the sprite player).
- Unchanged: shatter 15, token 0.25, hit-stop 0.08, shakes 0.35/0.25 and 0.08/0.1, recovery 0.15/0.45, cooldown 0.2, aim at the cursor, no air attack, InputGate guards, `OnStrikeStarted`/`OnStrikeResolved` (so the WaterWalker splash and the Animator clips still fire). Dash, jump, stamina, Focus and boss code are untouched.

### Reach
`attackReach = 4.1` (serialized). Old lunge: the tip circle started at `tipDistance` 0.6 and travelled `lungeSpeed 22 � lungeDuration 0.14 = 3.08 u`, so it could reach 0.6 + 3.08 + `tipRadius` 0.45 = 4.13 u from the body centre. Rounded to 4.1. The builder does not set it, so no scene rebuild was needed.

### Movement during the attack
Rooted. `ExternalMotion` stays true for the active window and the strike holds velocity at zero; then `LockMovement(recovery)` keeps the player still for the recovery (0.15 s on a shatter, 0.45 s otherwise). Movement comes back afterwards at normal speed.

### Results (`strike_play.ps1`, log `Temp/mcp_log_strike.txt`, run 15:52)
- Compile: 0 errors, 0 warnings.
- Standing LMB: position before (0.0000, -3.0000), after (0.0000, -3.0000), moved 0.0000, max velocity 0.00. **PASS**. The old lunge would have moved the player up to 3.08 u (22 � 0.14). That figure is computed from the old fields, not measured in this run.
- Strike while holding move right: velocity (0,0) at 0.1 s and 0.4 s (moved 0.0000), then 5.0 u/s again at 0.8 s.
- Dojo dummy: exposed weak point at 1.63 u gave **15 (weak)**. Body from 1.6 u gave 0.25, body from 3.3 u gave 0.25, and from 5 u nothing (out of reach). Player moved 0.0000 on every strike. **PASS**
- Boss arena: exposed weak point at 1.81 u gave **15**, moved 0.0000. **PASS**
- RMB dash: stamina 100.0 to 75.0, moved 2.52 u. **PASS**
- Sakura lake: a strike on water still splashes (droplets 0 to 5), moved 0.0000. **PASS**
- Console empty in all 3 scenes. Scenes not dirty after stopping. Input setting restored.
- Screenshot: `Temp/Screenshots/strike_inplace_dojo.jpg` (1296x408) shows the attack frame, the streak toward the dummy and the "WEAK POINT 15" popup.

### Not verified
- No physical mouse pass; input was simulated device state on the real bindings, as before.
- The old lunge distance was not re-measured live (the code is gone). The 3.08 u is computed.
- In an earlier run one extra strike fired when the driver focused the Game view (the known focus-click issue). The test now waits 1 s before the first strike.
- `player_play.ps1` and the other regressions were not re-run in full. Its (b) and (h1) steps cover the same checks as above.
