# Water ripple sprite checks in Sakura Falls (play mode): animated frames advance and return to the pool, idle rate,
# bounded pool over a 30 s lake walk, nothing on grass, waterfall-base ripples use the sheet, reflection, caustics
# toggle, and screenshots (JPEG 1280x720, e:/Demo/Temp/Screenshots/ripples_*.jpg). Log: e:/Demo/Temp/mcp_log_ripples.txt
param([switch]$ShotsOnly)
. e:/Demo/.agents/tools/art_common.ps1
$L = 'e:/Demo/Temp/mcp_log_ripples.txt'
New-Item -ItemType Directory -Force e:/Demo/Temp/Screenshots | Out-Null
function Playing { McpCall 'execute_code' @{ action = 'execute'; code = 'return UnityEditor.EditorApplication.isPlaying + "|" + UnityEngine.Time.frameCount;' } }
function StartPlay([string]$scenePath) {
    WaitReady
    Code ('open ' + $scenePath) ('if (UnityEditor.EditorApplication.isPlaying) return "already playing"; var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("' + $scenePath + '"); return s.path + " dirty=" + s.isDirty;') | Out-Null
    McpCall 'manage_editor' @{ action = 'play' } | Out-Null
    $stable = 0
    for ($i = 0; $i -lt 30 -and $stable -lt 3; $i++) { Start-Sleep -Milliseconds 500; if ((Playing) -match 'True\|') { $stable++ } else { $stable = 0 } }
    return $stable -ge 3
}
$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var pc = p.GetComponent<PlayerController>(); var ih = p.GetComponent<PlayerInputHandler>(); var ww = p.GetComponent<WaterWalker>(); var pool = WaterFxPool.Instance; System.Func<float, float, UnityEngine.Vector2> W = (px, py) => SakuraLayout.PixelToWorld(px, py); System.Action<UnityEngine.Vector2> SetMove = (m) => { ih.enabled = false; typeof(PlayerInputHandler).GetProperty("Move").SetValue(ih, m, null); }; '
# Active ripple renderers: "name@x,y" of their sprites; RIP returns a compact summary.
$RIP = 'var sb = new System.Text.StringBuilder(); int act = 0, anim = 0; foreach (UnityEngine.Transform c in pool.transform) { if (!c.gameObject.activeSelf || c.name != "Ripple") continue; act++; var s = c.GetComponent<UnityEngine.SpriteRenderer>(); if (s.sprite != null && s.sprite.name.StartsWith("water-surface-ripples")) anim++; if (act <= 6) sb.Append(s.sprite.name.Replace("water-surface-ripples_", "f") + "@" + ((UnityEngine.Vector2)c.position).ToString("F1") + " a=" + s.color.a.ToString("0.00") + " s=" + c.localScale.x.ToString("0.00") + "; "); } string R = "active=" + act + " animated=" + anim + " | " + sb; '
function TP([string]$x, [string]$y) { return 'var tp = W(' + $x + 'f, ' + $y + 'f); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; ' }
function CamShot([string]$file, [string]$x, [string]$y, [string]$size) {
    return ' var sgo = new UnityEngine.GameObject("TempShotCamera"); var scam = sgo.AddComponent<UnityEngine.Camera>(); sgo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); scam.orthographic = true; scam.orthographicSize = ' + $size + 'f; scam.transform.position = new UnityEngine.Vector3(' + $x + ', ' + $y + ', -10f); scam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; scam.backgroundColor = UnityEngine.Color.black; var srt = new UnityEngine.RenderTexture(1280, 720, 24); scam.targetTexture = srt; scam.Render(); var sprev = UnityEngine.RenderTexture.active; UnityEngine.RenderTexture.active = srt; var stex = new UnityEngine.Texture2D(1280, 720, UnityEngine.TextureFormat.RGB24, false); stex.ReadPixels(new UnityEngine.Rect(0, 0, 1280, 720), 0, 0); stex.Apply(); UnityEngine.RenderTexture.active = sprev; System.IO.File.WriteAllBytes("e:/Demo/Temp/Screenshots/' + $file + '", stex.EncodeToJPG(85)); scam.targetTexture = null; UnityEngine.Object.DestroyImmediate(stex); UnityEngine.Object.DestroyImmediate(sgo); srt.Release(); UnityEngine.Object.DestroyImmediate(srt); '
}

Log ('==== ripples play run ' + (Get-Date -Format 's')) | Out-Null
McpCall 'read_console' @{ action = 'clear' } | Out-Null
if (-not (StartPlay 'Assets/Scenes/SakuraFalls.unity')) { Log 'PLAY FAILED - play checks unverified' | Out-Null; return }
Start-Sleep -Seconds 3
Console 'after 3 s' | Out-Null
Code '(0) setup' ($P + 'var sl = UnityEngine.Object.FindFirstObjectByType<SceneLighting>(); return "frames=" + pool.rippleFrames.Length + " ms=" + pool.rippleFrameMs + " animLen=" + pool.RippleAnimLength + " cap=" + pool.RippleCapacity + " total=" + pool.TotalInstantiated + " global=" + (sl.globalLight != null ? sl.globalLight.intensity + " " + sl.globalLight.color : "none") + " caustics=" + sl.causticsEnabled + "/" + (sl.caustics != null ? sl.caustics.Length : 0);') | Out-Null

