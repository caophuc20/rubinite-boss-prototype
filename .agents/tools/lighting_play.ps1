# Lighting play-mode checks (arena then village). Log: e:/Demo/Temp/mcp_log_lighting.txt
. e:/Demo/.agents/tools/lighting_common.ps1
New-Item -ItemType Directory -Force e:/Demo/Temp/Screenshots | Out-Null
function Playing { McpCall 'execute_code' @{ action = 'execute'; code = 'return UnityEditor.EditorApplication.isPlaying + "|" + UnityEngine.Time.frameCount;' } }
function StartPlay([string]$scenePath) {
    Code ('open ' + $scenePath) ('if (UnityEditor.EditorApplication.isPlaying) return "already playing"; var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("' + $scenePath + '"); return s.path + " dirty=" + s.isDirty;') | Out-Null
    $ok = $false
    for ($attempt = 0; $attempt -lt 2 -and -not $ok; $attempt++) {
        if ($attempt -gt 0) { Start-Sleep -Seconds 5 }
        McpCall 'manage_editor' @{ action = 'play' } | Out-Null
        Start-Sleep -Seconds 1
        $stable = 0
        for ($i = 0; $i -lt 12; $i++) {
            Start-Sleep -Milliseconds 500
            $s = Playing
            if ($s -match 'True\|') { $stable++ } else { $stable = 0 }
            if ($stable -ge 2) { $ok = $true; break }
        }
        Log "play attempt $attempt stable=$ok last=$s" | Out-Null
    }
    return $ok
}
function StopPlay {
    Log ('console before stop: ' + (McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 50 })) | Out-Null
    Log ('stop: ' + (McpCall 'manage_editor' @{ action = 'stop' })) | Out-Null
    Start-Sleep -Seconds 2
}
# Temporary camera render (play mode) to Temp/Screenshots; camera and RT destroyed in the same call.
function CamShot([string]$file, [string]$x, [string]$y, [string]$size) {
    return ' var sgo = new UnityEngine.GameObject("TempShotCamera"); var scam = sgo.AddComponent<UnityEngine.Camera>(); sgo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); scam.orthographic = true; scam.orthographicSize = ' + $size + 'f; scam.transform.position = new UnityEngine.Vector3(' + $x + ', ' + $y + ', -10f); scam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; scam.backgroundColor = UnityEngine.Color.black; var srt = new UnityEngine.RenderTexture(1280, 720, 24); scam.targetTexture = srt; scam.Render(); var sprev = UnityEngine.RenderTexture.active; UnityEngine.RenderTexture.active = srt; var stex = new UnityEngine.Texture2D(1280, 720, UnityEngine.TextureFormat.RGB24, false); stex.ReadPixels(new UnityEngine.Rect(0, 0, 1280, 720), 0, 0); stex.Apply(); UnityEngine.RenderTexture.active = sprev; System.IO.File.WriteAllBytes("e:/Demo/Temp/Screenshots/' + $file + '", stex.EncodeToPNG()); scam.targetTexture = null; UnityEngine.Object.DestroyImmediate(stex); UnityEngine.Object.DestroyImmediate(sgo); srt.Release(); UnityEngine.Object.DestroyImmediate(srt); '
}
$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var ph = p.GetComponent<PlayerHealth>(); var sl = SceneLighting.Instance; '
$B = 'var boss = UnityEngine.GameObject.Find("Boss"); var bh = boss.GetComponent<BossHealth>(); var bc = boss.GetComponent<BossController>(); '
$FT = 'float sum = 0f; int n = 0; '

Log ('==== lighting play run ' + (Get-Date -Format 's')) | Out-Null
Code 'state' 'return "playing=" + UnityEditor.EditorApplication.isPlaying + " compiling=" + UnityEditor.EditorApplication.isCompiling + " updating=" + UnityEditor.EditorApplication.isUpdating;' | Out-Null
McpCall 'read_console' @{ action = 'clear' } | Out-Null

