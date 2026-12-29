# Boss Arena rain checks in play mode: rain on by default, covers the camera view (centre and a corner), keeps falling
# in the travel-menu pause, frame time, shots during the fight. Log: e:/Demo/Temp/mcp_log_ambient.txt
. e:/Demo/.agents/tools/ambient_common.ps1
Log ('==== ambient arena play ' + (Get-Date -Format 's')) | Out-Null
McpCall 'read_console' @{ action = 'clear' } | Out-Null
if (-not (StartPlay 'Assets/Scenes/BossArena.unity')) { Log 'PLAY FAILED (arena) - unverified' | Out-Null; return }
Start-Sleep -Seconds 3
$COV = 'var sl = SceneLighting.Instance; var cam = UnityEngine.Camera.main; float h = cam.orthographicSize * 2f, w = h * cam.aspect; var v = new UnityEngine.Rect(cam.transform.position.x - w / 2f, cam.transform.position.y - h / 2f, w, h); var cv = sl.rain.Coverage; bool cover = cv.Contains(v.min) && cv.Contains(v.max); '
Code '(r1) arena rain default' ($COV + 'var t = sl.rain.GetComponentInChildren<AmbientSpriteLoop>(); var tsr = t.GetComponent<UnityEngine.SpriteRenderer>(); bool pass = sl.rainEnabled && sl.rain.gameObject.activeInHierarchy && cover && sl.rain.transform.parent == cam.transform; return (pass ? "PASS" : "FAIL") + " tiles=" + sl.rain.TileCount + " coverage=" + cv + " view=" + v + " global=" + sl.globalLight.intensity.ToString("0.000") + " (lit " + sl.litGlobalIntensity + " x " + sl.rainGlobalMultiplier + ") lights=" + sl.lights.Length + " shadowLights=" + sl.shadowLights.Length + " tile layer=" + tsr.sortingLayerName + "/" + tsr.sortingOrder + " mat=" + tsr.sharedMaterial.shader.name + " color=" + tsr.color;') | Out-Null
Code '(r2) rain animates t0' ('var t = SceneLighting.Instance.rain.GetComponentInChildren<AmbientSpriteLoop>(); UnityEditor.SessionState.SetInt("amb_rf", t.CurrentFrame); return "frame=" + t.CurrentFrame;') | Out-Null
Start-Sleep -Milliseconds 300
Code '(r2) rain animates' ('var t = SceneLighting.Instance.rain.GetComponentInChildren<AmbientSpriteLoop>(); int f0 = UnityEditor.SessionState.GetInt("amb_rf", -1); return (t.CurrentFrame != f0 ? "PASS" : "FAIL") + " frame " + f0 + "->" + t.CurrentFrame;') | Out-Null
Code 'shot arena fight' ((MainCamShot 'ambient_arena_rain.jpg') + 'var b = UnityEngine.Object.FindFirstObjectByType<BossController>(); return "boss=" + (b != null ? b.name : "none") + " cam=" + UnityEngine.Camera.main.transform.position;') | Out-Null
# Camera in a corner: player to the south-west corner of the camera bounds, camera follows.
Code 'tp corner' ($P + 'var f = UnityEngine.Object.FindFirstObjectByType<CameraFollow2D>(); var b = f.arenaBounds; var tp = new UnityEngine.Vector2(b.xMin + 1.5f, b.yMin + 1.5f); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; return "bounds=" + b + " player=" + tp;') | Out-Null
Start-Sleep -Milliseconds 1500
Code '(r3) corner coverage' ($COV + 'return (cover ? "PASS" : "FAIL") + " coverage=" + cv + " view=" + v + " cam=" + cam.transform.position;') | Out-Null
Code 'shot arena corner' ((MainCamShot 'ambient_arena_rain_corner.jpg') + 'return "ok";') | Out-Null
Code 'tp back' ($P + 'var tp = new UnityEngine.Vector2(0f, -4f); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; return "ok";') | Out-Null
# Travel-menu pause.
Code '(t) open' ('var tm = TravelMenuUI.Instance; bool o = tm.OpenList(); var t = SceneLighting.Instance.rain.GetComponentInChildren<AmbientSpriteLoop>(); UnityEditor.SessionState.SetInt("amb_rf", t.CurrentFrame); return "open=" + o + " ts=" + UnityEngine.Time.timeScale + " frame=" + t.CurrentFrame;') | Out-Null
Start-Sleep -Milliseconds 500
Code '(t) paused' ('var tm = TravelMenuUI.Instance; var t = SceneLighting.Instance.rain.GetComponentInChildren<AmbientSpriteLoop>(); int f0 = UnityEditor.SessionState.GetInt("amb_rf", -1); bool pass = tm.IsOpen && UnityEngine.Time.timeScale == 0f && t.CurrentFrame != f0; string r = (pass ? "PASS" : "FAIL") + " isOpen=" + tm.IsOpen + " ts=" + UnityEngine.Time.timeScale + " rain frame " + f0 + "->" + t.CurrentFrame; tm.Close(); return r + " closed ts=" + UnityEngine.Time.timeScale;') | Out-Null
# Toggle check and frame time (rain on vs off).
$perfStart = 'UnityEditor.SessionState.SetFloat("amb_t0", UnityEngine.Time.realtimeSinceStartup); UnityEditor.SessionState.SetInt("amb_f0i", UnityEngine.Time.frameCount); '
$perfEnd = 'float dt = UnityEngine.Time.realtimeSinceStartup - UnityEditor.SessionState.GetFloat("amb_t0", 0f); int fr = UnityEngine.Time.frameCount - UnityEditor.SessionState.GetInt("amb_f0i", 0); '
Code '(perf) on start' ($perfStart + 'return "rain on";') | Out-Null
Start-Sleep -Seconds 3
Code '(perf) rain on' ($perfEnd + 'return "arena rain on: frames=" + fr + " avgMs=" + (dt * 1000f / UnityEngine.Mathf.Max(1, fr)).ToString("0.00");') | Out-Null
Code '(r4) SetRain(false)' ('var sl = SceneLighting.Instance; sl.SetRain(false); bool pass = !sl.rain.gameObject.activeSelf && UnityEngine.Mathf.Abs(sl.globalLight.intensity - sl.litGlobalIntensity) < 0.001f; ' + $perfStart + 'return (pass ? "PASS" : "FAIL") + " active=" + sl.rain.gameObject.activeSelf + " global=" + sl.globalLight.intensity.ToString("0.000");') | Out-Null
Start-Sleep -Seconds 3
Code '(perf) rain off' ($perfEnd + 'return "arena rain off: frames=" + fr + " avgMs=" + (dt * 1000f / UnityEngine.Mathf.Max(1, fr)).ToString("0.00");') | Out-Null
Code '(r5) SetRain(true)' ('var sl = SceneLighting.Instance; sl.SetRain(true); return ((sl.rain.gameObject.activeSelf && sl.rain.TileCount > 0) ? "PASS" : "FAIL") + " tiles=" + sl.rain.TileCount + " global=" + sl.globalLight.intensity.ToString("0.000");') | Out-Null
Code 'boss state' ('var b = UnityEngine.Object.FindFirstObjectByType<BossController>(); var gm = UnityEngine.Object.FindFirstObjectByType<GameManager>(); return "boss=" + (b != null) + " gm.mode=" + gm.mode;') | Out-Null
$c1 = McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 50 }
Log ('(x) arena console at end: ' + $c1 + ' -> ' + ($(if ($c1 -match 'Retrieved 0 log') { 'PASS' } else { 'CHECK' }))) | Out-Null
StopPlay
Log 'END ambient arena play' | Out-Null
