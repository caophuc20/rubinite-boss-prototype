# Integration rerun of session 2 (arena played directly) with the player invulnerable so boss hits cannot move it off the portal. Log: e:/Demo/Temp/mcp_log_integ.txt.
# across panels, arena regression (focus, shatter, token, phase 2, YOU DIED + R, VICTORY), travel both ways, and
# playing the arena directly. Results go to e:/Demo/Temp/mcp_log_integ.txt.
# Windows PowerShell 5.1: Start-Sleep -Seconds takes an int, so fractional waits use -Milliseconds.
. e:/Demo/.agents/tools/mcp.ps1
$L = 'e:/Demo/Temp/mcp_log_integ.txt'
$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var focus = p.GetComponent<FocusSystem>(); var ph = p.GetComponent<PlayerHealth>(); var pc = p.GetComponent<PlayerController>(); var pi = p.GetComponent<PlayerInteractor>(); var dui = DialogueUI.Instance; var tm = TravelMenuUI.Instance; var hud = UnityEngine.Object.FindFirstObjectByType<GameHUD>(); var banner = UnityEngine.Object.FindFirstObjectByType<MapBanner>(); '
$B = 'var boss = UnityEngine.GameObject.Find("Boss"); var bc = boss.GetComponent<BossController>(); var ft = boss.GetComponent<BossFocusTarget>(); var bh = boss.GetComponent<BossHealth>(); System.Func<int> exposedN = () => { int n = 0; foreach (var w in ft.weakPoints.points) if (w.IsExposed) n++; return n; }; '
$REG = 'string reg = "focusTargets=" + FocusTargets.All.Count + " interactables=" + Interactable.All.Count + " spawns=" + UnityEngine.Object.FindObjectsByType<SpawnPoint>(UnityEngine.FindObjectsSortMode.None).Length + " faders=" + UnityEngine.Object.FindObjectsByType<TravelFader>(UnityEngine.FindObjectsSortMode.None).Length + " gate=" + InputGate.IsBlocked + " ts=" + UnityEngine.Time.timeScale + " paused=" + TimeController.Instance.IsPaused; '
$ROWS = 'string rows = ""; for (int i = 0; i < tm.rows.Length; i++) rows += "[" + tm.rows[i].text.Trim() + "]"; '
function TP([string]$x, [string]$y) { return 'var tp = new UnityEngine.Vector2(' + $x + 'f, ' + $y + 'f); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; ' }
function Code([string]$label, [string]$code) { McpCode $label $code $L }
function Log([string]$s) { Add-Content $L $s }
function Shot([string]$name) { $r = McpCall 'manage_camera' @{ action = 'screenshot'; screenshot_file_name = $name }; Log ("shot " + $name + ": " + $r) }
function Playing { McpCall 'execute_code' @{ action = 'execute'; code = 'return UnityEditor.EditorApplication.isPlaying + "|" + UnityEngine.Time.frameCount;' } }
function Wait([int]$ms) { Start-Sleep -Milliseconds $ms }
$FOCUS = 'var gvType = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"); UnityEditor.EditorWindow.GetWindow(gvType, false, null, true).Focus(); var kb = UnityEngine.InputSystem.Keyboard.current; '
function Key([string]$label, [string]$key, [string]$after) {
    Code ($label + ' press') ($FOCUS + 'UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.' + $key + ')); return "queued ' + $key + '";')
    Wait 500
    Code ($label + ' release') ($FOCUS + 'UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState()); ' + $after)
    Wait 400
}
function StartPlay([string]$scenePath) {
    Code ('open ' + $scenePath) ('if (UnityEditor.EditorApplication.isPlaying) return "already playing"; var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("' + $scenePath + '"); return s.path + " dirty=" + s.isDirty;')
    $ok = $false
    for ($attempt = 0; $attempt -lt 2 -and -not $ok; $attempt++) {
        if ($attempt -gt 0) { Start-Sleep -Seconds 5 }
        McpCall 'manage_editor' @{ action = 'play' } | Out-Null
        Start-Sleep -Seconds 1
        $stable = 0
        for ($i = 0; $i -lt 12; $i++) {
            Wait 500
            $s = Playing
            if ($s -match 'True\|') { $stable++ } else { $stable = 0 }
            if ($stable -ge 2) { $ok = $true; break }
        }
        Log "play attempt $attempt stable=$ok last=$s"
    }
    return $ok
}
function StopPlay {
    McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 50 } | ForEach-Object { Log ('console: ' + $_) }
    McpCall 'manage_editor' @{ action = 'stop' } | ForEach-Object { Log ('stop: ' + $_) }
    Start-Sleep -Seconds 2
}

Log ('==== play run2 ' + (Get-Date -Format 's'))
# ================= Session 2: play the arena directly =================
if (-not (StartPlay 'Assets/Scenes/BossArena.unity')) { Log 'PLAY FAILED (arena)'; return }
Wait 800
Code 'D1 arena direct' ($P + $B + $REG + 'ph.Invulnerable = true; return "scene=" + TravelService.CurrentScene + " buildIndex=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex + " pos=" + p.transform.position + " banner=" + banner.title.text + " targetIsBoss=" + object.ReferenceEquals(focus.CurrentTarget, ft) + " " + reg;')
Code 'D2 list' ($P + 'bool o = tm.OpenList(); ' + $ROWS + 'string sel = tm.SelectedScene; float ts = UnityEngine.Time.timeScale; tm.Close(); return "open=" + o + " rows=" + rows + " selected=" + sel + " tsOpen=" + ts + " tsAfter=" + UnityEngine.Time.timeScale + " canAct=" + pc.CanAct;')
Code 'D3 portal' ($P + (TP '0' '-7.5') + 'return "ok";')
Wait 900
Code 'D3b portal interact' ($P + 'bool isPortal = pi.Current is PortalInteractable; bool ok = pi.TryInteract(); string sel = tm.SelectedScene; bool c = tm.Confirm(); return "currentIsPortal=" + isPortal + " interact=" + ok + " selected=" + sel + " confirm=" + c;')
Start-Sleep -Seconds 3
Code 'D4 village via arena portal' ($P + $REG + 'return "scene=" + TravelService.CurrentScene + " pos=" + p.transform.position + " hp=" + ph.Current + "/" + ph.Max + " inv=" + ph.Invulnerable + " banner=" + banner.title.text + " " + reg;')
StopPlay
Log '==== play run end'