if (-not $ShotsOnly) {
    # (1) Standing on the lake (away from the waterfall emitter): frames advance and instances return to the pool.
    Code '(1) tp lake' ($P + 'SetMove(UnityEngine.Vector2.zero); ' + (TP '520' '560') + 'return "pos=" + p.transform.position;') | Out-Null
    for ($k = 0; $k -lt 8; $k++) { Start-Sleep -Milliseconds 300; Code ('(1) idle t=' + (0.3 * ($k + 1))) ($P + $RIP + 'return "onWater=" + ww.OnWater + " " + R;') | Out-Null }
    # (2) Idle spawn rate: count spawn events over 9 s by watching for newly activated f00/f01 ripples near the player.
    Code '(2) idle count start' ('UnityEditor.SessionState.SetInt("rp_n", 0); UnityEditor.SessionState.SetFloat("rp_t0", UnityEngine.Time.time); return "ok";') | Out-Null
    $seen = 0
    for ($k = 0; $k -lt 45; $k++) {
        $r = McpCall 'execute_code' @{ action = 'execute'; code = ($P + 'int n = 0; foreach (UnityEngine.Transform c in pool.transform) { if (!c.gameObject.activeSelf || c.name != "Ripple") continue; if (((UnityEngine.Vector2)c.position - (UnityEngine.Vector2)p.transform.position).magnitude > 0.3f) continue; var s = c.GetComponent<UnityEngine.SpriteRenderer>().sprite.name; if (s.EndsWith("_00") || s.EndsWith("_01") || s.EndsWith("_02")) n++; } return "young=" + n;') }
        if ($r -match 'young=([1-9])') { $seen++ }
        Start-Sleep -Milliseconds 200
    }
    Log ("(2) idle: polls (200 ms) with a young ripple at the feet: $seen / 45 (0.9 s interval, frames 0-2 = 225 ms -> expect ~10-14)") | Out-Null

    # (3) 30 s lake walk (circle r 3.5 u round the lake centre) with a dodge every ~3 s: pool bounded.
    Code '(3) start' ($P + (TP '700' '282') + 'UnityEditor.SessionState.SetInt("rp_maxR", 0); UnityEditor.SessionState.SetInt("rp_maxA", 0); return "total=" + pool.TotalInstantiated + " children=" + pool.transform.childCount;') | Out-Null
    $sw = [Diagnostics.Stopwatch]::StartNew(); $n = 0
    while ($sw.Elapsed.TotalSeconds -lt 30) {
        $dodge = if ($n % 12 -eq 11) { 'typeof(PlayerController).GetMethod("TryDodge", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(pc, null); ' } else { '' }
        McpCall 'execute_code' @{ action = 'execute'; code = ($P + 'var c = W(700f, 450f); var d = (UnityEngine.Vector2)p.transform.position - c; var tan = new UnityEngine.Vector2(-d.y, d.x).normalized; var radial = -d.normalized * UnityEngine.Mathf.Clamp((d.magnitude - 3.5f) * 0.8f, -0.8f, 0.8f); SetMove((tan + radial).normalized); ' + $dodge + 'if (pool.ActiveRipples > UnityEditor.SessionState.GetInt("rp_maxR", 0)) UnityEditor.SessionState.SetInt("rp_maxR", pool.ActiveRipples); return "ok";') } | Out-Null
        $n++
        Start-Sleep -Milliseconds 250
    }
    Code '(3) result' ($P + $RIP + 'SetMove(UnityEngine.Vector2.zero); int maxR = UnityEditor.SessionState.GetInt("rp_maxR", 0); int sum = pool.RippleCapacity + pool.DropletCapacity; bool pass = maxR <= pool.RippleCapacity && pool.TotalInstantiated == sum && pool.transform.childCount == sum && maxR > 0; return (pass ? "PASS" : "FAIL") + " maxActiveRipples=" + maxR + "/" + pool.RippleCapacity + " total=" + pool.TotalInstantiated + " children=" + pool.transform.childCount + " expected=" + sum + " now " + R;') | Out-Null

    # (4) Grass: no ripples at the feet after the old ones expire.
    Code '(4) tp grass' ($P + 'SetMove(UnityEngine.Vector2.zero); ' + (TP '650' '860') + 'return "pos=" + p.transform.position;') | Out-Null
    Start-Sleep -Milliseconds 1600
    Code '(4) walk grass' ($P + 'SetMove(UnityEngine.Vector2.right); return "onWater=" + ww.OnWater;') | Out-Null
    Start-Sleep -Milliseconds 1200
    Code '(4) grass result' ($P + 'SetMove(UnityEngine.Vector2.zero); int near = 0; foreach (UnityEngine.Transform c in pool.transform) if (c.gameObject.activeSelf && c.name == "Ripple" && ((UnityEngine.Vector2)c.position - (UnityEngine.Vector2)p.transform.position).magnitude < 3f) near++; return (near == 0 && !ww.OnWater ? "PASS" : "FAIL") + " onWater=" + ww.OnWater + " ripplesWithin3u=" + near + " pos=" + p.transform.position;') | Out-Null

    # (5) Waterfall base: emitter ripples use the sheet (player on grass, far away).
    Code '(5) waterfall' ($P + $RIP + 'var em = UnityEngine.Object.FindFirstObjectByType<WaterRippleEmitter>(); int nearEm = 0, animEm = 0; foreach (UnityEngine.Transform c in pool.transform) { if (!c.gameObject.activeSelf || c.name != "Ripple") continue; if (((UnityEngine.Vector2)c.position - (UnityEngine.Vector2)em.transform.position).magnitude > 1f) continue; nearEm++; if (c.GetComponent<UnityEngine.SpriteRenderer>().sprite.name.StartsWith("water-surface-ripples")) animEm++; } return (nearEm > 0 && animEm == nearEm ? "PASS" : "FAIL") + " emitterRipples=" + nearEm + " animated=" + animEm + " | " + R;') | Out-Null

    # (6) Reflection on water and the caustics toggle.
    Code '(6) tp lake' ($P + (TP '600' '450') + 'return "ok";') | Out-Null
    Start-Sleep -Milliseconds 500
    Code '(6) reflection' ($P + 'var refl = p.transform.Find("Reflection"); var sr = refl != null ? refl.GetComponentInChildren<UnityEngine.SpriteRenderer>() : null; bool pass = refl != null && refl.gameObject.activeSelf && sr != null && sr.enabled && sr.sprite != null && sr.color.a > 0.1f; return (pass ? "PASS" : "FAIL") + " reflActive=" + (refl != null && refl.gameObject.activeSelf) + " sprite=" + (sr != null && sr.sprite ? sr.sprite.name : "null") + " a=" + (sr != null ? sr.color.a.ToString("0.00") : "-");') | Out-Null
    Code '(6) caustics' ('var sl = UnityEngine.Object.FindFirstObjectByType<SceneLighting>(); sl.SetCaustics(false); int on1 = 0; foreach (var g in sl.caustics) if (g.activeSelf) on1++; sl.SetCaustics(true); int on2 = 0; foreach (var g in sl.caustics) if (g.activeSelf) on2++; return (on1 == 0 && on2 == sl.caustics.Length && on2 > 0 ? "PASS" : "FAIL") + " off->active=" + on1 + " on->active=" + on2 + "/" + sl.caustics.Length;') | Out-Null
}

