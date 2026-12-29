# Implementation Plan: Stamina, Mana, basic Inventory

Work directly in `e:\Demo` (main, HEAD `fa9c1bd`). Do NOT commit, push or stage. Leave the uncommitted forest / Sakura work intact.
Unity 6000.3.2f1 editor, driven over MCP for Unity (127.0.0.1:8080) with the helpers in `e:/Demo/.agents/tools/art_common.ps1`
(`McpCall`, `Code`, `Log`, `Console`, `WaitReady`, `Compile`), same as `sakura_editor.ps1` / `sakura_play.ps1`.
Log for this task: `e:/Demo/Temp/mcp_log_inventory.txt`. Screenshots: `e:/Demo/Temp/Screenshots` (never `Assets/Screenshots`).

## Design decisions (fixed, do not re-decide)

- **Inventory is a static class** (`Inventory`), the same pattern as `TravelService`: static state survives `SceneManager.LoadScene`,
  and a `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` reset refills the starting set on every play-mode start / game
  launch. No MonoBehaviour, no DontDestroyOnLoad object, no saving.
- **R restart resets the inventory** to the starting set: `GameManager.Restart()` calls `Inventory.ResetToStartingSet()` before
  reloading, so every boss attempt starts with the same items. Travel does NOT reset it.
- **Stamina and mana live on the player** (`PlayerStamina`, `PlayerMana`). The player is rebuilt by every scene load, so both start
  full after travel, like HP today. Only the inventory carries across scenes.
- **Dodge cost lives on `PlayerStamina`** (`[SerializeField] dodgeCost = 25`). `PlayerController.TryDodge` asks
  `stamina.TryConsumeDodge()` only after its existing `CanAct`/cooldown check, so a dodge blocked by the gate, cooldown, death or a
  panel never shows the "no stamina" feedback, and a refused dodge returns before `OnDodgeStarted`, the dash FX, i-frames and
  perfect-dodge detection. WaterWalker's dodge splash hangs off `OnDodgeStarted`, so it keeps working unchanged.
- **Scaled time** for stamina regen/delay and mana regen (`Time.time` / `Time.deltaTime`), so pause and hit-stop freeze them.
- **Item system:** a small static table `ItemDatabase` of `ItemDef { id, name, description, maxStack, effect, amount }` with
  `enum ItemEffect { None, HealHp, FillStamina, RestoreMana }`. One `ItemEffects.Apply(def, PlayerRefs)` switch returns
  `(bool applied, string message)`; the item is consumed only when `applied`. Adding an item later = one table row (+ one enum case
  for a new effect).
- **InventoryUI = 4x3 slot grid** (12 slots; 5 used by the starting set). A grid uses all four WASD/arrow directions naturally.
  It lives under the HUD canvas (root object always active, `Box` toggles), like `TravelMenuUI`. It also owns the 1/2/3 quick-use
  keys, because it is always active in every scene and already has the player refs.
- **Feedback:** inside the panel, a feedback line under the description (unscaled timer, 1.5 s). Outside (quick use / "No stamina"),
  a floating world text via the existing `DamageNumber.Spawn(pos, text, color, scale)` above the player.
- **Blocked states:** the inventory and quick use are refused while `InputGate.IsBlocked`, `TravelService.IsTraveling`, the player is
  dead, or `GameManager.State != Playing` (arena win/lose screen, so R restart stays clean).
- **HUD layout:** the HP row moves up from y=60 to y=110 (bottom-left), STAMINA bar at y=72, MANA bar at y=44, both 220x18 starting
  under the pips (centre x=222). Labels "STA" / "MANA" at x=70, font 20. Stamina fill green (0.45,0.9,0.35) when Current >= dodgeCost,
  yellow (1,0.85,0.25) when below cost, red (1,0.2,0.2) for 0.35 s (unscaled) after a refused dodge. Mana fill blue (0.3,0.5,1).
- **HP heal flash fix:** `GameHUD.HandlePlayer` currently flashes red whenever `current < max`, so healing 3→4 would flash red. It
  will flash only when HP went down (track the last value). This is the only behaviour change to existing HUD code.

## Input conflict check (all keys are code-defined InputActions, polled with WasPressedThisFrame)

