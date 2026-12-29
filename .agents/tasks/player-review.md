# Animated player sprite, mouse attack/dash and Space jump

The blue capsule player is replaced by the `male_hero_template.png` sheet, sliced into 51 128x128 sprites with a shared feet pivot (64,48), Point filter and PPU 24, and played through a parameterless Animator driven by a new `PlayerAnimator`. Controls move to the mouse: left click strikes toward the cursor, right click dashes, and Space becomes a new jump. The jump only moves the `Visual` child, so the feet root, collider and shadow stay on the ground. It lets the player avoid the boss slam and nothing else. Combat numbers, stamina cost and boss values are unchanged apart from one `groundOnly` argument on the slam hit.

Watch for: the attack frames always draw a horizontal slash, so an up or down aim lunges one way while the art swings sideways (known, documented, cosmetic). The README and two older verification tools still describe J and the Space dodge (non-blocking, outside the plan). Neither blocks shipping.

**Verdict**: APPROVED

## High-level view

The sprite pipeline copies the boss and dummy setup pattern. A postprocessor scoped to top-level PNGs in `Assets/Player/` sets the import, and `PlayerSpriteSetup` measures the pivot from the decoded PNG, grid-slices only the non-empty cells, and writes 10 clips plus `Player.controller` under `Assets/Player/Animations/`. The PNG is untouched (19751 bytes, timestamp before the work started); only its `.meta` changed. The jump clip rates deviate from the plan (36/24/18 fps instead of 30/16/12), and `PlayerAnimator` picks Rise, Air or Fall by jump progress. The verification doc records the deviation and the reason.

`BuildPlayer` keeps the feet root, SortingGroup, shadow, footprint ShadowCaster2D, FocusAura and the r 0.3 collider. It swaps the capsule for one SpriteRenderer plus Animator on `Visual`, and it removes FacingIndicator because flipX and the visible cursor now show facing and aim. The capsule survives only as a fallback when the sheet is missing. The hurt flash uses `_FlashAmount` on a per-player instance of the boss lit material, and the i-frame blink now runs on that single renderer.

Input stays code-defined in `PlayerInputHandler`, and `InputSystem_Actions.inputactions` is untouched. Strike is `<Mouse>/leftButton`, Dodge is `<Mouse>/rightButton`, Jump is `<Keyboard>/space`, and J and the Space dodge are gone. Strike and jump are refused while `InputGate` is held and in the frame it changes. Because input callbacks fire before `DialogueUI`/`TravelMenuUI` release the gate, a Space that advances or closes a dialogue or confirms travel never also jumps. The play logs confirm this (jumps+0).

The jump is a 0.5 s parabola to 0.9 u with normal air control, no stamina cost and a 0.1 s landing lock. While jumping, strike, dash and focus are all refused, and a focusing player cannot start a jump. `IsAirborne` (height > 0.2 u) gates only `TryDamage(…, groundOnly: true)`, and only the slam passes that flag, so projectiles and the charge still hit mid-air. `HopShadow` gains an opt-in fade that defaults off for the boss. WaterWalker writes its water blend into `hop.baseAlpha` so the two no longer fight over the shadow alpha, and it adds take-off and landing splashes through `OnJumpStarted`/`OnJumpLanded`.

<details>
<summary>Issues (5)</summary>

1. **Horizontal slash on vertical aims** (confirmed, cosmetic): the Attack frames always swing sideways, while the lunge and hit tip follow the cursor up or down. Accept it for now, or add up/down attack art later.
2. **Focus click fires a strike** (confirmed, minor): the first click that focuses the Game view also performs `<Mouse>/leftButton`. Accept it in the editor. A build window does not have this problem.
3. **No input buffering on landing** (likely, minor): LMB, RMB or Space pressed during the last airborne frames or the 0.1 s landing lock is dropped rather than queued. Watch playtest feel, and add a short buffer if players report eaten inputs.
4. **Stale control docs** (confirmed, non-blocking): the README still lists J strike and the Space dodge. Update it when this work is committed.
5. **Stale older tools** (confirmed, non-blocking): `lighting_editor.ps1` looks for FacingIndicator and the capsule, and `inventory_editor.ps1` expects the old "1/2/3 Quick use" hint. Update their expectations before anyone reruns them.

</details>

<details>
<summary>Details</summary>

### Space routing between dialogue, travel menu and jump

