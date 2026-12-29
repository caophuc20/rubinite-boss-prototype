# Implementation Plan: Lightning Ultimate Form (R)

Repo `e:\Demo`, branch main, HEAD `fa9c1bd`. Work directly in `e:\Demo` (no worktree). **Do not commit, stage or push.**
The tree has a lot of uncommitted work (forest village, Sakura Falls, stamina/mana/inventory, player sprite, in-place
attack). Keep all of it. Never revert, `git checkout` or `git stash` anything.

Unity 6000.3.2f1, URP 2D, Input System only. The editor is open ("Demo - BossArena", PID 38632), so drive it over MCP
(HTTP 127.0.0.1:8080) with the helpers in `e:\Demo\.agents\tools\` (`art_common.ps1` gives `McpCall`, `Code`, `Log`,
`WaitReady`, `Compile`; `player_common.ps1` gives `StartPlay`, `StopPlay`, `ConsoleCheck`, `GameShot`; `player_play.ps1`
has the PreUpdate `InputState.Change` input driver (`Drive`, `At`, `Tick`, `MQ`, `SetMove`, `TPv`, `Rec`, `Shot`).
`strike_play.ps1` shows how to reuse that driver: it `Invoke-Expression`s the header of `player_play.ps1` up to
`Log ('==== player play run`). Follow the same pattern.

Protected (must show no diff): `Library/`, `Assets/Scenes/SampleScene.unity`, `Assets/InputSystem_Actions.inputactions`,
every source art file (VFX PNG/PSD/GIF included; only their `.meta` may change), boss gameplay values in
`BossController.cs` / `BossHealth.cs` / `BossWeakPoints.cs`.

## What I found (grounding)

- **Player** (`SceneBuilderCommon.BuildPlayer`): root "Player" with `SortingGroup`, Rigidbody2D, CircleCollider2D r 0.3
  at the feet. Children: `Shadow` (order -40, HopShadow), `ShadowCaster`, `Visual` (SpriteRenderer order 0, Animator,
  feet pivot, sprite 1.33 u tall, so the body centre is about y 0.65), `FocusAura` (order 3). `PlayerStrike` creates
  `ThrustStreak` at runtime (order 5). On Sakura, WaterWalker builds `Reflection` (order -39) in `Start` from
  `visual.GetComponentsInChildren<SpriteRenderer>()`.
- **PlayerController**: `CanAct` = playing && !dodging && !ExternalMotion && not locked && alive && !InputGate.IsBlocked.
  `TryDodge` calls `stamina.TryConsumeDodge()`. `FixedUpdate` speed = `moveSpeed (5) * focus * surfaceSpeedMultiplier`.
  Private `iFramesUntil`; `IsInvulnerable` reads it. `LockMovement(s)`. `IsJumping`, `JumpHeightNow`.
- **PlayerStrike**: `best.Shatter()` (WeakPoint.shatterDamage 15) and `touchedTarget.ReceiveStrike(tokenDamage 0.25, ...)`.
  The streak is drawn in `UpdateVisuals`. Events `OnStrikeStarted`, `OnStrikeResolved(bool)`. `dir` is private.
- **WeakPoint.Shatter()** calls `owner?.ReceiveStrike(shatterDamage, true, pos)`. Only caller is PlayerStrike.
  BossHealth and TrainingDummy take a float amount.
- **PlayerStamina**: `dodgeCost` 25 (serialized), `CanDodge => Current >= dodgeCost`, `OnRefused`.
- **PlayerMana**: max 100, regen 5/s in `Update`, `TrySpend`, `Add`, `IsFull`, `OnChanged`. Nothing spends it yet.
- **GameManager**: its own `restartAction` on `<Keyboard>/r`; `Update` restarts only when
  `mode == BossArena && State != Playing && !InputGate.IsBlocked && WasPressedThisFrame()`. `Restart()` resets the
  inventory then reloads the scene. `OnStateChanged` event; `SetState` is private.
- **PlayerInputHandler**: code-defined actions (move, dodge RMB, focus Shift, strike LMB, jump Space, interact E),
  `performed` events. No R binding anywhere except GameManager.
- **GameHUD**: stamina refused flash pattern (`staminaFlashUntil`, `DamageNumber.Spawn(... "No stamina" ...)` throttled
  0.4 s), `FlashScreen(Color, seconds)`. HUD layout (1920x1080 reference, bottom-left anchors): HP y 110, STA bar
  (222,72) 220x18, MANA bar (222,44) 220x18 (y 35..53). Bottom-centre focus bar y 51..69 (x 710..1210). Bottom-right
  hint at (-30, 8), 1400x28, font 20, currently x 910..1890.
- **Lighting**: `SceneBuilderCommon.PointLight` registers lights into `SceneLighting.lights`, and `SceneLighting.Apply()`
  sets `enabled = lightsEnabled` on all of them at `Start`. LightFlicker captures intensity in `Awake` and overwrites it
  every frame. Builders log light counts (`Village lights=19`, `Arena lights=9`, `Sakura lights=4`) that the
  regression tools compare.
- **Scene travel**: `TravelFader` fades 0.35 s holding InputGate, then `SceneManager.LoadScene`. The player is rebuilt
  per scene. `InputGate` clears on load. Nothing of the player is DontDestroyOnLoad.
- **VFX frames** (measured): current `.meta` files are Sprite Multiple (auto-sliced), PPU 100, bilinear. The art uses
  semi-transparent glow halos (alpha 51-166) around opaque cores, so plain alpha blending reads correctly.
  - VFX1 (4 x 256x128): one horizontal zig-zag bolt, content x 25..235, y 32..86. A crackling line that flickers.
  - VFX2 (4 x 256x128): arcs that travel left to right across the frame (frame 1 on the left, frame 4 on the right).
    Content x 17..239. A projectile sweep.
  - VFX3 (5 x 128x256): a bolt falls from the top and hits the bottom with a big white starburst (frame 3, impact
    centre about 34 px above the cell bottom), then sparks.
  - VFX4 (5 x 128x256): a long bolt from top to bottom, small impact at the bottom (lowest content 14 px above the
    cell bottom), then the bolt lingers and fades out (frames 4-5 dark and transparent). A "fading bolt".
  - VFX5 (4 x 128x128): a full RING of lightning arcs (blue and yellow) around the centre, content nearly the whole cell.
  - VFX6 (8 x 128x128): small blue/yellow sparks popping at different spots in the cell, frame 8 nearly empty.
    A one-shot crackle.

## Design decisions

1. **Two runtime components.** `PlayerUltimate` (state machine, R input, mana cost, buffs, cleanup, events) and
   `UltimateFx` (every visual: aura rings, light, trail pool, one-shot bolts, attack slash). Logic stays testable without
   visuals and follows the existing split (PlayerController / PlayerAnimator / WaterWalker each listen to events).
2. **Frame player instead of Animator clips.** A tiny `SpriteFramePlayer` component (sprite array, fps, loop, start
   frame, optional fade tail, scaled time) because the effects are pooled one-shots and per-instance phase-offset loops;
   Animator controllers per pooled instance would be heavier and harder to restart. The sprite arrays live in one
   generated ScriptableObject `Assets/Art/VFX/Generated/LightningVfxSet.asset`.
3. **Import** through `LightningVfxPostprocessor` (scoped to `Assets/Art/VFX/VFX<n>/Frames/*.png` only; Sprite-sheet
   PNGs, PSDs and GIFs are untouched) plus `LightningVfxSetup.EnsureAll()` that reimports frames whose settings are
   wrong and writes the set asset. Same pattern as `PlayerSpritePostprocessor` / `PlayerSpriteSetup`.
4. **Material: `Sprite-Unlit-Default` (alpha blend)**, i.e. `SceneBuilderCommon.unlitMat`. The halos are designed
   for alpha blending; additive would wash out over the bright village ground. The effects glow regardless of 2D lights.
5. **Light created at runtime** by UltimateFx (not via `SceneBuilderCommon.PointLight`). This keeps it out of
   `SceneLighting.lights` (which would force-enable it at `Start`), keeps the builder light counts unchanged for
   regression, and lets UltimateFx drive its own flicker and pulse (LightFlicker would overwrite the pulse). It respects
   `SceneLighting.Instance.lightsEnabled` when turning on.
6. **Aura and slash renderers live under a new child `Player/UltimateFX`**, not under `Visual`, so WaterWalker's
   reflection (built from Visual's renderers) and the PlayerHealth blink list are unaffected. UltimateFx moves the
   child's y by `controller.JumpHeightNow` so the ring rises with the jump. Inside the player SortingGroup.
7. **Trail and hit bolts are world objects** under a runtime root `UltimateFxPool` at the scene root (not
   DontDestroyOnLoad), so they stay where they were spawned and die with the scene.
8. **Buffs are multiplier hooks with default 1**, set by PlayerUltimate and reset on every exit path: speed on
   PlayerController, damage on PlayerStrike (passed into `WeakPoint.Shatter(multiplier)`), dash cost on PlayerStamina,
   regen pause on PlayerMana. No serialized gameplay value changes. Boss and weak point values unchanged.
9. **Buffs span the whole form including the 0.42 s dissipate** (the brief: "dissipate effect, then buffs end"). The
   trail stops at dissipate start; the HUD bar reaches 0 at dissipate start.
10. **Activation refused while focusing** (Shift held), in addition to the brief's list (panel, mid-air/jumping,
    dashing, already in the form). The cast roots the player, and Focus also refuses during the jump; this keeps
    the same "one stance at a time" rule. Silent refusal for every reason except mana.
11. **Mana potions still work during the form** (they add mana); only passive regen is paused. Documented.
12. **Timers use scaled time** (pause and hit-stop freeze the form), like stamina/mana.

## Numbers (all serialized on PlayerUltimate / UltimateFx; document in the verification file)

| Item | Value |
|---|---|
| Cost | full mana: requires `mana.IsFull` (100/100), spends `mana.Max` |
| Cast (summon) | 0.5 s, rooted (`LockMovement(0.5)`), i-frames 0.5 s, camera shake 0.3 amp / 0.3 s, HUD flash (0.6,0.9,1,0.45) 0.3 s |
| Form duration | 10 s (`formDuration`) |
| Dissipate | 0.42 s (`dissipateDuration`) |
| Move speed | x1.25 (5 -> 6.25 u/s on land; 5.625 on water with the 0.9 water factor). Dash speed unchanged |
| Damage | x1.5 on weak point shatter (15 -> 22.5) and token hit (0.25 -> 0.375) |
| Dash cost | x0.5 (25 -> 12.5) |
| Mana regen | paused from cast start until the form fully ends or is cancelled |
| Refused hint | mana bar red flash 0.35 s + floating "Not enough mana" (throttle 0.4 s) |

## VFX use, import and sort numbers

All frames: Sprite, Single mode, Point filter, Uncompressed, no mipmaps, Clamp, alphaIsTransparency, custom pivot.
Frames sorted by the number after `frame` in the file name. Material Sprite-Unlit-Default. Default sorting layer.

| VFX | Use | PPU | World size (visible) | Pivot | fps / loop | Placement and sort |
|---|---|---|---|---|---|---|
| VFX1 | **Summon burst** during the cast (user) | 64 | 4.0x2.0 cell (bolt about 3.3 u long) | (0.5, 0.5) | 8 fps, once (0.5 s = cast) | 3 instances under `Player/UltimateFX` at body centre (0, 0.7), rotated 0°, +60°, -60° (a starburst), order **6** (in front of the body) |
| VFX2 | **Attack slash in the form**: replaces the thin cyan ThrustStreak | 64 | 4.0x2.0 cell; content 3.47 u ≈ reach 4.1 - tipDistance 0.6 | (0.07, 0.5) (left end of the content) | 28 fps, once (0.143 s ≈ activeDuration 0.14) | 1 instance under `Player/UltimateFX`, at body centre + aim * 0.6, rotated `atan2(aim)`, order **5** (same as the streak) |
| VFX3 | **Hit bolt**: strikes onto the hit point when an attack lands in the form (visual only) | 80 | 1.6x3.2 u | (0.5, 0.13) (impact starburst) | 18 fps, once (0.28 s) | world pool of 3 under `UltimateFxPool`, at the weak point position or the token touch point, order **25** (over targets, below damage numbers at 110) |
| VFX4 | **Dissipate**: a bolt strikes the player's feet as the form ends, then fades | 80 | 1.6x3.2 u | (0.5, 0.08) (bolt tip) | 12 fps, once (0.42 s = dissipate) | 1 instance under `Player/UltimateFX` at the feet (0,0), order **6** |
| VFX5 | **The form itself**: lightning ring spinning behind the player (user) | 56 | 2.29 u across | (0.5, 0.5) | 10 fps, loop | 2 instances under `Player/UltimateFX` centred at (0, 0.7 + jump height): Ring A scale 1.0, alpha 1, order **-1**, spins +200°/s; Ring B scale 0.75, alpha 0.7, order **-2**, spins -140°/s, start frame 2. Both behind the body (order 0), above the shadow (-40) and reflection (-39). Fade in over 0.15 s at form start, fade out and shrink to 0.8 over the dissipate |
| VFX6 | **Trail** left behind while moving (user) | 100 | 1.28 u | (0.5, 0.5) | 16 fps, once (0.5 s), alpha fades over the last 40 % | world pool of **12** under `UltimateFxPool`, spawned at feet + (0, 0.3) every **0.7 u** travelled (accumulated `rb.position` distance, jumps over 2 u ignored as teleports), random z rotation 0/90/180/270 and random flipX; order **-30** (over the Ground layer and water ripples, under every character at order 0). Pool exhausted: recycle the oldest. Nothing while still. Stops at dissipate start |

Light2D `UltimateLight` (runtime child of `Player/UltimateFX` at (0, 0.7)): point, colour (0.45, 0.8, 1), base
intensity 1.2, outer 3.2, inner 0.4, falloff 0.6, shadows off, all sorting layers. Perlin flicker ±25 % at speed 14
(scaled time). Cast pulse: 0 -> 3.0 in 0.08 s, then down to 1.2 by the cast end. Dissipate: 1.2 -> 0, then the
GameObject is deactivated. Turned on only if `SceneLighting.Instance == null || SceneLighting.Instance.lightsEnabled`.

## State machine (PlayerUltimate)

States: `Idle -> Casting -> Active -> Dissipating -> Idle`. Public: `State`, `IsInForm` (Casting/Active/Dissipating),
`FormRemaining01` (Casting 1, Active `remaining / formDuration`, otherwise 0), `TryActivate()` (returns bool),
`Cancel()`. Events: `OnCastStarted`, `OnFormStarted`, `OnDissipateStarted`, `OnEnded(bool cancelled)`,
`OnRefused(UltimateRefusal reason)` with `enum UltimateRefusal { NotReady, NotEnoughMana }`.

- `TryActivate()` order of checks:
  1. Silent refusal (`OnRefused(NotReady)`, the HUD ignores it): `State != Idle`, `!controller.CanAct` (covers not
     Playing / end screen, dashing, striking, landing lag, dead, InputGate), `controller.IsJumping`,
     `focus.IsFocusing`, `InputGate.LastChangeFrame == Time.frameCount`, `TravelService.IsTraveling`.
  2. `!mana.IsFull` -> `OnRefused(NotEnoughMana)`, return false. Mana unchanged.
  3. `mana.TrySpend(mana.Max)`; `mana.RegenPaused = true`; `controller.LockMovement(castDuration)`;
     `controller.GrantIFrames(castDuration)`; `rb.linearVelocity = 0`; `State = Casting`; record `castEndsAt`;
     `LastActivationFrame = Time.frameCount`; `OnCastStarted`.
- `Update`: if `TravelService.IsTraveling` and in form -> `Cancel()`. Casting -> when `Time.time >= castEndsAt`:
  `ApplyBuffs()`, `State = Active`, `formEndsAt = Time.time + formDuration`, `OnFormStarted`. Active -> at `formEndsAt`:
  `State = Dissipating`, `OnDissipateStarted`. Dissipating -> at end: `RemoveBuffs()`, `State = Idle`, `OnEnded(false)`.
- `ApplyBuffs()`: `controller.buffSpeedMultiplier = 1.25`, `strike.damageMultiplier = 1.5`,
  `stamina.CostMultiplier = 0.5`. `RemoveBuffs()`: all back to 1, `mana.RegenPaused = false`.
- `Cancel()` (idempotent; no-op in Idle): `RemoveBuffs()`, `State = Idle`, `OnEnded(true)`. Cancel paths:
  `health.OnDied`, `GameManager.OnStateChanged` (any state other than Playing), travel start (Update poll),
  `GameManager.Restart()` (explicit call before the reload), `OnDisable`. Scene unload destroys the rest.
- Input: `PlayerInputHandler.OnUltimate` -> `TryActivate()`.

## R routing (no double handling)

- New `ultimate` action on `<Keyboard>/r` in PlayerInputHandler (performed -> `OnUltimate`). GameManager keeps its own
  `restartAction` with the exact same condition, plus one guard.
- During play (`State == Playing`), GameManager's condition is false, so R only activates the ultimate.
- On the end screen (`Won`/`Lost`), `controller.CanAct` is false (`IsPlaying` false), so `TryActivate` refuses silently
  (no mana hint) and GameManager restarts.
- Same-frame edge: input callbacks run before FixedUpdate/Update, so one R press could activate the form, then a strike
  in FixedUpdate kills the boss (Won), then `GameManager.Update` sees `WasPressedThisFrame` and restarts. Guard: GameManager
  stores `stateChangedFrame = Time.frameCount` in `SetState`, and `Update` also requires
  `Time.frameCount > stateChangedFrame`. Death in the same frame is already safe (dead -> CanAct false; cast has
  i-frames). This makes "one press never does both" hold in every order.
- End sub text stays "Press R to restart". The controls hint gains "R Ultimate".

## Implementation items

- [ ] 1. **VFX import: postprocessor, setup script and the set asset.**
      Create `LightningVfxSet` ScriptableObject (runtime, so builders and components can reference it): fields
      `Sprite[] summon, slash, strike, dissipate, aura, trail` (VFX1..6 in the table's mapping) and `Material material`.
      Create `LightningVfxPostprocessor` (`OnPreprocessTexture`, only for paths matching
      `^Assets/Art/VFX/VFX[1-6]/Frames/[^/]+\.png$`): Sprite, `SpriteImportMode.Single`, PPU and pivot from a static
      per-VFX table in `LightningVfxSetup` (VFX1 64 (0.5,0.5); VFX2 64 (0.07,0.5); VFX3 80 (0.5,0.13); VFX4 80 (0.5,0.08);
      VFX5 56 (0.5,0.5); VFX6 100 (0.5,0.5)), set via `TextureImporterSettings` with `spriteAlignment = Custom` and
      `spritePivot`; Point, Uncompressed, mipmaps off, Clamp, alphaIsTransparency. Create `LightningVfxSetup`
      (`#if UNITY_EDITOR`, static): `EnsureAll()` checks each frame importer (mode, PPU, pivot, filter, mips,
      compression) and `SaveAndReimport()`s only mismatched ones, loads each frame's `Sprite` by frame number, creates or
      updates `Assets/Art/VFX/Generated/LightningVfxSet.asset` (create the folder with `AssetDatabase.CreateFolder`),
      assigns `material = Sprite-Unlit-Default` (same path constant as SceneBuilderCommon), marks dirty and saves only
      when something changed, logs one summary line `[LightningVfxSetup] reimported=N VFX1=4 VFX2=4 VFX3=5 VFX4=5 VFX5=4 VFX6=8`
      (and a warning if a folder has an unexpected frame count). Menu `Tools/Lightning VFX/Rebuild Import`.
      Files: `Assets/Scripts/VFX/LightningVfxSet.cs` (new), `Assets/Scripts/Editor/LightningVfxPostprocessor.cs` (new),
      `Assets/Scripts/Editor/LightningVfxSetup.cs` (new); generated `Assets/Art/VFX/Generated/LightningVfxSet.asset`;
      frame `.meta` files change.
      Verify: `art_common.ps1` Compile -> console 0 errors / 0 warnings. Run the menu twice over MCP: first logs
      `reimported=30` (all 30 frames) and the counts, second logs `reimported=0`. Edit-mode `Code` check: each set array
      has the expected count, `aura[0].pixelsPerUnit == 56`, `strike[0].pivot == (64, 33.3±1)` px, texture filterMode
      Point, mipmapCount 1. `git status` shows only `.meta` changes under `Assets/Art/VFX` (PNG hashes unchanged:
      record `Get-FileHash` of the 30 frames before and after).

- [ ] 2. **SpriteFramePlayer component.**
      Runtime component on a SpriteRenderer: `Play(Sprite[] frames, float fps, bool loop, int startFrame = 0,
      float fadeTail01 = 0)`, `Stop()` (disables renderer and the GameObject), `IsPlaying`, `event Action<SpriteFramePlayer> OnFinished`.
      Advances with `Time.deltaTime` (scaled). For one-shots: alpha fades over the last `fadeTail01` of the life, then
      `OnFinished` and the GameObject deactivates. Keeps the renderer colour's rgb, writes alpha from a `baseAlpha` field.
      Files: `Assets/Scripts/VFX/SpriteFramePlayer.cs` (new).
      Verify: Compile -> 0 errors / 0 warnings.

- [ ] 3. **Buff and hook points in existing gameplay scripts (all default to the current behaviour).**
      - `PlayerController.cs`: `[NonSerialized] public float buffSpeedMultiplier = 1f;` multiplied into the normal
        movement speed in `FixedUpdate` (not the dodge). `public void GrantIFrames(float seconds)` ->
        `iFramesUntil = Mathf.Max(iFramesUntil, Time.time + seconds)`.
      - `PlayerStamina.cs`: `public float CostMultiplier { get; set; } = 1f;` `float EffectiveCost => dodgeCost * CostMultiplier;`
        used by `CanDodge` and `TryConsumeDodge`. `DodgeCost` keeps returning the serialized 25; add `CurrentDodgeCost`.
      - `PlayerMana.cs`: `public bool RegenPaused { get; set; }`; `Update` returns early when paused. Update the summary
        comment (mana is now spent by the ultimate).
      - `PlayerStrike.cs`: `[NonSerialized] public float damageMultiplier = 1f;` `[NonSerialized] public bool hideStreak;`
        (UpdateVisuals keeps `streak.enabled = !hideStreak`); `public Vector2 AimDirection => dir;`
        `public Vector2 BodyCenter => Origin;` `public event Action<Vector2, bool> OnStrikeLanded;` fired with
        (weak point position, true) after `best.Shatter(damageMultiplier)` and with (`fxAt`, false) after the token
        `ReceiveStrike(tokenDamage * damageMultiplier, ...)`.
      - `WeakPoint.cs`: `public void Shatter(float damageMultiplier = 1f)` -> `owner?.ReceiveStrike(shatterDamage * damageMultiplier, true, pos)`.
        `shatterDamage` stays 15.
      - `GameManager.cs`: `int stateChangedFrame = -1;` set in `SetState`; restart condition gains
        `&& Time.frameCount > stateChangedFrame`. `Restart()` first calls
        `playerHealth?.GetComponent<PlayerUltimate>()?.Cancel()` (add after item 4 exists; or add both in item 4 to keep
        the build green). Update the class doc comment (R = ultimate during play, restart on the end screen).
      - `PlayerInputHandler.cs`: `ultimate` action `<Keyboard>/r`, `event Action OnUltimate`, enable/disable/dispose
        alongside the others; update the summary comment.
      Files: `Assets/Scripts/Player/PlayerController.cs`, `PlayerStamina.cs`, `PlayerMana.cs`, `PlayerStrike.cs`,
      `PlayerInputHandler.cs`, `Assets/Scripts/Boss/WeakPoint.cs`, `Assets/Scripts/Core/GameManager.cs`.
      Verify: Compile -> 0 errors / 0 warnings. Then the existing regression `strike_play.ps1` -> all PASS (weak 15,
      token 0.25, dash 25, no movement on strike), proving the defaults changed nothing.

- [ ] 4. **PlayerUltimate (state machine, cost, buffs, cleanup).**
      Implement the state machine, checks, events and cancel paths exactly as in "State machine" and "R routing" above.
      Fields (serialized): `castDuration 0.5`, `formDuration 10`, `dissipateDuration 0.42`, `speedMultiplier 1.25`,
      `damageMultiplier 1.5`, `dashCostMultiplier 0.5`, `castShake 0.3`, `castShakeTime 0.3`. References:
      `input, controller, strike, stamina, mana, health, focus` with `GetComponent` fallbacks in `Awake` (pattern of
      PlayerController.Awake). Subscribe in `OnEnable` / unsubscribe in `OnDisable` (input.OnUltimate, health.OnDied;
      GameManager.Instance.OnStateChanged subscribed in `Start` because GameManager.Awake may run later, unsubscribed in
      `OnDestroy` with a null check). Camera shake at cast start via `CameraShake.Instance`. Static
      `LastActivationFrame` for tests. Add the `GameManager.Restart` cancel call here if not done in item 3.
      Files: `Assets/Scripts/Player/PlayerUltimate.cs` (new), `Assets/Scripts/Core/GameManager.cs`.
      Verify: Compile -> 0 errors / 0 warnings (component not yet in scenes; play checks come after item 7).

- [ ] 5. **UltimateFx (all visuals).**
      Serialized: `LightningVfxSet vfx`, `PlayerUltimate ultimate`, `PlayerController controller`, `PlayerStrike strike`,
      `Transform fxRoot` (the `Player/UltimateFX` child; fallback `transform.Find("UltimateFX")`, created if missing),
      plus every number from the VFX table (ring sizes/orders/spin speeds, trail spacing 0.7, pool sizes 12 and 3,
      light values). In `Awake`: create under fxRoot the 2 ring renderers (VFX5), 3 summon renderers (VFX1), 1 slash
      (VFX2), 1 dissipate bolt (VFX4), and the Light2D child, each with a SpriteFramePlayer, material `vfx.material`,
      the sorting orders from the table, all inactive. Create the world root `UltimateFxPool` (scene root) with 12
      trail and 3 hit-bolt objects, inactive. Event handling:
      - `OnCastStarted`: play the 3 VFX1 instances, start the light pulse, `strike.hideStreak = true` is NOT set yet.
      - `OnFormStarted`: rings on (loop, fade in 0.15 s), light steady with flicker, trail accumulator reset,
        `strike.hideStreak = true`.
      - `strike.OnStrikeStarted` while `ultimate.State == Active`: play VFX2 at `BodyCenter + AimDirection * tipDistance`
        (local to the player), rotated to the aim.
      - `strike.OnStrikeLanded` while in the form (Active or Dissipating): play a VFX3 from the pool at the point.
      - `OnDissipateStarted`: stop trail spawning, play VFX4 at the feet, rings fade out and shrink, light fades.
      - `OnEnded(any)`: deactivate every ring, summon, slash, dissipate, trail and hit-bolt object, light GameObject off,
        `strike.hideStreak = false`. Also do this in `OnDisable`, and destroy `UltimateFxPool` in `OnDestroy`.
      - `LateUpdate`: fxRoot local y = `controller.JumpHeightNow`; spin rings; light flicker/pulse; trail distance
        accumulation from `transform.position` (skip steps over 2 u) while Active and `rb` speed > 0.2, spawning every 0.7 u.
      Files: `Assets/Scripts/VFX/UltimateFx.cs` (new).
      Verify: Compile -> 0 errors / 0 warnings.

- [ ] 6. **HUD: refusal feedback, duration bar, hint.**
      `GameHUD.cs`: new fields `PlayerUltimate ultimate`, `GameObject ultimateBarRoot`, `Image ultimateFill`. In `Start`
      subscribe `ultimate.OnRefused` (only `NotEnoughMana`: `manaFlashUntil = unscaled + 0.35`, throttled floating text
      "Not enough mana" in (0.45, 0.7, 1) above the player, same `DamageNumber.Spawn` call shape as "No stamina") and
      `OnCastStarted` (`FlashScreen(new Color(0.6f, 0.9f, 1f, 0.45f), 0.3f)`); unsubscribe in `OnDestroy`. In `Update`:
      the mana fill uses the refused red `(1, 0.2, 0.2)` while flashing, else ManaColor; `ultimateBarRoot` active only
      while `ultimate.IsInForm`, `ultimateFill.fillAmount = ultimate.FormRemaining01`, colour cyan (0.35, 0.95, 1).
      `SceneBuilderCommon.BuildCommonHUD`: add label "ULT" (font 16) at (70, 20) 60x20 and bar `UltimateBar` at
      (222, 20) 220x10 (y 15..25, under the mana bar at 35..53) with a `MakeFill` child, both under one parent rect
      `UltimateRow` that is `ultimateBarRoot`, inactive; Flash stays the last child. Wire `hud.ultimate`.
      `ControlsHint` becomes
      `WASD Move  LMB Attack  RMB Dash  Space Jump  Shift Focus  R Ultimate  E Interact  M Map  I Inventory  1/2/3 Items`
      (about 1090 px at font 20, inside the 1400 px rect; still on y 8..30, clear of the focus bar at y 51..69).
      Files: `Assets/Scripts/UI/GameHUD.cs`, `Assets/Scripts/Editor/SceneBuilderCommon.cs`.
      Verify: Compile -> 0 errors / 0 warnings.

- [ ] 7. **Builder wiring and scene rebuild.**
      `SceneBuilderCommon.BuildPlayer`: after the existing components, `var vfxSet = LightningVfxSetup.EnsureAll();`
      create child `UltimateFX` (empty transform at (0,0)), add `PlayerUltimate` (wire input, controller, strike,
      stamina, mana, health, focus) and `UltimateFx` (wire vfx, ultimate, controller, strike, fxRoot). Do not touch the
      light lists. Then run Tools/Build Village, Tools/Build Boss Arena, Tools/Build Sakura Falls in that order.
      Update the stale hint expectation in `.agents/tools/player_editor.ps1` (line 34) to the new hint string.
      Files: `Assets/Scripts/Editor/SceneBuilderCommon.cs`, `.agents/tools/player_editor.ps1`,
      regenerated `Assets/Scenes/{Village,BossArena,SakuraFalls}.unity`.
      Verify: `player_editor.ps1` -> builders log the unchanged counts (`Village lights=19 shadowLights=5 casters=80
      homes=11 npcs=10 portals=2`, `Arena lights=9 shadowLights=4 casters=10`, `Sakura lights=4 shadowLights=0
      casters=2 colliders=15 occluders=7 lakeIslands=4`), console empty after each, scenes not dirty, per-scene facts
      PASS (including the new hint text and hint fit at 1920x1080: hint rect left edge > 710 or y range disjoint from the
      focus bar; and the UltimateRow rect y 15..25 disjoint from the mana bar 35..53). Add an edit-mode fact per scene:
      Player has PlayerUltimate + UltimateFx with all refs set, `UltimateFX` child exists, `hud.ultimate` set,
      `UltimateRow` inactive.

- [ ] 8. **Play-mode verification script and run.**
      Write `.agents/tools/ultimate_play.ps1` (log `Temp/mcp_log_ultimate.txt`) reusing the `player_play.ps1` driver
      header like `strike_play.ps1`. Add an R key helper (`InputState.Change(kb, new KeyboardState(Key.R))` then release)
      and confirm delivery through `InputSystem.onActionChange` like the existing presses. Checks, each logging PASS/FAIL:
      - **Village (a) refused:** `mana.TrySpend(30)` then R -> State Idle, mana unchanged (±regen delta computed), one
        `NotEnoughMana` refusal, "Not enough mana" DamageNumber exists, mana fill colour red next frame.
      - **(b) activate:** fill mana (`mana.Add(100)`) then real R -> State Casting, mana 0, `IsInvulnerable` True,
        velocity 0 while holding move, VFX1 3 instances active; screenshot `ult_summon.jpg` at about 0.2 s.
        After 0.5 s: State Active, light GameObject active, ring renderers enabled with sortingOrder -1/-2 < body 0
        and same SortingGroup, ring z rotation differs between two samples 0.25 s apart (rotating). Mana stays 0 for 2 s
        (regen paused). Screenshot `ult_form_standing.jpg`.
      - **(c) trail:** stand still 2 s -> trail active count 0. Hold move right 3 s -> trail spawns ≈ distance / 0.7
        (record spawned count vs distance, PASS within ±1), measured speed 6.25 ±0.05 (`rb.linearVelocity.magnitude`);
        screenshot `ult_moving_trail.jpg`. Over a 20 s run (re-activate as needed), the pool's total child count stays
        12 and active ≤ 12 (no instantiation after Awake).
      - **(d) buffs:** RMB dash in the form: stamina 100 -> 87.5. Dojo dummy: Focus-expose a weak point
        (`fs.AddObservation(1f)` as strike_play does), LMB on it -> `OnStruck` amount 22.5 (weak); body hit 0.375;
        VFX3 hit bolt active at the hit point; VFX2 slash active and ThrustStreak disabled; screenshot
        `ult_attack_dojo.jpg`. HUD: UltimateRow active, fill decreasing over two samples; screenshot `ult_hud_bar.jpg`.
      - **(e) end:** at the 10 s mark State Dissipating, VFX4 active; after 0.42 s State Idle; speed back to 5.0, dash
        cost 25, weak hit 15 (re-test), every UltimateFX child and pool object inactive, light inactive,
        `hideStreak` false, `UltimateRow` inactive, mana regenerating again.
      - **(f) refusals:** R mid-air (`TryJump` then R at 0.2 s), during a dash, with the inventory open, while holding
        Shift (focusing), and while already in the form -> no state change, mana unchanged, no "Not enough mana" text.
      - **(g) Sakura:** travel by M, activate on the lake: ripples still spawn (WaterFxPool active ripple count > 0),
        trail spawns on water, speed 5.625 ±0.05; then open M and travel to the arena mid-form -> in the new scene no
        `UltimateFxPool` leftovers from the old scene (`FindObjectsByType` count == 1, the new player's, all inactive),
        new player State Idle, buffs 1.
      - **(h) Arena:** boss disabled for determinism as in the inventory checks. During fight R with full mana ->
        ultimate (State Casting), `GameManager.State` Playing, no reload (scene load count unchanged after 1 s). Exposed
        boss weak point in the form -> 22.5. Kill the player (`TryDamage` after the cast) mid-form -> form cancelled
        (State Idle, all FX inactive), end screen; R -> restart only (`LastActivationFrame` unchanged, scene reloaded,
        inventory reset, new player Idle). Second run: activate, then call `GameManager.Restart()` mid-form -> clean
        reload. Same-frame guard: in one PreUpdate tick press R and force `SetState` (via the boss `OnDied` path:
        `bossHealth.TakeDamage(9999)`) in the same frame -> no restart that frame; next R press restarts.
      - **(i) frame time:** average `Time.unscaledDeltaTime` over 3 s idle vs 3 s in the form while moving (village);
        log both in ms.
      - Console empty (0 errors, 0 warnings) checked in each scene and at the end; input setting restored; play stopped;
        scenes not dirty; `Assets/Screenshots` absent (move any MCP screenshots to `Temp/Screenshots`, delete the folder
        and its `.meta`). Screenshots JPEG ≤ 1600x900; check size before viewing any image (≤ 1600 px, ≤ 3 MB, at most
        about 6 per turn).
      Files: `.agents/tools/ultimate_play.ps1` (new).
      Verify: run it; all lines PASS. Known issue: the first Play after an assembly reload may bounce; `StartPlay`
      retries once. If the user stops Play or rejects a call, mark the affected checks unverified instead of working around it.

- [ ] 9. **Regression and protected-file checks.**
      Run `strike_play.ps1`, `sakura_play.ps1 -SkipShots`, `sakura_travel.ps1`, `inventory_play.ps1 -SkipShots` and
      `player_play.ps1`. Expected: no new FAIL lines (inventory_editor's old "1/2/3 Quick use" hint expectation was
      already stale before this task; note it, do not count it). `git diff --stat` on
      `Assets/InputSystem_Actions.inputactions`, `Assets/Scenes/SampleScene.unity` empty; `git diff` of
      `BossController.cs`/`BossHealth.cs`/`BossWeakPoints.cs` unchanged from before this task; VFX PNG/PSD/GIF hashes
      unchanged; HEAD `fa9c1bd`, `git diff --cached` empty.
      Verify: commands above; all as expected.

- [ ] 10. **Write `e:\Demo\.agents\tasks\verification-ultimate.md`.**
      Sections: files (new/changed), VFX import table (PPU, pivot, frames, fps) and use of each VFX1-6, numbers, R
      handling (including the same-frame guard), state machine, decisions (the 12 above), verified (commands, logged
      values, screenshots `ult_summon.jpg`, `ult_form_standing.jpg`, `ult_moving_trail.jpg`, `ult_attack_dojo.jpg`,
      `ult_hud_bar.jpg`, frame times), not verified (no physical key/mouse pass, anything the run could not reach).
      Also README is out of date for controls; mention it, do not edit unless asked.
      Files: `.agents/tasks/verification-ultimate.md` (new).
      Verify: the file exists and every "Verified" claim cites a log line from `Temp/mcp_log_ultimate.txt` or the
      regression logs.

## Gaps and assumptions

- "Mana doesn't regen while the form is active": applied from cast start to the end of the dissipate; potions still add mana.
- Damage x1.5 applies to every strike outcome (weak point 22.5, token 0.375), on the boss as well. No other boss value changes.
- Speed x1.25 is normal movement only; the dash speed/distance is unchanged (dash cost is halved instead).
- VFX5 is a complete ring in the art, so "spinning around at the back" is two counter-rotating rings fully behind the
  body (order -1/-2), not an orbiting ellipse that passes in front. If it reads badly in the screenshot, the
  implementer may squash the ring to y-scale 0.8; record it.
- Travel cancels the form at travel start (the fade-out shows the player without the form for 0.35 s).
