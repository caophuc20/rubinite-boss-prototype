# Player sprite, mouse controls and jump: implementation plan

Repo `e:\Demo`, branch main, HEAD `fa9c1bd`. Work directly in the tree. **Do not commit, stage or push.** The tree has a lot of
uncommitted work (forest village, Sakura Falls, stamina/mana/inventory). Do not revert, reformat or touch it outside the edits
listed here. The Unity editor is open (title "Demo - SakuraFalls"), so drive it over MCP (`. e:/Demo/.agents/tools/art_common.ps1`
gives `Code`, `Log`, `Compile`, `WaitReady` and `Console`; set `$L` to your own log as `inventory_editor.ps1` does). Fall back to batchmode only
if MCP is down and no Unity process has the project open.

Protected: `Library/`, `Assets/Scenes/SampleScene.unity`, `Assets/InputSystem_Actions.inputactions`, every source PNG including
`Assets/Player/male_hero_template.png` (only its `.meta` may change), and boss gameplay values (timings, radii, damage, HP).

## 1. Findings from exploration

### The sheet (measured with System.Drawing, then viewed as 4x crops in `Temp/PlayerPreview/`)
`Assets/Player/male_hero_template.png` is 1280x1152 (32bpp ARGB, 19.7 KB), a grid of 128x128 cells (10 columns x 9 rows).
The figure is **not** at the bottom of the cell: its opaque rows are y 39..80 counted top-down inside each cell, and the
feet line is the top-down row 79 in every idle/walk/run frame. It faces right.

| Row | Non-empty cells | Opaque bounds (cell px, top-down) | What it shows (viewed) | Clip |
|---|---|---|---|---|
| 0 | 1 | x53-72 y48-79 | static standing pose | `Static` sprite only (death pose), no clip |
| 1 | 10 | x52-72 y48-79 | idle breathing, arm swing | **Idle** |
| 2 | 10 | x54-75 y46-79 | walk cycle | **Walk** |
| 3 | 10 | x50-85 y47-79 | run cycle, wide stride | **Run**, and **Dash** (same frames, faster) |
| 4 | 6 | x46-76 y39-79 | crouch, then stretch up and lift off | **JumpRise** (frame 0 also = **Land**) |
| 5 | 4 | x46-74 y40-79 | airborne, legs tucked, arms up | **JumpAir** |
| 6 | 3 | x47-73 y40-79 | falling, legs extended (near-identical frames) | **JumpFall** |
| 7 | 3 | x54-113 y42-80 | low lunge, cyan blade with a big white crescent slash to the right that fades | **Attack** |
| 8 | 4 | x54-87 y48-80 | blade lowers, trail breaks into fading marks, stands up | **AttackRecover** |

Row 8 reads as the follow-through of row 7 (the same blade, the figure straightens), not as a slide, so the dash uses the run frames.
Total non-empty cells: 51 (1+10+10+10+6+4+3+3+4). The existing `.meta` holds 54 auto-sliced sprites
(`male_hero_template_0..53`, PPU 100, centre pivot, bilinear). Nothing references them, so they are replaced.

### Pivot and PPU
- Feet row: top-down row 79 in every Idle frame, which is **48 px from the cell bottom** (127 - 79).
- Feet centre: the bottom 6 opaque rows of all 10 Idle frames span x 54..72, so the centre is 63.5. Round it to 64.
- **Pivot = (64, 48) px, normalized (0.5, 0.375), shared by all 51 cells.** Measure it in code (step 1) and warn if the result differs from (64, 48).
- **PPU = 24.** The idle figure (32 px, y 48..79) is then **1.333 u** tall, close to the old 1.2 u capsule, smaller than
  the 1.5 u dummy, and a bit taller than the 1.2 u NPC capsules. At ortho size 7 and 1080p one texel is 3.21 screen px. That is not an integer, but it
  matches the dummy's treatment (PPU 26, 2.97 px). The attack slash reaches 49 px = 2.0 u to the right of the feet.

### Code facts that drive the design
- `PlayerInputHandler` builds InputActions in code: Dodge = Space, Strike = J, and `performed` callbacks fire `OnDodge`, `OnStrike` and `OnInteract`.
  There is no InputSystem settings asset, so the update mode is the default (Dynamic). The `performed` callbacks therefore run in the
  input update **before** any MonoBehaviour `Update` in the same frame.
