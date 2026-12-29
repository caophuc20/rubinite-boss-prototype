# In-place strike checks (no lunge). Reuses the driver from player_play.ps1 (header only, nothing in it runs).
# Village: standing / holding-move displacement, dojo dummy (weak 15, body 0.25 near and far, miss beyond reach), RMB dash.
# Sakura Falls: strike splash on water. Boss Arena: exposed weak point = 15. Log: e:/Demo/Temp/mcp_log_strike.txt
$src = Get-Content e:/Demo/.agents/tools/player_play.ps1 -Raw
Invoke-Expression $src.Substring(0, $src.IndexOf("Log ('==== player play run"))
$L = 'e:/Demo/Temp/mcp_log_strike.txt'

Log ('==== strike play run ' + (Get-Date -Format 's')) | Out-Null
Code 'reset counters' 'foreach (var k in new[] { "strike", "dodge", "jump", "land", "hooked", "retry", "lost" }) UnityEditor.SessionState.EraseInt("pl_" + k); return "ok";' | Out-Null
McpCall 'manage_editor' @{ action = 'stop' } | Out-Null; Start-Sleep -Seconds 3
McpCall 'read_console' @{ action = 'clear' } | Out-Null
if (-not (StartPlay 'Assets/Scenes/Village.unity')) { Log 'PLAY FAILED (village)' | Out-Null; return }
Start-Sleep -Seconds 3
Code 'fields' ($P + 'return "reach=" + ps.attackReach + " active=" + ps.activeDuration + " tipDistance=" + ps.tipDistance + " tipRadius=" + ps.tipRadius + " recHit=" + ps.recoveryOnHit + " recMiss=" + ps.recoveryOnMiss + " cooldown=" + ps.cooldown + " token=" + ps.tokenDamage;') | Out-Null

# ---- (1) in place: standing still, then holding move right during the attack ----
$S1 = 'UnityEngine.Vector2 before = UnityEngine.Vector2.zero, after = UnityEngine.Vector2.zero; float maxDev = 0f, maxV = 0f; bool track = false; int s0 = 0; string r = ""; ' +
    'Tick = (tt) => { if (track) { maxDev = UnityEngine.Mathf.Max(maxDev, (rb.position - before).magnitude); maxV = UnityEngine.Mathf.Max(maxV, rb.linearVelocity.magnitude); } }; ' +
    'At(0f, () => { TPv(new UnityEngine.Vector2(0f, -3f)); st.Fill(); }); ' +
    'At(0.5f, () => { before = rb.position; s0 = C("strike"); track = true; MQ(rb.position + Ctr + new UnityEngine.Vector2(3f, 0f), 1); }); At(0.55f, () => MQ(rb.position + Ctr + new UnityEngine.Vector2(3f, 0f), 0)); ' +
    'At(1.5f, () => { track = false; after = rb.position; float d = (after - before).magnitude; r = (d < 0.05f && C("strike") - s0 == 1 ? "PASS" : "FAIL") + " standing strike+" + (C("strike") - s0) + " before=" + before.ToString("F4") + " after=" + after.ToString("F4") + " moved=" + d.ToString("0.0000") + " maxDev=" + maxDev.ToString("0.0000") + " maxVel=" + maxV.ToString("0.00"); Rec(r); }); ' +
    'At(1.8f, () => { maxDev = 0f; maxV = 0f; SetMove(new UnityEngine.Vector2(1f, 0f)); }); ' +
    'At(2.1f, () => { before = rb.position; s0 = C("strike"); track = true; Rec("direct strike while holding move=" + ps.TryStrikeToward(UnityEngine.Vector2.up)); }); ' +
    'At(2.2f, () => Rec("holding move, 0.1s in: striking=" + ps.IsStriking + " vel=" + rb.linearVelocity.ToString("F2"))); ' +
    'At(2.5f, () => Rec("holding move, 0.4s in: striking=" + ps.IsStriking + " canAct=" + pc.CanAct + " vel=" + rb.linearVelocity.ToString("F2") + " movedSoFar=" + (rb.position - before).magnitude.ToString("0.0000"))); ' +
    'At(2.9f, () => { track = false; Rec("holding move, 0.8s in: canAct=" + pc.CanAct + " vel=" + rb.linearVelocity.ToString("F2") + " moved=" + (rb.position - before).magnitude.ToString("0.00") + " (moves again after recovery)"); SetMove(UnityEngine.Vector2.zero); }); ' +
    'At(3.1f, () => { ih.enabled = true; }); '
