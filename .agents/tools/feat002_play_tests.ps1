# FEAT-002 play-mode checks for the boss arena (portal, travel menu, travel, banner). Results go to e:/Demo/Temp/mcp_log2.txt.
. e:/Demo/.agents/tools/mcp.ps1
$L = 'e:/Demo/Temp/mcp_log2.txt'
$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var focus = p.GetComponent<FocusSystem>(); var ph = p.GetComponent<PlayerHealth>(); var pc = p.GetComponent<PlayerController>(); var pi = p.GetComponent<PlayerInteractor>(); var boss = UnityEngine.GameObject.Find("Boss"); var bc = boss.GetComponent<BossController>(); var ft = boss.GetComponent<BossFocusTarget>(); var bh = boss.GetComponent<BossHealth>(); var tm = TravelMenuUI.Instance; var portal = UnityEngine.Object.FindFirstObjectByType<PortalInteractable>(); '
$ROWS = 'string rows = ""; for (int i = 0; i < tm.rows.Length; i++) rows += "[" + tm.rows[i].text.Trim() + " c=" + UnityEngine.ColorUtility.ToHtmlStringRGB(tm.rows[i].color) + "]"; string all = ""; foreach (var t in tm.GetComponentsInChildren<UnityEngine.UI.Text>(true)) all += t.text + "|"; '

function Code([string]$label, [string]$code) { McpCode $label $code $L }
function Shot([string]$name) { $r = McpCall 'manage_camera' @{ action = 'screenshot'; screenshot_file_name = $name }; Add-Content $L ("shot " + $name + ": " + $r) }
function Playing { McpCall 'execute_code' @{ action = 'execute'; code = 'return UnityEditor.EditorApplication.isPlaying + "|" + UnityEngine.Time.frameCount;' } }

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

