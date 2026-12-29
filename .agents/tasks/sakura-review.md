# Sakura Falls: third map with a walkable lake

The change adds a third scene, Sakura Falls, which `Tools/Build Sakura Falls` builds from the single painted grotto image at 48 PPU (34.81 x 19.60 u). Collision, the lake trigger, the island exclusions, the occluder cuts and every anchor are hand-measured pixel polygons in `SakuraLayout`, converted by one `PixelToWorld` helper. A new reusable `Water/` module (`WaterSurface`, `WaterWalker`, `WaterFxPool` and three small FX scripts) makes the lake walkable. On water the player gets ripples, droplet splashes, a wobbling reflection and a 0.9x speed multiplier. The scene reuses `SceneMode.Village` for peaceful play. It is wired into `TravelService` and the M menu, with a "TO VILLAGE" waystone in Sakura Falls and a new "TO SAKURA FALLS" waystone in the village.

Watch for: the reflection is built from overlapping semi-transparent capsule pieces, so it shows darker bands where they overlap (confirmed in the screenshots). It also spills onto the shore and cliff rock at the lake edge (confirmed, documented limitation). Splash droplets sort above every Default-layer sprite, including the canopy occluders (confirmed in code, small visual impact). None of these block shipping.

**Verdict**: APPROVED

## High-level view

The collider overlay JPEGs show every polygon tracking the painted edges closely. That covers the walkable loop, the cliff, trunk, lantern and boulder polygons, and the plateau faces. The faces leave the plateau steps (x 1434-1520) as the only way up. The lake is a trigger over the whole water surface. Its outline shares vertices with the walkable loop and follows the painted shoreline, so on-water detection switches at the bank. A flood fill from the entrance spawn reached the lake, the far shore, all four islands, the waterfall foam and the plateau top. The 2913 unreached free cells lie inside rock or outside the loop.

The seven occluders are cut into `Assets/Art/Generated/Sakura/` and share the background's lit material. The play shots show the player hidden under the big canopy while on the lake, and drawn in front of the trunk roots. `Occ_TopRightCliff` never occludes anything, because the walkable loop never reaches the area behind the cliff.

The ripples, footstep droplets and wake read clearly at play zoom without hiding the art. The lake shimmer (additive, intensity 0.1) adds soft wavy highlights, and the painted petals and fish stay readable at game zoom. The waterfall streaks, mist and falling petals (34 alive) are restrained. The reflection is where the quality gaps are: overlap banding, no shore mask, and droplets sorting above everything.

The shared `PlayerController` change is a non-serialized `surfaceSpeedMultiplier` and two dodge events. It does nothing outside Sakura Falls, because only the Sakura builder adds `WaterWalker`. `TravelMenuUI.ArrivalFor` now sends Village arrivals to `FromSakura` when the player comes from Sakura Falls. All five travel round trips landed on their spawns. The Boss Arena rebuild only adds the third menu row (lights 9/4, casters 10 unchanged). The village waystone sits on open grass west of the arena waystone, and the village is still fully reachable (29184/29184 cells). Nothing is committed, and the protected files and forest work are untouched. The Sakura PNG hash `02669DAE…BE5F82` matches.

<details>
<summary>Issues (6)</summary>

1. **Reflection overlap banding** — each capsule piece in the reflection is drawn at alpha 0.32, so the torso and cap overlaps show darker stripes. Render the reflection pieces opaque and fade the whole copy at once, or mirror a single combined sprite. Non-blocking.
2. **Reflection not masked at the shore** — the flipped copy draws over grass and cliff rock when the player stands at the lake edge (visible in the dodge shot). Clip it with a SpriteMask from `Sakura_LakeMask`, or fade it near the shore. Non-blocking, already documented.
3. **Droplets sort above occluders** — `WaterFxPool` droplets use Default order 5, which sorts above the order-0 occluders and the player group regardless of Y. Use order 0 so droplets join the Y-sort. Non-blocking.
4. **Dodge splash not shown in evidence** — the dodge screenshot shows ripples but only one droplet, so the 8- and 6-droplet bursts on dodge start and end are wired in code but not visually confirmed. Retake the shot a few frames after `OnDodgeStarted`. Non-blocking.
5. **Camera clamp not evidenced in play** — the play shots come from a separate, unclamped capture camera (hence the black bands in the trunk and waterfall shots), so no shot proves CameraFollow2D stays inside the image. Take one game-view shot at a map corner. Non-blocking.
6. **Real input not exercised** — movement, dodge, M and E were driven by reflection or direct calls. Do a short manual pass with the keyboard. Non-blocking.

