# Dodge stamina, passive mana and a carried inventory with quick use

The change adds a stamina pool that only the dodge spends, a mana pool that regenerates but has no consumer yet, and a small static inventory that survives scene travel. The inventory has a 4x3 panel on I/Tab and quick-use keys 1/2/3. The player gets `PlayerStamina` and `PlayerMana` components. `PlayerController.TryDodge` gains one gate line after the existing `CanAct`/cooldown check, so a refused dodge fires nothing and a dodge blocked for other reasons shows no stamina feedback. `SceneBuilderCommon` wires the bars, the extended controls hint and the panel into all three scenes, and the scenes were regenerated. R restart in the arena resets the inventory. Travel carries it over, and play-mode start or game launch refills it. The verification note records a clean compile, all three builders with unchanged Built counts, a play-mode session across Village, Sakura Falls and Arena with R restart, and a 51-line Sakura/travel regression with no FAIL.

Watch for: an item is consumed for a fractional top-up near full, which can produce "Restored 0 mana" (confirmed, minor). Quick use refused by a blocking state gives no feedback (confirmed, minor). Most panel and quick-use checks drove the handler methods directly. Real key delivery was only smoke-tested for I, D, Esc and 1.

**Verdict**: APPROVED

## High-level view

Stamina lives on the player, max 100, with a serialized dodge cost of 25, regeneration of 30/s and a 0.6 s delay since the last spend, all on scaled time. The gate sits after `if (!CanAct || Time.time < nextDodgeAt) return;` and before `OnDodgeStarted`, i-frames, the perfect-dodge check and the dash, so a refusal fires none of them, and the WaterWalker splash still fires on every successful dodge. Strike, Focus and movement do not touch stamina. A refusal raises `OnRefused`, and `GameHUD` turns it into a 0.35 s red bar and a throttled "No stamina" floating text.

Mana is a plain resource (max 100, starts full, 5/s regen) with `TrySpend`, `Add`, `Current`, `Max` and `OnChanged`. Nothing in game code spends it, and it is not connected to Focus or perfect dodge, which matches the user's "just do mana and inventory and let it there".

The inventory is a static class modelled on `TravelService`, with no save and no DontDestroyOnLoad object. It holds Healing Draught x3, Stamina Tonic x2, Mana Potion x2, Travel Rations x2 and Lantern Oil x1. `ItemEffects.Apply` decides whether an item is consumed, so a no-op (full HP, full stamina, full mana, or an unusable item) costs nothing. `InventoryUI` holds `InputGate` and pauses through `TimeController`. Mutual exclusion with the travel menu and dialogue comes from the existing gate checks, with no changes to those scripts.

The HUD moves the HP row up to y=110 and adds STA (green, yellow below the dodge cost) and MANA (blue) bars under it. The heal path required a fix: the HP red flash now fires only when HP drops, so healing does not flash red. This is the one behaviour change to pre-existing HUD code.

<details>
<summary>Issues (4)</summary>

1. **Fractional top-ups consume a whole item** — a Stamina Tonic at 99.5 stamina, or a Mana Potion at 99.9 mana, is spent, and the mana message rounds to "Restored 0 mana". Optionally treat "within 1 point of max" as full, or floor the message at 1. Not blocking.
2. **Silent quick-use refusal** — 1/2/3 pressed during dialogue, travel, death or the win/lose screen does nothing and shows nothing. Acceptable as is. A short "Can't use now" would match the other feedback.
3. **Real-key coverage of the panel** — Tab, E/Enter in the panel, arrow keys and 2/3 were exercised only through the handler methods. A manual pass with a physical keyboard before shipping would close this.
4. **Controls hint width** — the longer hint was only captured at 1307x412. Check a 16:9 window for overlap with the focus bar.

</details>

<details><summary>Details</summary>

## Dodge gate in `PlayerController.TryDodge`