| Key | Existing users | Resolution |
|---|---|---|
| I, Tab | none in project code | InventoryUI toggle (open when closed, close when open). `openedFrame` guard so the opening press does not also close. |
| 1 / 2 / 3 | none | Quick use, only when the panel is closed and nothing is blocked (see Blocked states). |
| E / Enter | PlayerInputHandler interact, DialogueUI advance, TravelMenuUI confirm | Inventory uses E/Enter only while open. While open, InventoryUI holds InputGate, so `PlayerInteractor.TryInteract` is refused (it checks `InputGate.IsBlocked` and `LastChangeFrame`), dialogue cannot open, and `TravelMenuUI.OpenList` returns false (it checks `InputGate.IsBlocked`). Travel/dialogue are never open at the same time because the inventory refuses to open while the gate is held. |
| Esc | DialogueUI close, TravelMenuUI cancel (only while they are open) | Inventory close only while open; the others are closed by construction. |
| W/A/S/D, arrows | player Move, TravelMenuUI up/down (only while open) | Inventory selection while open. Player movement is zeroed by `CanAct` (gate) and the game is paused. |
| Space | player dodge, TravelMenuUI confirm, DialogueUI advance | Not bound by the inventory. While open, `TryDodge` returns at `!CanAct`, and no stamina is spent or flashed. |
| M | TravelMenuUI toggle | `OpenList` refused while the inventory holds the gate. |
| R | GameManager restart (arena, Won/Lost, `!InputGate.IsBlocked`) | Inventory cannot open when State != Playing, so R is never blocked by it. |

No existing script file other than those listed below needs a change for these conflicts.

## Steps

- [ ] 1. Add `PlayerStamina` and `PlayerMana` components.
      `PlayerStamina`: `[SerializeField] float max = 100, dodgeCost = 25, regenPerSecond = 30, regenDelay = 0.6f`; `Current`, `Max`,
      `DodgeCost`, `CanDodge => Current >= dodgeCost`; `bool TryConsumeDodge()` (spend + stamp `lastSpendTime = Time.time`, or fire
      `OnRefused` and return false); `void Fill()`; `bool IsFull`; events `Action<float,float> OnChanged`, `Action OnRefused`. `Update`
      regens with `Time.deltaTime` only when `Time.time >= lastSpendTime + regenDelay`. Starts full in Awake.
      `PlayerMana`: `[SerializeField] float max = 100, regenPerSecond = 5`; starts full; `Current`, `Max`, `bool TrySpend(float)`,
      `float Add(float)` (returns the amount actually added), `IsFull`, `event Action<float,float> OnChanged`; regen in `Update` with
      `Time.deltaTime`. Nothing calls `TrySpend` in game code.
      Files: `Assets/Scripts/Player/PlayerStamina.cs`, `Assets/Scripts/Player/PlayerMana.cs` (new).
      Verify: MCP `Compile` → console has 0 errors / 0 warnings from project code.

- [ ] 2. Gate the dodge and add healing.
      `PlayerController`: add `public PlayerStamina stamina;` (fallback `GetComponent` in Awake). In `TryDodge`, right after
      `if (!CanAct || Time.time < nextDodgeAt) return;` add `if (stamina != null && !stamina.TryConsumeDodge()) return;`. Nothing else
      in the dodge changes (durations, i-frames, perfect window, cooldown untouched).
      `PlayerHealth`: add `public int Heal(int amount)` → 0 when dead or full, else raises `Current` (clamped to max), fires
      `OnChanged`, returns HP actually restored.
      Files: `Assets/Scripts/Player/PlayerController.cs`, `Assets/Scripts/Player/PlayerHealth.cs`.
      Verify: `Compile` clean.

