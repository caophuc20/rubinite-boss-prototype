# 2D lights, footprint shadows and soft drop shadows for Village and BossArena

The change turns the already-lit placeholder sprites into a lit scene. The global Light2D is dimmed to a warm dusk in the village (0.65) and a red-purple 0.5 in the arena. Point lights sit on the forge, lamp posts, door lanterns, the dojo yard, the portal, four arena braziers, wall torches and the boss's flame orb. Renderer-less `ShadowCaster2D` footprints cast wedges onto a new `Ground` sorting layer only, and the old shadow ellipses become one generated soft-shadow sprite offset along a per-scene sun direction. Gameplay-critical shapes switch to URP's unlit sprite material, and the boss and dummy move to a new lit flash shader whose white flash is applied after lighting. All of it is produced by the builders, and a `SceneLighting` component toggles lights and shadows.

Watch for: the boss body is hard to read against the dark arena floor (likely), and `Light_BossFlame` stays lit after the boss dies (confirmed, flagged by the coder). Neither blocks.

**Verdict**: APPROVED

## High-level view

The village reads as dusk but stays fully legible. The plaza, forge and dojo screenshots show warm light pools, footprint wedges that start at the base of trees, the anvil, NPCs, the dummy and the board and point away from the nearest shadow light, and ESE drop shadows. The ground-only shadow receiver means no building or character is darkened by its own caster, which matches the screenshots. The cost is that a character standing inside a wedge is not darkened. Five shadow lights in the village and four in the arena stay inside the 4-6 budget, and the builder warns above 6.

The arena is dark and ominous. Telegraphs, weak-point cores and rings, observation marks, the player and the portal stay at full brightness because they use the unlit material. The boss sprite itself is lit, and in `light_arena_boss.png` its dark robe nearly merges with the floor. The orange trim and the magenta flame glow carry the silhouette.

The flash shader is a three-pass copy of Sprite-Lit-Default with `_FlashColor`/`_FlashAmount` in every `UnityPerMaterial` CBUFFER and the lerp applied after `CommonLitFragment`. The play captures show the boss and dummy rendering pure white during the flash. `SpriteFlash.shader`, `BossSprite.mat`, the boss and dummy PNGs, `SampleScene.unity`, `InputSystem_Actions.inputactions` and `Renderer2D.asset` all carry pre-task timestamps. `Assets/Screenshots` does not exist.

<details>
<summary>Issues (3)</summary>

1. **Boss readability in the dark arena** (likely, non-blocking). The lit boss robe nearly merges with the floor in `light_arena_boss.png`. Raise `Light_ArenaFill` or `Light_BossFlame` slightly, or give the boss a small non-shadow key light, if play-testing confirms it.
2. **Boss flame light survives death** (confirmed, non-blocking). `Light_BossFlame` stays enabled after `DeathFade` (log `flameLight=True`), leaving a magenta glow over an empty spot. Fade or disable it alongside the sprite fade.
3. **No dedicated Y-sort shot against the Blacksmith** (possible, non-blocking). The coder flagged it as unverified. Risk is low because only flat ground sprites changed sorting layer and the CustomAxis sort is untouched. A quick play check would close it.

</details>

<details>
<summary>Details</summary>

### Ground-only shadow receivers and footprint casters

Every caster is a child `ShadowCaster` with no renderer, a 4-point rectangle or 12-point ellipse path, a non-zero path hash, `CastShadow`, `m_UseRendererSilhouette = false` and `m_ApplyToSortingLayers = [Ground]` (`SceneBuilderCommon.FootprintCaster`). Because the receivers are Ground-only, the forge shot shows the Blacksmith front wall without a shadow from its own caster, and the dojo shot shows the dummy's wedge running straight down the yard from `Light_Dojo` with Master Ren's running left. The trade-off is deliberate and documented: a character inside a wedge keeps full brightness, so the shadows are ground decoration rather than occlusion of characters.

The builder inserts the `Ground` layer before `Default` and requests a domain reload the first time. Without that reload, sprites on a layer created in the same session were not drawn. The coder verified this by deleting the layer and rebuilding.

### Arena lighting and boss readability

```
 Brazier_NW (shadow) ── TorchN_W ─────── TorchN_E ── Brazier_NE (shadow)
        │                  ArenaFill 0.3, r15                   │
        │               Boss ← Light_BossFlame (Anchors)        │
 Brazier_SW (shadow) ─────────── Portal ──────────── Brazier_SE (shadow)
```

Even after the coder raised brazier intensity to 2.0, the corner pools in the boss shot are subtle, and the centre is lit only by the 0.3 fill and the boss flame. The boss body uses the lit `BossSpriteLit.mat` on a very dark floor, so the robe loses contrast compared with `light_arena_off.png`. This is likely a readability problem in motion. The unlit weak points and telegraphs stay clear. `Light_BossFlame` follows the hop and the facing flip because it sits under `Anchors`. Nothing disables it when the boss dies (confirmed by the coder's `flameLight=True` log after `DeathFade`).

</details>

<details>
<summary>Files changed</summary>

- `Assets/Art/Boss/Shaders/SpriteFlashLit.shader`: new lit flash shader.
- `Assets/Art/Boss/BossSpriteLit.mat`: new material for the boss and dummy bodies.
- `Assets/Art/Generated/SoftShadow.png`: generated soft drop shadow.
- `Assets/Scripts/Core/LightFlicker.cs`, `SceneLighting.cs`, `HopShadow.cs`: new runtime visual components.
- `Assets/Scripts/Core/SpriteLibrary.cs`: unlit material and the `unlit` flag on `CreateShape`.
- `Assets/Scripts/Boss/AttackTelegraph.cs`, `BossProjectile.cs`, `Core/ShapeFX.cs`, `Player/PlayerStrike.cs`: runtime shapes set to unlit.
- `Assets/Scripts/Editor/SceneBuilderCommon.cs`: Ground layer, lighting, caster and drop-shadow helpers.
- `Assets/Scripts/Editor/VillageBuilder.cs`, `BossArenaBuilder.cs`: per-scene lights, casters, ground layer, unlit parts.
- `Assets/Scripts/Editor/BossSpriteSetup.cs`: `EnsureLitMaterial`.
- `ProjectSettings/TagManager.asset`: `Ground` sorting layer.
- `Assets/Scenes/Village.unity`, `BossArena.unity`: rebuilt.

The project is not a git repository. The full change list and evidence are in `.agents/tasks/verification-lighting.md` and `Temp/mcp_log_lighting.txt`.

</details>
