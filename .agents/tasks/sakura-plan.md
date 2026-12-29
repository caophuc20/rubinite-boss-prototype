# Sakura Falls: implementation plan

The authoritative task text is `e:\Demo\.agents\tasks\sakura-task.md`. Read it first, especially IMAGE RULES, the protected-files list, and the repo rules. Repo rules in short: work in `e:\Demo`, do NOT commit or push, and leave the uncommitted forest work alone (Village.unity, VillageBuilder.cs forest edits, ForestArtSetup.cs, the forest art folders).

Planner note: the planner could not view or measure the Sakura PNG because its shell/image calls were rejected. Every pixel coordinate below therefore comes from the task file and is approximate. Item 4 measures them before any collider or cut is authored.

## Decisions (with rationale)

| Topic | Decision | Why |
|---|---|---|
| PPU / scale | **PPU 48.** The map is 1671x941 px = **34.81 x 19.60 u**. The background pivot is at the image centre, at world origin. `PixelToWorld(px, py) = ((px - 835.5) / 48, (470.5 - py) / 48)`, where px/py are top-down source pixels. | The steps are ~100 px wide, which gives 2.08 u (target 1.5-2.5). The player (1.2 u) is about 58 px tall, which suits the painted props. Ortho 7 shows 14 x 24.9 u, so the camera scrolls about 5.6 u vertically and 9.9 u horizontally. |
| Camera clamp | `camBounds = Rect(-17.40625, -9.802083, 34.8125, 19.604167)`, exactly the image. lookAhead 0.8. | CameraFollow2D.Clamp keeps the view inside the bounds, so nothing outside the image is ever shown. |
| Peaceful mode | **Reuse `SceneMode.Village`.** No new enum value. | GameManager already treats Village as "no boss, invulnerable, no R". It is the only consumer of SceneMode (checked by grep). A new value would duplicate those three checks for no gain. |
| Water detection | `WaterSurface` owns a lake `PolygonCollider2D` (isTrigger) plus optional `excluded` trigger polygons (island tops). `IsOnWater(p) = lake.OverlapPoint(p) && no excluded.OverlapPoint(p)`. A static registry provides `WaterSurface.AnyContains(p)`. `WaterWalker` polls this each frame at the feet (the root position). | Polling is deterministic and survives teleports and spawns. Trigger enter/exit events can miss those. Explicit exclusion polygons avoid relying on PolygonCollider2D hole semantics. |
| Collision authoring | All point lists live in a new editor-only `SakuraLayout.cs` in pixel space, so the builder and the debug overlay share one source. The builder creates: (a) a closed `EdgeCollider2D` "Bound_Walkable" along the inner edge of the rock walls; (b) an `EdgeCollider2D` "Bound_Image" on the image rect as a backstop; (c) one `PolygonCollider2D` per solid obstacle (waterfall column, top-right raised cliff, tree trunks, lantern, big rocks); (d) open `EdgeCollider2D` polylines for the right plateau cliff faces, with a gap at the steps. The lake and the islands get no solid collider. | Edge loops are the simplest way to keep the player inside an irregular painted frame. Polygons suit isolated obstacles. Open polylines let the plateau be entered only through its steps. |
| Occluders | `SakuraArtSetup` cuts polygon regions from the decoded source bytes (`Texture2D.LoadImage(File.ReadAllBytes)`, the ForestArtSetup pattern) into PNGs under `Assets/Art/Generated/Sakura/`. Each PNG is the polygon's bounding box, alpha 0 outside the polygon. The custom pivot is at the ground point. Import: PPU 48, Point, uncompressed, no mipmaps. Each cut is placed as a Default-layer SpriteRenderer at `PixelToWorld(groundPoint)` with Sprite-Lit-Default (the same material as the background, so it is invisible until it occludes). | The source PNG is never modified. Identical pixels and lighting mean no visible seam. A pivot at the ground line gives correct CustomAxis Y-sort. |
| Reflection | `WaterWalker` creates one "Reflection" child under the player root at runtime. It holds copies of the player's `Visual` SpriteRenderers (same sprites and local positions mirrored in Y), with Sprite-Unlit, tint (0.6, 0.8, 1), alpha 0.32 × the on-water blend, sortingOrder -39 (inside the player SortingGroup, above the Shadow at -40). Wobble: x offset ±0.03 and x scale 1 ± 0.04 at 3.5 Hz. On water the existing "Shadow" child fades from its build alpha to 0.12, and back on land. Blink is mirrored by copying `enabled` every LateUpdate. There is no SpriteMask; the reflection fades in and out over 0.15 s at the shore. | One object is created once, so there is nothing to pool or leak. A mask was skipped as not worth the complexity (documented trade-off). |
| Speed on water | `PlayerController` gets `[NonSerialized] public float surfaceSpeedMultiplier = 1f;`, applied to normal movement only (not dodge or strike). `WaterWalker.waterSpeedMultiplier = 0.9f` (serialized) sets it while on water and resets it to 1 on land and in OnDisable. | This is a one-line hook. The default of 1 leaves the Village and the Arena unchanged. |
| Dodge/strike hooks | Add `public event Action OnDodgeStarted, OnDodgeEnded;` to PlayerController. Raise OnDodgeStarted in TryDodge after `IsDodging = true`, and OnDodgeEnded where FixedUpdate clears IsDodging. The strike splash uses the existing `PlayerStrike.OnStrikeResolved`. | These are the only splash triggers that are missing. PlayerStrike needs no change. |
| Pools | `WaterFxPool` (scene component on "WaterFX") prewarms 40 ripples and 64 droplets in Awake. When a pool is exhausted it recycles the oldest active item. It exposes `ActiveRipples`, `ActiveDroplets`, `RippleCapacity`, `DropletCapacity` and `TotalInstantiated`. | Bounded by construction, which makes the "no leaks" check a simple read. |
| Shaders | Three new unlit URP 2D shaders under `Assets/Art/Generated/Sakura/Shaders/`, following the `Assets/Art/Boss/Shaders/SpriteFlash.shader` structure (Core2D.hlsl, CBUFFER UnityPerMaterial, SRP-batcher safe): `Demo/WaterShimmer` (additive caustics: two scrolling value-noise layers in world space with UV distortion, `pow(1-abs(n1-n2), k)`, × mask alpha × _Intensity), `Demo/WaterfallStreaks` (additive downward-scrolling streak columns × mask alpha), and `Demo/SpriteAdditive` (Blend One One, rgb × a × vertex colour; for light rays and foam glow). Materials are created idempotently by SakuraArtSetup under `.../Sakura/Materials/`. | Custom shaders are required by the task. Additive output can only brighten, so the painted petals stay visible at a low intensity (0.15-0.2). |
| Masks | SakuraArtSetup also writes `Sakura_LakeMask.png` (lake polygon bbox, alpha = "blueness" (b - max(r,g) mapped 0..1) inside the lake polygon, so pink petals and the fish get ~0), `Sakura_WaterfallMask.png` (alpha = brightness inside the column polygon) and `Sakura_LightRays.png` (alpha = brightness above a threshold inside the top-left shaft polygon). Bilinear filtering for masks. | This confines the shimmer to the water and keeps it off the petals without hand-painting. |
| Particles | ParticleSystems are built in code. The renderer uses Sprite-Unlit-Default with Texture Sheet Animation in Sprites mode (generated petal/mist sprites). Falling petals: one system, a box shape over the whole map, rate 3.5/s, lifetime 8-12 s, maxParticles 40 (about 30-35 alive), slow down-right drift, rotation over lifetime, noise strength 0.3, colour-over-lifetime fade in/out, Default layer, sortingOrder 500. Waterfall foam: a burst-loop mist system at the column base (rate 12/s, life 0.8-1.4 s, upward 0.3-0.8 u/s, size 0.3-0.7, white alpha 0.35, max 30). Petals settling on the water: a `DriftingPetals` script with 14 pooled petal sprites on the Ground layer (order -85). They are placed by rejection sampling inside the lake (`WaterSurface.RandomPointInside`), drift at 0.05-0.15 u/s with a sine bob, live 10-18 s, fade, then respawn. | One shared unlit material, no new particle material asset. The counts match the task (20-40 alive). |
| Lighting | Global Light 2D intensity 0.85, colour (1, 0.95, 0.97). Point lights: `Light_Lantern` (warm (1, 0.8, 0.5), 1.0, outer 4, LightFlicker 0.15/6); `Light_Waterfall` ((0.6, 0.85, 1), 0.8, outer 6, at the column base); `Light_Rays` ((1, 0.95, 0.8), 0.5, outer 7, top-left); and the portal light from BuildPortal. **No shadow-casting lights** (shadowLights = 0). The background and occluders use lit Sprite-Lit-Default. FX are unlit. Everything goes through `FinishLighting`, so SceneLighting works. | The scene stays bright and readable, and the task asks for few or no shadow lights. |
| Sakura travel | Portal at the bottom-centre steps, at `PixelToWorld(1080, 895)`. Spawns `FromVillage` and `Default` share `PixelToWorld(1080, 818)` (~1.6 u north). Sign "TO VILLAGE", destination "Village", arrival "FromSakura". Adjust both points to the measured steps in item 4. | This uses the natural entrance. A spawn 1.6 u from the portal stays outside the 1.4 prompt radius, as in the existing scenes. |
| Village portal | New `SakuraPortalPos = (-4.5, -17.8)` and `FromSakuraPos = (-4.5, -15.9)` in VillageBuilder. `BuildPortal(null, SakuraPortalPos, "SakuraFalls", "FromVillage", "TO SAKURA FALLS", lightCastsShadows: false, lightIntensity: 0.9f, lightRadius: 4f)`. `AddSpawn(spawns, "FromSakura", FromSakuraPos)`. Add `blockedCircles` entries (3 / 2) next to the existing portal ones in BuildNature. | It sits south of Path_SouthWest (cells x -8..-2, y -16), west of the arena portal (x 0) and clear of the Watchtower box (x 5.4..7.6) and the ClothHut (-6.4, -14.6). The signs do not overlap: -6.5..-2.5 vs -2..2. A non-shadow light keeps the village shadowLights at 5. |
| Travel table / menu | Append `new MapInfo("SakuraFalls", "Sakura Falls", "Sakura Falls")` to `TravelService.maps`. `TravelMenuUI.ArrivalFor(scene)`: `"Village"` → `"FromSakura"` when `TravelService.CurrentScene == "SakuraFalls"`, else `"FromArena"`; `"BossArena"` → `"FromVillage"`; `"SakuraFalls"` → `"FromVillage"`. The menu rows are baked from `Maps.Count` at build time (`BuildTravelMenu`), so **all three scenes must be rebuilt** to show 3 rows. Rows at y 60/0/-60 fit the 420 px box. | This is the minimal change. Rebuilding is required anyway by the verification list. |
| BossArena.unity | A rebuild adds the third menu row, so its diff is no longer fileID-only. **Keep the rebuilt scene** and verify that the arena facts are unchanged (lights 9 / shadowLights 4 / casters 10). Do not `git checkout` it. | The task allows restoring the scene only for fileID-only churn. Here the row is a required change. |
| NPC | "Shrine Keeper" capsule NPC, 1.2 u south-west of the lantern, with 3 lines. Built by a local `ShrineKeeper()` helper in SakuraFallsBuilder that mirrors `VillageBuilder.NPC` (VillageBuilder's helpers are private and carry forest edits, so they are not refactored). | It is optional in the task and cheap, and it leaves VillageBuilder alone. |

## Sorting summary
- **Ground layer:** Background order -100, LakeShimmer -90, DriftingPetals -85, Ripples -80 (always under characters, over the water).
- **Default layer:** occluders (Y-sorted by pivot), player (SortingGroup; Reflection -39 and Shadow -40 inside), NPC, portal, droplets (order 5, Y-sorted), waterfall streak overlay (order 0, pivot at the column base), light-rays overlay and falling petals (order 500, always on top).

## Plan

- [ ] 1. **Player hooks.** In `PlayerController`, add `surfaceSpeedMultiplier` (applied in FixedUpdate to the normal movement speed only) and the `OnDodgeStarted` / `OnDodgeEnded` events, as in the decisions table. No other behaviour changes.
      Files: `Assets/Scripts/Player/PlayerController.cs`
      Verify: refresh in Unity (MCP `refresh_unity` + `read_console` errors/warnings, or batchmode compile log). Expect 0 errors and 0 warnings.

- [ ] 2. **Runtime water and ambient components** (new folder `Assets/Scripts/Water/`):
      - `WaterSurface` (lake trigger, excluded triggers, static registry `AnyContains`, `RandomPointInside(System.Random/UnityEngine.Random, tries)`);
      - `WaterFxPool` (prewarmed ripple and droplet pools, recycle-oldest, counters; `SpawnRipple(pos, startScale, endScale, life, alpha)`, `SpawnDroplets(pos, count, speedMin, speedMax)`; droplets use a fake-height arc with gravity 12, and on landing spawn a 0.25-scale ripple);
      - `WaterWalker` (on-water poll; ripple cadence: moving interval `Lerp(0.35, 0.12, speed/moveSpeed)`, idle 0.9 s, life 1.1 s, scale 0.5→1.6, alpha 0.45; footstep droplets every 0.6 u travelled (3 droplets + small ripple); dodge start 8 droplets + big ripple; dodge end 6; strike 5 at feet + facing×0.7; reflection and shadow blend; speed multiplier; public `OnWater`, `waterSpeedMultiplier`; all effects stop on land);
      - `WaterRippleEmitter` (periodic ripples at a point with jitter, for the waterfall base);
      - `DriftingPetals`;
      - `AlphaPulse` (SpriteRenderer alpha sine between min and max, for the light rays).
      Use `Time.deltaTime` (freezes under the travel-menu pause). Include null-guards so the components are inert without a pool.
      Files: `Assets/Scripts/Water/WaterSurface.cs`, `WaterFxPool.cs`, `WaterWalker.cs`, `WaterRippleEmitter.cs`, `DriftingPetals.cs`, `AlphaPulse.cs`
      Verify: compile with 0 errors and 0 warnings. Open the Village (unchanged) in play mode briefly over MCP: no exceptions, and moving and dodging work.

- [ ] 3. **Shaders.** Write `Demo/WaterShimmer`, `Demo/WaterfallStreaks` and `Demo/SpriteAdditive` per the decisions table (structure copied from `Assets/Art/Boss/Shaders/SpriteFlash.shader`).
      Files: `Assets/Art/Generated/Sakura/Shaders/WaterShimmer.shader`, `WaterfallStreaks.shader`, `SpriteAdditive.shader`
      Verify: after refresh, `Shader.Find` returns all three and `ShaderUtil.ShaderHasError` is false (MCP execute_code). The console has 0 shader errors or warnings.

- [ ] 4. **Measure the art (IMAGE RULES).** The source is 1671 px wide, so it must never be viewed directly. Write reduced copies to `Temp/sakura_measure/`:
      - a 1280-wide JPEG (q85) with a 50 px grid and labelled source coordinates;
      - 2x crops (≤1280 px wide, JPEG) of: the waterfall, the big right tree and lantern, the right plateau and its steps, the bottom-centre steps, the left islands and trees, and the bottom rim.
      Use Unity `ImageConversion.EncodeToJPG` in an editor menu `Tools/Sakura/Write Measure Crops` inside `SakuraArtSetup`, or System.Drawing. View at most about 6 per turn. Record the measured coordinates as pixel-space `Vector2[]` lists in `SakuraLayout` (editor static class):
      - `WalkableBoundary` (closed loop);
      - `Obstacles` (named polygons: waterfall column, top-right cliff, big-tree trunk, lantern, left/bottom-left trunks, big rocks);
      - `PlateauFaces` (open polylines, with a gap at the steps);
      - `Lake` (outline) and `Islands` (exclusions);
      - `Occluders` (name, polygon, ground point);
      - `WaterfallColumn`, `LightShafts`;
      - `EntrancePortal`, `EntranceSpawn`, `LanternPos`, `WaterfallBase`.

      Also add `PixelToWorld` and the `Ppu = 48` constant. If the measured steps width gives a width outside 1.5-2.5 u at PPU 48, choose another integer PPU in 45-55, and update the camBounds formula and this plan's table.
      Files: `Assets/Scripts/Editor/SakuraLayout.cs`, `Assets/Scripts/Editor/SakuraArtSetup.cs` (measure-crop menu only at this point)
      Verify: compile clean. The crops exist and each is ≤1280 px wide and ≤3 MB (checked before viewing).

- [ ] 5. **Art setup** (`SakuraArtSetup.EnsureAll()`, idempotent, menu `Tools/Sakura/Rebuild Art`). It does the following:
      - sets the background importer: Sprite Single, PPU 48, Point, Uncompressed, no mipmaps, Clamp, maxTextureSize 2048, pivot Center (only the .meta changes);
      - cuts the occluders: at minimum `Occ_BigTree` (canopy and trunk, ground point = trunk base ≈ y 420), `Occ_TreeBottomLeft`, `Occ_TreeLeft`, `Occ_TopRightCliff` (ground = cliff-face base ≈ y 280), `Occ_BottomRim` (ground = image bottom), plus `Occ_Lantern` and `Occ_WaterfallTop` (ground ≈ y 160);
      - writes the masks (LakeMask, WaterfallMask, LightRays);
      - generates the sprites: `Sakura_Ripple` (64x32 soft ellipse ring, PPU 64, bilinear), `Sakura_Droplet` (16x16 soft dot), `Sakura_Petal` (12x8 pixel petal, PPU 48, Point), `Sakura_Mist` (32x32 soft dot);
      - creates the materials `SakuraShimmer.mat`, `SakuraWaterfall.mat`, `SakuraAdditive.mat`.

      Write files only when their bytes differ (the ForestArtSetup `SequenceEqual` pattern). It returns a `SakuraArt` struct of sprites and materials.
      Files: `Assets/Scripts/Editor/SakuraArtSetup.cs`; generated `Assets/Art/Generated/Sakura/**`
      Verify: run the menu twice over MCP. The second run logs `changed=0`. Write a 3x3 contact-sheet JPEG of the cuts and view it: the cuts are clean, with no neighbouring pixels from outside their polygons. `git status` shows no change to the Sakura source PNG bytes (only a new .meta).

- [ ] 6. **Scene path and build order.** In `SceneBuilderCommon`, add `public const string SakuraFallsScenePath = "Assets/Scenes/SakuraFalls.unity";` and change `UpdateBuildSettings` to `[VillageScenePath, BossArenaScenePath, SakuraFallsScenePath, SampleScenePath]`. Update its doc comment.
      Files: `Assets/Scripts/Editor/SceneBuilderCommon.cs`
      Verify: compile clean.

- [ ] 7. **Travel table.** Add the SakuraFalls MapInfo to TravelService and the scene-aware `ArrivalFor` to TravelMenuUI. Update the SpawnPoint doc comment's id list (add FromSakura).
      Files: `Assets/Scripts/Core/TravelService.cs`, `Assets/Scripts/UI/TravelMenuUI.cs`, `Assets/Scripts/Core/SpawnPoint.cs` (comment only)
      Verify: compile clean.

- [ ] 8. **SakuraFallsBuilder** (`Tools/Build Sakura Falls`, `using static SceneBuilderCommon`, structured like BossArenaBuilder.Build). It builds, in this order:
      1. `Init()`; `SakuraArtSetup.EnsureAll()`;
      2. `NewSceneWithSystems(SceneMode.Village, "Sakura Falls", camBounds, 0.8f)`, with the camera background set to the image's dark rock colour; `SunDir = (1, -0.5)`;
      3. "Background" (Ground, -100, lit);
      4. "Collision" (Bound_Walkable, Bound_Image, obstacles, plateau faces, each converted with PixelToWorld);
      5. "Water" (the WaterSurface with the lake and island triggers, LakeShimmer sprite at -90, DriftingPetals);
      6. "Occluders";
      7. "Waterfall" (the streak overlay, a mist ParticleSystem, a WaterRippleEmitter);
      8. "Ambient" (falling petals ParticleSystem, LightRays additive sprite + AlphaPulse);
      9. "WaterFX" (WaterFxPool);
      10. the player via `BuildPlayer`, plus `AddComponent<WaterWalker>()` wired to the controller, strike, the Visual, the Shadow and the pool;
      11. the portal and spawns; the ShrineKeeper NPC;
      12. cross-references (gm.playerHealth, follow.player/playerBody, entry.player/banner);
      13. `BuildCommonHUD`; the lights, then `FinishLighting(setup, 0.85f, new Color(1f, 0.95f, 0.97f))`;
      14. save the scene; `UpdateBuildSettings()`.

      Log `[SakuraFallsBuilder] Built ... ppu=48 size=34.81x19.60 lights=N shadowLights=0 casters=N colliders=N occluders=N`. Also add `Tools/Sakura/Write Collider Overlay`. It draws every SakuraLayout polygon (solid = red, plateau faces = orange, lake = cyan, islands = green, occluder outlines = yellow, spawns/portal = magenta dots) on a 1280-wide downscale and saves `Temp/Screenshots/sakura_colliders.jpg` (q85).
      Files: `Assets/Scripts/Editor/SakuraFallsBuilder.cs`; generated `Assets/Scenes/SakuraFalls.unity`
      Verify: run `Tools/Build Sakura Falls` over MCP. It logs Built with no warnings, the scene is saved and `dirty=False`, and Build Settings read `[Village, BossArena, SakuraFalls, SampleScene]`. Run the overlay menu and view the JPEG. Each wall, cliff, trunk and waterfall outline follows the painted edges within about 10 px; fix SakuraLayout and rebuild until it does. Take an edit-mode full-map screenshot (camera ortho ~9.9, 1600x900 max, JPEG where possible) and view it.

- [ ] 9. **Sakura play-mode verification.** Write `.agents/tools/sakura_editor.ps1` and `.agents/tools/sakura_play.ps1` (adapted from `forest_editor.ps1` / `forest_play.ps1`; log to `Temp/mcp_log_sakura.txt`). Checks:
      - **Exceptions:** none in the console.
      - **Flood fill:** from the entrance spawn on a 0.25 grid, r 0.3, solid colliders only (`ContactFilter2D.useTriggers = false`). Report reachability of the lake centre, the far lake shore, each island top, the plateau top and the lantern front.
      - **Blocking probes:** rigidbody walks into a rock wall, a cliff face and the waterfall column stop at the edge.
      - **Water detection:** `WaterWalker.OnWater` is true at 3 lake points and false at 3 grass points.
      - **Pools:** over 30 s of scripted movement on water, ActiveRipples ≤ capacity and TotalInstantiated == capacity sum.
      - **Damage:** HP 5/5; `TryDamage(5)` returns false.
      - **Speed:** on water the velocity magnitude is moveSpeed × 0.9.
      - **NPC:** the dialogue opens.
      - **Performance:** average frame time over 3 s with WaterFX, Ambient and Waterfall active vs inactive.

      Take these play screenshots (≤1600x900, move them from Assets/Screenshots to Temp/Screenshots and delete that folder and its .meta): standing on the lake with ripples; moving on water with wake and splash (and dodge); behind the big cherry tree; in front of its trunk; the waterfall base with foam; falling petals. View them and tune the effect strength if it overpowers the art (shimmer intensity ≤0.2, ripple alpha ≤0.5).
      Files: `.agents/tools/sakura_editor.ps1`, `.agents/tools/sakura_play.ps1`
      Verify: every check logs PASS in `Temp/mcp_log_sakura.txt`. Fix any failures in items 2-8 and re-run.

- [ ] 10. **Village portal.** In VillageBuilder, add the `SakuraPortalPos` / `FromSakuraPos` constants, the second `BuildPortal(... "SakuraFalls", "FromVillage", "TO SAKURA FALLS" ...)`, the `FromSakura` spawn and the two `blockedCircles`. Update the class doc comment ("the waystones to the Scarlet Arena and Sakura Falls") and the build log (`portals=2`). Leave every forest edit untouched; check with `git diff Assets/Scripts/Editor/VillageBuilder.cs` that the only new hunks are these.
      Files: `Assets/Scripts/Editor/VillageBuilder.cs`
      Verify: run `Tools/Build Village`. It logs Built with no warnings: lights=19, shadowLights=5, casters=80, npcs=10, and the tree count is still 26 (if a tree moved, note it). Take an edit-mode screenshot of the south edge and view it: both portals and signs are readable, and no path or prop is blocked.

- [ ] 11. **Rebuild the Arena and run the regression checks.** Run `Tools/Build Boss Arena`. It must log `lights=9 shadowLights=4 casters=10`, and the HUD TravelMenu must have 3 rows. Re-run `Tools/Build Sakura Falls` last, so the Build Settings order is confirmed. Play-mode travel round trips:
      - Village → Sakura Falls by portal: lands at FromVillage, title "Sakura Falls".
      - Sakura Falls → Village by portal: lands at FromSakura.
      - Village → Sakura Falls by M, then M → Village: lands at FromSakura.
      - Sakura Falls → Scarlet Arena by M: lands at FromVillage, the boss is active, and the arena console is clean.
      - Arena → Village by M: FromArena.
      - The Village forest facts are unchanged (flood fill reachableCells, dialogues 10, TryDamage false).
      Files: rebuilt `Assets/Scenes/Village.unity`, `Assets/Scenes/BossArena.unity`, `Assets/Scenes/SakuraFalls.unity`
      Verify: all three builders log Built with 0 warnings. The compile console shows 0 errors and 0 warnings. Every round trip logs PASS. `git status` shows no staged changes and no new commits (`git log -1` is unchanged).

- [ ] 12. **Report.** Write `e:\Demo\.agents\tasks\verification-sakura.md` with:
      - files created and changed;
      - the PPU (48) and map size (34.81 x 19.60 u);
      - the collision approach and the polygon list (point counts and what each covers);
      - the occluder list with ground points;
      - the water-walking design (components, pool capacities, every parameter including waterSpeedMultiplier 0.9);
      - the shaders, materials, particles and lights (with values);
      - the SceneMode choice (Village reused);
      - the travel changes (map table, ArrivalFor, the village portal position);
      - the BossArena rebuild note;
      - a screenshot table (each viewed);
      - performance numbers;
      - what was verified and what was not.
      Files: `.agents/tasks/verification-sakura.md`
      Verify: the report covers every heading in the task's Report section. Every screenshot it lists exists in Temp/Screenshots, and each is ≤1600 px on its longest side and ≤3 MB.

## Gaps and assumptions
- The pixel coordinates are unmeasured; item 4 is mandatory before items 5 and 8.
- "Islands walkable": the islands get exclusion triggers only, with no solid rim. If their painted edges are tall rocks, add those rocks as Obstacles.
- The reflection is not masked to the water outline, and fades at the shore. This is documented as a limitation.
- If the Unity editor is closed, use batchmode (`-batchmode -projectPath e:\Demo -executeMethod SakuraFallsBuilder.Build -quit -logFile Temp/sakura_build.log`) for the builds. The play-mode checks then need the editor open; otherwise mark them unverified.
