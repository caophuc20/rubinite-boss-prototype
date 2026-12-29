# In-game admin / debug control panel (F1)

The change adds an F1 admin panel with six keyboard-driven tabs (PLAYER, ULTIMATE, INVENTORY, BOSS, WORLD, DEBUG) to all three scenes, built by the existing scene builders the same way the inventory, travel and dialogue panels are. Cheat state lives in one static class, `AdminCheats`, which gameplay code reads at the point of use. Because the values are read every time, they persist across travel and scene reloads, turning a toggle off takes effect at once, and no serialized value is ever written. Each gameplay hook is one line, and every new multiplier or flag defaults to 1 or off. The verification doc records a full play-mode session across the three scenes, with numeric results for every entry and 0 console errors.

Watch for: a boss phase 2 that is triggered while the boss is frozen behaves differently depending on where the brain was held (confirmed, cosmetic). Nothing found blocks shipping.

**Verdict**: APPROVED

## High-level view

`AdminCheats` holds every cheat. Its getters return the defaults when `AdminPanel.Enabled` is false, and a `SubsystemRegistration` hook resets it on every launch. The hooks sit in `PlayerHealth.TryDamage`, `PlayerStamina.TryConsumeDodge`, `PlayerMana.TrySpend`, the `PlayerController` speed product, the two `PlayerStrike` damage calls, `PlayerUltimate.FormDuration`, `TimeController.CurrentTarget`/`SlowMo`, and two new boss entry points (`BossHealth.AdminSetHealth01`, `BossController.Frozen`). The diff shows no default number changed in any of them. Time scale goes through `TimeController`, which owns `Time.timeScale` and re-applies it every frame. Writing `Time.timeScale` directly would have been overwritten, so this is the right place for the hook.

The panel follows the project's UI conventions: uGUI `Text` from `MakeText`, no EventSystem or raycast targets, and code-defined `InputAction`s polled with `WasPressedThisFrame`. Mutual exclusion uses the existing `InputGate` and needed no changes to the other panels. The panel opens only when the gate is free and no travel is running, and it holds the gate while open. The inventory, travel menu, `PlayerInteractor`, the R restart and every player action already refuse while the gate is held. The existing `LastChangeFrame` guards stop F1, E and Esc from leaking into gameplay on the frame the panel opens or closes. Pause is a toggle, not forced, and closing the panel always unpauses.

The per-scene state is noclip, lights, shadows, rain and pause. The `sceneLoaded` handler clears the noclip flag, and the panel re-enables the collider it disabled when it closes, is disabled or is destroyed. Everything else persists across travel and resets on launch, which matches the brief. Boss freeze waits for the current attack to finish and then holds the brain in Idle, so the attack coroutines and boss defaults stay untouched. As a result, a phase 2 started during a freeze does not have one consistent timing.

The coder left out plan step 6, the ambient tweaks (rain only in the Village, slower caustics). It does not appear in any user message, so leaving it out was correct.

<details>
<summary>Issues (2)</summary>

1. **Phase 2 during freeze is inconsistent** (confirmed, non-blocking). If the freeze lands while the brain is in the idle loop, a Set HP / Force phase 2 exits that loop and the 1.2 s transition plays while the boss is frozen. If the freeze lands during an attack, the transition waits until unfreeze. Either add a freeze hold before `PhaseTransition()`, or correct the verification note that says it always waits.
2. **Noclip also disables overlap-based hits** (confirmed, non-blocking, documented). Boss projectiles and the charge contact use `OverlapCircle` on the player's collider, so they miss while noclip is on. This is acceptable for a debug cheat. Consider adding one line to the README's Admin panel section so testers don't read it as a combat bug.

</details>

<details>
<summary>Details</summary>

### Boss freeze and the phase-2 transition

The freeze is applied at two points in `Brain()`: a `while (Frozen)` hold right after `State = Idle`, and an `if (Frozen) continue` inside the idle loop. The idle loop's condition is `t < idleTime && !pendingPhase2`, and the frozen branch does not suppress it.