- [ ] 3. Add the item data and the static inventory.
      `ItemDatabase` (static): `ItemDef` class + `ItemEffect` enum + the table and `Get(id)`:
      `healing_draught` "Healing Draught", "Restores 2 HP.", stack 9, HealHp 2;
      `stamina_tonic` "Stamina Tonic", "Fully restores stamina.", stack 9, FillStamina;
      `mana_potion` "Mana Potion", "Restores 50 mana.", stack 9, RestoreMana 50;
      `travel_rations` "Travel Rations", "Dried fruit and hard bread for the road.", stack 9, None;
      `lantern_oil` "Lantern Oil", "A small flask of oil for a lantern.", stack 9, None.
      `ItemEffects.Apply(ItemDef, PlayerHealth, PlayerStamina, PlayerMana, out string msg) → bool`:
      HealHp → "Restored N HP" / "HP already full"; FillStamina → "Stamina restored" / "Stamina already full";
      RestoreMana → "Restored N mana" (actual amount, rounded) / "Mana already full"; None → "Cannot be used"; missing component →
      "Cannot use that here".
      `Inventory` (static): `List<ItemStack>` (`ItemDef def; int count`), `IReadOnlyList<ItemStack> Stacks`, `event Action OnChanged`,
      `int Count(id)`, `bool Add(id, n)` (respects maxStack; used only by the starting set now), `bool TryUse(id, refs..., out msg)`
      (no stack → "No <name> left"; applies effect; on success decrement, remove empty stack, fire OnChanged),
      `ResetToStartingSet()` (Healing Draught 3, Stamina Tonic 2, Mana Potion 2, Travel Rations 2, Lantern Oil 1, in that order),
      `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)] static void ResetStatics() => ResetToStartingSet();`.
      `GameManager.Restart()`: call `Inventory.ResetToStartingSet();` first. Add one line to the class doc comment: "R restart also
      resets the inventory to the starting set."
      Files: `Assets/Scripts/Items/ItemDatabase.cs`, `Assets/Scripts/Items/Inventory.cs` (new folder), `Assets/Scripts/Core/GameManager.cs`.
      Verify: `Compile` clean; MCP `execute_code` in edit mode: `Inventory.ResetToStartingSet(); return Inventory.Stacks.Count + "|" + Inventory.Count("healing_draught");`
      → `5|3`.

- [ ] 4. Add `InventoryUI` (panel + quick use).
      Pattern: copy `TravelMenuUI` structure (static `Instance`, code-defined actions created in Awake, Enable/Disable/Dispose,
      `openedFrame` guard, `Close()` in OnDisable). Fields: `GameObject box; Text titleText; Image[] slotBgs; Text[] slotNames;
      Text[] slotCounts; Text descText; Text feedbackText; Text hintText; PlayerHealth health; PlayerStamina stamina; PlayerMana mana;`
      `const int Columns = 4;` `public const string Hint = "[WASD] Select   [E] Use   [Esc/I] Close";`.
      Actions: toggle (I, Tab), up (W, Up), down (S, Down), left (A, Left), right (D, Right), use (E, Enter, numpadEnter),
      cancel (Escape), quick1/2/3 (`<Keyboard>/1`, `/2`, `/3`; also `numpad1..3`).
      `bool CanOpen` = `!InputGate.IsBlocked && !TravelService.IsTraveling && (health == null || !health.IsDead) &&
      (GameManager.Instance == null || GameManager.Instance.State == GameState.Playing)`.
      Update when closed: toggle → `Open()`; else quick keys → `QuickUse(id)` when `CanOpen`. QuickUse calls `Inventory.TryUse` and
      spawns `DamageNumber.Spawn(player pos + up*1.4, msg, green (0.5,1,0.55) on success / grey (0.8,0.8,0.85) otherwise, 0.8f)`.
      Update when open (skip the opened frame): cancel or toggle → `Close()`; use → `UseSelected()`; arrows → move selection by ±1 /
      ±Columns, clamped to `[0, Stacks.Count-1]`.
      `Open()`: `IsOpen = true`, `InputGate.Acquire(this)`, `TimeController.Instance?.SetPaused(true)`, show box, Refresh.
      `Close()`: hide box, `InputGate.Release(this)`, `SetPaused(false)`. Subscribe to `Inventory.OnChanged` → Refresh (unsubscribe in
      OnDestroy, the event is static).
      Refresh: slot i shows name + "x" + count for stacks, empty slots dim (bg 0.12 grey, no text); selected bg gold (1,0.82,0.25,0.9)
      with dark text, others (0.18,0.18,0.22,0.95); desc = selected item's description ("Empty" when none); clamp Selected after a stack
      is removed. Feedback line shown for 1.5 s on `Time.unscaledTime`, cleared after.
      Expose for verification: `IsOpen`, `Selected`, `public bool Open()`, `public void Close()`, `public bool UseSelected()`,
      `public bool QuickUse(string id)`, `public string LastMessage`.
      Files: `Assets/Scripts/UI/InventoryUI.cs` (new).
      Verify: `Compile` clean.

- [ ] 5. HUD bars and red-flash fix in `GameHUD`.
      Add fields `[Header("Stamina / Mana")] Image staminaFill; Image manaFill; PlayerStamina stamina; PlayerMana mana;`.
      In `Update`: `staminaFill.fillAmount = Current/Max`, colour per the HUD layout decision (red while `Time.unscaledTime < staminaFlashUntil`);
      `manaFill.fillAmount = Current/Max`. In Start subscribe `stamina.OnRefused` → `staminaFlashUntil = Time.unscaledTime + 0.35f` and
      `DamageNumber.Spawn(player pos + up*1.4, "No stamina", (1,0.4,0.35), 0.8f)` throttled to once per 0.4 s unscaled; unsubscribe in
      OnDestroy. Change `HandlePlayer` to flash only when `current < lastHp` (init `lastHp = -1` so the Start call does not flash).
      Files: `Assets/Scripts/UI/GameHUD.cs`.
      Verify: `Compile` clean.

