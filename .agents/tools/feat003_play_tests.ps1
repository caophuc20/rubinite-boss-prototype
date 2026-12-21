# FEAT-003 play-mode checks for the Village (NPC dialogue, dojo dummy, readout, camera, travel round trip). Results go to e:/Demo/Temp/mcp_log3.txt.
. e:/Demo/.agents/tools/mcp.ps1
$L = 'e:/Demo/Temp/mcp_log3.txt'
$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var focus = p.GetComponent<FocusSystem>(); var ph = p.GetComponent<PlayerHealth>(); var pc = p.GetComponent<PlayerController>(); var pi = p.GetComponent<PlayerInteractor>(); var dui = DialogueUI.Instance; var tm = TravelMenuUI.Instance; '
$D = 'var dummy = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>(); var readout = UnityEngine.Object.FindFirstObjectByType<DamageTestReadout>(); var board = UnityEngine.Object.FindFirstObjectByType<DummyInteractable>(); var anim = dummy.animator; System.Func<string> st = () => { var h = anim.GetCurrentAnimatorStateInfo(0).shortNameHash; return h == UnityEngine.Animator.StringToHash("Idle") ? "Idle" : h == UnityEngine.Animator.StringToHash("Hit") ? "Hit" : h == UnityEngine.Animator.StringToHash("Breaking") ? "Breaking" : "?"; }; System.Func<string> ro = () => "total=" + readout.Total.ToString("0.##") + " hits=" + readout.Hits + " last=" + readout.LastHit.ToString("0.##") + " weak=" + readout.LastWeak + " dps=" + readout.Dps.ToString("0.00") + " text=" + readout.label.text.Replace("\n", " | "); '
function TP([string]$x, [string]$y) { return 'var tp = new UnityEngine.Vector2(' + $x + 'f, ' + $y + 'f); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; ' }

function Code([string]$label, [string]$code) { McpCode $label $code $L }
function Shot([string]$name) { $r = McpCall 'manage_camera' @{ action = 'screenshot'; screenshot_file_name = $name }; Add-Content $L ("shot " + $name + ": " + $r) }
function Playing { McpCall 'execute_code' @{ action = 'execute'; code = 'return UnityEditor.EditorApplication.isPlaying + "|" + UnityEngine.Time.frameCount;' } }
$FOCUS = 'var gvType = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"); UnityEditor.EditorWindow.GetWindow(gvType, false, null, true).Focus(); var kb = UnityEngine.InputSystem.Keyboard.current; '
function Key([string]$label, [string]$key, [string]$after) {
    Code ($label + ' press') ($FOCUS + 'UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.' + $key + ')); return "queued ' + $key + '";')
    Start-Sleep 0.5
    Code ($label + ' release') ($FOCUS + 'UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState()); ' + $after)
    Start-Sleep 0.4
}

Add-Content $L ('==== run ' + (Get-Date -Format 's'))
Code 'open village' 'if (UnityEditor.EditorApplication.isPlaying) return "already playing"; var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Village.unity"); return s.path + " dirty=" + s.isDirty;'

$ok = (Playing) -match 'True\|'
for ($attempt = 0; $attempt -lt 2 -and -not $ok; $attempt++) {
    if ($attempt -gt 0) { Start-Sleep 5 }
    McpCall 'manage_editor' @{ action = 'play' } | Out-Null
    Start-Sleep 1
    $stable = 0
    for ($i = 0; $i -lt 10; $i++) {
        Start-Sleep 0.5
        $s = Playing
        if ($s -match 'True\|') { $stable++ } else { $stable = 0 }
        if ($stable -ge 2) { $ok = $true; break }
    }
    Add-Content $L "attempt $attempt stable=$ok last=$s"
}
if (-not $ok) { Add-Content $L 'PLAY FAILED'; return }

