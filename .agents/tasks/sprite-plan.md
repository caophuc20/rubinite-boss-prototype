# Implementation Plan: pixel-art sprite sheets + animations for the boss

Work directly in `e:\Demo` (not a git repo). Never modify `Library/`, `Assets/Scenes/SampleScene.unity` or `Assets/InputSystem_Actions.inputactions`. Use Unity MCP for refresh, menu items, console and screenshots.

## Measured facts (from the PNGs, `System.Drawing`, alpha > 10)

- All sheets are single-row, 250x250 cells, `Format32bppArgb`. No `.meta` files exist yet for `Assets/Art/Boss/*.png`, so Unity has not imported them.
- Frame counts: Attack1 8, Attack2 8, Death 7, Fall 2, Idle 8, Jump 2, Run 8, "Take hit" 3.
- **Feet:** the lowest opaque row in every Idle frame is row 166 counted from the top. That is the bottom edge at **83 px from the bottom** of the cell. Run, Jump, Fall, Take hit, Attack1 and Death share it. Attack2 frames 5 and 6 reach rows 173 and 179 because the swing arc goes below the feet.
- **Horizontal centre:** the robe base in Idle spans x 108..140 (rows 160-166) and the hood/torso are centred near x 125. The red line at x = 125 in `.agents/tasks/preview/contact.png` runs through the body in every frame.
- **Idle silhouette:** opaque y 63..166 is about 103 px tall including the flame. The robed figure (hood top to feet) is about 54 px. The staff stands at x ≈ 140-150, right of the body. The red core of the flame orb is at pixel (144.6, 111), identical in all 8 Idle frames.
- Body landmarks in Idle frame 0 (top-down pixel coords): back elbow (115,132), staff hand (143,132), gold belt (125,148), orb core (145,111), hood (127,117).
- Attack1: the flame leaves the staff at **frame 3** (frames 0-2 draw back, 3-6 throw/arc). Attack2: wide overhead arc at frame 4, and the arc hits the ground at **frame 5** (the first frame whose bounds go below the feet).
- A preview of key frames with the feet line and x = 125 line drawn on is at `e:\Demo\.agents\tasks\preview\contact.png`. It is outside `Assets/`, so Unity does not import it.
- `com.unity.2d.sprite` 1.0.0 is installed. Its editor assembly `Unity.2D.Sprite.Editor` has `autoReferenced: true`, so `UnityEditor.U2D.Sprites.SpriteDataProviderFactories` / `ISpriteEditorDataProvider` are usable from `Assets/Scripts/Editor` with no asmdef. Use these instead of the obsolete `TextureImporter.spritesheet`.
- URP's `Sprite-Unlit-Default.shader` (Library/PackageCache/com.unity.render-pipelines.universal@66e99ffa09c7/Shaders/2D/) is 2.5 KB and handles flipX via `UnityFlipSprite(..., unity_SpriteProps.xy)`. A copy of it with a flash term keeps flipX and instancing working.

## Design decisions

