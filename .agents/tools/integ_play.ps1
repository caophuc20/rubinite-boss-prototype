# Integration (fixer) play-mode checks across both scenes: start in the Village, cross-scene registries, real keys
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

Log ('==== play run ' + (Get-Date -Format 's'))

# ================= Session 1: start in the Village (build index 0) =================
if (-not (StartPlay 'Assets/Scenes/Village.unity')) { Log 'PLAY FAILED (village)'; return }
Wait 800
Code 'V1 entry' ($P + $REG + 'return "scene=" + TravelService.CurrentScene + " buildIndex=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex + " pos=" + p.transform.position + " banner=" + banner.title.text + " alpha=" + banner.Alpha.ToString("0.00") + " mode=" + GameManager.Instance.mode + " inv=" + ph.Invulnerable + " focusLabel=" + hud.focusLabel.text + " target=" + (focus.CurrentTarget == null ? "null" : "set") + " " + reg;')
Shot 'integ_village_entry'
Code 'V2 no damage' ($P + 'bool hit = ph.TryDamage(5); return "tryDamage5=" + hit + " hp=" + ph.Current + "/" + ph.Max + " state=" + GameManager.Instance.State;')

# Seam: M while a dialogue is open must not open the travel menu (InputGate), Esc closes the dialogue only.
Code 'S1 teleport Brann' ($P + (TP '-15.6' '1.3') + 'return "ok";')
Wait 900
Code 'S1 open dialogue' ($P + 'bool ok = pi.TryInteract(); return "interact=" + ok + " dialogue=" + dui.IsOpen + " name=" + dui.nameText.text;')
Key 'S1 real M during dialogue' 'M' ('var tm = TravelMenuUI.Instance; return "travelOpen=" + tm.IsOpen + " dialogueOpen=" + DialogueUI.Instance.IsOpen + " paused=" + TimeController.Instance.IsPaused;')
Key 'S1 real Esc' 'Escape' ('return "dialogueOpen=" + DialogueUI.Instance.IsOpen + " travelOpen=" + TravelMenuUI.Instance.IsOpen + " gate=" + InputGate.IsBlocked;')

# Seam: with the travel menu open next to an NPC, real E confirms travel and does not start a dialogue.
Key 'S2 real M near Brann' 'M' ('var tm = TravelMenuUI.Instance; return "travelOpen=" + tm.IsOpen + " selected=" + tm.SelectedScene + " paused=" + TimeController.Instance.IsPaused + " ts=" + UnityEngine.Time.timeScale;')
Key 'S2 real E confirm' 'E' ('return "traveling=" + TravelService.IsTraveling + " travelOpen=" + TravelMenuUI.Instance.IsOpen + " dialogueOpen=" + (DialogueUI.Instance != null && DialogueUI.Instance.IsOpen);')
Start-Sleep -Seconds 3

# ================= Arena after travel from the Village =================
Code 'A1 arrived' ($P + $B + $REG + 'var d = UnityEngine.Vector2.Distance(p.transform.position, boss.transform.position); return "scene=" + TravelService.CurrentScene + " pos=" + p.transform.position + " hp=" + ph.Current + "/" + ph.Max + " inv=" + ph.Invulnerable + " mode=" + GameManager.Instance.mode + " banner=" + banner.title.text + " alpha=" + banner.Alpha.ToString("0.00") + " targetIsBoss=" + object.ReferenceEquals(focus.CurrentTarget, ft) + " distToBoss=" + d.ToString("0.0") + " hint=" + (UnityEngine.GameObject.Find("HUD/ControlsHint").GetComponent<UnityEngine.UI.Text>().text.Contains("E Interact")) + " " + reg;')
Shot 'integ_arena_arrival'
Code 'A2 states setup' ($P + 'ph.Invulnerable = true; return "ok";')
$states = @()
for ($i = 0; $i -lt 8; $i++) {
    Wait 700
    $r = McpCall 'execute_code' @{ action = 'execute'; code = 'return UnityEngine.GameObject.Find("Boss").GetComponent<BossController>().State.ToString();' }
    if ($r -match '"result":"([^"]+)"') { $states += $matches[1] } else { $states += $r }
}
Log ("A2 boss states: " + ($states -join ','))
Code 'A3 far focus + shatter' ($P + $B + (TP '0' '-9.5') + 'var d = UnityEngine.Vector2.Distance(p.transform.position, boss.transform.position); focus.AddObservation(1f); int ex = exposedN(); float before = bh.Current; WeakPoint open = null; foreach (var w in ft.weakPoints.points) if (w.IsExposed) { open = w; break; } if (open != null) open.Shatter(); return "dist=" + d.ToString("0.0") + " exposed=" + ex + " hp " + before + " -> " + bh.Current;')
Wait 600
Code 'A4 real lunge' ($P + $B + 'var bp = (UnityEngine.Vector2)boss.transform.position; var tp = bp + new UnityEngine.Vector2(0f, -2.4f); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; pc.SetFacing(UnityEngine.Vector2.up); var strike = p.GetComponent<PlayerStrike>(); float before = bh.Current; typeof(PlayerStrike).GetMethod("TryStrike", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(strike, null); return "striking=" + strike.IsStriking + " bossState=" + bc.State + " before=" + before;')
Wait 900
Code 'A4b after lunge' ($P + $B + 'return "bossHp=" + bh.Current;')