- [ ] 6. Wire everything in the shared scene builder.
      `BuildPlayer`: `var stamina = go.AddComponent<PlayerStamina>(); go.AddComponent<PlayerMana>(); ctrl.stamina = stamina;`
      (signature unchanged, so VillageBuilder / BossArenaBuilder / SakuraFallsBuilder need no edits).
      `BuildCommonHUD`: move HPLabel and pips from y=60 to y=110; add "STA" label + bar bg + `MakeFill` at y=72 and "MANA" at y=44
      (bg 0.08,0.08,0.1,0.9, size 220x18, x=222, anchor (0,0)); set `hud.stamina/mana = pCtrl.GetComponent<...>()`, `hud.staminaFill`,
      `hud.manaFill`. Add `ControlsHint` suffix `"  ·  I Inventory  ·  1/2/3 Quick use"`. Add `static InventoryUI BuildInventoryPanel(Transform root, PlayerHealth, PlayerController)`
      modelled on `BuildTravelMenu`: centred rect 980x600, `Box` with PanelColor, title "INVENTORY" (40, Gold) + underline, 4x3 slots
      (each 210x110, spacing 230x125, bg Image + Name Text 24 + Count Text 22 lower-right), Desc Text 24 (wrap) under the grid,
      Feedback Text 24 Gold, Hint Text 22 grey; box inactive. Call it after `BuildTravelMenu` and before the Flash (Flash stays the
      last child). Add `public InventoryUI inventory;` to `HudRefs`.
      Files: `Assets/Scripts/Editor/SceneBuilderCommon.cs`.
      Verify: `Compile` clean, then step 7.

- [ ] 7. Rebuild all three scenes and check edit-mode facts.
      Run, in order, `McpCall 'execute_menu_item'` for `Tools/Build Village`, `Tools/Build Boss Arena`, `Tools/Build Sakura Falls`
      (Sakura last, as in the previous task). After each: console empty, the `Built` log line counts equal the ones in
      `verification-sakura.md` (Village `lights=19 shadowLights=5 casters=80 npcs=10 portals=2`, BossArena `lights=9 shadowLights=4 casters=10`,
      Sakura `... colliders=15 occluders=7 lakeIslands=4`), scene not dirty, Build Settings still [Village, BossArena, SakuraFalls, SampleScene].
      In each scene (edit mode, `execute_code`): Player has PlayerStamina + PlayerMana, `PlayerController.stamina` set; HUD has
      `InventoryPanel` with 12 slots, GameHUD.staminaFill/manaFill/stamina/mana non-null, Flash is the last HUD child, ControlsHint text
      contains "I Inventory" and "1/2/3 Quick use".
      Write the checks as `e:/Demo/.agents/tools/inventory_editor.ps1` (pattern: `sakura_editor.ps1`).
      Files: `Assets/Scenes/Village.unity`, `BossArena.unity`, `SakuraFalls.unity` (regenerated), new tool script.
      Verify: script log shows PASS for every check.