1. **PPU = 540/7/2 ≈ 38.5714 (`const float PPU = 1080f / (2f * 7f) / 2f`).** The camera is orthographic size 7, so 1080 px of screen height covers 14 units (77.14 px/unit). At this PPU every texel is exactly 2x2 screen pixels at 1080p, which avoids uneven texel widths. The Idle silhouette comes out 103/38.57 = **2.67 units** tall (target 2.5-3). Transform scale stays 1 everywhere on the sprite. An integer PPU such as 36 would give 2.14 screen px per texel, which makes texel widths alternate.
2. **Pivot = pixel (125, 83) of each 250x250 cell, normalized (0.5, 0.332), custom alignment, the same for all sheets.** The editor setup script measures it from Idle.png on every run: `feetY` = the bottom-most opaque row across all Idle frames, as a bottom-up pixel count; `pivotX` = the rounded mean, over Idle frames, of the opaque x-span midpoint in the bottom 12 opaque rows. It logs the values and warns if they differ from the expected (125, 83). Because the values are whole pixels, the pivot is pixel-aligned.
3. **Import settings live in two editor scripts.** `BossSpritePostprocessor` (an AssetPostprocessor, `OnPreprocessTexture` for `Assets/Art/Boss/*.png`) enforces Sprite, Multiple, PPU, Point, Uncompressed, no mipmaps, Clamp and alphaIsTransparency on every import. `BossSpriteSetup` does the slicing, measures the pivot, and writes clips, controller and material, because the postprocessor cannot read pixels before import. The slice rects persist in the `.meta` files. The builder calls `BossSpriteSetup.EnsureAll()`, so `Tools/Build Boss Arena` alone reproduces everything.
4. **Sprite names: `<Clip>_<i>` with `Take hit.png` → `TakeHit_0..2`.** The other sheets use their file names (`Idle_0..7`, `Run_0..7`, `Jump_0..1`, `Fall_0..1`, `Attack1_0..7`, `Attack2_0..7`, `Death_0..6`). On re-slice, existing `SpriteRect.spriteID`s are reused by name so clip references stay valid.
5. **The Animator is driven only by `Animator.Play(hash, 0, 0f)` from BossController. The controller has no parameters and no transitions.** BossController's coroutines already own all timing, and blending between sprite clips does nothing visible, so Play gives frame-exact sync. States: Idle (default), Run, Jump, Fall, Attack1, Attack2, TakeHit, Death. Animator `updateMode = Normal`, so hit-stop (timeScale 0) freezes the sprite too. `cullingMode = AlwaysAnimate`.
6. **White flash uses a custom shader `Demo/SpriteFlash`, a copy of URP Sprite-Unlit-Default plus `_FlashColor` and `_FlashAmount`.** The fragment does `c.rgb = lerp(c.rgb, _FlashColor.rgb, _FlashAmount)` and keeps alpha. A color tint can't make the dark-purple art go white because tint multiplies. Unlit matches the current look because the only light is a white Global Light 2D at intensity 1. BossController uses `bodyRenderer.material` (one instance, one boss) and sets `_FlashAmount` to 0 or 1. Phase-2 tint changes from (1, 0.15, 0.2) to **(1, 0.72, 0.78)**: the old red multiply would blacken the purples. Document this change.
7. **Facing: `SpriteRenderer.flipX = sign < 0`, plus an `Anchors` child of Body with `localScale.x = sign`** that holds the hurtbox and the 4 weak points. The sprite faces right, so sign +1 means right. The animated renderer keeps scale +1, and one transform mirrors every attachment. Negative scale is fine for CircleCollider2D/CapsuleCollider2D and the symmetric weak-point sprites. Sign changes only when `|dir.x| > 0.1`, so a player straight above or below doesn't cause flicker.
8. **Hierarchy.** Root `Boss` stays at the feet with its SortingGroup, so the custom-Y sort is unchanged. `Body` moves to local (0,0,0) because the sprite pivot is already at the feet. The slam hop and wind-up jitter still move Body, so the sprite, weak points and hurtbox follow.
9. **Colliders, sized to the sprite at PPU 38.57.** Root solid `CircleCollider2D`: radius 1.1 → **0.5**, offset **(0, 0.2)**, which covers the robe footprint. The hurtbox changes from Body `CircleCollider2D` r 1.25 to an `Anchors` trigger `CapsuleCollider2D`, Vertical, size **(1.1, 1.7)**, offset **(0.08, 0.85)**. It covers x -0.47..0.63 and y 0..1.7: robe, hood, staff hand and orb. `contactRadius` (charge damage) stays 1.2, unchanged as gameplay. `passThroughWhileDodging` still uses the root CircleCollider2D.
10. **Weak points are defined in sprite pixels and converted by the builder**: `local = ((px + 0.5 - pivotX) / PPU, (249.5 - py - pivotY) / PPU)`, with py top-down. Values:

    | # | Old (Body local) | Part | Pixel (x,y top-down) | New Anchors local |
    |---|---|---|---|---|
    | 0 | (-0.7, 0.3) | back elbow | (115,132) | (-0.25, 0.89) |
    | 1 | (0.7, 0.3) | staff hand | (143,132) | (0.48, 0.89) |
    | 2 | (0, -0.4) | gold belt | (125,148) | (0.01, 0.48) |
    | 3 | (0, 0.9) | flame orb core | (145,111) | (0.53, 1.44) |

    The points are only 0.5-0.75 units apart, so the visuals shrink: core 0.45 → **0.32**, ring 0.95 → **0.7**, collider radius 0.35 → **0.3**. PlayerStrike's tip radius (0.45) still overlaps easily. `WeakPoint.Update` hard-codes `0.95f * pulse`, so it must read a base scale captured in Awake. Offsets are fitted to Idle frames; during attacks the art moves under them, which is acceptable because exposure mostly happens in Idle/Recover. Document this.