Drive '(1) in place' $S1 4

# ---- (2) dojo dummy: weak 15 from 1.6 u, body 0.25 from 1.6 u and 3.3 u, nothing from 5 u; attack screenshot ----
$S2 = 'var dm = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>(); string amounts = ""; dm.OnStruck += (amt, weak) => amounts += amt.ToString("0.##") + (weak ? "(weak)" : "") + ","; UnityEngine.Vector2 dp = dm.transform.position; UnityEngine.Vector2 bp = UnityEngine.Vector2.zero; bool shot = false, armShot = false; string log = ""; ' +
    'Tick = (tt) => { if (armShot && !shot && ps.IsStriking) { shot = true; Shot("strike_inplace_dojo"); } }; ' +
    'At(0f, () => { TPv(dp + new UnityEngine.Vector2(-1.6f, 0f)); st.Fill(); }); ' +
    'At(1.0f, () => { fs.AddObservation(1f); WeakPoint wp = null; foreach (var w in dm.GetComponentsInChildren<WeakPoint>()) if (w.IsExposed) wp = w; log += "exposed=" + (wp != null); bp = rb.position; if (wp != null) { log += " wpDist=" + UnityEngine.Vector2.Distance(rb.position + Ctr, wp.transform.position).ToString("0.00"); MQ(wp.transform.position, 1); } }); ' +
    'At(1.05f, () => MQ(dp + UnityEngine.Vector2.up * 0.8f, 0)); ' +
    'At(1.4f, () => { log += " weak:" + amounts + " moved=" + (rb.position - bp).magnitude.ToString("0.0000"); amounts = ""; foreach (var w in dm.GetComponentsInChildren<WeakPoint>()) w.Close(); TPv(dp + new UnityEngine.Vector2(-1.6f, 0f)); }); ' +
    'At(1.7f, () => { armShot = true; bp = rb.position; MQ(dp + UnityEngine.Vector2.up * 0.8f, 1); }); At(1.75f, () => MQ(dp + UnityEngine.Vector2.up * 0.8f, 0)); ' +
    'At(2.6f, () => { log += " | body@1.6:" + amounts + " moved=" + (rb.position - bp).magnitude.ToString("0.0000"); amounts = ""; TPv(dp + new UnityEngine.Vector2(-3.3f, 0f)); }); ' +
    'At(2.9f, () => { bp = rb.position; MQ(dp + UnityEngine.Vector2.up * 0.8f, 1); }); At(2.95f, () => MQ(dp + UnityEngine.Vector2.up * 0.8f, 0)); ' +
    'At(3.8f, () => { log += " | body@3.3:" + amounts + " moved=" + (rb.position - bp).magnitude.ToString("0.0000"); amounts = ""; TPv(dp + new UnityEngine.Vector2(-5f, 0f)); }); ' +
    'At(4.1f, () => { MQ(dp + UnityEngine.Vector2.up * 0.8f, 1); }); At(4.15f, () => MQ(dp + UnityEngine.Vector2.up * 0.8f, 0)); ' +
    'At(5.0f, () => { log += " | body@5:" + (amounts == "" ? "none" : amounts); bool pass = log.Contains("weak:15(weak),") && log.Contains("body@1.6:0.25,") && log.Contains("body@3.3:0.25,") && log.Contains("body@5:none"); Rec((pass ? "PASS" : "FAIL") + " dummy " + log); }); '
Drive '(2) dummy' $S2 6
Convert-Shot 'strike_inplace_dojo'

# ---- (3) RMB dash still moves and costs 25 ----
$S3 = 'UnityEngine.Vector2 before = UnityEngine.Vector2.zero; float sta0 = 0f; int d0 = 0; ' +
    'At(0f, () => { TPv(new UnityEngine.Vector2(0f, -3f)); st.Fill(); }); ' +
    'At(0.5f, () => { before = rb.position; sta0 = st.Current; d0 = C("dodge"); MQ(rb.position + Ctr + new UnityEngine.Vector2(3f, 0f), 2); }); At(0.55f, () => MQ(rb.position + Ctr + new UnityEngine.Vector2(3f, 0f), 0)); ' +
    'At(0.56f, () => Rec("sta right after dash " + sta0.ToString("0.0") + "->" + st.Current.ToString("0.0"))); ' +
    'At(1.3f, () => { float d = (rb.position - before).magnitude; bool pass = C("dodge") - d0 == 1 && d > 1f; Rec((pass ? "PASS" : "FAIL") + " RMB dash dodges+" + (C("dodge") - d0) + " moved=" + d.ToString("0.00") + " staNow=" + st.Current.ToString("0.0")); }); '