- [ ] 8. Play-mode verification script `e:/Demo/.agents/tools/inventory_play.ps1` (pattern: `sakura_play.ps1` StartPlay/StopPlay/Code;
      drive dodges by calling `TryDodge` via reflection with `PlayerInputHandler` disabled, as the earlier scripts did). Checks, each a
      PASS/FAIL log line:
      a. Village: console empty after 4 s; stamina 100/100, mana 100/100; inventory = 5 stacks (3,2,2,2,1).
      b. Stamina: dodge → stamina 75, `IsDodging` true; 4 dodges spaced past the 0.45 s cooldown → 0 after the 4th; 5th dodge refused:
         `IsDodging` false, no `OnDodgeStarted` (count via a subscribed counter), `OnRefused` fired, a "No stamina" DamageNumber exists.
         Regen: no gain within 0.5 s of the last dodge, then ≈30/s (100 again within ~4 s). Strike (`PlayerStrike` via its normal path)
         and holding Focus leave stamina unchanged.
      c. Pause freezes regen: spend, open TravelMenu (`OpenList`), wait 1.5 s → stamina unchanged; close.
      d. Inventory panel: `Open()` → IsOpen, `InputGate.IsBlocked`, `Time.timeScale == 0`; `TravelMenuUI.Instance.OpenList()` returns false;
         `PlayerInteractor.TryInteract()` next to an NPC returns false and `DialogueUI.IsOpen` false; UseSelected on Healing Draught →
         "HP already full", count still 3; select Travel Rations → "Cannot be used", count 2; `Close()` → gate free, timeScale 1.
         Reverse: open a dialogue, then `Open()` returns false; open TravelMenu, then `Open()` returns false.
      e. Quick use: spend 60 mana (`TrySpend(60)`) → QuickUse("mana_potion") → mana +50 (≈90), stack 2→1, "Restored 50 mana";
         spend 30 stamina via a dodge → QuickUse("stamina_tonic") → 100, stack 2→1; at full stamina → "Stamina already full", not consumed.
      f. Travel carry-over: Village → SakuraFalls via M (`OpenList`/`Step`/`Confirm`) → inventory counts identical, stamina/mana full;
         dodge on the lake still costs 25 and still spawns the WaterWalker dodge splash (active droplets > 0).
      g. Arena: travel to BossArena; `ph.TryDamage(2)` (with i-frames cleared) → HP 3/5; QuickUse("healing_draught") → HP 5/5, count −1,
         no red flash on heal (GameHUD flash alpha 0 right after); empty the stack → "No Healing Draught left". Kill the player
         (`TryDamage(5)` repeatedly) → State Lost; `Open()` returns false; `GameManager.Instance.Restart()` → after reload the inventory
         is back to (3,2,2,2,1) and the console is empty.
      h. Hit-stop freeze: `TimeController.HitStop(0.5f)` right after a dodge → stamina does not regen during it.
      i. Screenshots (code camera can't capture the overlay canvas; use `manage_editor`/game view screenshot or ScreenCapture to a
         Texture): `inv_hud_village.jpg` (bars under HP, controls hint not overlapping the focus bar), `inv_panel_open.jpg`
         (grid, highlight, description, feedback). View both.
      Files: new tool script only.
      Verify: every line PASS in `e:/Demo/Temp/mcp_log_inventory.txt`; any FAIL → fix code, rebuild the affected scenes (step 7), rerun.

- [ ] 9. Regression and hygiene, then write `e:/Demo/.agents/tasks/verification-inventory.md`.
      Rerun `sakura_play.ps1 -SkipShots` and `sakura_travel.ps1` (all PASS expected; they cover Sakura water, village dialogues,
      reachability and travel round trips). `git status` / `git diff --stat`: HEAD still `fa9c1bd`, nothing staged; no diff in
      `SampleScene.unity`, `InputSystem_Actions.inputactions`, tracked PNGs, Boss/*.cs, FocusSystem.cs, PlayerStrike.cs, TravelService.cs,
      TravelMenuUI.cs, DialogueUI.cs, WaterWalker.cs; the forest/Sakura uncommitted files still present. The verification doc lists
      files changed, the restart-resets-inventory decision, stamina/mana reset on scene load, the input conflict table, results of
      steps 7-9 and what was not verified (real keyboard presses).
      Verify: the doc exists and every check it cites has a PASS line in the log.

## Files touched (summary)

New: `Assets/Scripts/Player/PlayerStamina.cs`, `Assets/Scripts/Player/PlayerMana.cs`, `Assets/Scripts/Items/ItemDatabase.cs`,
`Assets/Scripts/Items/Inventory.cs`, `Assets/Scripts/UI/InventoryUI.cs`, `.agents/tools/inventory_editor.ps1`, `.agents/tools/inventory_play.ps1`.
Changed: `PlayerController.cs` (stamina field + one gate line), `PlayerHealth.cs` (Heal), `GameManager.cs` (inventory reset on Restart),
`GameHUD.cs` (bars, refusal flash, heal no longer flashes red), `SceneBuilderCommon.cs` (BuildPlayer components, HUD bars, hint,
inventory panel). Regenerated: the three scenes.
Unchanged on purpose: combat numbers, boss, FocusSystem, PlayerStrike, lighting, maps, travel, NPCs, Sakura water.

## Gaps / assumptions

- Mana has no consumer, so in normal play the Mana Potion always reports "Mana already full"; verification spends mana via `TrySpend`.
- In peaceful maps HP is always full, so Healing Draught reports "HP already full" and is not consumed (as the brief says).
- Stamina and mana are per-scene (full after travel); only the inventory persists. Restarting play mode resets everything.