11. **Other world-space numbers**: Shadow (2.9, 1.0) → **(1.6, 0.5)**. Observation marks y 3.1 → **3.0** (flame top is at 2.67). Phase/death ring FX origin `rb.position + up*1.3` → **up*0.9**. Remove the placeholder Eye, ShoulderL and ShoulderR. Leave the `eye` field unassigned; `Face()` already null-checks it.
12. **Placeholder fallback.** If `EnsureAll()` returns no Idle sprite (sheets missing), the builder logs a warning and builds the old circle body. Keep the old code in a `BuildPlaceholderBody` helper. This is trivial, so it is included.

## Animation mapping and BossController hook points

Clip fps: Idle 10, Run 12, Jump 10, Fall 10, Attack1 10, Attack2 10, TakeHit 12, Death 8. Each clip has n+1 keys; the extra key repeats the last sprite at time n/fps, so the last frame gets its full duration and `normalizedTime >= 1` means the clip has really finished. Loop clips (`loopTime = true`): Idle, Run. All others: `loopTime = false`; the Animator holds the last frame.

| Boss moment (code location) | Clip | Notes |
|---|---|---|
| `Brain()` Intro, before `WaitForSeconds(introTime)` | Idle | `PlayLoop(Idle)` |
| `Brain()` Idle while-loop, each frame | Run if `desiredVelocity != 0`, else Idle | `Locomotion(moving)`. Switch only when the current clip is a loop or a finished one-shot. |
| `Charge()` after `Face(dir)`, before `Windup(s.chargeTelegraph)` | Jump | `PlayOnce(Jump, returnToIdle:false)`: 0.2 s, then holds the lean pose for the rest of the 0.8/0.55 s telegraph |
| `Charge()` at `State = Execute` | Run, `animator.speed = chargeAnimSpeed` (2.0 → 24 fps) | Faces the dash direction (already set by `Face(dir)`) |
| `Charge()` after `StopCharge()` | Fall | `PlayOnce(Fall, true)`: 0.2 s brake/skid pose, then auto Idle. Fills the 0.25 s combo gap. |
| `Burst()` telegraph (0.7 s both phases) | Idle → Attack1 | Split `Windup(T)` into `Windup(T - lead)`, `PlayOnce(Attack1, true)`, `Windup(lead)` with `lead = Mathf.Min(T, burstReleaseFrame / attackClipFps)` = 0.3 s. Frame 3 (flame released) starts exactly when the projectiles spawn. Total telegraph time is unchanged. |
| `Slam()` start | Jump | `PlayOnce(Jump, false)`: rise of the body hop |
| `Slam()` hop loop, first frame where `t >= T - lead` (`lead = slamImpactFrame / attackClipFps` = 0.5 s, clamped to T) | Attack2 | `PlayOnce(Attack2, true)`. Frame 5 (impact) starts when the telegraph resolves and `tele.OnHit` fires. P1: Jump 0.5 s, then Attack2 from the hop peak. P2 (T = 0.7): Jump 0.2 s, Attack2 0.5 s. |
| `PhaseTransition()` | TakeHit, replayed at t = 0, 0.4, 0.8 | Flash flicker via `_FlashAmount` (replaces the color flicker). At the end, `PlayLoop(Idle)` and baseColor = (1, 0.72, 0.78). |
| `HandleDamaged(amount)` with `amount >= 5` (weak-point shatter = 15) and State ∈ {Intro, Idle, Recover} | TakeHit | `PlayOnce(TakeHit, true)`. During Telegraph/Execute only the white flash plays, so attack animations stay in sync with their hits. Token hits (0.25) flash only. |
| `HandleDied()` after `Halt()` | Death | `PlayOnce(Death, false)` holds frame 6 (lying down). Set `_FlashAmount = 0` and color = baseColor. `DeathFade` no longer fades `bodyRenderer`; it fades only the other child renderers (shadow, marks), then disables colliders as now. GameManager → Won → the victory panel shows, unchanged. |
| `HandleGameState(Lost)` | Idle | `PlayLoop(Idle)` |
| `Recover` | (none) | The auto-return rule below plays Idle when the previous one-shot ends |

