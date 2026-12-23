# Riverside tilemap ground and north-lane houses for the Village of Ashvale

The Village scene used to have flat-colour ground shapes. It now has a lit Unity Tilemap built from the second tileset, "Pixel Art Riverside Village Tileset". A new editor script, `VillageArt2Setup.cs`, slices that sheet into a generated 2048² atlas using per-pixel ownership masks. It also bakes 60 seamless Tile assets: flip variants for area tiles, 16 edge masks each for dirt and cobble, and shore and corner pieces. `VillageBuilder.cs` paints the ground cell by cell. It also adds a 12×6 pond with a walkable pier, a stream with a walkable bridge, five stilt houses on two new north lanes, four small buildings, a watchtower, two new villagers and a sheet-2 visual border. Two of the art-review fixes are new code: cage lanterns with a soft glow, and opaque door backings. The third fix is that `art_slices.png` must stay absent, and it does. All gameplay hooks are unchanged: dialogue, dummy and board, portal, M travel, invulnerability, spawns, the "Village of Ashvale" title and the camera clamp.

Watch for: dirt and cobble corners and T-junctions still show hard square steps, because the 4-neighbour masks have no inner-corner tiles (confirmed, accepted in plan D6). `BossArena.unity` carries about 10.7k lines of fileID-only churn (confirmed).

**Verdict**: APPROVED

## High-level view

Sheet 2 never goes through the sheet-1 rect slicer. `VillageArt2Setup` decodes the PNG read-only and assigns each alpha island, or each pixel of a shared island, to the seed rect that owns it. It writes one atlas imported at PPU 60, Bilinear and FullRect. A second run gives the same atlas SHA, so the builder is deterministic.

The ground is one Chunk-mode `TilemapRenderer` on the Ground layer at order -100 with Sprite-Lit-Default. It has 2666 cells covering the whole camera clamp, and every one of the 18 builder lights targets Ground. Seams across cells are hidden by mirror-flip tiling. The remaining hard edges come from the mask design (no inner corners, and no dirt↔cobble transition), not from tile wrap.

Water stays out of the walkable area through five box colliders: three around the pond leave a 1.1 u notch for the pier, and two along the stream leave a gap under the bridge sprite. In play mode the player stopped at both banks and at the pond edge, walked out to y -12.30 on the pier and crossed the bridge to x 29.70. A flood fill reached all 29258 free cells and none of the water. The old visible hedges became invisible `BorderCollider` boxes with the same sizes. The new border props have no colliders and no shadow casters.

The new houses use the same art-building helper as the existing ones: a SortingGroup root at the base, a deck-span collider placed on grass, and a shadow caster.

<details>
<summary>Issues (2)</summary>

1. **Hard inner corners on dirt and cobble** — T-junctions, the plaza octagon steps and plaza↔path joins show square edges at close zoom (tiles_closeup.png, tiles3_play_behind_N1.png). The plan accepted this. As a follow-up, add inner-corner and dirt↔cobble transition tiles if the user wants smoother edges. Not blocking.
2. **BossArena.unity fileID churn** — the rebuild rewrote about 10.7k lines of the arena scene, and the content is identical once object IDs are ignored. Revert it with `git checkout -- Assets/Scenes/BossArena.unity` before committing to keep the diff reviewable, or accept it as rebuild noise. Not blocking.

</details>

<details>
<summary>Details</summary>

### Ownership-mask slicing in VillageArt2Setup

Sheet 2's objects overlap and touch, so a plain rect slice would pull in pieces of neighbouring objects. The generator claims a whole island when one seed holds at least 95% of it. Otherwise it gives each pixel to the first seed, in table order, whose rect contains it. The tile-grid region is skipped unless a seed claims it. The documented slicing losses (R_House_Medium1 posts, 2 px of R_Boat_CoveredLarge, the shared bush row on R_Palm/R_Tree_Small) only affect sprites that are not placed or where the loss is not visible.

### Ground edges

```
grass | dirt(mask E) | dirt | cobble     <- dirt|cobble join is a hard edge
                 ┌──┘                      <- inner corner: no tile, square step
```

The mask bit is set only when the 4-neighbour is Grass or Soil. That gives two visible artefacts (confirmed in tiles3_play_behind_N1.png at the lane connector and in tiles3_pond.png at the lane above the pond). A diagonal-only grass neighbour leaves a square notch, and dirt meeting cobble has no blend. Both are listed in the plan and in the verification limitations. Fixing them would mean new transition tiles, so this review leaves the choice to the user.

### Water, pier and bridge colliders

The pond boxes are W 8.45..12.95, E 14.05..19.55 and S 12.95..14.05 / -14.55..-12.60. The pier corridor is therefore open from the north edge down to y -12.60, which matches the -12.30 the player reached. The stream boxes stop at y 0.30 and start again at y -0.95, inside the bridge sprite's -1.00..0.35, so the walkable gap stays under the drawn deck. The plan's x 10 pond walk was blocked by the pre-existing Pot_Jar at (10.4,-7.6). The x 9.4 walk is the evidence for the pond edge, and the flood fill confirms the pond interior is unreachable (2.50 u from the nearest reachable cell).

### Scene diffs

`Village.unity` is a full regeneration from `Tools/Build Village`. After the build the scene was `dirty=False`, so the builder fully reproduces it. In `BossArena.unity` the 10735 added and 10735 removed lines cancel exactly once numeric IDs are normalised (confirmed). The arena facts are unchanged (casters 10, toggle 9/4). `SceneBuilderCommon.Wall` is untouched, as the plan required, and no runtime script under `Assets/Scripts` outside `Editor/` was modified.

</details>

<details>
<summary>File map</summary>

- `Assets/Scripts/Editor/VillageArt2Setup.cs` (new): sheet-2 ownership-mask slicer, atlas packer, seamless tile and Tile-asset generator, two menu items.
- `Assets/Scripts/Editor/VillageBuilder.cs`: tilemap ground painting and masks, pond/stream/pier/bridge, north lanes and new buildings, two NPCs, waterfront and dressing, border colliders and props, lantern cage/glow and door backings.
- `Assets/Scripts/Editor/VillageArtSetup.cs`: `Lantern_Cage` seed.
- `Assets/Art/House/Southeast Asian Village Pixel Tileset.png.meta`: reimport with the new sub-sprite.
- `Assets/Art/House/Pixel Art Riverside Village Tileset.png` (+meta): user-supplied source art.
- `Assets/Art/Generated/Riverside/**`: generated atlas and 60 Tile assets.
- `Assets/Scenes/Village.unity`: rebuilt scene.
- `Assets/Scenes/BossArena.unity`: rebuilt, fileID churn only.
- `.agents/tools/tiles_editor.ps1`, `tiles_play.ps1`: verification scripts.

Full diff: `git -C e:\Demo diff` plus the untracked files above.

</details>