# ================= Arena =================
if (-not (StartPlay 'Assets/Scenes/BossArena.unity')) { Log 'PLAY FAILED (arena) - arena checks unverified' | Out-Null }
else {
    Start-Sleep -Seconds 5
    Log ('arena console after 5 s: ' + (McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 20 })) | Out-Null
    Code 'arena setup' ($P + 'ph.Invulnerable = true; return "inv=" + ph.Invulnerable + " lighting=" + (sl != null) + " lights=" + sl.lightsEnabled + " shadows=" + sl.shadowsEnabled;') | Out-Null
    # Flash: TakeDamage(15) starts the 0.08 s flash; render immediately (same call) with _FlashAmount forced to 1 on the instance
    # so the frame is guaranteed to be inside the flash. Read back the value set by the boss itself on the next sample.
    Code 'arena flash' ($P + $B + 'float before = bh.Current; bh.TakeDamage(15f); var m = bc.bodyRenderer.material; m.SetFloat("_FlashAmount", 1f); string sh = m.shader.name;' + (CamShot 'light_play_boss_flash.png' 'boss.transform.position.x' '(boss.transform.position.y + 1f)' '2.5') + ' return "hp " + before + "->" + bh.Current + " shader=" + sh + " flashAmount=" + m.GetFloat("_FlashAmount");') | Out-Null
    Code 'arena flash after' ($B + 'var m = bc.bodyRenderer.material; return "flashAmount(after ~0.5s)=" + m.GetFloat("_FlashAmount");') | Out-Null
    Code 'arena boss unflashed' ($B + 'var m = bc.bodyRenderer.material; m.SetFloat("_FlashAmount", 0f);' + (CamShot 'light_play_boss_noflash.png' 'boss.transform.position.x' '(boss.transform.position.y + 1f)' '2.5') + ' return "ok";') | Out-Null
    # Flicker: three samples of one brazier, 0.3 s apart.
    $flick = @()
    for ($i = 0; $i -lt 3; $i++) {
        $flick += (McpCall 'execute_code' @{ action = 'execute'; code = 'var l = UnityEngine.GameObject.Find("Arena/Braziers/Brazier_NW/Light_Brazier_NW").GetComponent<UnityEngine.Rendering.Universal.Light2D>(); return l.intensity.ToString("0.0000") + "/" + l.pointLightOuterRadius.ToString("0.000");' })
        Start-Sleep -Milliseconds 300
    }
    Log ('arena flicker samples: ' + ($flick -join ' || ')) | Out-Null
    # Hop shadow: lift Body to 0.9 for a frame and read the shadow scale after LateUpdate.
    Code 'hop set' ($B + 'var sh = boss.transform.Find("Shadow"); bc.body.localPosition = new UnityEngine.Vector3(0f, 0.9f, 0f); return "base=" + sh.localScale;') | Out-Null
    Code 'hop read' ($B + 'var sh = boss.transform.Find("Shadow"); var s = sh.localScale; bc.body.localPosition = UnityEngine.Vector3.zero; return "lifted scale=" + s + " bodyY now 0";') | Out-Null
    Start-Sleep -Milliseconds 300
    Code 'hop restored' ($B + 'var sh = boss.transform.Find("Shadow"); return "restored scale=" + sh.localScale;') | Out-Null
    # Travel pause: open the travel menu (TravelMenuUI open method as in integ_play), timeScale 0, flicker still changes.
    Code 'travel open' 'var tm = TravelMenuUI.Instance; bool o = tm.OpenList(); var l = UnityEngine.GameObject.Find("Arena/Braziers/Brazier_NW/Light_Brazier_NW").GetComponent<UnityEngine.Rendering.Universal.Light2D>(); return "open=" + o + " ts=" + UnityEngine.Time.timeScale + " i=" + l.intensity.ToString("0.0000");' | Out-Null
    Start-Sleep -Milliseconds 400
    Code 'travel paused sample' 'var tm = TravelMenuUI.Instance; var l = UnityEngine.GameObject.Find("Arena/Braziers/Brazier_NW/Light_Brazier_NW").GetComponent<UnityEngine.Rendering.Universal.Light2D>(); return "isOpen=" + tm.IsOpen + " ts=" + UnityEngine.Time.timeScale + " i=" + l.intensity.ToString("0.0000");' | Out-Null
    Start-Sleep -Milliseconds 400
    Code 'travel paused sample2' 'var tm = TravelMenuUI.Instance; var l = UnityEngine.GameObject.Find("Arena/Braziers/Brazier_NW/Light_Brazier_NW").GetComponent<UnityEngine.Rendering.Universal.Light2D>(); string r = "isOpen=" + tm.IsOpen + " ts=" + UnityEngine.Time.timeScale + " i=" + l.intensity.ToString("0.0000"); tm.Close(); return r + " closed ts=" + UnityEngine.Time.timeScale;' | Out-Null
    Log ('arena console after travel: ' + (McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 20 })) | Out-Null
    # Frame time: 20 samples of Time.smoothDeltaTime, 0.25 s apart, for lights on / shadows off / lights off.
    foreach ($mode in @('on', 'shadowsOff', 'lightsOff')) {
        $set = switch ($mode) { 'on' { 'sl.SetLights(true); sl.SetShadows(true);' } 'shadowsOff' { 'sl.SetLights(true); sl.SetShadows(false);' } 'lightsOff' { 'sl.SetLights(false); sl.SetShadows(true);' } }
        Code ('frametime set ' + $mode) ($P + $set + 'return "lights=" + sl.lightsEnabled + " shadows=" + sl.shadowsEnabled;') | Out-Null
        Start-Sleep -Milliseconds 500
        $vals = @()
        for ($i = 0; $i -lt 20; $i++) {
            $r = McpCall 'execute_code' @{ action = 'execute'; code = 'return (UnityEngine.Time.smoothDeltaTime * 1000f).ToString("0.00");' }
            if ($r -match '"result":"([0-9.]+)"') { $vals += [double]$Matches[1] }
            Start-Sleep -Milliseconds 250
        }
        $avg = if ($vals.Count) { ($vals | Measure-Object -Average).Average } else { -1 }
        Log ("frametime " + $mode + ": avg=" + [Math]::Round($avg, 2) + " ms over " + $vals.Count + " samples [" + ($vals -join ',') + "]") | Out-Null
    }
    Code 'restore lights' ($P + 'sl.SetLights(true); sl.SetShadows(true); return "ok";') | Out-Null
    Code 'arena screenshot' ($P + $B + (CamShot 'light_play_arena.png' '0f' '1f' '7') + ' return "ok";') | Out-Null
    # Death fade: the shadow alpha must reach 0.
    Code 'death' ($B + 'bh.TakeDamage(9999f); return "hp=" + bh.Current + " state=" + bc.State;') | Out-Null
    Start-Sleep -Seconds 3
    Code 'death fade' ($B + 'var sh = boss.transform.Find("Shadow").GetComponent<UnityEngine.SpriteRenderer>(); var fl = UnityEngine.GameObject.Find("Boss/Body/Anchors/Light_BossFlame"); return "shadowAlpha=" + sh.color.a.ToString("0.000") + " flameLight=" + (fl != null && fl.GetComponent<UnityEngine.Rendering.Universal.Light2D>().enabled);') | Out-Null
    StopPlay
}

