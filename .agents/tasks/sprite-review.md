# Animated pixel-art sprite for the Carmine Warden boss (pass 2)

This pass checks the fixes for the pass-1 findings. The animated SpriteRenderer, the import postprocessor, the slicing and clip generation, the parameterless controller driven by `Animator.Play`, the frame-synced Burst and Slam starts, flipX facing with mirrored Anchors, and the regenerated `BossArena.unity` were reviewed in pass 1 and have not changed since. In iteration 2, `Halt()` resets `Body` to its rest position, Death runs at 10 fps, and the 1080p crispness assumption is documented instead of fixed.

Watch for: crispness is still exact only at 1080p (and 540/2160) output heights, and the coder has documented this as needing a user decision (confirmed, non-blocking). The Lost-path reset was not exercised, but it runs the same `Halt()` code (likely fine).

**Verdict**: APPROVED

## High-level view

The blocking pass-1 finding is fixed. `Halt()` ends with `body.localPosition = Vector3.zero`, after it stops `brain`. Its only callers are `HandleDied` and the `GameState.Lost` handler. The builder creates `Body` at local zero, so the reset clears both the Slam hop offset and the windup jitter. In play mode the coder killed the boss mid-hop (`body.y = 0.506`). `Body` stayed at (0,0,0) for the next 240 frames, `Death_6` was held, and the state was Won. Only the death path was tested. The Lost path runs the same reset but was not tested on its own.

Death is now 10 fps. The regenerated `Death.anim` has `m_SampleRate: 10`, `m_StopTime: 0.7` and `m_LoopTime: 0`.

The pixel-scale issue was documented, not fixed. PPU 38.57 gives 2x2 texels only at 1080 px output height. Below ~540 px tall, thin details drop rows. The follow-up (integer PPU, URP Pixel Perfect Camera, matching ortho framing) changes how the game looks, so the decision is left to the user. The weak points stay fitted to the Idle pose, which pass 1 accepted.

The protected files were not touched. `SampleScene.unity` and `InputSystem_Actions.inputactions` are still dated 2025-11-06, the screenshot tool's `Assets/Screenshots` folder is gone, and `BossArena.unity` (12:59:36) is newer than the last script edit (12:58:02). The animation mapping is listed in the verification report.

<details>
<summary>Issues (2)</summary>

1. **Crispness only at 1080p multiples** (confirmed, non-blocking, documented): texels are uneven at output heights other than 540/1080/2160, and rows drop below ~540 px. Ask the user whether to switch to an integer PPU with a URP Pixel Perfect Camera.
2. **Weak points fixed to the Idle pose** (confirmed, non-blocking, accepted in pass 1): during Attack1/Attack2/Run the art moves under the fixed points. Add per-clip anchor curves if this reads badly in real play.

</details>

<details>
<summary>Details</summary>

### Screenshot judgement

In `iter2_edit_close.png` the texels are square and sharp with no filter bleed, and the robe hem and staff tip sit on the shadow ellipse. In `iter2_edit_main_camera_1080.png` the boss is about 2.7 units tall, roughly 1.6 times the player capsule, with crisp 2x2 texels. The head is clipped only because the edit-mode camera starts at y -3. In `iter2_play_hopkill_victory.png` (1309x506 game view) the Death_6 corpse lies flat at ground level beside the player, the shadow has faded, and the VICTORY panel is showing. At that window size the sprite is small and thin details are lost, which is the documented 1080p limitation. The weak-point and flipped screenshots from pass 1 still apply, because the anchor offsets did not change.

</details>

<details>
<summary>File map</summary>

- `Assets/Scripts/Boss/BossController.cs`: `Halt()` resets `Body` local position (iteration 2). Animator hooks, frame-synced attacks, flipX/Anchors facing, flash, phase-2 tint, death hold (iteration 1).
- `Assets/Scripts/Editor/BossSpriteSetup.cs`: Death 8 → 10 fps (iteration 2). Slicing, pivot measurement, clips, controller, material (iteration 1).
- `Assets/Art/Boss/Animations/Death.anim`: regenerated at 10 fps / 0.7 s, no loop.
- `Assets/Scenes/BossArena.unity`: regenerated at 12:59:36.
- Unchanged since pass 1: `BossSpritePostprocessor.cs`, `BossArenaBuilder.cs`, `WeakPoint.cs`, `SpriteFlash.shader`, `BossSprite.mat`, the other clips, `Boss.controller`, `*.png.meta`.
- Not modified: `Library/`, `SampleScene.unity`, `InputSystem_Actions.inputactions`. There is no git repo, so the changed files were read directly.

</details>