Fall is used as the charge brake rather than the slam descent: the slam has only 0.5/0.2 s of rise before Attack2 must start for the impact frame to line up, so there is no room for Fall. Document this split.

**Auto-return rule (in `Update`):** if the last `PlayOnce` had `returnToIdle = true`, State is not Dead or Telegraph, and `animator.GetCurrentAnimatorStateInfo(0)` has `shortNameHash == currentHash && normalizedTime >= 1`, then call `PlayLoop(Idle)`.

**No timing or balance values change.** All telegraph, idle and recover durations stay the same. The weak-point radius goes 0.35 → 0.3 and the root collider radius 1.1 → 0.5; both are needed to fit the art and are documented.

## Implementation Plan

- [ ] 1. Create the flash shader as a copy of URP `Sprite-Unlit-Default.shader`. Name it `Shader "Demo/SpriteFlash"`. Add `_FlashColor ("Flash Color", Color) = (1,1,1,1)` and `_FlashAmount ("Flash Amount", Range(0,1)) = 0` to Properties and to the `UnityPerMaterial` CBUFFER next to `_Color`. Replace the fragment with `half4 c = CommonUnlitFragment(input, input.color); c.rgb = lerp(c.rgb, _FlashColor.rgb, _FlashAmount); return c;`. Keep the vertex code (`UnityFlipSprite`, instancing, `SKINNED_SPRITE`) as is.
      Files: Assets/Art/Boss/Shaders/SpriteFlash.shader
      Verify: MCP `refresh_unity` (normal, not forced), wait until `EditorApplication.isCompiling` is false, then `read_console` (error, warning) shows no shader errors. `execute_code`: `Shader.Find("Demo/SpriteFlash") != null` and `!ShaderUtil.ShaderHasError(shader)`.