```csharp
if (!CanAct || Time.time < nextDodgeAt) return;
if (stamina != null && !stamina.TryConsumeDodge()) return;
...
IsDodging = true;
OnDodgeStarted?.Invoke();
```

Only the `stamina` field, its `GetComponent` fallback and the gate line come from this task. `OnDodgeStarted`/`OnDodgeEnded` and `surfaceSpeedMultiplier` in the same diff come from the earlier Sakura work. Because `TryDodge` runs from the `input.OnDodge` event, holding Space produces one refusal per press, not one per frame. The 0.4 s throttle on the floating text covers fast mashing. The verification shows dodges 1–4 each spending exactly 25 with i-frames and one `OnDodgeStarted`, and the refused 5th producing no dodge, no i-frames, no event and no lake splash (droplets 6→6), with a red bar on the next frame.

## Consumption rules and near-full top-ups

`ItemEffects.Apply` returns false, so nothing is consumed, when the effect cannot apply. `FillStamina` only checks `IsFull` (`Current >= max`), and `RestoreMana` uses `added > 0f`. During regeneration both pools pass through values like 99.6. A tonic or potion used at that moment is consumed for less than one point. For mana, `Mathf.RoundToInt(added)` then prints "Restored 0 mana" (confirmed by reading `ItemDatabase.cs`). In practice mana is almost always full, because nothing spends it, and stamina sits below max for only about 3 s after a dodge, so the impact is small. Healing uses integer HP and has no such edge.

## Inventory panel and input exclusion

`InventoryUI.CanOpen` refuses while `InputGate.IsBlocked`, while traveling, while the player is dead, or when the arena state is not Playing, and quick use shares this condition. Opening acquires the gate, so `TravelMenuUI.OpenList` and `PlayerInteractor.TryInteract` refuse without edits. Dialogue and travel hold the gate themselves, so the panel cannot open over them. When quick use is refused by `CanOpen`, `QuickUse` returns before spawning any text, so the player gets no feedback (confirmed). Every other outcome ("No X left", "already full", "Cannot be used") does show feedback.

## Test coverage

Play mode covers the dodge-cost sequence, regen delay and rate, pause and hit-stop freeze, every no-op message, stack removal, carry-over across both travel hops, the arena heal without a red flash, refusal after death and R restart refilling the set. Most of these steps called the handler methods directly.

Not tested: physical key presses for Tab, E/Enter in the panel, arrows and 2/3 (queued-event smoke test covered only I, D, Esc and 1); using items while the boss is attacking; the HUD at 16:9 or other aspect ratios.

## Scope

No gold, shop, spells, pickups, drops or saving. `git status` shows no modification to `SampleScene.unity`, `InputSystem_Actions.inputactions`, Boss scripts, FocusSystem, PlayerStrike, DialogueUI, Water scripts or tracked PNGs, and HEAD is still `fa9c1bd` with nothing staged. The per-scene builder diffs contain no stamina, mana or inventory edits, and the Built counts after regeneration match the previous task.

</details>

<details>
<summary>File map</summary>

New: `Assets/Scripts/Player/PlayerStamina.cs` (dodge-only stamina), `Assets/Scripts/Player/PlayerMana.cs` (passive mana resource), `Assets/Scripts/Items/ItemDatabase.cs` (item table and effects), `Assets/Scripts/Items/Inventory.cs` (static carried inventory), `Assets/Scripts/UI/InventoryUI.cs` (panel and quick use), `.agents/tools/inventory_editor.ps1` and `inventory_play.ps1` (verification scripts).

Changed: `PlayerController.cs` (stamina field and dodge gate), `PlayerHealth.cs` (`Heal`), `GameManager.cs` (inventory reset on restart), `GameHUD.cs` (bars, refusal flash, HP flash only on damage), `SceneBuilderCommon.cs` (components, HUD bars, hint, panel). Regenerated: `Village.unity`, `BossArena.unity`, `SakuraFalls.unity`.

Full diff: `git diff` in `e:\Demo` plus the untracked files above.

</details>