Code 'T1 banner' ('var b = UnityEngine.Object.FindFirstObjectByType<MapBanner>(); return "title=" + b.title.text + " alpha=" + b.Alpha.ToString("0.00") + " sinceLoad=" + UnityEngine.Time.timeSinceLevelLoad.ToString("0.00") + " traveling=" + TravelService.IsTraveling;')
Shot 'feat002_banner'
Code 'T1b banner' ('var b = UnityEngine.Object.FindFirstObjectByType<MapBanner>(); return "title=" + b.title.text + " alpha=" + b.Alpha.ToString("0.00") + " sinceLoad=" + UnityEngine.Time.timeSinceLevelLoad.ToString("0.00");')
Code 'T2 setup' ($P + 'ph.Invulnerable = true; var pos = new UnityEngine.Vector2(0f, -7.5f); rb.position = pos; p.transform.position = pos; rb.linearVelocity = UnityEngine.Vector2.zero; return "bossState=" + bc.State + " gm=" + GameManager.Instance.State;')
for ($i = 0; $i -lt 3; $i++) {
    Start-Sleep 0.4
    Code ('T2 poll ' + $i) ($P + 'return "frame=" + UnityEngine.Time.frameCount + " pos=" + p.transform.position + " all=" + Interactable.All.Count + " blocked=" + InputGate.IsBlocked + " dead=" + ph.IsDead + " current=" + (pi.Current != null) + " prompt=" + pi.promptRoot.activeSelf + " piEnabled=" + pi.isActiveAndEnabled + " ts=" + UnityEngine.Time.timeScale + " paused=" + TimeController.Instance.IsPaused;')
}
Code 'T3 portal prompt + interact' ($P + 'bool isPortal = object.ReferenceEquals(pi.Current, portal); bool promptOn = pi.promptRoot.activeSelf; string promptText = pi.promptText.text; var stateBefore = bc.State; bool ok = pi.TryInteract(); ' + $ROWS + 'return "pos=" + p.transform.position + " distToPortal=" + UnityEngine.Vector2.Distance(p.transform.position, portal.transform.position).ToString("0.00") + " currentIsPortal=" + isPortal + " promptActive=" + promptOn + " prompt=" + promptText + " promptPos=" + pi.promptRoot.transform.position + " bossState=" + stateBefore + " gm=" + GameManager.Instance.State + " interact=" + ok + " open=" + tm.IsOpen + " blocked=" + InputGate.IsBlocked + " paused=" + TimeController.Instance.IsPaused + " ts=" + UnityEngine.Time.timeScale + " selected=" + tm.Selected + " rows=" + rows + " texts=" + all + " hasLeaving=" + (all.Contains("Leaving") || all.Contains("resets"));')
Start-Sleep 1
Shot 'feat002_travel_menu'
Code 'T4 paused held, close' ($P + 'float held = UnityEngine.Time.timeScale; bool canActOpen = pc.CanAct; tm.Close(); return "tsHeld=" + held + " canActWhileOpen=" + canActOpen + " open=" + tm.IsOpen + " blocked=" + InputGate.IsBlocked + " paused=" + TimeController.Instance.IsPaused + " ts=" + UnityEngine.Time.timeScale + " canAct=" + pc.CanAct;')
Code 'T5 OpenList (M path)' ($P + 'bool opened = tm.OpenList(); ' + $ROWS + 'bool confirm = tm.Confirm(); bool stillOpen = tm.IsOpen; tm.Close(); return "opened=" + opened + " current=" + TravelService.CurrentScene + " canLoadVillage=" + TravelService.CanLoad("Village") + " selected=" + tm.Selected + " rows=" + rows + " confirmWithNothing=" + confirm + " stillOpen=" + stillOpen + " afterClose ts=" + UnityEngine.Time.timeScale + " canAct=" + pc.CanAct;')
# Real keyboard: M opens, Esc closes (Input System queued events with the Game view focused).
$FOCUS = 'var gvType = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"); UnityEditor.EditorWindow.GetWindow(gvType, false, null, true).Focus(); var kb = UnityEngine.InputSystem.Keyboard.current; '
function Key([string]$label, [string]$key) {
    Code ($label + ' press') ($FOCUS + 'UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.' + $key + ')); return "queued ' + $key + ' focused=" + UnityEditor.EditorWindow.focusedWindow;')
    Start-Sleep 0.4
    Code ($label + ' release') ($FOCUS + 'UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState()); return "open=" + TravelMenuUI.Instance.IsOpen + " paused=" + TimeController.Instance.IsPaused + " ts=" + UnityEngine.Time.timeScale + " blocked=" + InputGate.IsBlocked;')
    Start-Sleep 0.4
}
Key 'T6 M' 'M'
Key 'T6 S (no selectable row)' 'S'
Key 'T6 Esc' 'Escape'
Key 'T6 M again' 'M'
Key 'T6 M closes' 'M'
Code 'T6z ensure closed' 'if (TravelMenuUI.Instance.IsOpen) TravelMenuUI.Instance.Close(); return "open=" + TravelMenuUI.Instance.IsOpen + " ts=" + UnityEngine.Time.timeScale;'
# Take 2 damage, then travel to the arena again.
Code 'T7 damage 1' ($P + 'ph.Invulnerable = false; var pos = new UnityEngine.Vector2(0f, -40f); rb.position = pos; p.transform.position = pos; bool hit = ph.TryDamage(1); return "hit=" + hit + " hp=" + ph.Current;')
Start-Sleep 1.5
Code 'T7b damage 2' ($P + 'bool hit = ph.TryDamage(1); ph.Invulnerable = true; return "hit=" + hit + " hp=" + ph.Current + " bossState=" + bc.State;')
Code 'T8 travel' ('bool ok = TravelService.Travel("BossArena", "FromVillage"); return "travel=" + ok + " traveling=" + TravelService.IsTraveling + " blocked=" + InputGate.IsBlocked + " frame=" + UnityEngine.Time.frameCount;')
Start-Sleep 0.2
Code 'T8b mid fade' ('var f = UnityEngine.GameObject.Find("TravelFader"); var img = f.GetComponentInChildren<UnityEngine.UI.Image>(true); return "faderAlpha=" + img.color.a.ToString("0.00") + " enabled=" + img.enabled + " sorting=" + f.GetComponent<UnityEngine.Canvas>().sortingOrder + " blocked=" + InputGate.IsBlocked + " sinceLoad=" + UnityEngine.Time.timeSinceLevelLoad.ToString("0.00");')
Start-Sleep 1.5
Code 'T9 arrived' ($P + 'var f = UnityEngine.GameObject.Find("TravelFader"); var img = f.GetComponentInChildren<UnityEngine.UI.Image>(true); var b = UnityEngine.Object.FindFirstObjectByType<MapBanner>(); return "scene=" + TravelService.CurrentScene + " sinceLoad=" + UnityEngine.Time.timeSinceLevelLoad.ToString("0.00") + " playerPos=" + p.transform.position + " rbPos=" + rb.position + " hp=" + ph.Current + "/" + ph.Max + " traveling=" + TravelService.IsTraveling + " faderAlpha=" + img.color.a.ToString("0.00") + " banner=" + b.title.text + " alpha=" + b.Alpha.ToString("0.00") + " blocked=" + InputGate.IsBlocked + " ts=" + UnityEngine.Time.timeScale + " bossState=" + bc.State + " pending=" + TravelService.PendingSpawnId;')
Code 'T10 boss runs (invulnerable player)' ($P + 'ph.Invulnerable = true; return "bossState=" + bc.State;')
$states = @()
for ($i = 0; $i -lt 8; $i++) {
    Start-Sleep 0.7
    $states += (McpCall 'execute_code' @{ action = 'execute'; code = 'return UnityEngine.GameObject.Find("Boss").GetComponent<BossController>().State.ToString();' })
}
Add-Content $L ("T10b boss states: " + (($states | ForEach-Object { if ($_ -match '"result":"([^"]+)"') { $matches[1] } else { $_ } }) -join ','))
Code 'T11 phase2 damage' ($P + 'var pos = new UnityEngine.Vector2(0f, -40f); rb.position = pos; p.transform.position = pos; bh.TakeDamage(bh.Current - 45f); return "hp=" + bh.Current + " phase2=" + bh.IsPhase2;')
for ($i = 0; $i -lt 12; $i++) {
    Start-Sleep 1
    $r = McpCall 'execute_code' @{ action = 'execute'; code = 'var bh = UnityEngine.GameObject.Find("Boss").GetComponent<BossHealth>(); return "inv=" + bh.Invulnerable;' }
    if ($r -match 'inv=False') { break }
}
Start-Sleep 0.5
Code 'T12 phase2 expose' ($P + 'bool isBoss = object.ReferenceEquals(focus.CurrentTarget, ft); focus.AddObservation(1f); int exposed = 0; var pts = ft.weakPoints.points; for (int i = 0; i < pts.Length; i++) if (pts[i].IsExposed) exposed++; return "phase2=" + bh.IsPhase2 + " inv=" + bh.Invulnerable + " currentIsBoss=" + isBoss + " exposedPhase2=" + exposed + " count=" + ft.ExposeCount + " bossState=" + bc.State;')
Code 'T13 victory' ($P + 'bh.TakeDamage(999f); var hud = UnityEngine.Object.FindFirstObjectByType<GameHUD>(); return "state=" + GameManager.Instance.State + " hp=" + bh.Current + " endPanel=" + hud.endPanel.activeSelf + " title=" + hud.endTitle.text;')
Start-Sleep 1
Shot 'feat002_victory'
McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 50 } | ForEach-Object { Add-Content $L ('console: ' + $_) }
McpCall 'manage_editor' @{ action = 'stop' } | ForEach-Object { Add-Content $L ('stop: ' + $_) }