- [ ] 2. Create the import pipeline editor scripts.
      `BossSpritePostprocessor : AssetPostprocessor` with `OnPreprocessTexture`. For `assetPath` starting with `Assets/Art/Boss/` and ending in `.png`, set textureType Sprite, spriteImportMode Multiple, spritePixelsPerUnit `BossSpriteSetup.PPU`, filterMode Point, textureCompression Uncompressed, mipmapEnabled false, wrapMode Clamp, alphaIsTransparency true. Do not touch slicing.
      `BossSpriteSetup` (static, `#if UNITY_EDITOR`) defines:
      - Constants: `SheetDir = "Assets/Art/Boss"`, `AnimDir = "Assets/Art/Boss/Animations"`, `Cell = 250`, `PPU = 1080f/14f/2f`, `MaterialPath = "Assets/Art/Boss/BossSprite.mat"`, `ControllerPath = AnimDir + "/Boss.controller"`.
      - A sheet table with (file, clipName, fps, loop): `Idle.png/Idle/10/loop`, `Run.png/Run/12/loop`, `Jump.png/Jump/10`, `Fall.png/Fall/10`, `Attack1.png/Attack1/10`, `Attack2.png/Attack2/10`, `Take hit.png/TakeHit/12`, `Death.png/Death/8`.
      - `WeakPointPixels` = the 4 pixel coords from decision 10.
      - `public static Vector2Int MeasurePivot()`: `File.ReadAllBytes` + `ImageConversion.LoadImage` into a temporary readable Texture2D, measured as in decision 2. Destroy the temp texture afterwards. Warn if the result is not (125, 83).
      - `public static Vector2 PixelToLocal(Vector2 px, Vector2Int pivot)`, the formula from decision 10.
      - `public static BossSpriteAssets EnsureAll()` returns `{ Sprite idleFirst; RuntimeAnimatorController controller; Material material; Vector2Int pivot; }`. For each sheet: (a) get the frame count as `texture width / 250`, read from the importer or the source PNG size; (b) through `SpriteDataProviderFactories` → `GetSpriteEditorDataProviderFromObject(importer)` → `InitSpriteEditorDataProvider()`, build SpriteRects named `<clip>_<i>` with `rect (i*250, 0, 250, 250)`, `alignment = SpriteAlignment.Custom`, `pivot = pivot / 250f`, reusing existing spriteIDs by name; (c) only if rects, pivot or importer settings differ, `SetSpriteRects`, `Apply()`, `importer.SaveAndReimport()`; (d) load the sprites with `AssetDatabase.LoadAllAssetsAtPath`, filter to `Sprite`, sort by the numeric suffix; (e) create or update the `.anim` in AnimDir. If the clip exists, load it and clear its curves so the GUID stays the same. Set `frameRate = fps`. Add an `ObjectReferenceKeyframe` curve on `EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite")` with n+1 keys (the last key repeats sprite n-1 at n/fps). Set `loopTime` via `AnimationUtility.Get/SetAnimationClipSettings`.
      Also create or update `Boss.controller`: if it exists, remove all states from layer 0, then `AddMotion` each clip under its clip name, set Idle as the default state, with no parameters or transitions. Create or update `BossSprite.mat` with shader `Demo/SpriteFlash`. Finish with `AssetDatabase.SaveAssets()`.
      Add `[MenuItem("Tools/Boss Sprites/Rebuild Import and Animations")]` that calls EnsureAll and logs a summary: pivot, PPU, sprites per sheet, clip lengths.
      Files: Assets/Scripts/Editor/BossSpritePostprocessor.cs, Assets/Scripts/Editor/BossSpriteSetup.cs
      Verify: `refresh_unity`, wait for compile, `read_console` shows 0 errors and no obsolete-API warnings from these files. `execute_menu_item "Tools/Boss Sprites/Rebuild Import and Animations"`. The log shows pivot (125, 83), PPU 38.571 and sprite counts 8/8/7/2/8/2/8/3. `execute_code` confirms that `Idle_0` exists, `sprite.bounds.size.y` = 250/PPU ≈ 6.48, `sprite.pivot` = (125, 83), `texture.filterMode == Point`, `mipmapCount == 1`, Idle/Run clips loop and the others don't, Attack1 length = 0.8 s, and the controller has 8 states with default Idle. Run the menu a second time: the log shows nothing was reimported (idempotent).

- [ ] 3. Make `WeakPoint` keep its ring's authored scale. Capture `ringBaseScale = ring.transform.localScale.x` in Awake and use `ringBaseScale * pulse` in Update instead of `0.95f * pulse`.
      Files: Assets/Scripts/Boss/WeakPoint.cs
      Verify: `refresh_unity`, then `read_console` shows 0 errors.