# ---- banner, plaza, invulnerability ----
Code 'V1 banner' ('var b = UnityEngine.Object.FindFirstObjectByType<MapBanner>(); var hud = UnityEngine.Object.FindFirstObjectByType<GameHUD>(); return "scene=" + TravelService.CurrentScene + " title=" + b.title.text + " alpha=" + b.Alpha.ToString("0.00") + " gm=" + GameManager.Instance.mode + "/" + GameManager.Instance.State + " hint=" + UnityEngine.GameObject.Find("HUD/ControlsHint").GetComponent<UnityEngine.UI.Text>().text + " bossBarRoot=" + (hud.bossBarRoot == null) + " bossName=" + (hud.bossName == null);')
Shot 'feat003_plaza'
Code 'V2 no death' ($P + 'bool inv = ph.Invulnerable; bool hit = ph.TryDamage(5); return "invulnerable=" + inv + " tryDamage5=" + hit + " hp=" + ph.Current + "/" + ph.Max + " dead=" + ph.IsDead + " state=" + GameManager.Instance.State + " pos=" + p.transform.position;')

# ---- camera clamp ----
foreach ($c in @(@('-29', '-19'), @('29', '19'))) {
    Code ('V3 teleport ' + $c[0]) ($P + (TP $c[0] $c[1]) + 'return "ok";')
    Start-Sleep 0.6
    Code ('V3 camera ' + $c[0]) ($P + 'var cam = UnityEngine.Camera.main; var f = cam.GetComponent<CameraFollow2D>(); f.SnapToTarget(); var cp = cam.transform.position; float hh = cam.orthographicSize, hw = hh * cam.aspect; var b = f.arenaBounds; bool inside = cp.x - hw >= b.xMin - 0.01f && cp.x + hw <= b.xMax + 0.01f && cp.y - hh >= b.yMin - 0.01f && cp.y + hh <= b.yMax + 0.01f; return "player=" + p.transform.position + " cam=" + cp + " view=[" + (cp.x - hw).ToString("0.00") + "," + (cp.x + hw).ToString("0.00") + "]x[" + (cp.y - hh).ToString("0.00") + "," + (cp.y + hh).ToString("0.00") + "] bounds=" + b + " inside=" + inside;')
}

# ---- Y-sort: behind and in front of the Blacksmith ----
Code 'V4 behind blacksmith' ($P + (TP '-14.0' '6.6') + 'return "ok";')
Start-Sleep 1.2
Shot 'feat003_ysort_behind'
Code 'V4 behind pos' ($P + 'return "pos=" + p.transform.position;')
Code 'V4 front blacksmith' ($P + (TP '-14.0' '3.5') + 'return "ok";')
Start-Sleep 1.2
Shot 'feat003_ysort_front'

# ---- NPC dialogue ----
$npcs = @(
    @('NPC_ElderHollis', '2.0', '8.2'),
    @('NPC_Brann', '-15.6', '1.3'),
    @('NPC_Mira', '17.0', '1.6'),
    @('NPC_MasterRen', '-19.5', '-13.4'),
    @('NPC_LittleMei', '10.2', '-9.5')
)
foreach ($n in $npcs) {
    Code ('N ' + $n[0] + ' teleport') ($P + (TP $n[1] $n[2]) + 'return "ok";')
    Start-Sleep 0.8
    Code ('N ' + $n[0] + ' talk') ($P + 'var npc = UnityEngine.GameObject.Find("NPCs/' + $n[0] + '").GetComponent<DialogueInteractable>(); bool isCur = object.ReferenceEquals(pi.Current, npc); bool promptOn = pi.promptRoot.activeSelf; string prompt = pi.promptText.text; bool ok = pi.TryInteract(); string bodies = ""; bool canActOpen = pc.CanAct; string nameT = dui.nameText.text; bodies += dui.bodyText.text; for (int i = 1; i < npc.lines.Length; i++) { dui.Advance(); bodies += " / " + dui.bodyText.text; } dui.Advance(); string menu = dui.InMenu ? (dui.menuTitleText.text + " :: " + dui.menuItemsText.text.Replace("\n", " ; ") + " :: " + dui.menuFooterText.text) : "none"; bool openAfter = dui.IsOpen; dui.Close(); return "dist=" + UnityEngine.Vector2.Distance(p.transform.position, npc.transform.position).ToString("0.00") + " current=" + isCur + " prompt=" + promptOn + " \"" + prompt + "\" interact=" + ok + " name=" + nameT + " speaker=" + (dui.Speaker == null ? "-" : dui.Speaker.speakerName) + " canActWhileOpen=" + canActOpen + " blockedWhileOpen=" + (!canActOpen) + " lines=" + bodies + " menu=" + menu + " openAtMenu=" + openAfter + " closed=" + (!dui.IsOpen) + " canActAfter=" + pc.CanAct;')
    Start-Sleep 0.3
}
# Farmer Tomo wanders: teleport next to wherever he is.
Code 'N Tomo teleport' ($P + 'var t = UnityEngine.GameObject.Find("NPCs/NPC_FarmerTomo").transform; var tp = (UnityEngine.Vector2)t.position + new UnityEngine.Vector2(0.9f, 0f); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; return "tomo=" + t.position;')
Start-Sleep 0.8
Code 'N Tomo talk' ($P + 'var npc = UnityEngine.GameObject.Find("NPCs/NPC_FarmerTomo").GetComponent<DialogueInteractable>(); bool isCur = object.ReferenceEquals(pi.Current, npc); bool ok = pi.TryInteract(); string nameT = dui.nameText.text; string body = dui.bodyText.text; dui.Close(); return "current=" + isCur + " interact=" + ok + " name=" + nameT + " body=" + body + " tomoKinematic=" + npc.GetComponent<UnityEngine.Rigidbody2D>().bodyType;')

