# Sakura Falls edit-mode checks: compile, Tools/Build Sakura Falls, Build Settings order, art idempotency (second run
# changed=0), scene facts, collider overlay JPEGs and an edit-mode full-map screenshot (JPEG, 1600x900) into
# e:/Demo/Temp/Screenshots. Log: e:/Demo/Temp/mcp_log_sakura.txt
param([switch]$SkipBuild, [switch]$SkipShots)
. e:/Demo/.agents/tools/art_common.ps1
$L = 'e:/Demo/Temp/mcp_log_sakura.txt' # art_common's helpers read $L at call time
New-Item -ItemType Directory -Force e:/Demo/Temp/Screenshots | Out-Null

Log ('==== sakura editor run ' + (Get-Date -Format 's')) | Out-Null
Code 'state' 'return "playing=" + UnityEditor.EditorApplication.isPlaying;' | Out-Null
Compile | Out-Null

if (-not $SkipBuild) {
    McpCall 'read_console' @{ action = 'clear' } | Out-Null
    Log ('menu sakura: ' + (McpCall 'execute_menu_item' @{ menu_path = 'Tools/Build Sakura Falls' })) | Out-Null
    WaitReady
    Code 'sakura dirty' 'var s = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene(); return s.path + " dirty=" + s.isDirty;' | Out-Null
    Log ('builder log: ' + (McpCall 'read_console' @{ action = 'get'; types = @('log'); format = 'plain'; count = 10; filter_text = 'Built' })) | Out-Null
    Console 'after build (must be empty)' | Out-Null
    Code 'build settings' 'string s = ""; foreach (var e in UnityEditor.EditorBuildSettings.scenes) s += System.IO.Path.GetFileNameWithoutExtension(e.path) + (e.enabled ? "" : "(off)") + ","; s = s.TrimEnd(new[] { char.Parse(",") }); return "[" + s + "] PASS=" + (s == "Village,BossArena,SakuraFalls,SampleScene");' | Out-Null
    McpCall 'read_console' @{ action = 'clear' } | Out-Null
    Code 'art rerun' 'SakuraArtSetup.EnsureAll(); return "ok";' | Out-Null
    Log ('art rerun log (expect changed=0): ' + (McpCall 'read_console' @{ action = 'get'; types = @('log'); format = 'plain'; count = 5; filter_text = 'SakuraArtSetup' })) | Out-Null
    Code 'scene still clean' 'var s = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene(); return s.path + " dirty=" + s.isDirty;' | Out-Null
}

# Facts: colliders, water, occluders (sprite, ground, sort point), lights, particle systems, pool, walker wiring.
$facts = 'var sb = new System.Text.StringBuilder(); var bg = UnityEngine.GameObject.Find("Background").GetComponent<UnityEngine.SpriteRenderer>(); sb.Append("bg ppu=" + bg.sprite.pixelsPerUnit + " size=" + bg.bounds.size.x.ToString("0.000") + "x" + bg.bounds.size.y.ToString("0.000") + " filter=" + bg.sprite.texture.filterMode + " layer=" + bg.sortingLayerName + " order=" + bg.sortingOrder + " mat=" + bg.sharedMaterial.name + " | "); foreach (UnityEngine.Transform c in UnityEngine.GameObject.Find("Collision").GetComponentsInChildren<UnityEngine.Transform>()) { var e = c.GetComponent<UnityEngine.EdgeCollider2D>(); var p = c.GetComponent<UnityEngine.PolygonCollider2D>(); if (e != null) sb.Append(c.name + ":edge" + e.pointCount + " "); if (p != null) sb.Append(c.name + ":poly" + p.GetTotalPointCount() + " "); } var ws = UnityEngine.Object.FindFirstObjectByType<WaterSurface>(); sb.Append("| lake pts=" + ws.Lake.GetTotalPointCount() + " trigger=" + ws.Lake.isTrigger + " excluded=" + ws.excluded.Length + " | occ: "); foreach (UnityEngine.Transform o in UnityEngine.GameObject.Find("Occluders").transform) { var sr = o.GetComponent<UnityEngine.SpriteRenderer>(); sb.Append(o.name + "@" + ((UnityEngine.Vector2)o.position).ToString("0.00") + " " + sr.sprite.rect.width + "x" + sr.sprite.rect.height + " sort=" + sr.spriteSortPoint + " layer=" + sr.sortingLayerName + "; "); } var sl = UnityEngine.Object.FindFirstObjectByType<SceneLighting>(); sb.Append("| lights=" + sl.lights.Length + " shadowLights=" + sl.shadowLights.Length + " global=" + sl.litGlobalIntensity + " | ps: "); foreach (var ps in UnityEngine.Object.FindObjectsByType<UnityEngine.ParticleSystem>(UnityEngine.FindObjectsSortMode.None)) sb.Append(ps.name + " max=" + ps.main.maxParticles + " rate=" + ps.emission.rateOverTime.constant + " sheet=" + ps.textureSheetAnimation.spriteCount + "; "); var pool = UnityEngine.Object.FindFirstObjectByType<WaterFxPool>(); sb.Append("| pool ripple=" + (pool.rippleSprite != null ? pool.rippleSprite.name : "null") + " droplet=" + (pool.dropletSprite != null ? pool.dropletSprite.name : "null") + " mat=" + (pool.material != null ? pool.material.name : "null")); var ww = UnityEngine.Object.FindFirstObjectByType<WaterWalker>(); sb.Append(" | walker ctrl=" + (ww.controller != null) + " strike=" + (ww.strike != null) + " visual=" + (ww.visual != null) + " shadow=" + (ww.shadow != null) + " pool=" + (ww.pool != null) + " mult=" + ww.waterSpeedMultiplier); var se = UnityEngine.Object.FindFirstObjectByType<SceneEntry>(); var gm = UnityEngine.Object.FindFirstObjectByType<GameManager>(); sb.Append(" | title=" + se.mapTitle + " mode=" + gm.mode + " portals=" + UnityEngine.Object.FindObjectsByType<PortalInteractable>(UnityEngine.FindObjectsSortMode.None).Length + " spawns=" + UnityEngine.Object.FindObjectsByType<SpawnPoint>(UnityEngine.FindObjectsSortMode.None).Length + " npcs=" + UnityEngine.Object.FindObjectsByType<DialogueInteractable>(UnityEngine.FindObjectsSortMode.None).Length + " cam=" + UnityEngine.Object.FindFirstObjectByType<CameraFollow2D>().arenaBounds); return sb.ToString();'
Code 'open sakura' 'var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/SakuraFalls.unity"); return s.path + " dirty=" + s.isDirty;' | Out-Null
Code 'sakura facts' $facts | Out-Null

