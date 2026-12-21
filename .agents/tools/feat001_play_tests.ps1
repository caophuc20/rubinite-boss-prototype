# FEAT-001 play-mode checks for the boss arena. Results are appended to e:/Demo/Temp/mcp_log.txt.
. e:/Demo/.agents/tools/mcp.ps1
$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var focus = p.GetComponent<FocusSystem>(); var ph = p.GetComponent<PlayerHealth>(); var pc = p.GetComponent<PlayerController>(); var boss = UnityEngine.GameObject.Find("Boss"); var ft = boss.GetComponent<BossFocusTarget>(); var bh = boss.GetComponent<BossHealth>(); '

function Playing { $r = McpCall 'execute_code' @{ action = 'execute'; code = 'return UnityEditor.EditorApplication.isPlaying + "|" + UnityEngine.Time.frameCount;' }; return $r }

# Enter play mode (retry after ~5 s if it bounces), then require two stable polls.
$ok = (Playing) -match 'True\|'
for ($attempt = 0; $attempt -lt 2 -and -not $ok; $attempt++) {
    if ($attempt -gt 0) { Start-Sleep 5 }
    McpCall 'manage_editor' @{ action = 'play' } | Out-Null
    Start-Sleep 3
    $stable = 0
    for ($i = 0; $i -lt 8; $i++) {
        Start-Sleep 1.5
        $s = Playing
        if ($s -match 'True\|') { $stable++ } else { $stable = 0 }
        if ($stable -ge 2) { $ok = $true; break }
    }
    Add-Content e:/Demo/Temp/mcp_log.txt "attempt $attempt stable=$ok last=$s"
}
if (-not $ok) { Add-Content e:/Demo/Temp/mcp_log.txt 'PLAY FAILED'; return }