# Real keys on Brann: E opens, E advances, Esc closes.
Code 'K teleport Brann' ($P + (TP '-15.6' '1.3') + 'return "ok";')
Start-Sleep 0.8
Key 'K E' 'E' ($P + 'return "open=" + dui.IsOpen + " name=" + dui.nameText.text + " line=" + dui.LineIndex + " canAct=" + pc.CanAct + " vel=" + rb.linearVelocity;')
Key 'K E advance' 'E' ($P + 'return "open=" + dui.IsOpen + " line=" + dui.LineIndex + " inMenu=" + dui.InMenu;')
Key 'K Esc' 'Escape' ($P + 'return "open=" + dui.IsOpen + " canAct=" + pc.CanAct + " blocked=" + InputGate.IsBlocked;')
Code 'K ensure closed' ($P + 'if (dui.IsOpen) dui.Close(); return "open=" + dui.IsOpen;')

# ---- Dojo dummy ----
Code 'D1 teleport dojo' ($P + (TP '-14.8' '-13.5') + 'pc.SetFacing(UnityEngine.Vector2.left); return "ok";')
Start-Sleep 0.8
Code 'D2 focus + shatter' ($P + $D + 'string cur = focus.CurrentTarget == null ? "null" : (object.ReferenceEquals(focus.CurrentTarget, dummy) ? "dummy" : "other"); int targets = FocusTargets.All.Count; readout.ResetStats(); focus.AddObservation(1f); int exposed = 0; WeakPoint open = null; foreach (var w in dummy.weakPoints.points) if (w.IsExposed) { exposed++; open = w; } string wpPos = open != null ? open.transform.position.ToString("F2") : "-"; bool inBounds = open != null && dummy.body.bounds.Contains(new UnityEngine.Vector3(open.transform.position.x, open.transform.position.y, dummy.body.bounds.center.z)); if (open != null) open.Shatter(); string labels = ""; foreach (var dn in UnityEngine.Object.FindObjectsByType<DamageNumber>(UnityEngine.FindObjectsSortMode.None)) labels += "[" + dn.Label.Replace("\n", "\\n") + "]"; return "target=" + cur + " targets=" + targets + " exposed=" + exposed + " wp=" + wpPos + " wpInSprite=" + inBounds + " " + ro() + " damageNumbers=" + labels + " anim=" + st() + " acc=" + dummy.Accumulated;')
Start-Sleep 0.15
Shot 'feat003_dojo_damage'
Code 'D3 token' ($P + $D + 'dummy.ReceiveStrike(0.25f, false, dummy.transform.position); string labels = ""; foreach (var dn in UnityEngine.Object.FindObjectsByType<DamageNumber>(UnityEngine.FindObjectsSortMode.None)) labels += "[" + dn.Label.Replace("\n", "\\n") + "]"; return ro() + " anim=" + st() + " numbers=" + labels;')
Start-Sleep 1.0
Code 'D4 hit back to idle' ($P + $D + 'return "anim=" + st() + " " + ro();')
Code 'D5 real lunge' ($P + $D + 'var strike = p.GetComponent<PlayerStrike>(); pc.SetFacing(UnityEngine.Vector2.left); typeof(PlayerStrike).GetMethod("TryStrike", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(strike, null); return "striking=" + strike.IsStriking + " pos=" + p.transform.position;')
Start-Sleep 0.8
Code 'D5b after lunge' ($P + $D + 'float expectDps = readout.Total / 5f; return ro() + " expectedDps(all within 5s)=" + expectDps.ToString("0.00") + " pos=" + p.transform.position;')
Code 'D6 break' ($P + $D + 'float need = 100f - dummy.Accumulated; dummy.ReceiveStrike(need, false, dummy.transform.position); return "dealt=" + need.ToString("0.##") + " broken=" + dummy.IsBroken + " canBeStruck=" + dummy.CanBeStruck + " observable=" + dummy.Observable + " anim=" + st() + " " + ro();')
Start-Sleep 0.5
Shot 'feat003_dummy_breaking'
Code 'D6b while broken' ($P + $D + 'float before = readout.Total; dummy.ReceiveStrike(5f, false, dummy.transform.position); return "ignoredWhileBroken=" + (readout.Total == before) + " anim=" + st() + " broken=" + dummy.IsBroken;')
$t0 = Get-Date
for ($i = 0; $i -lt 12; $i++) {
    Start-Sleep 0.5
    $r = McpCall 'execute_code' @{ action = 'execute'; code = ($D + 'return "broken=" + dummy.IsBroken + " anim=" + st() + " acc=" + dummy.Accumulated + " t=" + UnityEngine.Time.time.ToString("0.00");') }
    if ($r -match 'broken=False') { break }
}
Add-Content $L ("D7 rebuilt after ~" + ((Get-Date) - $t0).TotalSeconds.ToString('0.0') + " s wall: " + $r)
Code 'D8 interact reset' ($P + $D + (TP '-12.2' '-14.6') + 'dummy.ReceiveStrike(1f, false, dummy.transform.position); return "before " + ro();')
Start-Sleep 0.8
Code 'D8b interact' ($P + $D + 'bool isBoard = object.ReferenceEquals(pi.Current, board); string prompt = pi.promptText.text; bool ok = pi.TryInteract(); return "currentIsBoard=" + isBoard + " prompt=" + prompt + " interact=" + ok + " after " + ro();')
Code 'D9 auto reset setup' ($P + $D + 'dummy.ReceiveStrike(2f, false, dummy.transform.position); return "t=" + UnityEngine.Time.time.ToString("0.00") + " " + ro();')
Start-Sleep 7
Code 'D9b auto reset' ($P + $D + 'return "t=" + UnityEngine.Time.time.ToString("0.00") + " " + ro();')