- [ ] 4. Update `BossController` with the animation and facing hooks.
      - Add fields: `public Animator animator; public Transform flipRoot; public float chargeAnimSpeed = 2f; public int burstReleaseFrame = 3; public int slamImpactFrame = 5; public float attackClipFps = 10f; public Color phase2Tint = new Color(1f, 0.72f, 0.78f, 1f);`.
      - Add static `Animator.StringToHash` ids for the 8 state names and `Shader.PropertyToID("_FlashAmount")`.
      - Add private helpers: `PlayLoop(int hash, float speed = 1f)`, `PlayOnce(int hash, bool returnToIdle)` (both set `animator.speed`, call `animator.Play(hash, 0, 0f)`, and record `currentHash` and the return flag; `PlayLoop` skips the call if that loop is already playing), `Locomotion(bool moving)`, `SetFlash(bool on)` (sets the float on the material instance if it has the property, otherwise falls back to setting color to white), and `ApplyFacing(int sign)`.
      - Awake: if `animator` is null, get it from `bodyRenderer`. Take `flashMat = bodyRenderer.material`. Set `baseColor = Color.white`.
      - `Face()`: keep the existing body. Add the sign update with the 0.1 dead zone, then `ApplyFacing`, which sets `bodyRenderer.flipX = sign < 0` and `flipRoot.localScale = new Vector3(sign, 1, 1)`.
      - Wire every hook in the mapping table. `Update` replaces the color flash with `SetFlash(Time.time < flashUntil)` plus `bodyRenderer.color = baseColor`, still skipped in PhaseTransition and Dead, and applies the auto-return rule.
      - Change the `1.3f` FX offsets to `0.9f`. In `DeathFade`, skip `bodyRenderer` in the fade loop.
      - Every helper must null-check `animator` so the placeholder fallback still runs.
      - Do not change any timing value or the order of `yield`s apart from the `Burst` windup split.
      Files: Assets/Scripts/Boss/BossController.cs
      Verify: `refresh_unity`, wait for compile, `read_console` shows 0 errors and 0 warnings from BossController.

- [ ] 5. Update `BossArenaBuilder.BuildBoss` and `Build`.
      - At the top of `Build()`, after `LoadOrCreateSprites()`, call `var art = BossSpriteSetup.EnsureAll();`.
      - Root collider: radius 0.5, offset (0, 0.2). Shadow scale (1.6, 0.5).
      - `Body` at local (0,0,0) with child `Sprite`: SpriteRenderer with sprite `art.idleFirst`, sharedMaterial `art.material`, sortingOrder 0, color white; Animator with controller `art.controller`, `cullingMode = AlwaysAnimate`, `updateMode = Normal`, `applyRootMotion = false`.
      - `Body/Anchors` at (0,0) with a trigger `CapsuleCollider2D` (Vertical, size (1.1, 1.7), offset (0.08, 0.85)) and the 4 `WeakPoint_i` children at `BossSpriteSetup.PixelToLocal(WeakPointPixels[i], art.pivot)`. Each weak point gets core 0.32, ring 0.7, collider radius 0.3, with the same order 20/21 and the same disabled-at-start wiring.
      - Marks at local y 3.0.
      - `ctrl.bodyRenderer = sprite SR; ctrl.body = Body; ctrl.animator = animator; ctrl.flipRoot = Anchors;` and no eye.
      - If `art.idleFirst == null`: `Debug.LogWarning` and call `BuildPlaceholderBody(...)`, which holds the current circle/shoulder/eye code with old offsets and parents the weak points directly to Body.
      - Update the comments that mention "1.3 above the feet". Leave all other builder code alone.
      Files: Assets/Scripts/Editor/BossArenaBuilder.cs
      Verify: `refresh_unity`, wait for compile, `read_console` shows 0 errors. Make sure play mode is off (`manage_editor` get state), then `execute_menu_item "Tools/Build Boss Arena"`. The log shows "Built Assets/Scenes/BossArena.unity" and there are no exceptions. Then `execute_code` on the scene checks:
      - `Boss/Body/Sprite` has a SpriteRenderer (sprite Idle_0, material shader Demo/SpriteFlash) and an Animator (controller Boss).
      - `Boss/Body/Anchors` has 4 WeakPoints, and each world position lies inside the sprite renderer's bounds and inside the CapsuleCollider2D (`collider.OverlapPoint`).
      - `sprite bounds.min.y` relative to the boss root is about -2.15 (the 83 px of empty cell below the feet), and the opaque feet line sits at the root y (3.0).
      - `BossController.animator`/`flipRoot` are assigned.

