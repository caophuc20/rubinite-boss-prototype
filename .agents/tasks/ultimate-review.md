# Lightning ultimate form on R

Pressing R with a full mana bar starts a 0.5 s rooted, invulnerable cast (VFX1 starburst, light pulse, screen flash). It then enters a 10 s form with two counter-rotating VFX5 rings behind the player sprite and VFX6 sparks left behind while moving, followed by a 0.42 s VFX4 dissipate. While the form is on, move speed is x1.25, strike damage x1.5 and dash cost x0.5, and mana regen is paused. The work is split into a logic component (`PlayerUltimate`) and a visuals component (`UltimateFx`), both added by `SceneBuilderCommon.BuildPlayer`, so all three scenes get them. Every buff is a multiplier hook that defaults to 1, and the existing regression scripts still pass with stock values (weak 15, token 0.25, dash 25).

Watch for: nothing blocking. The minor items: the VFX2 slash also plays during the dissipate, which differs from the plan (likely harmless), and the form light only checks `SceneLighting.lightsEnabled` when the cast starts (possible).

**Verdict**: APPROVED

## High-level view

The VFX mapping matches the request. VFX1 is three rotated copies at body centre during the cast, sorting order 6, in front of the body. VFX5 is the form: two rings under `Player/UltimateFX` inside the player SortingGroup at orders -1 and -2, just behind the body at 0, spinning at +200°/s and -140°/s. VFX6 is a world-space trail that spawns one spark per 0.7 u travelled and nothing while standing still. VFX2, VFX3 and VFX4 are used for the in-form slash, the hit bolt and the dissipate bolt. The screenshots show each of these as described.

Two guards keep R from doing both things. On the end screen, `PlayerUltimate.TryActivate` refuses silently because `CanAct` is false, so only GameManager restarts. During play, GameManager's condition requires `State != Playing`. The new `stateChangedFrame` guard blocks the case where one press activates the form and the fight ends in that same frame. The play evidence covers all three cases (h, h2, h3).

Cleanup goes through one idempotent `Cancel()`, triggered by death, a GameManager state change, travel (polled in `Update`), `GameManager.Restart()` and `OnDisable`. `UltimateFx` reacts to `OnEnded` by hiding every renderer, the pools and the light, and by resetting `hideStreak`. The pools have a fixed size (12 trail sparks and 3 hit bolts) and recycle round-robin. They live under a scene-root object that `OnDestroy` removes.

<details>
<summary>Issues (3)</summary>

1. **Slash plays during dissipate** — `HandleStrikeStarted` accepts `Dissipating` as well as `Active` (the plan said Active only). This is consistent with buffs and `hideStreak` lasting through the dissipate. Either update the plan or doc, or restrict the slash to Active. Non-blocking.
2. **Light toggle checked only at cast** — `LightsAllowed` is read only in `HandleCast`. If something toggles `SceneLighting.lightsEnabled` mid-form, the form light does not follow. Re-check it in `LateUpdate` if a runtime toggle exists. Non-blocking.
3. **README controls stale** — README does not list "R Ultimate", as the verification doc admits. Add it when the README is next updated. Non-blocking.

</details>

<details><summary>Details</summary>

### VFX placement against the request

`UltimateFx.Awake` builds the rings, summon copies, slash, dissipate bolt and `UltimateLight` under the `UltimateFX` child. That child is not under `Visual`, so the WaterWalker reflection and the PlayerHealth blink list ignore them. The Sakura screenshot confirms this: the reflection shows only the body. Rings are at `(0, 0.7)` and rise with `JumpHeightNow` in `LateUpdate`. In the standing and dojo screenshots, the ring is drawn behind the sprite and the body covers the inner arcs. That matches "spinning around at the back". Because VFX5 is a full ring in the art, the coder chose concentric spinning rings over an elliptical orbit and kept `ringSquash = 1` as a tuning knob. That is a reasonable reading of the request. The trail screenshots (village and Sakura lake) show VFX6 sparks left at the feet along the path and sorted over the water ripples (order -30).

