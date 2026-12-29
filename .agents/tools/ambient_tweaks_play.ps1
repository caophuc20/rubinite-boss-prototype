# Ambient tweaks play-mode checks, one play session per scene: rain default (on in the Village only), global intensity,
# admin panel Rain toggle, rain tile count / size / alpha, measured frame rate of the caustics and rain at the shipped
# playbackSpeed vs playbackSpeed 1 (the old rate), screenshots. Log: e:/Demo/Temp/mcp_log_ambient_tweaks.txt
param([string[]]$Scenes = @('Village', 'BossArena', 'SakuraFalls'))
. e:/Demo/.agents/tools/ambient_common.ps1
$L = 'e:/Demo/Temp/mcp_log_ambient_tweaks.txt'

# Returns (unscaledTime, frame, frameCount) for the loop found by $find (C# expression yielding an AmbientSpriteLoop named l).
function Sample([string]$find) {
    $r = McpCall 'execute_code' @{ action = 'execute'; code = ($find + ' return UnityEngine.Time.unscaledTime.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + "|" + l.CurrentFrame + "|" + l.frames.Length;') }
    if ($r -match '"result":"([0-9.]+)\|(-?\d+)\|(\d+)"') { return @([double]$Matches[1], [int]$Matches[2], [int]$Matches[3]) }
    return $null
}
# Measured frames per second over $n intervals of ~$ms (sum of modulo frame steps / elapsed realtime).
function Rate([string]$label, [string]$find, [int]$n = 8, [int]$ms = 350) {
    # Warm-up: while the editor idles between MCP calls unscaledTime lags real time and then catches up in one burst.
    Sample $find | Out-Null; Start-Sleep -Milliseconds $ms
    $prev = Sample $find; $t0 = $prev[0]; $steps = 0
    for ($i = 0; $i -lt $n; $i++) {
        Start-Sleep -Milliseconds $ms
        $cur = Sample $find
        if ($null -eq $cur -or $null -eq $prev) { Log "$label sample failed" | Out-Null; return -1 }
        $steps += (($cur[1] - $prev[1]) % $cur[2] + $cur[2]) % $cur[2]
        $prev = $cur
    }
    $fps = $steps / ($prev[0] - $t0)
    Log ("$label rate: frames=$steps over " + ($prev[0] - $t0).ToString('0.00') + ' s -> ' + $fps.ToString('0.00') + ' fps') | Out-Null
    return $fps
}
function RateCompare([string]$label, [string]$find, [double]$manifestFps, [double]$expRatio = 0.55) {
    Code ($label + ' speed') ($find + ' return "playbackSpeed=" + l.playbackSpeed;') | Out-Null
    $after = Rate ($label + ' shipped') $find
    Code ($label + ' speed=1') ($find + ' UnityEditor.SessionState.SetFloat("amb_ps", l.playbackSpeed); l.playbackSpeed = 1f; return "ok";') | Out-Null
    $before = Rate ($label + ' speed 1 (old)') $find
    Code ($label + ' restore') ($find + ' l.playbackSpeed = UnityEditor.SessionState.GetFloat("amb_ps", 1f); return "playbackSpeed=" + l.playbackSpeed;') | Out-Null
    $ratio = if ($before -gt 0) { $after / $before } else { -1 }
    $ok = [math]::Abs($ratio - $expRatio) -lt 0.08
    Log ("($label) rate ratio " + ($(if ($ok) { 'PASS' } else { 'FAIL' })) + " shipped=" + $after.ToString('0.00') + " old=" + $before.ToString('0.00') + " manifest=" + $manifestFps.ToString('0.00') + " ratio=" + $ratio.ToString('0.000')) | Out-Null
}
$RAIN = 'var sl = SceneLighting.Instance; '
$STATE = $RAIN + 'var rw = sl.rain; System.Func<string> St = () => { var cam = UnityEngine.Camera.main; float h = cam.orthographicSize * 2f, w = h * cam.aspect; var v = new UnityEngine.Rect(cam.transform.position.x - w / 2f, cam.transform.position.y - h / 2f, w, h); var t0 = rw.GetComponentInChildren<AmbientSpriteLoop>(); var cv = rw.Coverage; return "rainEnabled=" + sl.rainEnabled + " rainGo=" + rw.gameObject.activeSelf + " global=" + sl.globalLight.intensity.ToString("0.000") + " lit=" + sl.litGlobalIntensity + " tiles=" + rw.TileCount + " tileWorld=" + (t0 != null ? (t0.GetComponent<UnityEngine.SpriteRenderer>().bounds.size.x).ToString("0.00") : "-") + " alpha=" + rw.tint.a + " covers=" + (cv.Contains(v.min) && cv.Contains(v.max)) + " view=" + w.ToString("0.0") + "x" + h.ToString("0.0"); }; '
$TOGGLE = 'var ap = AdminPanel.Instance; System.Func<string> Tg = () => { bool o = ap.Open(); ap.SetTab(4); bool s = ap.SelectRow("Rain"); ap.Activate(); string val = ap.RowValue("Rain"); ap.Close(); return "open=" + o + " row=" + s + " value=" + val; }; '

