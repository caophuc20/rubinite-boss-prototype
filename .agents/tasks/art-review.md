# Village of Ashvale buildings and props swapped to the Southeast Asian tileset

The change replaces the placeholder buildings, trees, rocks and fences in the generated Village scene with sprites cut from the user's AI-generated tileset (1536x1024). It also adds six villager homes and two ambient NPCs, Grandma Lan and Fisher Bao. A new `VillageArtSetup` editor script slices 43 named sprites. Each sprite starts from a hand-placed seed rect, is tightened to the opaque pixels inside it, and gets a bottom-centre pivot. An `AssetPostprocessor` scoped to `Assets/Art/House/` re-applies the import settings, and `VillageBuilder` lays out buildings, colliders, casters, lights and NPC landings from measured sheet coordinates. Both scenes were regenerated, nothing was committed, no protected file changed, and the name "Village of Ashvale" is kept.

Watch for: the door lanterns are still flat yellow squares and read as placeholders on the new art (confirmed, cosmetic). The player's facing arrow shows faintly through House A's doorway when the player stands behind it (confirmed, cosmetic, noted by the coder).

**Verdict**: APPROVED

## High-level view

The slicing uses 43 disjoint seed rects instead of pure alpha-island slicing, because several objects on the sheet touch through shared grass strips. A flood-fill coverage check (95% of every island must fall inside a seed) guards against missed objects. The check logged 0 warnings, and a second run reported `reimported=False`, so the setup is idempotent. The sheet uses one PPU of 60, which makes House A 7.55 u, House B 7.68 u and the pavilion 7.30 u wide, all inside the 6-8 u target. Bilinear filtering was chosen over Point, and the 3x zoom crops support that choice: Point gives uneven doubled rows on the roof thatch at a 1.29 px/texel ratio.

The mapping follows the task. House A is the Village Head's house, the pavilion plus the extra stall is the shop, Hut_Pot is the blacksmith (the placeholder forge and anvil are kept), and House B is the dojo hall behind a banner gate cut into the north fence. Six homes sit in NW and NE clusters along two new paths, plus one flipped home by the pond. Every building collider spans the measured stilt/base width and starts at the pivot line, so the front edge doubles as the Y-sort boundary. The screenshots confirm this: the player is hidden behind House A and Home_NE1 and drawn over the stairs in front of them.

The lighting budget holds at 14 lights with 5 shadow casters. The boss arena scene changed only in object IDs. After normalising fileIDs and sorting, the old and new `BossArena.unity` files have zero differing lines, so arena gameplay is untouched.

<details>
<summary>Issues (3)</summary>

1. **Placeholder door lanterns** — (confirmed, non-blocking) the door and porch lanterns are flat yellow squares that clash with the painted art. Swapping them for a small crop of `Post_Lantern`, or for a sliced lantern sprite, would fit better.
2. **Translucent doorway on House A** — (confirmed, non-blocking) the player's arrow shows through the dark door opening when the player is behind the house. Accept it, or add a small opaque backing quad behind the doorway.
3. **Stale oversized artefact** — (confirmed, non-blocking) `Temp/Screenshots/art_slices.png` (3840x2040, 13:20) predates the final slicing. Delete it or regenerate it below 2000 px so later reviewers don't misread it.

</details>

<details><summary>Details</summary>

### Seed-rect slicing and the import contract

Pure island slicing would merge watchtower + short fence, tripod + market stall, and palm + leafy tree + garden fence + ground patch. Seed rects avoid that, and because each final rect is still measured from the alpha mask, the bounds stay tight. The only overlap is `Fence_Post`, a deliberate sub-slice of `Fence_Section`. The postprocessor calls `ApplySettings` only when `SettingsOk` fails, so it doesn't fight a manual Sprite Editor tweak on every import. It does force PPU 60 and Multiple mode on *any* PNG later dropped into `Assets/Art/House/`. That PNG gets no slicing until a seed table exists for it, which is harmless today (likely).

### Structure fit and Y-sort

```
   roof/eave (sprite only, no collider)
   ┌─────────────────────────┐
   │ stilts / base  [collider, depth 1.4 u]
   └────────pivot line───────┘  ← collider front edge = Y-sort boundary
        NPC landing (pivot - 0.35)
```

In the collider overlays (`art_overview_colliders`, `art_homes_colliders`, `art_dojo_colliders`, `art_blacksmith_colliders`), the magenta boxes cover the stilt spans and stop at the grass strip. None of them reaches into the paths. The dojo hall's deeper 2.4 u box meets the yard's north fence, which closes the gap behind the hall. The gate has two post circles with a 1.34 u opening, and the scripted walk passed through it to (-12.2, -12.9). The flood fill reached every NPC within 0.20 u, and the dummy and readout board are reachable inside the yard. All 10 building centres were unreachable.

`art_play_behind_ne1` hides the player completely. In `art_play_behind` only the faint arrow shows through House A's translucent doorway (issue 2). In `art_play_front`, the player standing in front of A's stairs draws over the posts and gets the "[E] Talk" prompt for Elder Hollis.

### Lanterns and signs on the new art

The door lanterns sit near the stair-top post as solid yellow squares. Against the painted shading they look like leftover placeholders (issue 1). Their Light2D pools work, and only the sprite is out of place.

### Evidence quality

Both logged runs (editor 14:21, play 15:13) came after the last builder write at 14:09. Not verified: no keyboard play-test, M opened through `TravelMenuUI.OpenList` instead of a key press, no camera-motion shimmer comparison, no boss fight played. None of these gaps is blocking for an art swap.

</details>

<details>
<summary>File map</summary>

- `Assets/Scripts/Editor/VillageArtSetup.cs` (new): seed table, alpha-tight rects, coverage check, pivots, import settings, `Tools/Village Art/Rebuild Import`.
- `Assets/Scripts/Editor/VillageArtPostprocessor.cs` (new): enforces import settings under `Assets/Art/House/`.
- `Assets/Art/House/` + `House.meta` (new, untracked): user's tileset PNG and its 43-rect importer meta.
- `Assets/Scripts/Editor/VillageBuilder.cs`: art buildings, homes, decor, sprite fences/trees/rocks, dojo gate, new paths, NPC landings, 2 NPCs, lights.
- `Assets/Scenes/Village.unity`: regenerated.
- `Assets/Scenes/BossArena.unity`: regenerated, fileID churn only.
- `.agents/tools/art_*.ps1`: MCP check scripts.

Full diff: `git -C e:\Demo diff` plus the untracked files in `git status`.
</details>