# YOU DIED, then real R restarts the arena (Default spawn, full HP).
Code 'A5 die setup' ($P + (TP '0' '-40') + 'ph.Invulnerable = false; return "hp=" + ph.Current;')
for ($i = 0; $i -lt 7; $i++) {
    $r = McpCall 'execute_code' @{ action = 'execute'; code = ($P + 'bool h = ph.TryDamage(1); return "hit=" + h + " hp=" + ph.Current + " state=" + GameManager.Instance.State;') }
    Log ("A5 hit " + $i + ": " + $r)
    if ($r -match 'state=Lost') { break }
    Wait 1200
}
Wait 800
Code 'A5b lost' ($P + 'return "state=" + GameManager.Instance.State + " endPanel=" + hud.endPanel.activeSelf + " title=" + hud.endTitle.text + " dead=" + ph.IsDead;')
Shot 'integ_arena_you_died'
Key 'A6 real R restart' 'R' ('return "r queued";')
Start-Sleep -Seconds 2
Code 'A6b restarted' ($P + $B + $REG + 'return "scene=" + TravelService.CurrentScene + " state=" + GameManager.Instance.State + " pos=" + p.transform.position + " hp=" + ph.Current + "/" + ph.Max + " bossHp=" + bh.Current + " endPanel=" + hud.endPanel.activeSelf + " " + reg;')

# Phase 2 exposes 2, then VICTORY; M on the victory screen travels to the Village.
Code 'A7 phase2' ($P + $B + (TP '0' '-40') + 'ph.Invulnerable = true; bh.TakeDamage(bh.Current - 45f); return "hp=" + bh.Current + " phase2=" + bh.IsPhase2;')
for ($i = 0; $i -lt 12; $i++) {
    Start-Sleep -Seconds 1
    $r = McpCall 'execute_code' @{ action = 'execute'; code = 'var bh = UnityEngine.GameObject.Find("Boss").GetComponent<BossHealth>(); return "inv=" + bh.Invulnerable;' }
    if ($r -match 'inv=False') { break }
}
Wait 500
Code 'A7b phase2 expose' ($P + $B + 'focus.AddObservation(1f); return "phase2=" + bh.IsPhase2 + " exposed=" + exposedN() + " expectCount=" + ft.ExposeCount;')
Code 'A8 victory' ($P + $B + 'bh.TakeDamage(999f); return "state=" + GameManager.Instance.State + " endPanel=" + hud.endPanel.activeSelf + " title=" + hud.endTitle.text;')
Wait 1000
Key 'A9 real M on victory' 'M' ('var tm = TravelMenuUI.Instance; return "travelOpen=" + tm.IsOpen + " selected=" + tm.SelectedScene + " ts=" + UnityEngine.Time.timeScale;')
Shot 'integ_arena_victory_travel'
Key 'A9b real Enter' 'Enter' ('return "traveling=" + TravelService.IsTraveling;')
Start-Sleep -Seconds 3