</details>

<details>
<summary>Details</summary>

### Occluder Y-sort around the big cherry tree

`Occ_BigTree` is a single sprite for both canopy and trunk, with its pivot at the trunk foot (y 428 px). The whole behind/in-front decision is made at the trunk base. The lake strip under the canopy (y 232-320 px) lies north of that line, so the player is hidden there. The trunk's `keepAll` polygon also picks up grass pixels around the trunk base, out to x 1565. Those pixels match the background, so the only effect is a few-pixel sliver over a player who hugs the trunk from the east (likely, minor).

```
canopy (y 0-300 px)          <- player on the lake strip is behind it
  trunk keepAll (y 225-432)
  ---- pivot y 428 ----      <- player south of here draws in front
plateau grass / lantern (Occ_Lantern pivot 430)
```

### Reflection and droplet layering

The reflection mirrors each `Visual` SpriteRenderer separately at `alpha 0.32 * blend`. Where the torso square and the two cap circles overlap, the alpha stacks, so the reflection reads as a stack of discs with darker seams. This is confirmed in `sakura_play_lake_move.jpg` and `sakura_play_behind_tree.jpg`. The reflection has no mask, so at the shore it draws over the cliff rock, as `sakura_play_lake_dodge.jpg` shows (confirmed). All play shots were taken at roughly twice the game zoom, so both artefacts will look smaller in game.

The droplets are pooled on the Default layer at order 5 (`WaterFxPool.dropletSortingOrder`). Explicit order wins over the custom-axis Y-sort, so droplets draw above the order-0 occluders and the player's SortingGroup wherever they are (confirmed). Droplets only rise about 0.43 u, and the canopy covers the head rather than the feet, so the visible effect is small.

The ripple pool hit 40/40 in one 30 s run with dodges. A full pool recycles the oldest ripple, which is nearly transparent by then, and the object count stays at 104.

</details>

<details>
<summary>File map</summary>

- `Assets/Scripts/Water/WaterSurface.cs`: lake trigger minus island exclusions, static registry, point queries.
- `Assets/Scripts/Water/WaterWalker.cs`: on-water detection, speed multiplier, ripples, splashes, reflection, shadow blend.
- `Assets/Scripts/Water/WaterFxPool.cs`: prewarmed ripple (40) and droplet (64) pools with oldest-first recycling.
- `Assets/Scripts/Water/WaterRippleEmitter.cs`, `DriftingPetals.cs`, `AlphaPulse.cs`: waterfall ripples, petals on the water, light-ray pulse.
- `Assets/Scripts/Editor/SakuraLayout.cs`: PPU, PixelToWorld, all pixel polygons and anchors.
- `Assets/Scripts/Editor/SakuraArtSetup.cs`: source importer, occluder cuts, masks, FX sprites, materials.
- `Assets/Scripts/Editor/SakuraFallsBuilder.cs`: Tools/Build Sakura Falls and the collider overlay writer.
- `Assets/Art/Generated/Sakura/**`: 7 occluder PNGs, masks, FX sprites, 3 shaders, 3 materials.
- `Assets/Scenes/SakuraFalls.unity`: generated scene.
- `Assets/Scripts/Player/PlayerController.cs`: `surfaceSpeedMultiplier`, dodge start/end events.
- `Assets/Scripts/Core/TravelService.cs`, `UI/TravelMenuUI.cs`, `Core/SpawnPoint.cs`: map row, arrival rule, doc comment.
- `Assets/Scripts/Editor/SceneBuilderCommon.cs`, `ProjectSettings/EditorBuildSettings.asset`: scene path and the 4-scene build order.
- `Assets/Scripts/Editor/VillageBuilder.cs`, `Assets/Scenes/Village.unity`: second waystone, `FromSakura` spawn, exclusion circles.
- `Assets/Scripts/Editor/BossArenaBuilder.cs`, `Assets/Scenes/BossArena.unity`: log string, third menu row.

Full diff: `git -C e:\Demo diff` plus the untracked files listed in `git -C e:\Demo status`.

</details>