if (-not $SkipShots) {
    Code 'overlay' 'SakuraFallsBuilder.WriteColliderOverlay(); return "ok";' | Out-Null
    function Shot([string]$file, [float]$x, [float]$y, [float]$size) {
        Code 'pump' 'UnityEditor.EditorApplication.QueuePlayerLoopUpdate(); UnityEditor.SceneView.RepaintAll(); return "ok";' | Out-Null
        Start-Sleep -Milliseconds 1200
        $code = 'var prevAsync = UnityEditor.ShaderUtil.allowAsyncCompilation; UnityEditor.ShaderUtil.allowAsyncCompilation = false; var go = new UnityEngine.GameObject("TempShotCamera"); var cam = go.AddComponent<UnityEngine.Camera>(); go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); cam.orthographic = true; cam.orthographicSize = ' + $size + 'f; cam.transform.position = new UnityEngine.Vector3(' + $x + 'f, ' + $y + 'f, -10f); cam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; cam.backgroundColor = new UnityEngine.Color(0.05f, 0.05f, 0.07f, 1f); var rt = new UnityEngine.RenderTexture(1600, 900, 24); cam.targetTexture = rt; cam.Render(); cam.Render(); var prev = UnityEngine.RenderTexture.active; UnityEngine.RenderTexture.active = rt; var tex = new UnityEngine.Texture2D(1600, 900, UnityEngine.TextureFormat.RGB24, false); tex.ReadPixels(new UnityEngine.Rect(0, 0, 1600, 900), 0, 0); tex.Apply(); UnityEngine.RenderTexture.active = prev; System.IO.File.WriteAllBytes("e:/Demo/Temp/Screenshots/' + $file + '", tex.EncodeToJPG(85)); cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(go); rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEditor.ShaderUtil.allowAsyncCompilation = prevAsync; return "saved ' + $file + ' dirty=" + UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().isDirty;'
        Code ('shot ' + $file) $code | Out-Null
    }
    Shot 'sakura_full.jpg' 0 0 9.9
    Code 'reopen sakura' 'var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/SakuraFalls.unity"); return s.path + " dirty=" + s.isDirty;' | Out-Null
    Add-Type -AssemblyName System.Drawing
    foreach ($f in Get-ChildItem e:/Demo/Temp/Screenshots/sakura_*.jpg) { $i = [System.Drawing.Image]::FromFile($f.FullName); Log ("image " + $f.Name + " " + $i.Width + "x" + $i.Height + " " + [math]::Round($f.Length / 1KB) + "KB") | Out-Null; $i.Dispose() }
}
if (Test-Path e:/Demo/Assets/Screenshots) { Log 'Assets/Screenshots exists' | Out-Null } else { Log 'no Assets/Screenshots folder' | Out-Null }
Console 'end editor' | Out-Null
Log 'END sakura editor' | Out-Null
