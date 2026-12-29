# Village ambient checks in play mode: rain off by default, SetRain(true/false), pond / stream caustics animate and are
# masked, pond shot, travel pause. Log: e:/Demo/Temp/mcp_log_ambient.txt
. e:/Demo/.agents/tools/ambient_common.ps1
Log ('==== ambient village play ' + (Get-Date -Format 's')) | Out-Null
McpCall 'read_console' @{ action = 'clear' } | Out-Null
if (-not (StartPlay 'Assets/Scenes/Village.unity')) { Log 'PLAY FAILED (village) - unverified' | Out-Null; return }
Start-Sleep -Seconds 3
Code '(v1) rain default off' ('var sl = SceneLighting.Instance; return ((sl.rain != null && !sl.rainEnabled && !sl.rain.gameObject.activeSelf) ? "PASS" : "FAIL") + " rainEnabled=" + sl.rainEnabled + " global=" + sl.globalLight.intensity.ToString("0.000");') | Out-Null
Code '(v2) caustics setup' ('var sb = new System.Text.StringBuilder(); foreach (var l in UnityEngine.Object.FindObjectsByType<AmbientSpriteLoop>(UnityEngine.FindObjectsSortMode.InstanceID)) { if (l.GetComponentInParent<RainWeather>() != null) continue; var sr = l.GetComponent<UnityEngine.SpriteRenderer>(); sb.Append(l.transform.parent.parent.name + " size=" + sr.size + " mask=" + sr.maskInteraction + " alpha=" + sr.color.a + "; "); } UnityEditor.SessionState.SetString("amb_vs", ""); return sb.ToString();') | Out-Null
for ($i = 0; $i -lt 6; $i++) {
    McpCall 'execute_code' @{ action = 'execute'; code = 'var g = UnityEngine.GameObject.Find("Village/Pond/Caustics/Tiles"); var l = g != null ? g.GetComponent<AmbientSpriteLoop>() : null; UnityEditor.SessionState.SetString("amb_vs", UnityEditor.SessionState.GetString("amb_vs", "") + (l != null ? l.CurrentFrame : -1) + ","); return "ok";' } | Out-Null
    Start-Sleep -Milliseconds 150
}
Code '(v2) caustics advance' ('string s = UnityEditor.SessionState.GetString("amb_vs", ""); int d = new System.Collections.Generic.HashSet<string>(s.TrimEnd(new[] { (char)44 }).Split((char)44)).Count; return (d > 1 && !s.Contains("-1") ? "PASS" : "FAIL") + " pond caustics samples=" + s;') | Out-Null
Code 'shot pond' ((CamShot 'ambient_village_pond.jpg' '14f' '-12f' '4.5') + 'return "ok";') | Out-Null
Code 'shot stream' ((CamShot 'ambient_village_stream.jpg' '26.5f' '-1f' '4.5') + 'return "ok";') | Out-Null
Code '(v3) SetRain(true)' ('var sl = SceneLighting.Instance; sl.SetRain(true); var cam = UnityEngine.Camera.main; float h = cam.orthographicSize * 2f, w = h * cam.aspect; var v = new UnityEngine.Rect(cam.transform.position.x - w / 2f, cam.transform.position.y - h / 2f, w, h); var cv = sl.rain.Coverage; bool pass = sl.rain.gameObject.activeSelf && cv.Contains(v.min) && cv.Contains(v.max); return (pass ? "PASS" : "FAIL") + " tiles=" + sl.rain.TileCount + " coverage=" + cv + " view=" + v + " global=" + sl.globalLight.intensity.ToString("0.000");') | Out-Null
Start-Sleep -Milliseconds 500
Code 'shot village rain' ((MainCamShot 'ambient_village_rain.jpg') + 'return "ok";') | Out-Null
Code '(v4) travel pause with rain' ('var tm = TravelMenuUI.Instance; bool o = tm.OpenList(); return "open=" + o + " ts=" + UnityEngine.Time.timeScale;') | Out-Null
Start-Sleep -Milliseconds 400
Code '(v4) close' ('var tm = TravelMenuUI.Instance; string r = "isOpen=" + tm.IsOpen + " ts=" + UnityEngine.Time.timeScale; tm.Close(); return r + " closed ts=" + UnityEngine.Time.timeScale;') | Out-Null
Code '(v5) SetRain(false)' ('var sl = SceneLighting.Instance; sl.SetRain(false); bool pass = !sl.rain.gameObject.activeSelf && UnityEngine.Mathf.Abs(sl.globalLight.intensity - sl.litGlobalIntensity) < 0.001f; return (pass ? "PASS" : "FAIL") + " global=" + sl.globalLight.intensity.ToString("0.000");') | Out-Null
$c1 = McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 50 }
Log ('(x) village console at end: ' + $c1 + ' -> ' + ($(if ($c1 -match 'Retrieved 0 log') { 'PASS' } else { 'CHECK' }))) | Out-Null
StopPlay
Log 'END ambient village play' | Out-Null