- `DialogueUI` (E/Space/Enter advance), `TravelMenuUI` (E/Enter/**Space** confirm, M, Esc) and `InventoryUI` poll
  `WasPressedThisFrame` in `Update` and `Acquire`/`Release` `InputGate`. `PlayerController.CanAct` includes `!InputGate.IsBlocked`.
  So a Space press that closes the dialogue reaches the jump callback while the gate is still held, and the jump is refused.
  `PlayerInteractor.TryInteract` also guards with `InputGate.LastChangeFrame == Time.frameCount`, and this plan uses the same guard for jump, strike and dash as a backstop.
  No panel uses the mouse, and there is no EventSystem, so clicks are neither swallowed nor doubled. The gate alone blocks attacks and dashes while a panel is open.
- Nothing hides the cursor today (no `Cursor.` calls).
- `BuildPlayer` (SceneBuilderCommon.cs ~l.335) is called by all three builders. `SakuraFallsBuilder` (~l.46) adds `WaterWalker` and
  sets `walker.visual = player.transform.Find("Visual")`. `WaterWalker` mirrors every SpriteRenderer under Visual and copies
  sprite, flipX and pose every LateUpdate, so a single SpriteRenderer is mirrored with the right frame without code changes.
- Boss damage to the player: projectiles (`BossProjectile` l.80, `TryDamage(1)`), charge contact (`BossController` ~l.563), and slam
  (`BossController.Slam` OnHit closure ~l.378, `ph.TryDamage(1)`). Only the slam is a ground AoE.
- The boss and dummy hit flash uses `_FlashAmount` on a `renderer.material` instance of `BossSpriteLit.mat` (`Demo/SpriteFlashLit`),
  from `BossSpriteSetup.EnsureLitMaterial()`.
- `HopShadow` only scales (by design: BossController.DeathFade owns the boss shadow colour). On Sakura, `WaterWalker.ApplyBlend` writes the
  player shadow alpha every LateUpdate.
- Text to update: `SceneBuilderCommon.ControlsHint`, `GameHUD` l.159 `"EXPOSED ... STRIKE (J)"`, `VillageBuilder` l.936 dojo
  line "Press J to Strike one". The old hint sits at y 25..55 (1920x1080 reference), and the focus bar spans x 710..1210, y 51..69, so the two are a few px apart.
- Old verification tools call `PlayerController.TryDodge` by reflection (private, no args). Keep that signature.

## 2. Design decisions

- **Sprite pipeline.** A new `PlayerSpritePostprocessor` plus `PlayerSpriteSetup`, copied from the BossSpriteSetup/DummySpriteSetup
  pattern. The setup grid-slices only the non-empty cells, uses one measured pivot, builds clips with one key per frame (length = n/fps)
  and an AnimatorController with no parameters or transitions, driven by `Animator.Play`. It is idempotent. Menu:
  `Tools/Player Sprites/Rebuild Import and Animations`. Output goes to `Assets/Player/Animations/`.
- **Clips** (fps, loop): Idle 10f @8 loop; Walk 10f @10 loop; Run 10f @14 loop; Dash = Run frames @28 loop (a separate clip, so
  `animator.speed` is never touched); JumpRise 6f @30 once (0.2 s); JumpAir 4f @16 once (holds the last frame); JumpFall 3f @12 once (holds);
  Land = `Rise_0` 1 key; Attack 3f @20 once (0.15 s, matches the 0.14 s lunge); AttackRecover 4f @16 once (0.25 s). Default state Idle.
  Sprite names: `Static_0`, `Idle_0..9`, `Walk_0..9`, `Run_0..9`, `Rise_0..5`, `Air_0..3`, `Fall_0..2`, `Attack_0..2`, `Recover_0..3`.
- **Visual.** `Player/Visual` sits at local (0,0,0) (the sprite pivot is the feet) and has a SpriteRenderer (Idle_0, order 0, lit flash
  material `BossSpriteLit.mat`) and an Animator (`Player.controller`, AlwaysAnimate, Normal update). The new runtime component
  `PlayerAnimator` on the root picks the state, sets flipX, and runs the hurt flash, dash afterimages and death pose.
  If the sheet is missing, the builder falls back to the old capsule (the capsule code moves into `BuildPlaceholderVisual`).
- **Kept:** feet root, SortingGroup, Y-sort, the drop shadow (0.9x0.4), the footprint ShadowCaster2D (0.45x0.2), FocusAura,
  the CircleCollider2D r 0.3 at the feet (the feet span is 0.79 u, so r 0.3 still fits; no collider change, which keeps doors, NPC reach and paths as already verified),
  and the i-frame blink (`blinkRenderers = { body sprite }`).
- **FacingIndicator removed.** The sprite's flipX shows left/right facing, and the strike aims at the visible OS cursor, so the
  triangle is redundant. `ctrl.facingIndicator` stays null (`SetFacing` already null-checks it).
- **Placeholder spear hidden.** `PlayerStrike.showSpear` (new, default true) is set false by BuildPlayer, because the Attack frames draw
  the blade and slash. Hit detection (tip circle, lunge) is unchanged.
- **Facing:** `flipX = facingSign < 0`. `facingSign` updates from `controller.Facing.x` only when |x| > 0.1, so it is kept while moving purely
  vertically. The strike calls `SetFacing(aimDir)`, so the sprite faces the cursor while attacking.
- **Hurt flash:** `_FlashAmount = 1` for 0.1 s of unscaled time whenever `PlayerHealth.OnChanged` reports a drop. The blink still runs from PlayerHealth.
- **Death pose:** on `OnDied`, PlayerAnimator disables the Animator, sets `Static_0`, puts Visual at y 0, rotates it ±90° about the
  feet (falls backward, away from the facing side), and tints it to (0.75,0.75,0.75). PlayerHealth skips its root squash when a PlayerAnimator is
  present, and keeps the squash as the fallback for the capsule.
- **Input map** (all in PlayerInputHandler, code-defined): Move WASD/arrows; Strike `<Mouse>/leftButton` (J removed); Dodge
  `<Mouse>/rightButton` (Space removed); Jump `<Keyboard>/space` (new `OnJump`); Focus Left Shift; Interact E. Unchanged elsewhere: M,
  I/Tab, 1/2/3, R and Esc live in their own UI scripts. `OnEnable` sets `Cursor.visible = true` and `Cursor.lockState = None` in every scene.
  **No crosshair** (optional in the brief): the OS cursor is the aim marker.
- **Aim:** `PlayerInputHandler.AimDirection(Vector2 origin, Vector2 fallback)` takes the cursor from `Camera.main.ScreenToWorldPoint(Mouse.current.position)`
  minus the origin and normalizes it. It returns the fallback if there is no mouse, no camera, or the cursor is within 0.1 u of the origin.
  The origin is the body centre `rb.position + up * centerHeight (0.6)`.
- **Strike** direction = aim toward the cursor (fallback `Facing`). The old move-direction aim is removed.
- **Dash** direction = movement input if moving, otherwise toward the cursor, otherwise `Facing`. The cost (25), i-frames, perfect
  dodge, pass-through and `OnDodgeStarted/Ended` are unchanged.
- **Jump** (in PlayerController, so `CanAct`-style gating stays in one place):
  - Fields: `jumpHeight 0.9`, `jumpDuration 0.5`, `jumpLandingLag 0.1`, `airborneMinHeight 0.2`, `visual` (Transform).
  - Visual y = `4·h·t·(1−t)`, with t = elapsed/duration. The root, feet collider and shadow stay on the ground.
  - Air control: normal movement continues in FixedUpdate (focus is off and the surface multiplier still applies).
  - Landing: Visual is set back to y 0, then `LockMovement(jumpLandingLag)` gives the landing lag and doubles as the cooldown, and `OnJumpLanded` fires.
  - No stamina cost.
  - API: `IsJumping`, `IsAirborne` (jumping and height > 0.2 u, about the middle 0.39 s of the 0.5 s hop), `JumpT01`, `IsLanding` (inside the landing lag after a jump), and `OnJumpStarted`/`OnJumpLanded`.
  - **Refused when:** `!CanAct` (dodging, striking or strike recovery, locked, dead, panel open, not Playing), already jumping, `focus.IsFocusing`,
    or `InputGate.LastChangeFrame == Time.frameCount`. Focus does **not** cancel into a jump: release Shift first. That keeps Focus a committed stance, and the brief says "can't jump while focusing".
  - **While jumping, these are refused:** Strike (no air attack), Dash (no air dash; the jump is a commitment, and no stamina is spent on a refused dash), and Focus (`FocusSystem` adds `!controller.IsJumping`).
    Interact (E) is still allowed.
  - Death mid-air ends the jump at once (Visual back to y 0, no landing event).
  - Collision still happens during the jump: it is a visual hop, the player cannot jump over walls, and the feet still decide water/land.
- **Airborne immunity = boss slam only.** `PlayerHealth.TryDamage(int amount, bool groundOnly = false)` returns false when `groundOnly`
  and `controller.IsAirborne`. The only boss edit is the slam closure: `ph.TryDamage(1, groundOnly: true)`. No boss value changes.
  Projectiles and the charge still hit while airborne, so the jump counters the slam but is not a second dodge (the dash i-frames still cover everything).
- **Jump shadow:** a `HopShadow` on `Player/Shadow` with `body = Visual`, `maxHeight 0.9`, `minScale 0.55` and new opt-in fade fields
  `fadeMinFactor 0.45` and `public float baseAlpha`. With `fadeMinFactor < 1`, HopShadow writes `color.a = baseAlpha·lerp(1, fadeMinFactor, k)`.
  With the default `1` it never writes colour, so the boss is unchanged. WaterWalker writes its land/water blend into
  `hop.baseAlpha` instead of `shadow.color.a` when the shadow has a HopShadow, so the two never fight.
- **Water:** WaterWalker subscribes to `OnJumpStarted` (4 droplets, small ripple) and `OnJumpLanded` (`jumpLandDroplets 8`, ripple
  ×1.4). While `controller.IsAirborne` it spawns no move ripples or step splashes. The reflection follows the single sprite (frame,
  flipX, pose). During a jump the mirrored copy moves down while the body goes up, which is the correct reflection. One renderer
  means no overlap banding.
- **Dash look:** the Dash clip, plus afterimages: every 0.045 s while `IsDodging`, PlayerAnimator calls `ShapeFX.Spawn(currentSprite, visual.position,
  (0.55,0.8,1,0.45), 1, 1, 0.22, order 0)` and copies flipX onto the FX renderer. Order 0, so Y-sort applies. The existing dash circle FX stays.
- **State priority in PlayerAnimator** (Update, `[DefaultExecutionOrder(50)]`, `Play` only on state change):
  dead → (pose) > attack sequence (`OnStrikeStarted` → Attack, at normalizedTime ≥ 1 → AttackRecover, then locomotion) > Dash
  (`IsDodging`) > jump (Rise until its clip ends, then Air, then Fall once `JumpT01 ≥ 0.6`) > Land (`IsLanding`) > locomotion by
  `rb.linearVelocity.magnitude`: < 0.2 Idle, < 3.0 Walk (focus 2.0 u/s), otherwise Run (5 u/s land, 4.5 u/s water).
- **HUD hint** = `WASD Move  LMB Attack  RMB Dash  Space Jump  Shift Focus  E Interact  M Map  I Inventory  1/2/3 Items`, font 20,
  moved to anchoredPosition (-30, 8) with height 28, so the text box (y 8..36) stays clear of the focus bar (y 51..69) at any width.
  GameHUD exposed label becomes `STRIKE (LMB)`. The dojo line becomes "Left-click to Strike one".
- **Test hooks (minimal):** `PlayerController.TryJump()` and `PlayerStrike.TryStrikeToward(Vector2 dir)` are public. `TryStrike()`
  computes the aim and calls the latter. `TryDodge` stays private (existing tools use reflection).

## 3. Steps

- [ ] 1. Add the sprite import pipeline.
      Create `PlayerSpritePostprocessor` (OnPreprocessTexture for exactly `Assets/Player/*.png` at the top level: Sprite, Multiple, PPU 24, Point,
      Uncompressed, no mipmaps, Clamp, alphaIsTransparency).
      Create `PlayerSpriteSetup` (constants SheetPath `Assets/Player/male_hero_template.png`, AnimDir
      `Assets/Player/Animations`, ControllerPath `.../Player.controller`, Cell 128, Cols 10, Rows 9, PPU 24, ExpectedPivot (64,48)).
      Row table: `{name, row, expectedCount}` per section 2.
      - `MeasurePivot()`: decode the PNG. The feet are the lowest opaque row (alpha > 10) over the row-1 cells. x is the mean centre of the bottom 6 opaque rows. Warn if the result is not (64,48).
      - `CountFrames(row)`: count non-empty cells left to right. Warn if a count differs from the table.
      - `EnsureSliced`: `ISpriteEditorDataProvider`. Each rect is `Rect(c*128, (8-row)*128, 128, 128)`, with Custom alignment and the shared pivot. Reuse IDs by name and write the name/fileId pairs, as BossSpriteSetup does.
      - `EnsureClip` and `EnsureController`: copy the Boss versions. Add the Dash and Land clips, which reuse sprites from Run and Rise.
      - `EnsureAll()` returns a `PlayerSpriteAssets {idleFirst, staticSprite, controller, litMaterial (BossSpriteSetup.EnsureLitMaterial()), pivot}`.
      - Menu `Tools/Player Sprites/Rebuild Import and Animations`. Do not modify the PNG.
      Files: `Assets/Scripts/Editor/PlayerSpritePostprocessor.cs`, `Assets/Scripts/Editor/PlayerSpriteSetup.cs` (new);
      `Assets/Player/male_hero_template.png.meta` (rewritten by the importer); `Assets/Player/Animations/*.anim`, `Player.controller` (generated).
      Verify: `Compile` reports 0 errors and 0 warnings. Run the menu over MCP. The log shows `pivot=(64,48) PPU=24` and the counts
      Static 1, Idle 10, Walk 10, Run 10, Rise 6, Air 4, Fall 3, Attack 3, Recover 4 (51 sprites), and every clip length is n/fps.
      `Idle_0`: `bounds.size.y` = 128/24, pivot (64,48), filter Point, mipmapCount 1, RGBA32. The controller has 10 states, default Idle, and 0 parameters.
      A second run logs `sheetsReimported=0`. `git diff --stat -- Assets/Player/male_hero_template.png` is empty.

- [ ] 2. Remap the input and add aiming.
      In `PlayerInputHandler`:
      - Strike `<Mouse>/leftButton`, Dodge `<Mouse>/rightButton`, new Jump `<Keyboard>/space` with `public event Action OnJump`.
        Enable, disable and dispose it like the others.
      - Add `AimDirection(origin, fallback)` per section 2 (cache `Camera.main` and re-fetch it if null).
      - `OnEnable` sets `Cursor.visible = true` and `Cursor.lockState = CursorLockMode.None`.
      - Update the summary comment.

      In `PlayerStrike`:
      - `TryStrike()` → `TryStrikeToward(input.AimDirection(rb.position + up*centerHeight, controller.Facing))`.
      - `public bool TryStrikeToward(Vector2 dir)` carries the old body, adds refusals for `controller.IsJumping` (added in step 3; until then
        guard only on `InputGate.LastChangeFrame == Time.frameCount`), and fires a new `public event Action OnStrikeStarted`.
      - Add `public bool showSpear = true`: when false, the spear is never enabled.
      - Damage, tip, lunge, recovery and cooldown are unchanged.

      In `PlayerController.TryDodge`: direction = Move if moving, otherwise `input.AimDirection(rb.position + up*0.6, Facing)`. Add the same-frame gate guard.
      Files: `Assets/Scripts/Player/PlayerInputHandler.cs`, `Assets/Scripts/Player/PlayerStrike.cs`, `Assets/Scripts/Player/PlayerController.cs`.
      Verify: `Compile` reports 0 errors and 0 warnings. A play-mode smoke test in the current scene (Sakura) with `InputState.Change(Mouse.current.position, ...)`
      to the right of the player, then `TryStrike` via reflection, gives `IsStriking=True` and `Facing.x > 0.9`. Exit play mode.

- [ ] 3. Implement the jump and the ground-only damage (depends on 2).
      In `PlayerController`:
      - Add the jump fields, state, API and events from section 2, plus `public Transform visual` (falls back to `transform.Find("Visual")`).
      - `TryJump()` is public and subscribed to `input.OnJump` in OnEnable/OnDisable.
      - The Visual height update runs in Update.
      - Landing calls `LockMovement(jumpLandingLag)`.
      - `TryDodge` refuses while `IsJumping`, before stamina is checked.
      - Death mid-air ends the jump (check `health.IsDead` in Update).

      `PlayerStrike.TryStrikeToward` refuses while `controller.IsJumping`.

      `FocusSystem.Update`: `IsFocusing = held && !interruptLatched && controller.CanAct && !controller.IsJumping`.

      `PlayerHealth.TryDamage(int amount, bool groundOnly = false)`: add the airborne check first, before any state change.
      Replace the root squash with `if (GetComponent<PlayerAnimator>() == null) transform.localScale = ...` (PlayerAnimator arrives in step 5,
      so add the check in step 5 if it doesn't compile yet).

      `BossController.Slam` OnHit: `ph.TryDamage(1, groundOnly: true)`. This is the only boss edit.
      Files: `Assets/Scripts/Player/PlayerController.cs`, `PlayerStrike.cs`, `FocusSystem.cs`, `PlayerHealth.cs`,
      `Assets/Scripts/Boss/BossController.cs`.
      Verify: `Compile` reports 0 errors and 0 warnings. In play mode (current scene, capsule visual still in place):
      - `TryJump()` makes `Visual.localPosition.y` peak at about 0.9 at about 0.25 s, while the root y stays constant. It lands at about 0.5 s and `OnJumpLanded` fires once.
      - With `ph.Invulnerable = false` set temporarily (peaceful maps set it true): mid-air, `TryDamage(1, true)` returns false and `TryDamage(1, false)` returns true. On the ground, `TryDamage(1, true)` returns true. Restore `Invulnerable` afterwards.
      - Mid-air, strike, dash and focus are all refused, and stamina is unchanged.
      - `git diff Assets/Scripts/Boss/BossController.cs` shows only the one-argument change.

- [ ] 4. Add the jump shadow fade and the water hooks (depends on 3).
      `HopShadow`: add `[Range(0,1)] public float fadeMinFactor = 1f` and `[NonSerialized] public float baseAlpha`, captured in Awake from the
      SpriteRenderer colour. Write the colour only when `fadeMinFactor < 1`. Keep the scale logic.

      `WaterWalker`:
      - Subscribe to `controller.OnJumpStarted` and `OnJumpLanded`, with splashes only when the feet are on water. Add the `jumpStartDroplets 4` and `jumpLandDroplets 8` fields.
      - Skip ripples and steps while `controller.IsAirborne`.
      - Find a `HopShadow` on the shadow. If one exists, use `hop.baseAlpha` as the shadow base alpha, both when capturing it and when applying the blend.
      - Update the class summary.
      Files: `Assets/Scripts/Core/HopShadow.cs`, `Assets/Scripts/Water/WaterWalker.cs`.
      Verify: `Compile` reports 0 errors and 0 warnings. The boss HopShadow serialized values are unchanged (`fadeMinFactor` defaults to 1, so the boss never writes colour).

- [ ] 5. Add the animation driver.
      Create `PlayerAnimator` (root component). Fields: `controller`, `strike`, `health`, `body` (SpriteRenderer), `animator`,
      `visual`, `deathSprite`, `afterimageInterval 0.045`, `afterimageColor`, `afterimageLife 0.22`, `flashTime 0.1`.
      State hashes per section 2. `Play(hash, 0, 0)` runs only on change, and the state exposes `CurrentState` (string) for tests.
      It also handles flipX, the hurt flash (material instance with `_FlashAmount`, falling back to a colour swap), the afterimages, and the death pose on `OnDied`.
      Files: `Assets/Scripts/Player/PlayerAnimator.cs` (new); `PlayerHealth.cs` (squash check, if it was deferred from step 3).
      Verify: `Compile` reports 0 errors and 0 warnings.

- [ ] 6. Build the sprite player and update the texts (depends on 1–5).
      In `SceneBuilderCommon.BuildPlayer`:
      - Call `PlayerSpriteSetup.EnsureAll()`.
      - If `idleFirst != null`: Visual at (0,0,0) with a SpriteRenderer (sprite Idle_0, lit flash material, order 0) and an Animator
        (`Player.controller`, AlwaysAnimate). Otherwise use `BuildPlaceholderVisual` (the old capsule at y 0.6).
      - Remove FacingIndicator.
      - `HopShadow` on the Shadow (`body` = Visual, maxHeight 0.9, minScale 0.55, fadeMinFactor 0.45).
      - Add `PlayerAnimator` and wire it. Set `ctrl.visual`, `strike.showSpear = false` (only on the sprite path), and `health.blinkRenderers = { body }`.
      - Keep the SortingGroup, shadow, ShadowCaster, FocusAura, collider and the interact prompt as they are.

      Texts:
      - Replace `ControlsHint` with the exact string from section 2, and change the hint rect to (-30, 8) with height 28.
      - `GameHUD` l.159: `STRIKE (LMB)`.
      - `VillageBuilder` l.936: "Left-click to Strike one".
      Files: `Assets/Scripts/Editor/SceneBuilderCommon.cs`, `Assets/Scripts/UI/GameHUD.cs`, `Assets/Scripts/Editor/VillageBuilder.cs`.
      Verify: `Compile` reports 0 errors and 0 warnings (the rebuild is step 7).

- [ ] 7. Rebuild all scenes and run the edit-mode checks.
      Write `.agents/tools/player_editor.ps1`, modelled on `inventory_editor.ps1`, with log `Temp/mcp_log_player.txt`:
      - Compile, then run Tools/Build Village, Boss Arena and Sakura Falls in that order. After each: the console is empty, the Built line is logged, and the scene is not dirty.
      - Build Settings order is `Village,BossArena,SakuraFalls,SampleScene`.
      - Per-scene facts:
        - `Player/Visual` has a SpriteRenderer (Idle_0, shader Demo/SpriteFlashLit), Animator controller Player, and localPosition 0.
        - There is no FacingIndicator. The Shadow has a HopShadow whose body is Visual. The ShadowCaster, FocusAura, SortingGroup and CircleCollider r 0.3 are present.
        - `PlayerAnimator` refs are set. `strike.showSpear` is false. The hint equals the new string.
        - Sakura only: `WaterWalker.visual` is Visual.
      - Expected Built counts are the previous ones (Village `lights=19 shadowLights=5 casters=80 homes=11 npcs=10 portals=2`; Arena `lights=9 shadowLights=4 casters=10`;
        Sakura `lights=4 shadowLights=0 casters=2 colliders=15 occluders=7 lakeIslands=4`). The player caster count is unchanged, because FacingIndicator was not a caster.
      - Hint fit: render the HUD at 1920x1080 (Game view or `ScreenCapture` into a RenderTexture). Compute the hint's text rect from
        `preferredWidth`/`preferredHeight` with right/bottom alignment and assert that it does not intersect the FocusBar or FocusLabel rects.
      - Close-up screenshot: a temporary ortho-2.5 camera on the village player placed next to an NPC and the dummy, saved to
        `Temp/Screenshots/player_edit_closeup.jpg` (≤1600x900). Destroy the camera and leave the scene not dirty.
      Files: `.agents/tools/player_editor.ps1` (new); `Assets/Scenes/{Village,BossArena,SakuraFalls}.unity` (regenerated).
      Verify: the script logs PASS for every fact, the console is empty after each build, and the screenshot shows crisp texels, the feet on the shadow, and a height between the NPC and the dummy.

- [ ] 8. Run the play-mode checks, take screenshots and run the regression.
      Write `.agents/tools/player_play.ps1`, modelled on `inventory_play.ps1` / `sakura_play.ps1`, as one session Village → Sakura → Arena (by M).
      Input delivery:
      - Use `InputState.Change` on `Mouse.current.position/leftButton/rightButton` and `Keyboard.current.spaceKey` with the Game view focused (press, then release on the next call) to exercise the real bindings.
      - Where delivery fails, fall back to `TryStrike`/`TryDodge` (reflection) or `TryJump`, and label those lines "dispatcher".

      Checks (log PASS/FAIL):
      a. Animator `CurrentState` sequence: Idle → Walk (SetMove 0.5) / Run (SetMove 1) → Attack → AttackRecover on LMB → Dash on RMB →
         JumpRise → JumpAir → JumpFall → Land on Space → Idle. flipX is true when moving left, false when moving right, and follows the cursor side on a strike.
      b. Village dummy: Focus (hold, or `AddObservation(1)`) exposes the weak points, then LMB with the cursor on a weak point shatters it, and the readout shows 15.
         LMB on the unexposed body gives 0.25.
      c. RMB dashes 1–4 each spend 25 and grant i-frames. The 5th is refused (no `OnDodgeStarted`). Standing still with the cursor to the left dashes left.
      d. Space jump: the Visual peaks at about 0.9 while the root and Shadow positions stay constant. The shadow scale and alpha drop at the peak and come back on landing.
         Mid-air: LMB, RMB and Shift are refused, and stamina is unchanged.
      e. Dialogue with Elder Hollis: Space advances the line, and the visual y stays 0 with no `OnJumpStarted`. Space on the last line closes the dialogue without jumping.
         With the inventory open and with the travel menu open, LMB and RMB do nothing (no strike, no dash, stamina unchanged).
         The travel-menu Space confirm does not jump.
      f. Sakura lake: ripples while moving. The reflection copy has the same `sprite` and `flipX` as the body every sampled frame, and there is exactly one copy (no banding). A jump on water adds droplets on takeoff and landing. The dash splash still works.
      g. Y-sort: the player stands behind and in front of a village house and a tree (the sorting order flips with y, shown in a screenshot), and the NPC prompts still appear at the existing reach. The M travel round trip works.
      h. Arena: a live boss Slam while the player is airborne at resolve gives no HP loss (time `TryJump` from the telegraph's remaining time). If that can't be timed,
         call `TryDamage(1, true)` mid-air and mark the live part unverified. `BossProjectile.Spawn` onto the airborne player removes 1 HP. LMB toward the cursor on an exposed boss weak point deals 15.
         Death shows the rotated pose with no exceptions, and R restart works.

      Screenshots (JPEG ≤1600x900, moved out of `Assets/Screenshots`, which is then deleted with its .meta): `player_village_idle_npc.jpg`,
      `player_midjump_shadow.jpg`, `player_arena_attack_cursor.jpg`, `player_dash.jpg`, `player_sakura_reflection.jpg`.

      Regression: run `sakura_play.ps1 -SkipShots`, `sakura_travel.ps1` and the stamina and inventory parts of `inventory_play.ps1`.
      Update stale expectations in those tools only where they assumed the Space dodge or the capsule (for example the "Space while panel open" check now means jump),
      and record each such change.
      Files: `.agents/tools/player_play.ps1` (new); small expectation fixes in the existing tools if needed.
      Verify: all checks PASS (or are explicitly marked unverified with the reason), and the console has 0 errors/exceptions during and after the session.
      Play mode is stopped and the scene is not dirty. Known bounce: if the first Play after a reload bounces, refresh, wait, and retry once.

- [ ] 9. Write `e:\Demo\.agents\tasks\verification-player-sprite.md`.
      Contents:
      - the files (new and changed), slicing (cells, rects, names), the row→clip mapping table with fps, PPU and pivot with the measurements, and the controls
      - the jump design (numbers, refusals, slam-only immunity and why) and the decisions from section 2 (FacingIndicator removed, spear hidden, dash direction, no crosshair, collider unchanged)
      - Verified, with log excerpts and screenshot paths, and Not verified, with reasons (for example no physical mouse or keyboard pass, the live slam timing if it fell back)
      - git status showing HEAD `fa9c1bd`, nothing staged, and protected files unchanged

      Files: `.agents/tasks/verification-player-sprite.md`.
      Verify: run `git status --short` and `git diff --stat -- Assets/Player/male_hero_template.png Assets/InputSystem_Actions.inputactions Assets/Scenes/SampleScene.unity`
      and confirm that the diff for the protected files is empty and HEAD is `fa9c1bd`.

## 4. Known gaps and assumptions
- PPU 24 is not texel-exact at 1080p (3.21 px), the same compromise as the dummy. A Pixel Perfect Camera is out of scope.
- The attack frames always draw a horizontal slash, even when the lunge aims up or down. The lunge direction shows the aim, and the sprite flips to the cursor side.
- Clicking into the editor Game view to focus it fires one LMB strike, which is harmless.
- Old tools (`lighting_editor.ps1`) look up `FacingIndicator`. They are not part of this regression and will report it missing. Note this in the doc and do not edit those tools.