# (x) Screenshots: standing on the lake (2.5 s idle), then walking.
Code '(x) tp idle' ($P + 'SetMove(UnityEngine.Vector2.zero); ' + (TP '520' '560') + 'return "ok";') | Out-Null
Start-Sleep -Milliseconds 2500
Code '(x) shot idle' ($P + $RIP + (CamShot 'ripples_lake_idle.jpg' 'p.transform.position.x' '(p.transform.position.y + 0.6f)' '2.6') + 'return "pos=" + p.transform.position + " " + R;') | Out-Null
Code '(x) move' ($P + (TP '450' '520') + 'SetMove(new UnityEngine.Vector2(1f, 0.15f).normalized); return "ok";') | Out-Null
Start-Sleep -Milliseconds 1600
Code '(x) shot move' ($P + $RIP + (CamShot 'ripples_lake_move.jpg' 'p.transform.position.x' '(p.transform.position.y + 0.6f)' '2.6') + 'return "pos=" + p.transform.position + " v=" + rb.linearVelocity.magnitude.ToString("0.00") + " " + R;') | Out-Null
Code '(x) stop' ($P + 'SetMove(UnityEngine.Vector2.zero); ih.enabled = true; return "ok";') | Out-Null
Code '(x) tp waterfall' ($P + (TP '900' '200') + 'return "ok";') | Out-Null
Start-Sleep -Milliseconds 1500
Code '(x) shot waterfall' ($P + (CamShot 'ripples_waterfall.jpg' 'W(835f, 140f).x' 'W(835f, 140f).y' '3') + 'return "ok";') | Out-Null

Console 'end of session' | Out-Null
Log ('stop: ' + (McpCall 'manage_editor' @{ action = 'stop' })) | Out-Null
Start-Sleep -Seconds 2
Console 'after stop' | Out-Null
Add-Type -AssemblyName System.Drawing
foreach ($f in Get-ChildItem e:/Demo/Temp/Screenshots/ripples_*.jpg) { $i = [System.Drawing.Image]::FromFile($f.FullName); Log ("image " + $f.Name + " " + $i.Width + "x" + $i.Height + " " + [math]::Round($f.Length / 1KB) + "KB") | Out-Null; $i.Dispose() }
Log 'END ripples play' | Out-Null