# ================= Village after the arena =================
Code 'V3 back' ($P + $REG + 'return "scene=" + TravelService.CurrentScene + " pos=" + p.transform.position + " hp=" + ph.Current + "/" + ph.Max + " inv=" + ph.Invulnerable + " mode=" + GameManager.Instance.mode + " state=" + GameManager.Instance.State + " banner=" + banner.title.text + " " + reg;')
Code 'V4 R before' 'return "sinceLoad=" + UnityEngine.Time.timeSinceLevelLoad.ToString("0.00");'
Key 'V4 real R in village' 'R' ('return "sinceLoad=" + UnityEngine.Time.timeSinceLevelLoad.ToString("0.00") + " scene=" + TravelService.CurrentScene + " state=" + GameManager.Instance.State;')
Wait 800
Code 'V4b R after' 'return "sinceLoad=" + UnityEngine.Time.timeSinceLevelLoad.ToString("0.00") + " scene=" + TravelService.CurrentScene;'
Code 'V5 dojo teleport' ($P + (TP '-14.8' '-13.5') + 'pc.SetFacing(UnityEngine.Vector2.left); return "ok";')
Wait 900
Code 'V5b dojo after round trip' ($P + 'var dummy = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>(); var readout = UnityEngine.Object.FindFirstObjectByType<DamageTestReadout>(); readout.ResetStats(); bool isDummy = object.ReferenceEquals(focus.CurrentTarget, dummy); focus.AddObservation(1f); WeakPoint open = null; int ex = 0; foreach (var w in dummy.weakPoints.points) if (w.IsExposed) { ex++; open = w; } if (open != null) open.Shatter(); return "targetIsDummy=" + isDummy + " exposed=" + ex + " readout=" + readout.label.text.Replace("\n", " | ") + " focusLabel=" + hud.focusLabel.text;')
Wait 300
Shot 'integ_dojo_after_round_trip'
Code 'V6 portal' ($P + (TP '0' '-16.6') + 'return "ok";')
Wait 900
Code 'V6b portal interact' ($P + 'bool isPortal = pi.Current is PortalInteractable; string prompt = pi.promptText.text; bool ok = pi.TryInteract(); ' + $ROWS + 'string sel = tm.SelectedScene; bool c = tm.Confirm(); return "currentIsPortal=" + isPortal + " prompt=" + prompt + " interact=" + ok + " rows=" + rows + " selected=" + sel + " confirm=" + c;')
Start-Sleep -Seconds 3
Code 'A10 arena via village portal' ($P + $REG + 'return "scene=" + TravelService.CurrentScene + " pos=" + p.transform.position + " hp=" + ph.Current + "/" + ph.Max + " state=" + GameManager.Instance.State + " " + reg;')
StopPlay

# ================= Session 2: play the arena directly =================
if (-not (StartPlay 'Assets/Scenes/BossArena.unity')) { Log 'PLAY FAILED (arena)'; return }
Wait 800
Code 'D1 arena direct' ($P + $B + $REG + 'return "scene=" + TravelService.CurrentScene + " buildIndex=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex + " pos=" + p.transform.position + " banner=" + banner.title.text + " targetIsBoss=" + object.ReferenceEquals(focus.CurrentTarget, ft) + " " + reg;')
Code 'D2 list' ($P + 'bool o = tm.OpenList(); ' + $ROWS + 'string sel = tm.SelectedScene; float ts = UnityEngine.Time.timeScale; tm.Close(); return "open=" + o + " rows=" + rows + " selected=" + sel + " tsOpen=" + ts + " tsAfter=" + UnityEngine.Time.timeScale + " canAct=" + pc.CanAct;')
Code 'D3 portal' ($P + (TP '0' '-7.5') + 'return "ok";')
Wait 900
Code 'D3b portal interact' ($P + 'bool isPortal = pi.Current is PortalInteractable; bool ok = pi.TryInteract(); string sel = tm.SelectedScene; bool c = tm.Confirm(); return "currentIsPortal=" + isPortal + " interact=" + ok + " selected=" + sel + " confirm=" + c;')
Start-Sleep -Seconds 3
Code 'D4 village via arena portal' ($P + $REG + 'return "scene=" + TravelService.CurrentScene + " pos=" + p.transform.position + " hp=" + ph.Current + "/" + ph.Max + " inv=" + ph.Invulnerable + " banner=" + banner.title.text + " " + reg;')
StopPlay
Log '==== play run end'
