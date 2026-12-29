# Sakura Falls ambient checks in play mode: waterfall + caustics animate, rain off by default, SetRain(true/false),
# travel-menu pause, shots. Log: e:/Demo/Temp/mcp_log_ambient.txt
param([switch]$ShotsOnly)
. e:/Demo/.agents/tools/ambient_common.ps1
Log ('==== ambient sakura play ' + (Get-Date -Format 's')) | Out-Null
McpCall 'read_console' @{ action = 'clear' } | Out-Null
if (-not (StartPlay 'Assets/Scenes/SakuraFalls.unity')) { Log 'PLAY FAILED (sakura) - unverified' | Out-Null; return }
Start-Sleep -Seconds 3
$F = 'System.Func<string, AmbientSpriteLoop> LP = (n) => { var g = UnityEngine.GameObject.Find(n); return g != null ? g.GetComponent<AmbientSpriteLoop>() : null; }; '
# Waterfall close-up (player standing in the foam east of the column) and the lake with caustics, player on water.
Code 'tp waterfall' ($P + (TP '905' '200') + 'return "pos=" + p.transform.position;') | Out-Null
Start-Sleep -Milliseconds 1500
Code 'shot waterfall' ($P + (CamShot 'ambient_sakura_waterfall.jpg' 'W(828f, 120f).x' 'W(828f, 120f).y' '2.6') + 'return "ok";') | Out-Null
Code 'tp lake' ($P + (TP '640' '470') + 'return "pos=" + p.transform.position + " onWater=" + p.GetComponent<WaterWalker>().OnWater;') | Out-Null
Start-Sleep -Milliseconds 1500
Code 'shot lake' ($P + (CamShot 'ambient_sakura_lake.jpg' 'p.transform.position.x' '(p.transform.position.y + 0.5f)' '4.5') + 'return "onWater=" + p.GetComponent<WaterWalker>().OnWater;') | Out-Null
Code 'shot lake wide' ($P + (CamShot 'ambient_sakura_lake_wide.jpg' '0f' '0f' '9.8' 1600 900) + 'return "ok";') | Out-Null
if ($ShotsOnly) { StopPlay; return }