Drive '(3) dash' $S3 2
ConsoleCheck 'village end' | Out-Null
StopPlay

# ---- (4) Sakura: strike on water still splashes ----
if (StartPlay 'Assets/Scenes/SakuraFalls.unity') {
    Start-Sleep -Seconds 3
    $S4 = 'var pool = WaterFxPool.Instance; var ww = p.GetComponent<WaterWalker>(); int d0 = 0; UnityEngine.Vector2 before = UnityEngine.Vector2.zero; ' +
        'At(0f, () => TPv(SakuraLayout.PixelToWorld(new UnityEngine.Vector2(520f, 520f)))); ' +
        'At(1.0f, () => { before = rb.position; d0 = pool.ActiveDroplets; MQ(rb.position + Ctr + new UnityEngine.Vector2(3f, 0f), 1); }); At(1.05f, () => MQ(rb.position + Ctr + new UnityEngine.Vector2(3f, 0f), 0)); ' +
        'At(1.25f, () => { bool pass = ww.OnWater && pool.ActiveDroplets > d0; Rec((pass ? "PASS" : "FAIL") + " water strike onWater=" + ww.OnWater + " droplets " + d0 + "->" + pool.ActiveDroplets + " moved=" + (rb.position - before).magnitude.ToString("0.0000")); }); '
    Drive '(4) sakura splash' $S4 2
    ConsoleCheck 'sakura end' | Out-Null
    StopPlay
} else { Log 'PLAY FAILED (sakura)' | Out-Null }

# ---- (5) Arena: exposed boss weak point = 15 ----
if (StartPlay 'Assets/Scenes/BossArena.unity') {
    Start-Sleep -Seconds 3
    $S5 = 'var boss = UnityEngine.Object.FindFirstObjectByType<BossController>(); var bh = boss.GetComponent<BossHealth>(); string dmg = ""; bh.OnDamaged += (a) => dmg += a.ToString("0.##") + ","; string info = ""; UnityEngine.Vector2 before = UnityEngine.Vector2.zero; ' +
        'Tick = (tt) => { if (ph.Current <= 2 && !ph.IsDead) ph.Heal(5); }; ' +
        'At(0.2f, () => { TPv((UnityEngine.Vector2)boss.transform.position + new UnityEngine.Vector2(-2.2f, -0.3f)); fs.AddObservation(1f); }); ' +
        'At(0.3f, () => { WeakPoint wp = null; foreach (var w in boss.GetComponentsInChildren<WeakPoint>()) if (w.IsExposed) wp = w; info = "exposed=" + (wp != null); if (wp == null) return; UnityEngine.Vector2 wpos = wp.transform.position; TPv(wpos + new UnityEngine.Vector2(-1.8f, -0.8f)); before = rb.position; MQ(wpos, 1); info += " wpDistFromCenter=" + UnityEngine.Vector2.Distance(rb.position + Ctr, wpos).ToString("0.00"); }); ' +
        'At(0.35f, () => MQ(rb.position, 0)); ' +
        'At(1.2f, () => { bool pass = dmg.StartsWith("15"); Rec((pass ? "PASS" : "FAIL") + " boss " + info + " damage=" + dmg + " moved=" + (rb.position - before).magnitude.ToString("0.0000")); }); '
    Drive '(5) boss weak point' $S5 2
    ConsoleCheck 'arena end' | Out-Null
    StopPlay
} else { Log 'PLAY FAILED (arena)' | Out-Null }

Code 'scene after stop' 'var s = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene(); return s.path + " dirty=" + s.isDirty + " playing=" + UnityEditor.EditorApplication.isPlaying;' | Out-Null
Code 'restore input setting' 'UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.PointersAndKeyboardsRespectGameViewFocus; return "ed=" + UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode;' | Out-Null
Log 'END strike play' | Out-Null