# ================= Village =================
if (-not (StartPlay 'Assets/Scenes/Village.unity')) { Log 'PLAY FAILED (village) - village checks unverified' | Out-Null }
else {
    Start-Sleep -Seconds 4
    Log ('village console after 4 s: ' + (McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 20 })) | Out-Null
    Code 'village invulnerable' ($P + 'bool hit = ph.TryDamage(5); return "tryDamage5=" + hit + " hp=" + ph.Current + "/" + ph.Max + " inv=" + ph.Invulnerable;') | Out-Null
    $flick = @()
    for ($i = 0; $i -lt 3; $i++) {
        $flick += (McpCall 'execute_code' @{ action = 'execute'; code = 'var l = UnityEngine.GameObject.Find("Village/BlacksmithProps/Forge/Light_Forge").GetComponent<UnityEngine.Rendering.Universal.Light2D>(); return l.intensity.ToString("0.0000");' })
        Start-Sleep -Milliseconds 300
    }
    Log ('forge flicker samples: ' + ($flick -join ' || ')) | Out-Null
    # Dummy flash on a strike (ReceiveStrike is the strike entry point); render inside the 0.08 s flash in the same call.
    Code 'dummy flash' ('var d = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>(); d.ReceiveStrike(5f, false, (UnityEngine.Vector2)d.transform.position + UnityEngine.Vector2.up); var m = d.body.material; float f = m.GetFloat("_FlashAmount"); string sh = m.shader.name;' + (CamShot 'light_play_dummy_flash.png' 'd.transform.position.x' '(d.transform.position.y + 0.8f)' '1.6') + ' return "shader=" + sh + " flashAmount=" + f;') | Out-Null
    Code 'village screenshot' ($P + (CamShot 'light_play_village.png' 'p.transform.position.x' 'p.transform.position.y' '7') + ' return "ok";') | Out-Null
    StopPlay
}
Log ('console after session: ' + (McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 20 })) | Out-Null
if (Test-Path e:/Demo/Assets/Screenshots) { Log 'Assets/Screenshots exists' | Out-Null } else { Log 'no Assets/Screenshots folder' | Out-Null }
Log 'END play'