foreach ($scene in $Scenes) {
    Log ('==== ambient tweaks play ' + $scene + ' ' + (Get-Date -Format 's')) | Out-Null
    McpCall 'read_console' @{ action = 'clear' } | Out-Null
    if (-not (StartPlay ('Assets/Scenes/' + $scene + '.unity'))) { Log ('PLAY FAILED (' + $scene + ') - unverified') | Out-Null; continue }
    Start-Sleep -Seconds 3
    $expOn = if ($scene -eq 'Village') { 'true' } else { 'false' }
    $expGlobal = if ($scene -eq 'Village') { 'sl.litGlobalIntensity * sl.rainGlobalMultiplier' } else { 'sl.litGlobalIntensity' }
    Code "($scene) default rain" ($STATE + 'bool pass = sl.rainEnabled == ' + $expOn + ' && rw.gameObject.activeSelf == ' + $expOn + ' && UnityEngine.Mathf.Abs(sl.globalLight.intensity - ' + $expGlobal + ') < 0.001f; return (pass ? "PASS " : "FAIL ") + St();') | Out-Null
    Code "($scene) admin Rain toggle 1" ($TOGGLE + $STATE + 'string r = Tg(); return (sl.rainEnabled != ' + $expOn + ' && rw.gameObject.activeSelf != ' + $expOn + ' ? "PASS " : "FAIL ") + r + " -> " + St();') | Out-Null
    if ($scene -ne 'Village') { Start-Sleep -Milliseconds 600; Code "($scene) rain on via panel" ($STATE + 'return St();') | Out-Null }
    if ($scene -eq 'Village') {
        Start-Sleep -Milliseconds 300
        Code "($scene) admin Rain toggle 2" ($TOGGLE + $STATE + 'string r = Tg(); return (sl.rainEnabled && rw.gameObject.activeSelf && UnityEngine.Mathf.Abs(sl.globalLight.intensity - sl.litGlobalIntensity * sl.rainGlobalMultiplier) < 0.001f ? "PASS " : "FAIL ") + r + " -> " + St();') | Out-Null
        Start-Sleep -Milliseconds 800
    }
    # Rain is on now in every scene: measure one tile's rate.
    RateCompare "$scene rain" 'var l = SceneLighting.Instance.rain.transform.GetChild(0).GetComponent<AmbientSpriteLoop>();' (1000.0 / 60.0)
    if ($scene -eq 'Village') {
        Code 'shot village rain (after)' ((MainCamShot 'tweaks_village_rain.jpg') + 'return "ok";') | Out-Null
        # Old look for comparison: tileScale 1, alpha 0.42, playback 1 (restored after the shot).
        Code 'old rain look' ($RAIN + 'var rw = sl.rain; rw.tileScale = 1f; rw.tint = new UnityEngine.Color(rw.tint.r, rw.tint.g, rw.tint.b, 0.42f); rw.Rebuild(); return "tiles=" + rw.TileCount;') | Out-Null
        Start-Sleep -Milliseconds 300
        Code 'shot village rain (before)' ((MainCamShot 'tweaks_village_rain_before.jpg') + 'return "ok";') | Out-Null
        Code 'restore rain look' ($RAIN + 'var rw = sl.rain; rw.tileScale = 1.4f; rw.tint = new UnityEngine.Color(rw.tint.r, rw.tint.g, rw.tint.b, 0.36f); rw.Rebuild(); return "tiles=" + rw.TileCount;') | Out-Null
        RateCompare 'Village pond caustics' 'var l = UnityEngine.GameObject.Find("Village/Pond/Caustics/Tiles").GetComponent<AmbientSpriteLoop>();' 12.5
        Code 'caustics facts' ('var sb = new System.Text.StringBuilder(); foreach (var n in new[] { "Village/Pond/Caustics/Tiles", "Village/Stream/Caustics/Tiles" }) { var g = UnityEngine.GameObject.Find(n); var sr = g.GetComponent<UnityEngine.SpriteRenderer>(); sb.Append(n + " scale=" + g.transform.lossyScale.x + " tileWorld=" + (sr.sprite.bounds.size.x * g.transform.lossyScale.x).ToString("0.00") + " drawn=" + (sr.size * g.transform.lossyScale.x) + " bounds=" + sr.bounds.size + " alpha=" + sr.color.a + "; "); } return sb.ToString();') | Out-Null
        Code 'shot pond' ((CamShot 'tweaks_village_pond.jpg' '14f' '-12f' '4.5') + 'return "ok";') | Out-Null
    }
    if ($scene -eq 'SakuraFalls') {
        RateCompare 'Sakura lake caustics' 'var l = UnityEngine.GameObject.Find("Water/LakeCaustics").GetComponent<AmbientSpriteLoop>();' 12.5
        RateCompare 'Sakura waterfall (unchanged)' 'var l = UnityEngine.GameObject.Find("Falls_0").GetComponent<AmbientSpriteLoop>();' (1000.0 / 75.0) 1.0
        Code 'lake facts' ('var g = UnityEngine.GameObject.Find("Water/LakeCaustics"); var sr = g.GetComponent<UnityEngine.SpriteRenderer>(); return "scale=" + g.transform.lossyScale.x + " tileWorld=" + (sr.sprite.bounds.size.x * g.transform.lossyScale.x).ToString("0.00") + " bounds=" + sr.bounds.size + " mask=" + sr.maskInteraction + " alpha=" + sr.color.a;') | Out-Null
        Code 'rain off for shots' ($TOGGLE + 'return Tg() + " rain=" + SceneLighting.Instance.rainEnabled;') | Out-Null
        Code 'tp lake' ($P + (TP '640' '470') + 'return "pos=" + p.transform.position;') | Out-Null
        Start-Sleep -Milliseconds 1500
        Code 'shot lake' ($P + (CamShot 'tweaks_sakura_lake.jpg' 'p.transform.position.x' '(p.transform.position.y + 0.5f)' '4.5') + 'return "ok";') | Out-Null
        Code 'shot lake wide' ((CamShot 'tweaks_sakura_lake_wide.jpg' '0f' '0f' '9.8' 1600 900) + 'return "ok";') | Out-Null
    }
    if ($scene -ne 'Village') {
        if ($scene -eq 'BossArena') {
            Code "($scene) admin Rain toggle back off" ($TOGGLE + $STATE + 'string r = Tg(); return (!sl.rainEnabled && !rw.gameObject.activeSelf && UnityEngine.Mathf.Abs(sl.globalLight.intensity - sl.litGlobalIntensity) < 0.001f ? "PASS " : "FAIL ") + r + " -> " + St();') | Out-Null
            Start-Sleep -Milliseconds 300
            Code 'shot arena no rain' ((MainCamShot 'tweaks_arena_no_rain.jpg') + 'return "ok";') | Out-Null
        } else {
            Code "($scene) rain state end" ($STATE + 'return ((!sl.rainEnabled && !rw.gameObject.activeSelf && UnityEngine.Mathf.Abs(sl.globalLight.intensity - sl.litGlobalIntensity) < 0.001f) ? "PASS " : "FAIL ") + St();') | Out-Null
        }
    }
    $c1 = McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 50 }
    Log ("($scene) console at end: " + $c1 + ' -> ' + ($(if ($c1 -match 'Retrieved 0 log') { 'PASS' } else { 'CHECK' }))) | Out-Null
    StopPlay
}
Log 'END ambient tweaks play' | Out-Null