# (a1) animation: frame indices sampled 6 times (a loop is 1.2 s / 1.92 s, so two samples can alias); PASS when each
# loop showed more than one distinct frame and the two falls halves are on different frames.
Code 'anim reset' 'UnityEditor.SessionState.SetString("amb_fa", ""); UnityEditor.SessionState.SetString("amb_fc", ""); return "ok";' | Out-Null
for ($i = 0; $i -lt 6; $i++) {
    McpCall 'execute_code' @{ action = 'execute'; code = ($F + 'var a = LP("Waterfall/AnimatedFalls/Falls_0"); var c = LP("Water/LakeCaustics"); UnityEditor.SessionState.SetString("amb_fa", UnityEditor.SessionState.GetString("amb_fa", "") + a.CurrentFrame + ","); UnityEditor.SessionState.SetString("amb_fc", UnityEditor.SessionState.GetString("amb_fc", "") + c.CurrentFrame + ","); return "ok";') } | Out-Null
    Start-Sleep -Milliseconds 150
}
Code '(a1) anim advance' ($F + 'var a = LP("Waterfall/AnimatedFalls/Falls_0"); var b = LP("Waterfall/AnimatedFalls/Falls_1"); string fa = UnityEditor.SessionState.GetString("amb_fa", ""), fc = UnityEditor.SessionState.GetString("amb_fc", ""); int da = new System.Collections.Generic.HashSet<string>(fa.TrimEnd(new[] { (char)44 }).Split((char)44)).Count, dc = new System.Collections.Generic.HashSet<string>(fc.TrimEnd(new[] { (char)44 }).Split((char)44)).Count; bool pass = da > 1 && dc > 1 && a.CurrentFrame != b.CurrentFrame; return (pass ? "PASS" : "FAIL") + " falls0 samples=" + fa + " caustics samples=" + fc + " falls0/falls1 now=" + a.CurrentFrame + "/" + b.CurrentFrame + " sprite=" + a.GetComponent<UnityEngine.SpriteRenderer>().sprite.name + " streaks=" + (UnityEngine.GameObject.Find("Waterfall/Streaks") != null) + " mist=" + (UnityEngine.GameObject.Find("Waterfall/Mist") != null) + " rippleEmitter=" + (UnityEngine.GameObject.Find("Waterfall/RippleEmitter") != null) + " columnCollider=" + (UnityEngine.GameObject.Find("Collision/Obstacles/WaterfallColumn") != null);') | Out-Null
# (a2) caustics renderer: masked, tiled over the lake bounds.
Code '(a2) caustics setup' ('var c = UnityEngine.GameObject.Find("Water/LakeCaustics").GetComponent<UnityEngine.SpriteRenderer>(); var m = UnityEngine.GameObject.Find("Water/LakeCausticsMask").GetComponent<UnityEngine.SpriteMask>(); bool pass = c.maskInteraction == UnityEngine.SpriteMaskInteraction.VisibleInsideMask && c.drawMode == UnityEngine.SpriteDrawMode.Tiled && m.sprite != null && m.sprite.name == "Sakura_LakeMask"; return (pass ? "PASS" : "FAIL") + " size=" + c.size + " bounds=" + c.bounds + " mask=" + m.sprite.name + " cutoff=" + m.alphaCutoff + " alpha=" + c.color.a + " mat=" + c.sharedMaterial.shader.name + " layer=" + c.sortingLayerName + "/" + c.sortingOrder;') | Out-Null
# (r) rain off by default, SetRain(true) covers the view, SetRain(false) restores the light.
Code '(r1) rain default' ('var sl = SceneLighting.Instance; return ((sl.rain != null && !sl.rainEnabled && !sl.rain.gameObject.activeSelf) ? "PASS" : "FAIL") + " rainEnabled=" + sl.rainEnabled + " active=" + (sl.rain != null && sl.rain.gameObject.activeSelf) + " global=" + sl.globalLight.intensity.ToString("0.000");') | Out-Null
Code '(r2) SetRain(true)' ('var sl = SceneLighting.Instance; sl.SetRain(true); var cam = UnityEngine.Camera.main; float h = cam.orthographicSize * 2f, w = h * cam.aspect; var v = new UnityEngine.Rect(cam.transform.position.x - w / 2f, cam.transform.position.y - h / 2f, w, h); var cv = sl.rain.Coverage; bool cover = cv.Contains(v.min) && cv.Contains(v.max); bool pass = sl.rain.gameObject.activeSelf && sl.rain.TileCount > 0 && cover; return (pass ? "PASS" : "FAIL") + " tiles=" + sl.rain.TileCount + " coverage=" + cv + " view=" + v + " global=" + sl.globalLight.intensity.ToString("0.000");') | Out-Null
Start-Sleep -Milliseconds 600
Code 'shot sakura rain' ((MainCamShot 'ambient_sakura_rain.jpg') + 'return "ok";') | Out-Null
Code '(r3) SetRain(false)' ('var sl = SceneLighting.Instance; sl.SetRain(false); bool pass = !sl.rain.gameObject.activeSelf && UnityEngine.Mathf.Abs(sl.globalLight.intensity - sl.litGlobalIntensity) < 0.001f; return (pass ? "PASS" : "FAIL") + " active=" + sl.rain.gameObject.activeSelf + " global=" + sl.globalLight.intensity.ToString("0.000");') | Out-Null
# (t) travel-menu pause: timeScale 0, the ambient loops keep animating (unscaled), no exception.
Code '(t) open' ($F + 'SceneLighting.Instance.SetRain(true); var tm = TravelMenuUI.Instance; bool o = tm.OpenList(); var a = LP("Waterfall/AnimatedFalls/Falls_0"); UnityEditor.SessionState.SetInt("amb_tf", a.CurrentFrame); return "open=" + o + " ts=" + UnityEngine.Time.timeScale + " falls=" + a.CurrentFrame;') | Out-Null
Start-Sleep -Milliseconds 500
Code '(t) paused' ($F + 'var tm = TravelMenuUI.Instance; var a = LP("Waterfall/AnimatedFalls/Falls_0"); var r = UnityEngine.Object.FindFirstObjectByType<RainWeather>(); var rt = r.GetComponentInChildren<AmbientSpriteLoop>(); bool pass = tm.IsOpen && UnityEngine.Time.timeScale == 0f && a.CurrentFrame != UnityEditor.SessionState.GetInt("amb_tf", -1); string res = (pass ? "PASS" : "FAIL") + " isOpen=" + tm.IsOpen + " ts=" + UnityEngine.Time.timeScale + " falls " + UnityEditor.SessionState.GetInt("amb_tf", -1) + "->" + a.CurrentFrame + " rainTile=" + rt.CurrentFrame; tm.Close(); SceneLighting.Instance.SetRain(false); return res + " closed ts=" + UnityEngine.Time.timeScale;') | Out-Null
# (perf) frame time, everything on (rain on too) vs ambient off.
$perfStart = 'UnityEditor.SessionState.SetFloat("amb_t0", UnityEngine.Time.realtimeSinceStartup); UnityEditor.SessionState.SetInt("amb_f0i", UnityEngine.Time.frameCount); '
$perfEnd = 'float dt = UnityEngine.Time.realtimeSinceStartup - UnityEditor.SessionState.GetFloat("amb_t0", 0f); int fr = UnityEngine.Time.frameCount - UnityEditor.SessionState.GetInt("amb_f0i", 0); '
Code '(perf) on start' ($P + (TP '640' '470') + 'SceneLighting.Instance.SetRain(true); ' + $perfStart + 'return "rain on";') | Out-Null
Start-Sleep -Seconds 3
Code '(perf) all on' ($perfEnd + 'return "everything on (waterfall, caustics, rain): frames=" + fr + " avgMs=" + (dt * 1000f / UnityEngine.Mathf.Max(1, fr)).ToString("0.00");') | Out-Null
Code '(perf) off start' ('SceneLighting.Instance.SetRain(false); UnityEngine.GameObject.Find("Water/LakeCaustics").SetActive(false); UnityEngine.GameObject.Find("Waterfall/AnimatedFalls").SetActive(false); ' + $perfStart + 'return "ambient off";') | Out-Null
Start-Sleep -Seconds 3
Code '(perf) ambient off' ($perfEnd + 'return "ambient off: frames=" + fr + " avgMs=" + (dt * 1000f / UnityEngine.Mathf.Max(1, fr)).ToString("0.00");') | Out-Null
Code '(perf) restore' ('foreach (var g in UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.GameObject>()) if ((g.name == "LakeCaustics" || g.name == "AnimatedFalls") && g.scene.IsValid()) g.SetActive(true); return "restored";') | Out-Null
$c1 = McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 50 }
Log ('(x) sakura console at end: ' + $c1 + ' -> ' + ($(if ($c1 -match 'Retrieved 0 log') { 'PASS' } else { 'CHECK' }))) | Out-Null
StopPlay
Log 'END ambient sakura play' | Out-Null