```csharp
State = BossState.Idle;
while (Frozen) { HoldFrozen(); yield return null; }       // hold A: phase 2 waits here
float t = 0f;
while (t < S.idleTime && !pendingPhase2)
{
    if (Frozen) { HoldFrozen(); yield return null; continue; }  // hold B: pendingPhase2 breaks out
    ...
}
if (pendingPhase2) continue;   // -> PhaseTransition() runs while frozen, then hold A
```

The result depends on when the freeze lands. If the boss was idling when the freeze was turned on, it is held at B. Setting HP to 50% then exits the loop and plays the transition: red flash, camera shake, `HideAll` on the weak points, and 1.2 s of invulnerability. After that the boss settles at A. If the freeze lands mid-attack, the boss reaches A first, and the transition waits until unfreeze. That second case is the one the verification doc describes as the behaviour. Neither path deals damage, so this is only a predictability issue for testers who freeze the boss to study phase 2 (confirmed by reading the code). A `while (Frozen)` before `PhaseTransition()` at the top of the loop would make phase 2 always wait.

### Noclip side effect on overlap-based hits

The verification doc describes the side effect as "boss hits that need the collider", but it reaches further. `BossProjectile` and the boss contact check both find the player through `Physics2D.OverlapCircle`, so every projectile passes through the player while noclip is on (confirmed). The README does not mention this.

### Test coverage

The play-mode session covers every entry in the brief with measured values: speed, damage, noclip wall pass, freeze, kill/victory, time scale across travel, and the overlays. It also covers the key conflicts with real key events, including E next to an NPC and 1 for quick use, and mutual exclusion in both directions for the inventory, travel menu and dialogue. Not tested: the 1920x1080 layout at exactly 16:9 (only 1296x638 was seen; the panel fits with room to spare), `AdminPanel.Enabled = false` at runtime (the getter gating is visible in the code), and phase 2 triggered while frozen, which is the inconsistency above.

</details>

<details>
<summary>File map</summary>

- `Assets/Scripts/Core/AdminCheats.cs` (new): static cheat flags and multipliers, gated by `AdminPanel.Enabled`, with a launch reset and noclip cleared on scene load.
- `Assets/Scripts/UI/AdminPanel.cs` (new): the F1 panel, with tabs/rows data, code-defined InputActions, the gate, pause, noclip ownership and the queued ultimate activation.
- `Assets/Scripts/UI/AdminDebugOverlay.cs` (new): FPS line, position/state readout, and pooled LineRenderer collider outlines.
- `Assets/Scripts/Player/PlayerHealth.cs`, `PlayerStamina.cs`, `PlayerMana.cs`, `PlayerController.cs`, `PlayerStrike.cs`, `PlayerUltimate.cs`: one-line cheat hooks, and the `FormDuration` property.
- `Assets/Scripts/Core/TimeController.cs`: admin time-scale multiplier.
- `Assets/Scripts/Boss/BossHealth.cs`, `BossController.cs`: `AdminSetHealth01`, and the `Frozen` hold.
- `Assets/Scripts/Items/Inventory.cs`: `Clear()`.
- `Assets/Scripts/Editor/SceneBuilderCommon.cs`: `BuildAdminPanel`/`BuildAdminOverlay` in `BuildCommonHUD`, and `F1 Admin` in the controls hint.
- `README.md`: F1 row and an "Admin panel" section with the `Enabled` flag.
- `Assets/Scenes/Village.unity`, `BossArena.unity`, `SakuraFalls.unity`: rebuilt, each with `HUD/AdminPanel` and `HUD/AdminOverlay`.
- `.agents/tools/admin_play.ps1` (new): play-mode verification script.

Full diff: `git -C e:/Demo diff` plus the untracked files above. The working tree also holds unrelated earlier uncommitted work.

</details>