### R routing between GameManager and PlayerUltimate

```
R press ─┬─> PlayerInputHandler.ultimate.performed -> PlayerUltimate.TryActivate
         │       refuses if !CanAct (end screen, dead, panel) / jumping / focusing / traveling
         └─> GameManager.Update restartAction
                 only if BossArena && State != Playing && frameCount > stateChangedFrame && !InputGate
```

The two conditions don't overlap: one requires `Playing` and the other requires not `Playing`. The same-frame guard closes the remaining order dependency (confirmed: `SetState` records the frame and `Update` checks `>`). `Restart()` cancels the form before the inventory reset and reload, so buffs and paused regen can't leak into an object that is about to be destroyed.

### Cleanup and pool bounds

`HideAll` uses `SetActive(false)` on a live player but only disables renderers while the player is being deactivated or destroyed, which avoids Unity's SetActive-during-deactivation error. When the player is only disabled, the world pool objects stay active with their renderers off and idle until the next `Play`. The trail and bolt arrays are allocated once in `Awake` and indexed with modulo counters, so the pool can't grow (the evidence shows 15 pool children through 46 spawns).

The slash also plays in `Dissipating` (confirmed, `HandleStrikeStarted` line `State != Active && State != Dissipating`). This is a small departure from the plan's "while Active". It is consistent, since the damage buff and `hideStreak` both last through the dissipate.

`HandleCast` reads `LightsAllowed` once. After that, `LateUpdate` drives the intensity whenever the light GameObject is active, without re-checking (possible issue, and it only matters if something flips `lightsEnabled` at runtime).

### Builders and scenes

All three regenerated scenes contain exactly one `PlayerUltimate`, one `UltimateFx`, one `UltimateRow` and the new hint string (checked by GUID count). Builder light counts are unchanged because the light is created at runtime outside `SceneLighting.lights`. The `BossController.cs` diff against HEAD (`groundOnly: true`) belongs to the earlier jump work, and the verification doc records its hash as unchanged across this task.

### Test coverage

The play script covers refusal, cast, form, trail versus distance, speed, dash cost, weak and token damage on the dummy and the boss, the HUD bar drain, natural end, every refusal reason, the Sakura lake, travel cancel, death cancel, end-screen restart, `Restart()` mid-form and the same-frame edge. Not tested: physical keyboard and mouse input, the HUD at a real 16:9 window, and frame time in a player build. The doc lists all three.

</details>

<details>
<summary>File map</summary>

- `Assets/Scripts/Player/PlayerUltimate.cs` (new): state machine, cost, buffs, cancel paths.
- `Assets/Scripts/VFX/UltimateFx.cs` (new): rings, summon, slash, bolts, trail pool, light.
- `Assets/Scripts/VFX/SpriteFramePlayer.cs` (new): sprite-array player with fade tail.
- `Assets/Scripts/VFX/LightningVfxSet.cs` (new), `Assets/Art/VFX/Generated/LightningVfxSet.asset`: frame arrays and material.
- `Assets/Scripts/Editor/LightningVfxPostprocessor.cs`, `LightningVfxSetup.cs` (new): import settings and `EnsureAll`.
- `PlayerController.cs`, `PlayerStamina.cs`, `PlayerMana.cs`, `PlayerStrike.cs`, `WeakPoint.cs`: multiplier hooks and the `OnStrikeLanded` event.
- `PlayerInputHandler.cs`: R `Ultimate` action.
- `GameManager.cs`: same-frame restart guard, cancel on `Restart()`.
- `GameHUD.cs`, `SceneBuilderCommon.cs`: mana refusal flash, ULT row, hint, player wiring.
- `Village.unity`, `BossArena.unity`, `SakuraFalls.unity`: regenerated.

Full diff: `git diff` plus the untracked files in `git status` in `e:\Demo`.

</details>
