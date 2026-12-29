# Shared helpers for the player sprite / mouse controls / jump play checks. Log: e:/Demo/Temp/mcp_log_player.txt
. e:/Demo/.agents/tools/art_common.ps1
$L = 'e:/Demo/Temp/mcp_log_player.txt'
New-Item -ItemType Directory -Force e:/Demo/Temp/Screenshots | Out-Null
function Playing { McpCall 'execute_code' @{ action = 'execute'; code = 'return UnityEditor.EditorApplication.isPlaying + "|" + UnityEngine.Time.frameCount;' } }
function StartPlay([string]$scenePath) {
    WaitReady
    Code ('open ' + $scenePath) ('if (UnityEditor.EditorApplication.isPlaying) return "already playing"; var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("' + $scenePath + '"); return s.path + " dirty=" + s.isDirty;') | Out-Null
    $ok = $false
    for ($attempt = 0; $attempt -lt 2 -and -not $ok; $attempt++) {
        if ($attempt -gt 0) { Start-Sleep -Seconds 5; WaitReady }
        McpCall 'manage_editor' @{ action = 'play' } | Out-Null
        Start-Sleep -Seconds 1
        $stable = 0
        for ($i = 0; $i -lt 16; $i++) {
            Start-Sleep -Milliseconds 500
            $s = Playing
            if ($s -match 'True\|') { $stable++ } else { $stable = 0 }
            if ($stable -ge 3) { $ok = $true; break }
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
function ConsoleCheck([string]$label) {
    $c = McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 30 }
    Log ($label + ' console: ' + $c + ' -> ' + ($(if ($c -match 'Retrieved 0 log') { 'PASS' } else { 'CHECK' }))) | Out-Null
}

# Common prelude. Counters live in SessionState (survive between execute_code calls); Hook() subscribes once per scene load.
$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var pc = p.GetComponent<PlayerController>(); var ph = p.GetComponent<PlayerHealth>(); var ps = p.GetComponent<PlayerStrike>(); var pa = p.GetComponent<PlayerAnimator>(); var ih = p.GetComponent<PlayerInputHandler>(); var pi = p.GetComponent<PlayerInteractor>(); var st = p.GetComponent<PlayerStamina>(); var fs = p.GetComponent<FocusSystem>(); var vis = p.transform.Find("Visual"); var body = vis.GetComponent<UnityEngine.SpriteRenderer>(); var shadow = p.transform.Find("Shadow").GetComponent<UnityEngine.SpriteRenderer>(); var inv = InventoryUI.Instance; var tm = TravelMenuUI.Instance; var dui = DialogueUI.Instance; var cam = UnityEngine.Camera.main; var mouse = UnityEngine.InputSystem.Mouse.current; var kb = UnityEngine.InputSystem.Keyboard.current; System.Func<string, int> C = (k) => UnityEditor.SessionState.GetInt("pl_" + k, 0); System.Action<string> Inc = (k) => UnityEditor.SessionState.SetInt("pl_" + k, UnityEditor.SessionState.GetInt("pl_" + k, 0) + 1); System.Func<string> S = () => "state=" + pa.CurrentState + " flipX=" + body.flipX + " facing=" + pc.Facing.ToString("F2") + " sta=" + st.Current.ToString("0.0") + " hp=" + ph.Current + " visY=" + vis.localPosition.y.ToString("0.00") + " root=" + p.transform.position.ToString("F2") + " jumping=" + pc.IsJumping + " striking=" + ps.IsStriking + " dodging=" + pc.IsDodging + " gate=" + InputGate.IsBlocked + " strikes=" + C("strike") + " dodges=" + C("dodge") + " jumps=" + C("jump") + " lands=" + C("land"); System.Action<UnityEngine.Vector2, int> MouseAt = (w, btn) => { var sp = cam.WorldToScreenPoint(new UnityEngine.Vector3(w.x, w.y, 0f)); var ms = new UnityEngine.InputSystem.LowLevel.MouseState { position = new UnityEngine.Vector2(sp.x, sp.y) }; if (btn == 1) ms = ms.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left); if (btn == 2) ms = ms.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right); UnityEngine.InputSystem.LowLevel.InputState.Change(mouse, ms, UnityEngine.InputSystem.LowLevel.InputUpdateType.Dynamic); }; System.Action<bool> Space = (down) => { UnityEngine.InputSystem.LowLevel.InputState.Change(kb, down ? new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Space) : new UnityEngine.InputSystem.LowLevel.KeyboardState(), UnityEngine.InputSystem.LowLevel.InputUpdateType.Dynamic); }; '
$HOOK = 'if (UnityEditor.SessionState.GetInt("pl_hooked", 0) != p.GetInstanceID()) { UnityEditor.SessionState.SetInt("pl_hooked", p.GetInstanceID()); ps.OnStrikeStarted += () => Inc("strike"); pc.OnDodgeStarted += () => Inc("dodge"); pc.OnJumpStarted += () => Inc("jump"); pc.OnJumpLanded += () => Inc("land"); } '
function TP([string]$x, [string]$y) { return 'var tp = new UnityEngine.Vector2(' + $x + ', ' + $y + '); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; ' }
# Real binding presses: synchronous InputState.Change on the device control (the action fires its performed callback).
function Btn([string]$ctl, [string]$v) { return 'UnityEngine.InputSystem.LowLevel.InputState.Change(' + $ctl + ', ' + $v + 'f); ' }
$FOCUSGV = 'var gvType = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"); UnityEditor.EditorWindow.GetWindow(gvType, false, null, true).Focus(); '
function GameShot([string]$name) {
    $png = 'e:/Demo/Temp/Screenshots/' + $name + '.png'
    if (Test-Path $png) { Remove-Item $png }
    Code ('shot ' + $name) ($FOCUSGV + 'UnityEngine.ScreenCapture.CaptureScreenshot("' + $png + '"); return "queued";') | Out-Null
    for ($i = 0; $i -lt 20 -and -not (Test-Path $png); $i++) { Start-Sleep -Milliseconds 300 }
    Start-Sleep -Milliseconds 500
    if (-not (Test-Path $png)) { Log ('shot ' + $name + ': NOT WRITTEN - screenshot unverified') | Out-Null; return }
    try {
        Add-Type -AssemblyName System.Drawing
        $src = [System.Drawing.Image]::FromFile($png)
        $k = [math]::Min(1.0, [math]::Min(1600.0 / $src.Width, 900.0 / $src.Height))
        $w = [int]($src.Width * $k); $h = [int]($src.Height * $k)
        $bmp = New-Object System.Drawing.Bitmap $w, $h
        $g = [System.Drawing.Graphics]::FromImage($bmp); $g.InterpolationMode = 'HighQualityBicubic'; $g.DrawImage($src, 0, 0, $w, $h); $g.Dispose()
        $srcInfo = "$($src.Width)x$($src.Height)"; $src.Dispose()
        $jpg = 'e:/Demo/Temp/Screenshots/' + $name + '.jpg'
        $bmp.Save($jpg, [System.Drawing.Imaging.ImageFormat]::Jpeg); $bmp.Dispose()
        Remove-Item $png
        Log ('shot ' + $name + ': ' + $srcInfo + ' -> ' + $w + 'x' + $h + ' ' + [math]::Round((Get-Item $jpg).Length / 1KB) + 'KB') | Out-Null
    } catch { Log ('shot ' + $name + ' convert error: ' + $_.Exception.Message) | Out-Null }
}
