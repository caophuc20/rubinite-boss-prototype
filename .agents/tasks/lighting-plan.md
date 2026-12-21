# Lighting plan: visual shadows and 2D lights

Scope: visual only. No change to collisions, damage, input, timing or AI. Work directly in `e:/Demo` (not a git repo).
Do not touch `Library/`, `Assets/Scenes/SampleScene.unity`, `Assets/InputSystem_Actions.inputactions`, `Assets/Art/Boss/Shaders/SpriteFlash.shader`, `Assets/Art/Boss/BossSprite.mat`, or any PNG under `Assets/Art/Boss/` or `Assets/Art/Training Dummy 2D Pixel Art/`.

There is no test framework in the project. "Compile" in this plan means the MCP routine already used by `e:/Demo/.agents/tools/integ_editor.ps1`:
`read_console clear` → `refresh_unity` (mode if_dirty, compile request, wait_for_ready) → poll `EditorApplication.isCompiling|isUpdating` until both are false → `read_console` (types error, warning) must return **0 entries** (MCP's own "WebSocket is not initialised" notice is not ours). Use `. e:/Demo/.agents/tools/mcp.ps1` and `McpCall` / `McpCode` (execute_code) for every check. Put new helper scripts in `e:/Demo/.agents/tools/lighting_*.ps1` and logs in `e:/Demo/Temp/mcp_log_lighting.txt`.

## Facts found during exploration (do not re-derive)

- `SceneBuilderCommon.Init()` loads `Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat` into `mat`, and `Shape()` assigns it to every builder sprite. So all placeholder sprites are **already lit**. `SpriteLibrary.Assign(..., mat)` passes the same lit material to runtime-spawned shapes (`SpriteLibrary.CreateShape`), which are used by `AttackTelegraph`, `BossProjectile`, `ShapeFX` and `PlayerStrike` (spear). These must become unlit.
- `NewSceneWithSystems()` creates `Global Light 2D` (intensity 1, white). With it, Sprite-Lit renders identically to unlit, which is why the scenes look unlit today.
- `BossSpriteSetup.EnsureMaterial()` creates `Assets/Art/Boss/BossSprite.mat` (shader `Demo/SpriteFlash`, unlit, no LightMode tag). `BossArenaBuilder.BuildBoss` uses `art.material`; `VillageBuilder.BuildDummy` loads `BossSpriteSetup.MaterialPath` directly. `BossController` and `TrainingDummy` only check `sharedMaterial.HasProperty("_FlashAmount")` and then use a `.material` instance, so a new material with the same property works with no runtime change.
- URP source (`Library/PackageCache/com.unity.render-pipelines.universal@66e99ffa09c7`): `Shaders/2D/Sprite-Lit-Default.shader` has 3 passes (Universal2D lit via `CommonLitFragment`, NormalsRendering, UniversalForward unlit), each with `CBUFFER_START(UnityPerMaterial) half4 _Color; CBUFFER_END`.
- `ShadowCaster2D` (URP 17.3): `shapePath` is read-only, `shadowCastingSource` is internal. Serialized fields to set by `SerializedObject`: `m_ShapePath` (Vector3[]), `m_ShapePathHash` (int, must be non-zero and change when the path changes, otherwise the mesh is not rebuilt), `m_ShadowCastingSource` (int: 0 None, 1 ShapeEditor, 2 ShapeProvider), `m_CastingOption` (int: 0 SelfShadow, 1 CastShadow, 2 CastAndSelfShadow, 3 NoShadow), `m_ApplyToSortingLayers` (int[] of sorting layer IDs). `Update()` is ExecuteAlways and rebuilds the mesh when the hash differs from the non-serialized previous hash, so a saved scene rebuilds on load.
- Shadows are applied **per sorting layer**: a caster only darkens layers listed in its `m_ApplyToSortingLayers` (`Light2DCullResult`, `ShadowRendering.cs: IsShadowedLayer(layerToRender)`). Lights only affect layers in `Light2D.targetSortingLayers` (public setter).
- `Light2D` public API used: `lightType`, `color`, `intensity`, `pointLightOuterRadius`, `pointLightInnerRadius`, `falloffIntensity`, `shadowsEnabled`, `shadowIntensity`, `shadowSoftness`, `targetSortingLayers`, `blendStyleIndex` (keep 0 = Multiply).
- `ProjectSettings/TagManager.asset` has a single sorting layer `Default` (uniqueID 0).
- `Renderer2D.asset`: CustomAxis sort (0,1,0), light RT scale 0.5, max light RTs 16, max shadow RTs 1. No change needed.
- No asmdef under `Assets/`; runtime scripts in `Assets/Scripts/{Core,Boss,Player,Dojo,UI,...}` can use `UnityEngine.Rendering.Universal` directly.
- The boss slam hop moves `Body` up by `sin(k·π)·0.9`; the `Shadow` sprite sits at the boss root, so it already stays on the ground. **Nothing currently scales or fades it during the hop** (the brief assumed it did). `BossController.DeathFade` fades the alpha of every child `SpriteRenderer` except the animated body, including the shadow.
- Ground-level sprites are all outside `SortingGroup`s (Ground, Checker, Paths, Plaza, Pond, DojoYard FloorMat/Ring, Field Soil/Crops, Flowers in the village; Arena Ground and Checker tiles). This makes moving them to their own sorting layer safe.

## Design decisions

1. **Shadows only fall on the ground (new "Ground" sorting layer).** Add a sorting layer `Ground` *before* `Default` (via `SerializedObject` on `ProjectSettings/TagManager.asset`, created idempotently by `SceneBuilderCommon.Init()`), and move only flat ground sprites to it. Every `ShadowCaster2D` gets `m_ApplyToSortingLayers = [Ground]`. Rationale: in a 3/4 view a footprint shadow cast away from a door lantern runs straight up across the building's own front face. Limiting receivers to the ground means buildings, characters and the boss are never darkened by their own or anyone's cast shadow. This also covers the "self shadows" requirement (see 3). Cost: characters standing in a cast shadow are not darkened; that is documented. This is the only project-settings change, and it is unrelated to the play-mode bounce. All lights target both layers.
2. **Footprint casters on renderer-less child objects.** Each caster is a child GameObject `ShadowCaster` with only a `ShadowCaster2D`, local scale 1, and a hand-made path: the base/footprint only (a rectangle or a 12-point ellipse), never the whole sprite rectangle. Rationale: the tall parts (house walls, canopies, the boss's body) are "in the air" in a 3/4 view, so shadows should start where the object touches the ground. Placing casters on separate children avoids URP's renderer-silhouette path and works with the multi-sprite SortingGroup props.
3. **Casting option `CastShadow` (self shadows off).** The caster children have no Renderer, so self-shadowing has nothing to act on, and receivers are Ground-only anyway. Set `m_CastingOption = 1` explicitly so the scene file states it.
4. **Few shadow-casting lights.** Village: 5. Arena: 4. Every other light has `shadowsEnabled = false`. Shadows are bounded by each light's radius (a shadow is "absence of that light"), so footprint wedges never run across the map.
5. **Lit flash shader.** New `Demo/SpriteFlashLit` = copy of URP Sprite-Lit-Default with `_FlashColor`/`_FlashAmount` added to the `UnityPerMaterial` CBUFFER in **all three passes** (identical layout keeps SRP-batcher compatibility). The lerp is applied to the **final** lit colour in the Universal2D pass (`c = CommonLitFragment(...); c.rgb = lerp(c.rgb, _FlashColor.rgb, _FlashAmount);`), and the same in the UniversalForward fallback pass, so the flash reads pure white regardless of lighting. New material `Assets/Art/Boss/BossSpriteLit.mat`. The old shader and material stay untouched and remain the fallback.
6. **Unlit material for gameplay-critical shapes.** `SceneBuilderCommon.unlitMat` = URP `Sprite-Unlit-Default.mat` (`Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat`, confirmed present). Unlit: telegraphs, weak-point cores and rings, observation marks, projectile orb and core, ShapeFX, the spear, the player FacingIndicator and FocusAura, the portal Glow/Rune/Ring, and emissive bits (forge Glow and Mouth, lantern and brazier flames, building windows). World-space labels, damage numbers and the HUD are uGUI and already ignore 2D lights; no change.
7. **Soft drop shadows from a generated texture.** `Assets/Art/Generated/SoftShadow.png`, 64x32, white RGB, elliptical radial alpha falloff, imported as Sprite PPU 64 (1 x 0.5 units), pivot centre, **Bilinear** (it is a soft blur, not pixel art), Clamp, no mips, uncompressed. All existing `Shadow` sprites are replaced through one helper `DropShadow(...)`, which keeps the object name `Shadow` and sorting order -40, and offsets the sprite in one per-scene sun direction. Village sun: shadows fall to the east-south-east, `SunDir = (1, -0.5)`. Arena: shadows fall to the west-south-west, `SunDir = (-1, -0.5)`. Offset = `(SunDir.x * size.x * 0.12, SunDir.y * size.y * 0.25)`. No skew. Runtime projectile shadows stay as they are.
8. **Hop shadow.** A small `HopShadow` runtime component on the boss `Shadow` scales the shadow down to 70% as `Body.localPosition.y` rises to 0.9. It changes **scale only**, never colour, so `DeathFade` keeps working unchanged.
9. **LightFlicker uses unscaled time by default** (`useUnscaledTime = true`): Perlin noise on `Time.unscaledTime`, no division by delta time. The lights keep flickering under the travel-menu pause (`timeScale = 0`) and during hit-stop, and nothing can divide by zero. The flag can be switched to scaled time per light.
10. **Toggle = `SceneLighting` component** on a `Lighting` root object in each scene. It has serialized `lightsEnabled` and `shadowsEnabled` plus `SetLights(bool)`, `SetShadows(bool)` and `Apply()`. Lights off means the global light goes back to intensity 1 white and every point light is disabled, which gives exactly the pre-task look. Shadows off sets `shadowsEnabled = false` on the shadow lights. `OnValidate` calls `Apply()` only while playing (inspector toggle in play mode); edit-mode tests call `SetLights`/`SetShadows` through execute_code and do not save the scene. The name avoids `UnityEngine.LightingSettings`.
11. **Light props have no colliders** (lamp posts, braziers, torches), so movement and collision are unchanged. Village lamp posts sit only inside zones that are *already* blocked (path/plaza/building inflates) and are **not** added to `blockedRects`/`blockedCircles`. This keeps the seeded tree/rock placement (`System.Random(1234)`) identical.
12. **No `Renderer2D.asset` change.** The defaults (light RT scale 0.5, 1 shadow RT) are enough for these light counts. The CustomAxis sort stays.

## Light lists

Every light: `lightType` Point (except global), `blendStyleIndex` 0, `targetSortingLayers` = [Ground, Default], `falloffIntensity` 0.6, `shadowSoftness` 0.3 on shadow lights. "Flicker" = `LightFlicker` (intensity ±amount, radius ±0.04, speed).

### Village (`VillageBuilder`)

| Name | World pos | Colour | Int. | Outer / inner | Shadows | Flicker |
|---|---|---|---|---|---|---|
| Global Light 2D | — | (1.00, 0.84, 0.72) warm dusk | 0.65 | — | — | no |
| Light_Forge | (-12.6, 3.95), child of Forge | (1.0, 0.55, 0.2) | 1.3 | 6 / 0.6 | **yes** (0.55) | strong: ±0.25, speed 9 |
| Light_PlazaW | (-4.6, 2.35), LampPost_PlazaW | (1.0, 0.78, 0.45) | 1.0 | 6 / 0.5 | **yes** (0.5) | ±0.08, speed 4 |
| Light_PlazaE | (4.6, -1.65), LampPost_PlazaE | (1.0, 0.78, 0.45) | 1.0 | 6 / 0.5 | **yes** (0.5) | ±0.08, speed 4 |
| Light_Dojo | (-16, -12.4), child of DojoYard | (1.0, 0.92, 0.75) soft | 0.8 | 6.5 / 1 | **yes** (0.45) | no |
| Light_Portal | (0, -17.3), child of Portal | (0.7, 0.4, 1.0) | 1.0 | 4.5 / 0.5 | **yes** (0.5) | gentle: ±0.12, speed 2 |
| Light_DoorVillageHead | (-1.4, 9.6) | (1.0, 0.75, 0.4) | 0.8 | 4 / 0.3 | no | ±0.08 |
| Light_DoorBlacksmith | (-18.4, 3.6) | (1.0, 0.75, 0.4) | 0.8 | 4 / 0.3 | no | ±0.08 |
| Light_DoorDojo | (-14.6, -10.9) | (1.0, 0.75, 0.4) | 0.6 | 3 / 0.3 | no | ±0.08 |
| Light_ShopStall | (17, 1.9), child of Counter | (1.0, 0.8, 0.5) | 0.9 | 4.5 / 0.4 | no | ±0.08 |
| Light_PathSouth | (1.8, -10.15), LampPost_PathSouth | (1.0, 0.78, 0.45) | 0.8 | 4.5 / 0.3 | no | ±0.08 |
| Light_PathWest | (-9, 2.15), LampPost_PathWest | (1.0, 0.78, 0.45) | 0.8 | 4.5 / 0.3 | no | ±0.08 |

Shadow-casting lights: **5**. Lamp-post roots sit at (-4.6, 2.0), (4.6, -2.0), (1.8, -10.5) and (-9, 1.8); their light is at local (0, 0.35) so the pool of light sits on the ground around the post foot. All four roots are inside already-blocked zones (the plaza circle r 7, the N-S path inflate to x 2.2, the E-W path inflate to y 2.2). Farmer Tomo can wander past the east plaza post; it has no collider, so this is only a visual overlap.

### Arena (`BossArenaBuilder`)

| Name | World pos | Colour | Int. | Outer / inner | Shadows | Flicker |
|---|---|---|---|---|---|---|
| Global Light 2D | — | (0.80, 0.55, 0.75) red-purple | 0.5 | — | — | no |
| Light_ArenaFill | (0, 0) | (0.6, 0.45, 0.75) | 0.3 | 15 / 4 | no | no |
| Light_Brazier_NW | (-11.4, 6.65) | (1.0, 0.45, 0.2) | 1.2 | 6.5 / 0.6 | **yes** (0.65) | ±0.22, speed 8 |
| Light_Brazier_NE | (11.4, 6.65) | same | 1.2 | 6.5 / 0.6 | **yes** (0.65) | same |
| Light_Brazier_SW | (-11.4, -7.35) | same | 1.2 | 6.5 / 0.6 | **yes** (0.65) | same |
| Light_Brazier_SE | (11.4, -7.35) | same | 1.2 | 6.5 / 0.6 | **yes** (0.65) | same |
| Light_TorchN_W | (-6, 9.4) | (1.0, 0.5, 0.25) | 0.8 | 4.5 / 0.3 | no | ±0.2, speed 8 |
| Light_TorchN_E | (6, 9.4) | same | 0.8 | 4.5 / 0.3 | no | same |
| Light_BossFlame | flame orb, child of Boss `Anchors` (follows the hop and the facing flip) | (0.95, 0.3, 0.6) | 0.9 | 4 / 0.4 | no | ±0.18, speed 7 |
| Light_Portal | (0, -8.2), child of Portal | (0.7, 0.4, 1.0) | 0.8 | 3.5 / 0.4 | no | gentle |

Shadow-casting lights: **4**. Brazier roots at (±11.4, 6.3) and (±11.4, -7.7), 1.6 units inward from each pillar, light at local (0, 0.35). The boss flame light is non-shadow because it sits inside the boss's own footprint. The fill light keeps the centre readable while the corners stay dark.

## Shadow casters (all `CastShadow`, `m_ApplyToSortingLayers = [Ground]`)

Local to the prop root (base/feet at y = 0). "Ellipse w x h" = 12-point polygon centred at (0, cy).

| Object | Shape | Count |
|---|---|---|
| Building (VillageHead 11, Blacksmith 7, Shop 6, Dojo 8 wide) | rect x ±w/2, y 0..0.6 | 4 |
| Well | ellipse 1.4 x 0.6, cy 0.25 | 1 |
| Anvil | rect x ±0.3, y 0..0.3 | 1 |
| Shop counter | rect x ±2, y 0..0.4 | 1 |
| Readout board | rect x ±1, y 0..0.2 | 1 |
| Tree (trunk base) | ellipse 0.5 x 0.25, cy 0.05 | 30 |
| Rock (scale s) | ellipse 0.8s x 0.4s, cy 0.15s | 12 |
| Player | ellipse 0.45 x 0.2, cy 0 | 1 per scene |
| NPC | ellipse 0.45 x 0.2, cy 0 | 6 |
| Training dummy | ellipse 0.5 x 0.22, cy 0 | 1 |
| Arena pillar | ellipse 1.0 x 0.45, cy 0.1 | 4 |
| Arena wall | full wall rect (walls are flat tops in this view) | 4 |
| Boss | ellipse 0.9 x 0.35, cy 0.1, at the boss root (stays on the ground during the hop) | 1 |

No casters on the forge, the portal slab, lamp posts or braziers, because their own light sits inside or right next to them. Fences, hedges, reeds and flowers are left out because they are too thin or too many.

---

# Implementation Plan

- [ ] 1. Add the lit flash shader and its material setup.
      Create `Assets/Art/Boss/Shaders/SpriteFlashLit.shader` (`Shader "Demo/SpriteFlashLit"`): copy the URP 17.3 `Sprite-Lit-Default.shader` (path above). Add `_FlashColor ("Flash Color", Color) = (1,1,1,1)` and `_FlashAmount ("Flash Amount", Range(0,1)) = 0` to Properties, and `half4 _FlashColor; half _FlashAmount;` to the `UnityPerMaterial` CBUFFER of **all three** passes. In `LitFragment` and the UniversalForward `UnlitFragment`, apply `c.rgb = lerp(c.rgb, _FlashColor.rgb, _FlashAmount);` to the returned colour. Leave the NormalsRendering fragment unchanged. Header comment: "Lit copy of Sprite-Lit-Default with a post-lighting flash lerp".
      In `BossSpriteSetup.cs`: add `LitMaterialPath = "Assets/Art/Boss/BossSpriteLit.mat"` and `LitShaderPath = "Assets/Art/Boss/Shaders/SpriteFlashLit.shader"`. Add `public static Material EnsureLitMaterial()` (same create-or-fix-shader pattern as `EnsureMaterial`, `Shader.Find("Demo/SpriteFlashLit")` fallback, warning if missing). Add a `litMaterial` field to `BossSpriteAssets` and set it in `EnsureAll` (before `SaveAssets`). Do not change `EnsureMaterial` or `BossSprite.mat`.
      Files: `Assets/Art/Boss/Shaders/SpriteFlashLit.shader` (new), `Assets/Scripts/Editor/BossSpriteSetup.cs`.
      Verify: compile with 0 errors/warnings. Run menu `Tools/Boss Sprites/Rebuild Import and Animations` → logs `[BossSpriteSetup] ... Done.`. execute_code: `BossSpriteLit.mat` exists, `shader.name == "Demo/SpriteFlashLit"`, `HasProperty("_FlashAmount")` is true, `ShaderUtil.ShaderHasError(shader)` is false, and `ShaderUtil.GetShaderMessages(shader).Length == 0`. `BossSprite.mat` still uses `Demo/SpriteFlash`.

- [ ] 2. Add the runtime lighting components and the unlit path for runtime shapes.
      - `Assets/Scripts/Core/LightFlicker.cs`: `[RequireComponent(typeof(Light2D))]`. Fields: `intensityAmount` (0.15), `radiusAmount` (0.04), `speed` (6), `useUnscaledTime` (true). Awake caches the base intensity and outer radius and a seed from the position. Update: `t = (useUnscaledTime ? Time.unscaledTime : Time.time) * speed`, two Perlin samples mapped to [-1, 1]; `intensity = base * (1 + intensityAmount * n1)`, `pointLightOuterRadius = baseR * (1 + radiusAmount * n2)`. The XML doc states the unscaled-time choice and that it is pause-safe.
      - `Assets/Scripts/Core/SceneLighting.cs`: as in decision 10. Fields `lightsEnabled`, `shadowsEnabled`, `globalLight`, `litGlobalIntensity`, `litGlobalColor`, `Light2D[] lights` (all non-global), `Light2D[] shadowLights`. `static Instance` (set in Awake, cleared in OnDestroy), `Start → Apply()`, `OnValidate → if (Application.isPlaying) Apply()`. Null-safe loops.
      - `Assets/Scripts/Core/HopShadow.cs`: fields `Transform body`, `maxHeight` 0.9, `minScale` 0.7. Awake caches `transform.localScale`. LateUpdate: `k = Clamp01(body.localPosition.y / maxHeight)` and scale = base × `Lerp(1, minScale, k)`. Scale only.
      - `Assets/Scripts/Core/SpriteLibrary.cs`: add `[SerializeField] Material unlitMaterial`, extend `Assign(..., Material mat, Material unlit = null)`, and add an optional last parameter `bool unlit = false` to `CreateShape` that picks `unlitMaterial` when set, otherwise the lit one.
      - Pass `unlit: true` in `Assets/Scripts/Boss/AttackTelegraph.cs` (all 4 `CreateShape` calls), `Assets/Scripts/Boss/BossProjectile.cs` (Orb and Core only; its Shadow stays lit), `Assets/Scripts/Core/ShapeFX.cs`, and `Assets/Scripts/Player/PlayerStrike.cs` (Spear).
      Files: the 3 new scripts plus the 5 edited scripts above.
      Verify: compile with 0 errors/warnings. The existing scenes still open, and a quick play of BossArena (built before this change, so its SpriteLibrary has no unlit material) shows no exceptions for about 5 s, confirming the fallback to the lit material.

- [ ] 3. Extend SceneBuilderCommon with the Ground layer, materials, soft shadow and lighting helpers. (Depends on 1 and 2.)
      In `Assets/Scripts/Editor/SceneBuilderCommon.cs`:
      - `Init()`: call `EnsureSortingLayer("Ground")`. Through `SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0])`, `m_SortingLayers`: if no entry is named Ground, insert one at index 0 with `name = "Ground"`, a unique non-zero `uniqueID` (random uint not already used), `locked = 0`, then `ApplyModifiedPropertiesWithoutUndo`. Store `public static int GroundLayerId = SortingLayer.NameToID("Ground")`. Load `unlitMat` (Sprite-Unlit-Default.mat). Load or create `softShadow` (next bullet). Keep `mat` as is.
      - `LoadOrCreateSoftShadow()`: `Assets/Art/Generated/SoftShadow.png`, 64x32. For each pixel, `d = sqrt(((x+0.5-32)/32)^2 + ((y+0.5-16)/16)^2)`, `alpha = 1 - smoothstep(0.3, 1.0, d)` (0 for d ≥ 1), RGB white. Write the PNG only if missing. Importer settings (fix when wrong, like `LoadOrCreate`): Sprite, Single, PPU 64, pivot centre, Bilinear, Clamp, no mips, uncompressed, alphaIsTransparency.
      - Helpers: `GroundShape(...)` (= `Shape` + `sortingLayerID = GroundLayerId`), `UnlitShape(...)` (= `Shape` + `sharedMaterial = unlitMat`), and `public static Vector2 SunDir`. `DropShadow(Transform parent, Vector2 size, float alpha = 0.42f)` returns a SpriteRenderer named `Shadow` using `softShadow`, colour (0,0,0,alpha), localScale `(size.x, size.y * 2)` (the sprite is 1 x 0.5), order -40, localPos = sun offset from decision 7.
      - `Light2D PointLight(string name, Transform parent, Vector2 localPos, Color c, float intensity, float outer, float inner, bool shadows, float shadowIntensity = 0.55f, float flicker = 0f, float flickerSpeed = 6f)`: sets the fields in "Light lists", `targetSortingLayers = all SortingLayer.layers ids`, adds `LightFlicker` when flicker > 0, and records the light in static `List<Light2D> sceneLights` / `sceneShadowLights`.
      - `ShadowCaster2D FootprintCaster(Transform parent, Vector2 center, Vector2 size, bool ellipse)`: child `ShadowCaster` at `center`, `AddComponent<ShadowCaster2D>`, then `SerializedObject`: `m_ShapePath` (4-point rect or 12-point ellipse, z 0), `m_ShapePathHash` (hash of the points, forced non-zero), `m_ShadowCastingSource = 1`, `m_CastingOption = 1`, `m_ApplyToSortingLayers = [GroundLayerId]`. Apply without undo and increment a static `casterCount`.
      - `NewSceneWithSystems`: reset the static lists and counters; keep the global light but store it in a new `SceneSetup.globalLight` field and set its `targetSortingLayers` to all layers; pass `unlitMat` to `lib.Assign`.
      - `SceneLighting FinishLighting(SceneSetup s, float globalIntensity, Color globalColor)`: sets the global light, creates the `Lighting` root with `SceneLighting` filled from the lists, and logs a warning if there are more than 6 shadow lights. Returns it so the builders can add counts to their log line.
      - `BuildPlayer`: replace the `Shadow` Shape with `DropShadow(t, new Vector2(0.9f, 0.4f))`; add `FootprintCaster(t, Vector2.zero, new Vector2(0.45f, 0.2f), true)`; make `FacingIndicator` and `FocusAura` `UnlitShape`.
      - `BuildPortal(..., bool lightCastsShadows = false, float lightIntensity = 0.8f, float lightRadius = 3.5f)`: Glow, Rune and Ring become `UnlitShape`; Shadow becomes `DropShadow(t, new Vector2(1.6f, 0.55f))`; add `PointLight("Light_Portal", t, new Vector2(0f, 0.2f), new Color(0.7f, 0.4f, 1f), lightIntensity, lightRadius, 0.4f, lightCastsShadows, 0.5f, 0.12f, 2f)`. Both builders pass all three values explicitly.
      - `Wall(...)`: unchanged signature; walls get their caster in the arena builder (hedges get none).
      Files: `Assets/Scripts/Editor/SceneBuilderCommon.cs`.
      Verify: compile with 0 errors/warnings. Run `Tools/Build Village` and `Tools/Build Boss Arena` (they still build, using only the common changes) with no console errors. execute_code: `SortingLayer.layers` names = `[Ground, Default]`; `Assets/Art/Generated/SoftShadow.png` imports as a 64x32 sprite, PPU 64, Bilinear; the Player has a `ShadowCaster` child whose `shapePath.Length == 12`.

- [ ] 4. Light, shade and re-layer the village in VillageBuilder. (Depends on 3.)
      In `Assets/Scripts/Editor/VillageBuilder.cs`:
      - After `NewSceneWithSystems`: `SunDir = new Vector2(1f, -0.5f)`.
      - Ground layer via `GroundShape`: Grass, Patch, every `PathRect`, PlazaStone, PlazaInner, Pond Shore/Water/Shine, DojoYard FloorMat and Ring, Field Soil and Crop, Flowers. Hedges stay in Default.
      - Replace every `Shape("Shadow", ...)` with `DropShadow` (sizes ≈ the old ellipse × 1.15). Well (1.8, 0.7). Forge (2.2, 0.7). Anvil (1.15, 0.4). Counter (4.6, 0.6). Building (w + 1.2, 1.2). Rock (1.15, 0.4)·s. Tree (2.0, 0.75), the tall prop gets a longer ground shadow. NPC (0.9, 0.4). Dummy (1.0, 0.4). Board (2.5, 0.45).
      - Unlit: Building WindowL/WindowR, Forge Glow and Mouth, the dummy WeakPoint Core/Ring and Mark_0..3, and the new lantern flames.
      - Casters per the caster table: Building (inside `Building()`), Well, Anvil, Counter, Board, Tree, Rock, NPC, Dummy (`FootprintCaster` on the prop root).
      - Lights per the village table: Forge light under Forge at local (0, -0.35); door lanterns as `UnlitShape` sprites on the building (small 0.3 x 0.35 warm square at door x ± 1.1, y 2.0, order 2) plus the PointLight at the listed world position (parented to the building with the local offset); the shop stall lantern sprite on the Counter at local (1.8, 1.1) with its light at local (0, -0.5); Light_Dojo under DojoYard; a new `LampPost(Transform parent, string name, Vector2 pos, bool shadows)` helper (Prop root + DropShadow (0.5, 0.2) + post `Shape` 0.14 x 1.6 + `UnlitShape` lantern head at y 1.7 + PointLight at local (0, 0.35), **no collider, not added to the blocked lists**), called for PlazaW, PlazaE, PathSouth and PathWest from `BuildPlaza`/`BuildPaths`.
      - Dummy body material: `var flashMat = BossSpriteSetup.EnsureLitMaterial();` with fallback `MaterialPath`, then `mat`.
      - Portal: `BuildPortal(null, PortalPos, ..., lightCastsShadows: true, lightIntensity: 1.0f, lightRadius: 4.5f)`.
      - Before saving: `var lighting = FinishLighting(setup, 0.65f, new Color(1f, 0.84f, 0.72f));` and extend the log line to `[VillageBuilder] Built Assets/Scenes/Village.unity (Build Settings index 0). lights=N shadowLights=5 casters=K`.
      Files: `Assets/Scripts/Editor/VillageBuilder.cs`.
      Verify: compile with 0 errors/warnings, then `Tools/Build Village`. The log shows shadowLights=5, casters=58 (4 buildings + well + anvil + counter + board + 30 trees + 12 rocks + 6 NPCs + dummy + player) and lights=11. The scene is not dirty afterwards. execute_code on the open Village: tree count is still 30 and rock count 12, at the **same positions** as before (record the first 5 tree positions before step 4 and compare after); every Light2D includes GroundLayerId in its targetSortingLayers; Grass is on Ground; `TrainingDummy.body.sharedMaterial.shader.name == "Demo/SpriteFlashLit"`; weak-point Core material is Sprite-Unlit-Default; there are still 6 `DialogueInteractable`s and the total `Collider2D` count equals the count recorded before step 4 (no new colliders).

- [ ] 5. Light, shade and re-layer the arena in BossArenaBuilder. (Depends on 3; independent of 4.)
      In `Assets/Scripts/Editor/BossArenaBuilder.cs`:
      - `SunDir = new Vector2(-1f, -0.5f)` after `NewSceneWithSystems`.
      - Ground and Tile via `GroundShape`.
      - Walls: after each `Wall(...)`, add `FootprintCaster(walls, pos, size, false)` (rect = full wall).
      - Pillars: Shadow → `DropShadow(pillar, new Vector2(1.8f, 0.7f))`, plus `FootprintCaster(pillar, new Vector2(0, 0.1f), new Vector2(1.0f, 0.45f), true)`.
      - Braziers: new `Brazier(Transform parent, Vector2 pos)` (SortingGroup root, DropShadow (0.9, 0.35), Stand `Shape` 0.35 x 0.6 dark, Bowl `Shape` 0.8 x 0.25 at y 0.65, Flame `UnlitShape` orange circle 0.45 x 0.55 at y 0.95, PointLight at local (0, 0.35) with shadows; no collider). Wall torches: `UnlitShape` flame at (±6, 10.2) order -79 plus a PointLight at (±6, 9.4), no shadows. Light_ArenaFill at (0, 0).
      - Boss: Shadow → `DropShadow(t, useSprite ? new Vector2(1.8f, 0.6f) : new Vector2(3.2f, 1.1f))`, then add `HopShadow` on it with `body = body`. Add `FootprintCaster(t, new Vector2(0, 0.1f), new Vector2(0.9f, 0.35f), true)`. Sprite material: `art.litMaterial ?? art.material ?? mat`. Weak point Core/Ring and Mark_* via `UnlitShape`. Add Light_BossFlame under `anchors` (sprite) or `body` (placeholder) at `offsets[3]` (the flame orb), non-shadow, with flicker.
      - Portal: `BuildPortal(null, ..., lightCastsShadows: false, lightIntensity: 0.8f, lightRadius: 3.5f)`.
      - `FinishLighting(setup, 0.5f, new Color(0.8f, 0.55f, 0.75f))` and extend the log line with `lights=N shadowLights=4 casters=K`.
      Files: `Assets/Scripts/Editor/BossArenaBuilder.cs`.
      Verify: compile with 0 errors/warnings, then `Tools/Build Boss Arena`. The log shows shadowLights=4, casters=10 (4 walls + 4 pillars + player + boss) and lights=9. The scene is not dirty. execute_code: boss body material shader `Demo/SpriteFlashLit`; `Light_BossFlame` is under `Boss/Body/Anchors`; the boss `Shadow` has a `HopShadow` with `body` set; the weak-point Core material is unlit; Build Settings are still `[Village, BossArena, SampleScene]`.

- [ ] 6. Edit-mode visual check with screenshots. (Depends on 4 and 5.)
      Write `e:/Demo/.agents/tools/lighting_editor.ps1`. For each shot: open the scene, call `EditorApplication.QueuePlayerLoopUpdate()` and wait about 1 s so the ShadowCaster2D meshes rebuild, create a temporary orthographic camera (with `UniversalAdditionalCameraData`), render it to a 1920x1080 RenderTexture, save the PNG straight to `e:/Demo/Temp/Screenshots/`, then destroy the camera and RT. Do not save the scene; confirm `isDirty == false`, or reopen without saving.
      Shots: `light_village_plaza.png` (centre (0, 0), size 7); `light_village_forge.png` ((-14, 4), size 4); `light_village_dojo.png` ((-16, -12.5), size 4, with the dummy's weak-point Core/Ring renderers enabled for the shot and disabled again afterwards); `light_arena_boss.png` ((0, 1), size 7, weak points and marks temporarily enabled, plus a temporary `AttackTelegraph`-like red circle made with `SpriteLibrary.CreateShape(..., unlit: true)` and destroyed afterwards); and `light_arena_off.png` (same framing after `SceneLighting.Instance.SetLights(false)`, then `SetLights(true)`).
      If the MCP screenshot tool is used instead, move its files from `Assets/Screenshots` to `Temp/Screenshots` and delete the folder and its `.meta`.
      Judge each image: shadows start at object bases and fall away from their light, nothing tall is darkened by its own caster, pixel art stays crisp, Y-sort is unchanged (player behind/in front of the Blacksmith), and telegraphs/weak points/marks/labels are full brightness. If something looks wrong, fix the numbers in steps 4/5 and rebuild.
      Files: `e:/Demo/.agents/tools/lighting_editor.ps1` (new tool script only).
      Verify: 5 PNGs in `e:/Demo/Temp/Screenshots`, no `Assets/Screenshots` folder, console has 0 errors/warnings, both scenes are not dirty.

- [ ] 7. Play-mode checks. (Depends on 6.)
      Write `e:/Demo/.agents/tools/lighting_play.ps1`. Enter Play with `manage_editor play` after the refresh has finished. If it bounces back to edit mode, wait about 5 s and retry once. If Play is stopped from outside or a call is rejected, record that check as unverified and do not work around it.
      Arena (open BossArena, play):
      - No exceptions after about 5 s.
      - Boss flash while lit: make the player invulnerable as the earlier test scripts did, call `BossHealth.TakeDamage(15)`, take a Game-view screenshot within the 0.08 s flash (or set `_FlashAmount` 1 on the boss material instance and shoot), and confirm the body reads pure white. Read back the material's `_FlashAmount`.
      - Flicker runs: sample one brazier's `intensity` 3 times, 0.3 s apart; the values differ.
      - Hop shadow: set `Body.localPosition = (0, 0.9, 0)` for a frame; the boss Shadow localScale.x is about 70% of base. Restore it.
      - Travel pause: open the travel menu (real M key or `TravelMenuUI` open method as in `integ_play.ps1`). `Time.timeScale == 0`, the brazier intensity still changes between two samples, and there are no exceptions. Close it.
      - Frame time: average `Time.unscaledDeltaTime` over 120 frames (sample `Time.smoothDeltaTime` 20 times, 0.25 s apart, if per-frame sampling is not possible) with lights on, then `SceneLighting.Instance.SetLights(false)` and repeat. Also measure `SetShadows(false)` alone. Note that the editor Game view throttles when unfocused.
      Village (travel there or open Village.unity and play):
      - No exceptions.
      - The dummy flash shows white on a strike (`TakeHit`/shatter path used in `integ_play.ps1`).
      - The player is still invulnerable (`TryDamage(5)` returns false).
      - Forge light flicker varies.
      - Screenshot `light_play_village.png`.
      Stop Play. Console must show 0 errors/warnings. Move screenshots out of `Assets/Screenshots` and delete the folder and its `.meta`.
      Files: `e:/Demo/.agents/tools/lighting_play.ps1` (new tool script only).
      Verify: the log `e:/Demo/Temp/mcp_log_lighting.txt` records each result, and the console is clean after the session.

- [ ] 8. Write `e:/Demo/.agents/tasks/verification-lighting.md`. (Depends on 6 and 7.)
      Cover:
      - files created and changed;
      - the Ground sorting layer and why;
      - the light list per scene with shadow casters flagged (final values);
      - the shader and material changes (SpriteFlashLit, BossSpriteLit.mat, the unlit list);
      - the caster approach (footprint children, CastShadow, Ground-only receivers, the trade-off that characters are not darkened by cast shadows);
      - the soft drop-shadow texture and the sun directions;
      - HopShadow, and that nothing scaled the shadow before;
      - LightFlicker time choice;
      - the `SceneLighting` toggle and how to use it (inspector in play mode, or `SceneLighting.Instance.SetLights/SetShadows`);
      - screenshots with judgements;
      - the frame-time numbers;
      - what was verified and what was not (for example no human play-test, no standalone build).
      Files: `e:/Demo/.agents/tasks/verification-lighting.md`.
      Verify: the file exists and every claim in it matches a log line in `mcp_log_lighting.txt` or a screenshot. Finish with one last compile and `read_console`: 0 errors/warnings, and both scenes rebuilt by their menus in this final state.

## Final acceptance checklist

1. Compile: 0 errors, 0 warnings.
2. `Tools/Build Village` and `Tools/Build Boss Arena` both succeed. The logs show 5 and 4 shadow lights. Neither scene is dirty afterwards. Build Settings are `[Village, BossArena, SampleScene]`.
3. Sorting layers are `[Ground, Default]`. All ground sprites are on Ground and all casters target Ground only.
4. The boss and dummy use `Demo/SpriteFlashLit`, and their flash is pure white while lit.
5. Telegraphs, weak points and rings, marks, projectiles, FX, the spear, portal glow, labels, damage numbers and the HUD stay unlit and bright.
6. Edit-mode screenshots (plaza, forge, dojo, arena with boss, arena lights off) are judged plausible and readable.
7. Play: no exceptions, flicker runs, M pause does not throw and flicker continues, HopShadow scales, and the death fade still fades the shadow (optional: `TakeDamage(999)`, then check the shadow alpha reaches 0).
8. Gameplay unchanged: same tree/rock positions, no new colliders, village invulnerability holds, travel still works.
9. `verification-lighting.md` is written.

## Known gaps and assumptions

- The brief says the slam hop "already scales or fades its shadow". It does not, so `HopShadow` adds scale-only behaviour.
- Characters are not darkened when they stand in a cast shadow (Ground-only receivers). This is the chosen trade-off for correct 3/4-view shadows.
- The boss flame light stays on after death (the Death frame stays visible too). No fade is added.
- Adding the Ground sorting layer edits `ProjectSettings/TagManager.asset`. It is created idempotently by the builders, so rebuilding reproduces it.