McpCode 'S0 setup' ($P + 'ph.Invulnerable = true; var pos = new UnityEngine.Vector2(0f, -40f); rb.position = pos; p.transform.position = pos; return "hp=" + bh.Current + " state=" + GameManager.Instance.State + " ts=" + UnityEngine.Time.timeScale;')
Start-Sleep 1
McpCode 'S1 far focus+shatter' ($P + 'float dist = UnityEngine.Vector2.Distance(p.transform.position, boss.transform.position); bool isBoss = object.ReferenceEquals(focus.CurrentTarget, ft); float hp0 = bh.Current; focus.AddObservation(1f); int exposed = 0; WeakPoint first = null; var pts = ft.weakPoints.points; for (int i = 0; i < pts.Length; i++) { if (pts[i].IsExposed) { exposed++; if (first == null) first = pts[i]; } } if (first != null) first.Shatter(); return "dist=" + dist.ToString("0.0") + " currentIsBoss=" + isBoss + " targets=" + FocusTargets.All.Count + " exposedAfterAdd1=" + exposed + " hpBefore=" + hp0 + " hpAfterShatter=" + bh.Current;')
Start-Sleep 0.5
McpCode 'S2 token strike start' ($P + 'var pos = (UnityEngine.Vector2)boss.transform.position + new UnityEngine.Vector2(0f, -1.6f); rb.position = pos; p.transform.position = pos; rb.linearVelocity = UnityEngine.Vector2.zero; pc.SetFacing(UnityEngine.Vector2.up); var st = p.GetComponent<PlayerStrike>(); var m = typeof(PlayerStrike).GetMethod("TryStrike", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); float hp0 = bh.Current; bool canAct = pc.CanAct; m.Invoke(st, null); return "hpBefore=" + hp0 + " canAct=" + canAct + " striking=" + st.IsStriking;')
Start-Sleep 1
McpCode 'S3 token strike result' ($P + 'return "hpAfterToken=" + bh.Current + " striking=" + p.GetComponent<PlayerStrike>().IsStriking;')
McpCode 'S4 input gate' ($P + 'var o = new object(); bool before = pc.CanAct; InputGate.Acquire(o); bool blocked = InputGate.IsBlocked; bool during = pc.CanAct; int f = InputGate.LastChangeFrame; InputGate.Release(o); bool after = pc.CanAct; return "canActBefore=" + before + " blocked=" + blocked + " canActWhileAcquired=" + during + " canActAfterRelease=" + after + " lastChangeFrame=" + f + " frame=" + UnityEngine.Time.frameCount;')
McpCode 'S5 pause on' 'TimeController.Instance.SetPaused(true); return "ts=" + UnityEngine.Time.timeScale + " paused=" + TimeController.Instance.IsPaused + " frame=" + UnityEngine.Time.frameCount;'
Start-Sleep 1.5
McpCode 'S6 pause held' 'float held = UnityEngine.Time.timeScale; int f = UnityEngine.Time.frameCount; TimeController.Instance.SetPaused(false); return "tsAfterFrames=" + held + " frame=" + f + " tsAfterUnpause=" + UnityEngine.Time.timeScale + " paused=" + TimeController.Instance.IsPaused;'
Start-Sleep 0.5
McpCode 'S6b unpause held' 'return "ts=" + UnityEngine.Time.timeScale + " frame=" + UnityEngine.Time.frameCount;'
McpCode 'S7 phase2 damage' ($P + 'var pos = new UnityEngine.Vector2(0f, -40f); rb.position = pos; p.transform.position = pos; bh.TakeDamage(bh.Current - 45f); return "hp=" + bh.Current + " phase2=" + bh.IsPhase2;')
for ($i = 0; $i -lt 10; $i++) {
    Start-Sleep 1
    $r = McpCall 'execute_code' @{ action = 'execute'; code = 'var bh = UnityEngine.GameObject.Find("Boss").GetComponent<BossHealth>(); return "inv=" + bh.Invulnerable;' }
    if ($r -match 'inv=False') { break }
}
Start-Sleep 0.5
McpCode 'S8 phase2 expose' ($P + 'bool isBoss = object.ReferenceEquals(focus.CurrentTarget, ft); focus.AddObservation(1f); int exposed = 0; var pts = ft.weakPoints.points; for (int i = 0; i < pts.Length; i++) if (pts[i].IsExposed) exposed++; return "phase2=" + bh.IsPhase2 + " inv=" + bh.Invulnerable + " currentIsBoss=" + isBoss + " exposedPhase2=" + exposed + " fill=" + ft.FillTime + " count=" + ft.ExposeCount;')
McpCode 'S9 victory' ($P + 'bh.TakeDamage(999f); var hud = UnityEngine.Object.FindFirstObjectByType<GameHUD>(); return "state=" + GameManager.Instance.State + " hp=" + bh.Current + " endPanel=" + hud.endPanel.activeSelf + " title=" + hud.endTitle.text;')
Start-Sleep 1
McpCode 'S10 press R' 'var gvType = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"); UnityEditor.EditorWindow.GetWindow(gvType, false, null, true).Focus(); var kb = UnityEngine.InputSystem.Keyboard.current; if (kb == null) return "no keyboard"; UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.R)); return "queued R frame=" + UnityEngine.Time.frameCount;'
Start-Sleep 1
McpCode 'S10b release R' 'var kb = UnityEngine.InputSystem.Keyboard.current; UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState()); var bh = UnityEngine.GameObject.Find("Boss").GetComponent<BossHealth>(); return "afterR state=" + GameManager.Instance.State + " hp=" + bh.Current + " frame=" + UnityEngine.Time.frameCount + " levelLoadTime=" + UnityEngine.Time.timeSinceLevelLoad.ToString("0.00");'
Start-Sleep 1
McpCode 'S11 state' 'var bh = UnityEngine.GameObject.Find("Boss").GetComponent<BossHealth>(); return "state=" + GameManager.Instance.State + " hp=" + bh.Current + " sinceLoad=" + UnityEngine.Time.timeSinceLevelLoad.ToString("0.00") + " gateBlocked=" + InputGate.IsBlocked + " ts=" + UnityEngine.Time.timeScale + " playing=" + UnityEditor.EditorApplication.isPlaying;'
McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain' } | ForEach-Object { Add-Content e:/Demo/Temp/mcp_log.txt ('console: ' + $_) }