- [ ] 6. Edit-mode visual check. Use `manage_scene` screenshot from Main Camera, plus a positioned capture centred on the boss at (0, 4) with orthographic size about 3 so the art is large. Look at the screenshots and confirm: pixels are crisp (no blur, square texels), the figure is about 2.7 units tall (about 1/5 of the 14-unit view height), feet on the shadow and ground, weak-point positions on the elbow, staff hand, belt and orb. Turn on the 4 weak-point Core renderers temporarily with `execute_code` (don't save the scene), take the screenshot, then reload the scene without saving. Repeat with `flipX = true` and Anchors scale x -1 to confirm the points mirror onto the flipped art. If a point sits on transparent pixels, adjust `WeakPointPixels` in BossSpriteSetup, rebuild, and re-check.
      Files: (adjust Assets/Scripts/Editor/BossSpriteSetup.cs pixel coords only if needed)
      Verify: Screenshots saved under `Temp/Screenshots/` and inspected. After reloading, the scene is not dirty.

- [ ] 7. Play-mode check. Do not force a recompile right before this step. Do a normal `refresh_unity` and poll `execute_code` `EditorApplication.isCompiling` until it is false. Then `manage_editor play`, wait about 2 s, and confirm `EditorApplication.isPlaying` is true.
      If play mode holds:
      - Sample the Animator state every 0.5 s for about 8 s via `execute_code`. Use `animator.GetCurrentAnimatorStateInfo(0).shortNameHash`, compared against `Animator.StringToHash` of the 8 names. Record the sequence; expect Idle/Run, then Jump/Attack1/Attack2 matching `BossController.State`.
      - Force a shatter with `boss.GetComponent<BossHealth>().TakeDamage(15)` while State is Idle or Recover, and check that TakeHit plays.
      - Force phase 2 with damage to ≤ 50 and check that TakeHit repeats with no exceptions.
      - Kill the boss with `TakeDamage(999)` and check that Death holds frame `Death_6` (`spriteRenderer.sprite.name`) and that the HUD EndPanel is active with "VICTORY".
      - Take a Game-view screenshot, run `read_console` for errors and exceptions (expect 0), then `manage_editor stop`.
      If play mode bounces back to edit mode (Editor.log "Reloading assemblies after forced synchronous recompile" → `Temp/__Backupscenes`), try once more after a 5 s idle. If it still bounces, record runtime as unverified. Do not change project settings.
      Files: (fixes only, wherever needed)
      Verify: Console shows 0 runtime exceptions. The state sequence and screenshots are recorded.

- [ ] 8. Write `e:\Demo\.agents\tasks\verification-sprites.md` covering:
      - Files created and changed: SpriteFlash.shader, BossSprite.mat, BossSpritePostprocessor.cs, BossSpriteSetup.cs, the 8 `.anim` files and Boss.controller in Assets/Art/Boss/Animations, the PNG `.meta` files, WeakPoint.cs, BossController.cs, BossArenaBuilder.cs, the regenerated BossArena.unity.
      - Chosen PPU (38.5714, and why) and the pivot (125, 83) with how it was measured.
      - The full animation mapping table, including the Fall-as-charge-brake split and the frame-sync constants (burst release frame 3 → 0.3 s lead, slam impact frame 5 → 0.5 s lead). State that the user has not confirmed this mapping.
      - Changed values: root collider 1.1 → 0.5, hurtbox circle → capsule, weak-point offsets / visual sizes / radius 0.35 → 0.3, phase-2 tint, shadow and marks, FX offset, death no longer fades the boss sprite, unlit flash shader (2D lights other than the global light won't affect the boss). Note that no attack timings changed.
      - What was verified, with screenshot paths and the console counts.
      - What is unverified (play-mode items if they bounced; keyboard feel).
      Files: .agents/tasks/verification-sprites.md
      Verify: The file exists and every section above is filled in with concrete values, not placeholders.