The design relies on an ordering fact. In Dynamic update mode, `performed` callbacks run inside the input update, before any MonoBehaviour `Update`. When Space closes the last dialogue line, `TryJump` therefore sees `InputGate.IsBlocked` still true, because `CanAct` folds it in, and refuses the jump. `DialogueUI` releases the gate afterwards in the same frame. The added `InputGate.LastChangeFrame == Time.frameCount` guard in `TryJump`, `TryStrikeToward` and `TryDodge` is a backstop in case the update order ever flips, for example if someone sets the Input System to manual or fixed update. It mirrors the existing `PlayerInteractor` guard. The (e) and (e2) play checks show jumps+0 through four dialogue lines, the close, and the travel confirm, then +1 on the next free Space. Clicks with the inventory or travel panel open give strikes+0 and dodges+0, with stamina unchanged.

### Jump, airborne window and the slam

```
t:     0 ──── 0.1 ─────────── 0.4 ──── 0.5 ── 0.6
height 0      >0.2 (airborne)  <0.2     0      landing lock ends
       Rise   Air ............ Fall     Land
```

Only the middle ~0.39 s counts as airborne, so a jump pressed too early or too late still eats the slam. The live arena check confirms both sides: an airborne player at 0.90 u inside the radius lost no HP, and a grounded player took 1 HP. Death mid-air ends the jump without `OnJumpLanded`, so no landing splash or landing lock fires on a corpse.

(Likely, minor) The jump commits the player for its full duration plus the landing lock, and nothing buffers inputs. A strike pressed 50 ms before touchdown is lost. That is consistent with the plan's "jump is a commitment", but it is the first thing playtesters will feel.

### Shadow alpha ownership on water

With `fadeMinFactor < 1`, HopShadow is the only writer of the shadow alpha. Without that rule it would race WaterWalker's per-LateUpdate write. WaterWalker reads `baseAlpha` in `Start`, after HopShadow captured it in `Awake`, so the base value is the authored shadow alpha. The boss keeps `fadeMinFactor = 1`, so `BossController.DeathFade` still owns its shadow colour.

### Attack presentation versus aim

The strike aims from the body centre (feet + 0.6) toward the cursor and calls `SetFacing(aim)`, so the sprite flips to the cursor side. The art only has a rightward slash (Attack row 7). Aiming straight up or down therefore shows a sideways swing while the lunge and hit tip go up or down (confirmed; the verification doc lists it under known gaps).

### Evidence gaps and stale references

All input in the play session was simulated device state on the real bindings. No human click or press was recorded, and the doc states this openly. All eight screenshots are within the image limits: the game views are 1296x408 (the editor Game view size, not 16:9), and the close-ups are 1280x720 and 1600x900. The doc's 1920x1080 reference measurement (hint x 910..1890, y 8..30; focus bar y 51..69) covers the 16:9 fit requirement. In those shots the hint sits on one line, clear of the focus bar. (Confirmed) The README and some older `.agents/tools` scripts still encode J, the Space dodge and the capsule. They don't affect the game, but anyone rerunning `lighting_editor.ps1` or `inventory_editor.ps1` will get false FAILs.

</details>

<details>
<summary>File map</summary>

- `Assets/Scripts/Editor/PlayerSpritePostprocessor.cs` (new): import settings for top-level `Assets/Player/*.png`.
- `Assets/Scripts/Editor/PlayerSpriteSetup.cs` (new): pivot measurement, slicing, clips, controller, menu.
- `Assets/Scripts/Player/PlayerAnimator.cs` (new): state selection, flipX, hurt flash, afterimages, death pose.
- `Assets/Player/Animations/*` (generated): 10 clips and `Player.controller`. `male_hero_template.png.meta` was reimported.
- `PlayerInputHandler.cs`: mouse bindings, Space jump, `AimDirection`, visible cursor.
- `PlayerController.cs`: jump state, events and refusals; dash direction; same-frame gate guard.
- `PlayerStrike.cs`: `TryStrikeToward`, cursor aim, `OnStrikeStarted`, `showSpear`, no air strike.
- `FocusSystem.cs`: no focus while jumping.
- `PlayerHealth.cs`: `groundOnly` damage, squash only for the capsule.
- `HopShadow.cs`: opt-in alpha fade with `baseAlpha`.
- `WaterWalker.cs`: jump splashes, airborne ripple suppression, `baseAlpha` blend.
- `BossController.cs`: slam passes `groundOnly: true`.
- `SceneBuilderCommon.cs`, `GameHUD.cs`, `VillageBuilder.cs`: sprite player build, hint text/rect, `STRIKE (LMB)`, dojo line.
- `Assets/Scenes/{Village,BossArena,SakuraFalls}.unity`: rebuilt.

Full diff: `git -C e:\Demo diff` (mixed with earlier uncommitted features).

</details>