# ---- travel round trip ----
Code 'T1 M list in village' ($P + (TP '0' '-3') + 'bool opened = tm.OpenList(); string rows = ""; for (int i = 0; i < tm.rows.Length; i++) rows += "[" + tm.rows[i].text.Trim() + "]"; return "opened=" + opened + " rows=" + rows + " selected=" + tm.SelectedScene + " paused=" + TimeController.Instance.IsPaused + " ts=" + UnityEngine.Time.timeScale + " blocked=" + InputGate.IsBlocked;')
Start-Sleep 0.5
Shot 'feat003_travel_menu'
Code 'T2 confirm arena' 'bool ok = TravelMenuUI.Instance.Confirm(); return "confirm=" + ok + " traveling=" + TravelService.IsTraveling;'
Start-Sleep 3
Code 'T3 in arena' ($P + 'var b = UnityEngine.Object.FindFirstObjectByType<MapBanner>(); return "scene=" + TravelService.CurrentScene + " pos=" + p.transform.position + " rb=" + rb.position + " hp=" + ph.Current + "/" + ph.Max + " banner=" + b.title.text + " traveling=" + TravelService.IsTraveling + " inv=" + ph.Invulnerable + " gm=" + GameManager.Instance.mode;')
Code 'T4 damage in arena' ($P + (TP '0' '-40') + 'bool h = ph.TryDamage(1); return "hit=" + h + " hp=" + ph.Current;')
Start-Sleep 1.5
Code 'T4b damage 2' ($P + 'bool h = ph.TryDamage(1); ph.Invulnerable = true; return "hit=" + h + " hp=" + ph.Current;')
Code 'T5 portal' ($P + (TP '0' '-7.5') + 'return "ok";')
Start-Sleep 0.8
Code 'T5b portal interact' ($P + 'var boss = UnityEngine.GameObject.Find("Boss").GetComponent<BossController>(); bool isPortal = pi.Current is PortalInteractable; bool ok = pi.TryInteract(); string sel = tm.SelectedScene; bool c = tm.Confirm(); return "bossState=" + boss.State + " currentIsPortal=" + isPortal + " interact=" + ok + " selected=" + sel + " confirm=" + c + " hpBefore=" + ph.Current;')
Start-Sleep 3
Code 'T6 back in village' ($P + 'var b = UnityEngine.Object.FindFirstObjectByType<MapBanner>(); return "scene=" + TravelService.CurrentScene + " pos=" + p.transform.position + " hp=" + ph.Current + "/" + ph.Max + " banner=" + b.title.text + " inv=" + ph.Invulnerable;')
Code 'T7 M to arena again' 'var tm = TravelMenuUI.Instance; bool o = tm.OpenList(); string sel = tm.SelectedScene; bool c = tm.Confirm(); return "open=" + o + " selected=" + sel + " confirm=" + c;'
Start-Sleep 3.5
Code 'T8 arena mid fight' ($P + (TP '0' '-40') + 'var boss = UnityEngine.GameObject.Find("Boss").GetComponent<BossController>(); bool h = ph.TryDamage(1); return "scene=" + TravelService.CurrentScene + " bossState=" + boss.State + " gm=" + GameManager.Instance.State + " hit=" + h + " hp=" + ph.Current;')
Start-Sleep 1.5
Code 'T8b M mid fight' ($P + 'var boss = UnityEngine.GameObject.Find("Boss").GetComponent<BossController>(); string bs = boss.State.ToString(); bool o = tm.OpenList(); string all = ""; foreach (var t in tm.GetComponentsInChildren<UnityEngine.UI.Text>(true)) all += t.text + "|"; string sel = tm.SelectedScene; bool c = tm.Confirm(); return "bossState=" + bs + " open=" + o + " selected=" + sel + " confirm=" + c + " noConfirmText=" + !(all.Contains("Leaving") || all.Contains("?")) + " hp=" + ph.Current;')
Start-Sleep 3
Code 'T9 village again' ($P + 'return "scene=" + TravelService.CurrentScene + " pos=" + p.transform.position + " hp=" + ph.Current + "/" + ph.Max + " ts=" + UnityEngine.Time.timeScale + " blocked=" + InputGate.IsBlocked;')
Key 'T10 real M' 'M' ('return "open=" + TravelMenuUI.Instance.IsOpen + " paused=" + TimeController.Instance.IsPaused;')
Key 'T10 real Esc' 'Escape' ('return "open=" + TravelMenuUI.Instance.IsOpen + " paused=" + TimeController.Instance.IsPaused + " ts=" + UnityEngine.Time.timeScale;')

McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 50 } | ForEach-Object { Add-Content $L ('console: ' + $_) }
McpCall 'manage_editor' @{ action = 'stop' } | ForEach-Object { Add-Content $L ('stop: ' + $_) }
