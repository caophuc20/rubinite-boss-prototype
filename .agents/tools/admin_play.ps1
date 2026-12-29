# Admin panel play-mode checks (one play session: BossArena -> Village -> SakuraFalls -> BossArena via the panel's travel rows).
# Drives AdminPanel through its public API (Open / SetTab / SelectRow / Activate / Change) and real queued key events for F1,
# Esc, 1-6, PageUp/PageDown, W/S/E/D and I. Log: e:/Demo/Temp/mcp_log_admin.txt. Screenshots: e:/Demo/Temp/Screenshots.
param([string]$Only = '')
. e:/Demo/.agents/tools/ambient_common.ps1
$L = 'e:/Demo/Temp/mcp_log_admin.txt'
Log ('==== admin play run ' + (Get-Date -Format 's')) | Out-Null

$P = 'var ap = AdminPanel.Instance; var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var pc = p.GetComponent<PlayerController>(); var ph = p.GetComponent<PlayerHealth>(); var st = p.GetComponent<PlayerStamina>(); var mn = p.GetComponent<PlayerMana>(); var ul = p.GetComponent<PlayerUltimate>(); var ps = p.GetComponent<PlayerStrike>(); var pi = p.GetComponent<PlayerInteractor>(); var ih = p.GetComponent<PlayerInputHandler>(); System.Action<UnityEngine.Vector2> SetMove = (m) => { ih.enabled = m != UnityEngine.Vector2.zero ? false : true; if (m != UnityEngine.Vector2.zero) typeof(PlayerInputHandler).GetProperty("Move").SetValue(ih, m, null); }; var inv = InventoryUI.Instance; var tm = TravelMenuUI.Instance; var dui = DialogueUI.Instance; var bh = UnityEngine.Object.FindFirstObjectByType<BossHealth>(); var bc = UnityEngine.Object.FindFirstObjectByType<BossController>(); var bw = bh != null ? bh.GetComponent<BossWeakPoints>() : null; var hud = UnityEngine.Object.FindFirstObjectByType<GameHUD>(); var td = typeof(PlayerController).GetMethod("TryDodge", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); ' +
  'System.Func<int, string, int, string> Run = (tab, label, dir) => { bool was = ap.IsOpen; if (!was && !ap.Open()) return "OPEN REFUSED " + label; ap.SetTab(tab); if (!ap.SelectRow(label)) { if (!was) ap.Close(); return "NOROW " + label; } if (dir == 0) ap.Activate(); else ap.Change(dir); string v = ap.IsOpen ? ap.RowValue(label) : "(closed)"; if (!was && ap.IsOpen) ap.Close(); return label + "=" + v + " (" + ap.LastMessage + ")"; }; ' +
  'System.Func<string> S = () => "scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " open=" + ap.IsOpen + " tab=" + ap.Tab + " sel=" + ap.Selected + " gate=" + InputGate.IsBlocked + " ts=" + UnityEngine.Time.timeScale + " hp=" + ph.Current + " sta=" + st.Current.ToString("0") + " mana=" + mn.Current.ToString("0") + " pos=" + rb.position.ToString("F2"); '
$FOCUS = 'var gvType = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"); UnityEditor.EditorWindow.GetWindow(gvType, false, null, true).Focus(); var kb = UnityEngine.InputSystem.Keyboard.current; '
function C([string]$label, [string]$code) { Code $label ($P + $code) }
function Key([string]$label, [string]$key, [string]$after) {
    Code ($label + ' press') ($FOCUS + 'UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.' + $key + ')); return "queued ' + $key + '";') | Out-Null
    Start-Sleep -Milliseconds 300
    Code ($label + ' release') ($FOCUS + 'UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState()); ' + $P + $after)
    Start-Sleep -Milliseconds 250
}
function Hold([string]$key) { Code ('hold ' + $key) ($FOCUS + 'UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.' + $key + ')); return "holding ' + $key + '";') | Out-Null }
function Release([string]$after) { Code 'release' ($FOCUS + 'UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState()); ' + $P + $after) }
function Ms([int]$ms) { Start-Sleep -Milliseconds $ms }
# Game-view capture (includes the overlay HUD): ScreenCapture into Temp/Screenshots as PNG, then converted to JPEG <= 1600x900.
function GameShot([string]$name) {
    $png = 'e:/Demo/Temp/Screenshots/' + $name + '.png'
    if (Test-Path $png) { Remove-Item $png }
    Code ('shot ' + $name) ($FOCUS + 'UnityEngine.ScreenCapture.CaptureScreenshot("' + $png + '"); return "requested";') | Out-Null
    for ($i = 0; $i -lt 20 -and -not (Test-Path $png); $i++) { Ms 250 }
    Ms 300
    if (-not (Test-Path $png)) { Log ('shot ' + $name + ': NO FILE') | Out-Null; return }
    Add-Type -AssemblyName System.Drawing
    $img = [System.Drawing.Image]::FromFile($png)
    $scale = [Math]::Min(1.0, [Math]::Min(1600.0 / $img.Width, 900.0 / $img.Height))
    $w = [int]($img.Width * $scale); $h = [int]($img.Height * $scale)
    $bmp = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bmp); $g.InterpolationMode = 'HighQualityBicubic'; $g.DrawImage($img, 0, 0, $w, $h); $g.Dispose()
    $codec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
    $ep = New-Object System.Drawing.Imaging.EncoderParameters 1
    $ep.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), 85L
    $jpg = 'e:/Demo/Temp/Screenshots/' + $name + '.jpg'
    $bmp.Save($jpg, $codec, $ep); $bmp.Dispose()
    Log ('shot ' + $name + ': source ' + $img.Width + 'x' + $img.Height + ' -> ' + $w + 'x' + $h + ' ' + (Get-Item $jpg).Length + ' bytes') | Out-Null
    $img.Dispose(); Remove-Item $png
}

if (-not (StartPlay 'Assets/Scenes/BossArena.unity')) { Log 'PLAY DID NOT START' | Out-Null; return }
Ms 1500
C 'A0 start' 'return S() + " enabled=" + AdminPanel.Enabled + " panel=" + (ap != null) + " box=" + ap.box.activeSelf + " overlay=" + (UnityEngine.Object.FindFirstObjectByType<AdminDebugOverlay>() != null) + " cheats god=" + AdminCheats.GodMode + " speed=" + AdminCheats.MoveSpeedMultiplier;' | Out-Null
# Boss frozen first so it does not interfere with the player checks (the freeze test itself is in A11).
C 'A0 freeze' 'return Run(3, "Freeze", 0);' | Out-Null

# ---- A1 real keys: F1 open, Esc close, F1 open, F1 close ----
Key 'A1 F1' 'F1' 'return "after F1: " + S() + " box=" + ap.box.activeSelf + " canAct=" + pc.CanAct;' | Out-Null
Key 'A1 Esc' 'Escape' 'return "after Esc: " + S() + " box=" + ap.box.activeSelf;' | Out-Null
Key 'A1 F1 again' 'F1' 'return "after F1: " + S();' | Out-Null
Key 'A1 F1 close' 'F1' 'return "after F1 (close): " + S();' | Out-Null

# ---- A2 keys inside the panel ----
Key 'A2 F1' 'F1' 'return S();' | Out-Null
C 'A2 heal count' 'SessionState.SetInt("admin_heal", Inventory.Count(ItemDatabase.HealingDraught)); return "healing=" + Inventory.Count(ItemDatabase.HealingDraught) + " fps=" + AdminCheats.ShowFps;' | Out-Null
Key 'A2 6' 'Digit6' 'return "after 6: " + S() + " row0=" + ap.RowValue("FPS");' | Out-Null
Key 'A2 E' 'E' 'return "after E: fps=" + AdminCheats.ShowFps + " " + S() + " dialogue=" + dui.IsOpen;' | Out-Null
Key 'A2 D' 'D' 'return "after D: fps=" + AdminCheats.ShowFps + " pos=" + rb.position.ToString("F2");' | Out-Null
Key 'A2 S' 'S' 'return "after S: sel=" + ap.Selected;' | Out-Null
Key 'A2 W' 'W' 'return "after W: sel=" + ap.Selected;' | Out-Null
Key 'A2 PgDn' 'PageDown' 'return "after PgDn: tab=" + ap.Tab;' | Out-Null
Key 'A2 PgUp' 'PageUp' 'return "after PgUp: tab=" + ap.Tab;' | Out-Null
Key 'A2 PgUp wrap' 'PageUp' 'return "after PgUp: tab=" + ap.Tab;' | Out-Null
Key 'A2 1' 'Digit1' 'return "after 1: tab=" + ap.Tab + " healing=" + Inventory.Count(ItemDatabase.HealingDraught) + " was=" + SessionState.GetInt("admin_heal", -1) + " invOpen=" + inv.IsOpen;' | Out-Null
Key 'A2 I' 'I' 'return "after I: invOpen=" + inv.IsOpen + " " + S();' | Out-Null
Key 'A2 M' 'M' 'return "after M: travelOpen=" + tm.IsOpen + " " + S();' | Out-Null
Key 'A2 Esc' 'Escape' 'return "after Esc: " + S() + " invOpen=" + inv.IsOpen + " travelOpen=" + tm.IsOpen;' | Out-Null

# ---- A3 mutual exclusion (API) ----
C 'A3 inv first' 'bool a = inv.Open(); bool b = ap.Open(); bool gate = InputGate.IsBlocked; inv.Close(); return "invOpen=" + a + " adminOpenOverInv=" + b + " gate=" + gate;' | Out-Null
C 'A3 travel first' 'bool a = tm.OpenList(); bool b = ap.Open(); tm.Close(); return "travelOpen=" + a + " adminOpenOverTravel=" + b;' | Out-Null
Ms 200
C 'A3 admin first' 'bool a = ap.Open(); bool i = inv.Open(); bool t = tm.OpenList(); bool q = inv.QuickUse(ItemDatabase.HealingDraught); return "adminOpen=" + a + " inv=" + i + " travel=" + t + " quickUse=" + q + " gate=" + InputGate.IsBlocked + " canAct=" + pc.CanAct + " jump=" + pc.TryJump() + " ult=" + ul.TryActivate();' | Out-Null
Ms 200
C 'A3 ult tab' 'ap.SetTab(1); return "tab=" + ap.Tab + " sel=" + ap.Selected;' | Out-Null
C 'A3 admin open later frame' 'return "strike=" + ps.TryStrikeToward(UnityEngine.Vector2.right) + " jump=" + pc.TryJump() + " canAct=" + pc.CanAct + " " + S();' | Out-Null
C 'A3 move' 'SetMove(UnityEngine.Vector2.right); return "move set";' | Out-Null
Ms 600
C 'A3 moved' 'string r0 = "pos=" + rb.position.ToString("F2") + " vel=" + rb.linearVelocity.magnitude.ToString("0.00"); SetMove(UnityEngine.Vector2.zero); return "moved while open? " + r0 + " ignored= pos=" + rb.position.ToString("F2") + " vel=" + rb.linearVelocity.magnitude.ToString("0.00");' | Out-Null
C 'A3 close' 'ap.Close(); return S();' | Out-Null

# ---- A4 god mode ----
C 'A4 god on' 'return Run(0, "God", 0);' | Out-Null
C 'A4 damage god' 'int before = ph.Current; bool a = ph.TryDamage(1); bool b = ph.TryDamage(99); return "before=" + before + " hit1=" + a + " hit99=" + b + " after=" + ph.Current + " dead=" + ph.IsDead + " state=" + GameManager.Instance.State;' | Out-Null
C 'A4 god off' 'return Run(0, "God", 0);' | Out-Null
C 'A4 damage normal' 'int before = ph.Current; bool a = ph.TryDamage(1); return "before=" + before + " hit=" + a + " after=" + ph.Current;' | Out-Null
Ms 300
C 'A4 refill' 'return Run(0, "Refill", 0) + " hp=" + ph.Current;' | Out-Null
C 'A4 god on again' 'return Run(0, "God", 0);' | Out-Null

# ---- A6 infinite stamina ----
C 'A6 inf sta on' 'return Run(0, "Infinite stamina", 0) + " sta=" + st.Current;' | Out-Null
for ($i = 1; $i -le 6; $i++) {
    Ms 750
    C ('A6 dash ' + $i) 'td.Invoke(pc, null); return "dodging=" + pc.IsDodging + " sta=" + st.Current.ToString("0.0");' | Out-Null
}
Ms 750
C 'A6 inf sta off' 'return Run(0, "Infinite stamina", 0);' | Out-Null
Ms 200
C 'A6 dash normal' 'td.Invoke(pc, null); return "dodging=" + pc.IsDodging + " sta=" + st.Current.ToString("0.0");' | Out-Null
Ms 750

# ---- A7 move speed ----
C 'A7 tp centre' ((TPW '0' '-5') + 'return S();') | Out-Null
C 'A7 speed x2' 'string r = Run(0, "Move speed", 1); r += " | " + Run(0, "Move speed", 1); return r + " mult=" + AdminCheats.MoveSpeedMultiplier;' | Out-Null
Ms 200
C 'A7 move' 'SetMove(UnityEngine.Vector2.right); return "move set";' | Out-Null
Ms 500
C 'A7 vel x2' 'return "vel=" + rb.linearVelocity.ToString("F2") + " mag=" + rb.linearVelocity.magnitude.ToString("0.00") + " moveSpeed=" + pc.moveSpeed;' | Out-Null
C 'A7 stop' 'SetMove(UnityEngine.Vector2.zero); return "stopped";' | Out-Null
C 'A7 speed back' 'string r = Run(0, "Move speed", -1); r += " | " + Run(0, "Move speed", -1); return r + " mult=" + AdminCheats.MoveSpeedMultiplier;' | Out-Null
Ms 200
C 'A7 move left' 'SetMove(UnityEngine.Vector2.left); return "move set";' | Out-Null
Ms 500
C 'A7 vel x1' 'return "vel=" + rb.linearVelocity.ToString("F2") + " mag=" + rb.linearVelocity.magnitude.ToString("0.00");' | Out-Null
C 'A7 stop2' 'SetMove(UnityEngine.Vector2.zero); return "stopped";' | Out-Null

# ---- A8 noclip through the right wall ----
C 'A8 wall' 'var w = UnityEngine.GameObject.Find("Wall_Right"); var wc = w.GetComponent<UnityEngine.Collider2D>(); SessionState.SetFloat("admin_wallx", wc.bounds.min.x); var tp = new UnityEngine.Vector2(wc.bounds.min.x - 1.5f, -5f); rb.position = tp; p.transform.position = tp; return "wall minX=" + wc.bounds.min.x.ToString("F2") + " maxX=" + wc.bounds.max.x.ToString("F2") + " colliderOn=" + pc.bodyCollider.enabled + " playerColliders=" + p.GetComponentsInChildren<UnityEngine.Collider2D>().Length;' | Out-Null
Ms 200
C 'A8 move' 'SetMove(UnityEngine.Vector2.right); return "move set";' | Out-Null
Ms 1200
C 'A8 stop' 'SetMove(UnityEngine.Vector2.zero); return "noclip off: x=" + rb.position.x.ToString("F2") + " wallMinX=" + SessionState.GetFloat("admin_wallx", 0f).ToString("F2");' | Out-Null
C 'A8 noclip on' 'return Run(0, "Noclip", 0) + " colliderOn=" + pc.bodyCollider.enabled;' | Out-Null
Ms 200
C 'A8 move2' 'SetMove(UnityEngine.Vector2.right); return "move set";' | Out-Null
Ms 1200
C 'A8 stop2' 'SetMove(UnityEngine.Vector2.zero); return "noclip on: x=" + rb.position.x.ToString("F2") + " colliderOn=" + pc.bodyCollider.enabled;' | Out-Null
C 'A8 noclip off' 'string r = Run(0, "Noclip", 0); return r + " colliderOn=" + pc.bodyCollider.enabled;' | Out-Null
C 'A8 teleport spawn' 'string r = Run(0, "Teleport", 0); var sp = SpawnPoint.Find(SpawnPoint.DefaultId); return r + " pos=" + rb.position.ToString("F2") + " spawn=" + ((UnityEngine.Vector2)sp.transform.position).ToString("F2") + " cam=" + ((UnityEngine.Vector2)UnityEngine.Camera.main.transform.position).ToString("F2");' | Out-Null
C 'A8 noclip on for travel' 'return Run(0, "Noclip", 0) + " colliderOn=" + pc.bodyCollider.enabled;' | Out-Null
C 'A8 reset all' 'string r = Run(0, "Reset all", 0); return r + " colliderOn=" + pc.bodyCollider.enabled + " noclip=" + AdminCheats.Noclip + " god=" + AdminCheats.GodMode + " freeze=" + AdminCheats.FreezeBoss;' | Out-Null
C 'A8 re-arm' 'return Run(0, "God", 0) + " | " + Run(3, "Freeze", 0);' | Out-Null

# ---- A9 ultimate ----
C 'A9 inf mana on' 'return Run(0, "Infinite mana", 0) + " mana=" + mn.Current;' | Out-Null
C 'A9 activate' 'string r = Run(1, "Fill mana", 0); return r + " open=" + ap.IsOpen + " state=" + ul.State;' | Out-Null
Ms 400
C 'A9 after activate' 'return "state=" + ul.State + " mana=" + mn.Current.ToString("0") + " msg=" + ap.LastMessage + " buff=" + pc.buffSpeedMultiplier;' | Out-Null
Ms 900
C 'A9 active' 'return "state=" + ul.State + " mana=" + mn.Current.ToString("0") + " remaining01=" + ul.FormRemaining01.ToString("0.00") + " formDuration=" + ul.FormDuration + " serialized=" + ul.formDuration;' | Out-Null
C 'A9 end' 'string r = Run(1, "End the form", 0); return r + " state=" + ul.State + " buff=" + pc.buffSpeedMultiplier;' | Out-Null
C 'A9 duration 5' 'string r = Run(1, "Duration", 1); return r + " override=" + AdminCheats.UltimateDurationOverride;' | Out-Null
Ms 300
C 'A9 activate 5s' 'SessionState.SetFloat("admin_t0", UnityEngine.Time.time); return Run(1, "Fill mana", 0);' | Out-Null
Ms 3000
C 'A9 at ~3s' 'return "t=" + (UnityEngine.Time.time - SessionState.GetFloat("admin_t0", 0f)).ToString("0.00") + " state=" + ul.State + " formDuration=" + ul.FormDuration + " remaining01=" + ul.FormRemaining01.ToString("0.00");' | Out-Null
Ms 3300
C 'A9 at ~6.3s' 'return "t=" + (UnityEngine.Time.time - SessionState.GetFloat("admin_t0", 0f)).ToString("0.00") + " state=" + ul.State;' | Out-Null
Ms 1200
C 'A9 duration off' 'string r = Run(1, "Duration", -1); return r + " override=" + AdminCheats.UltimateDurationOverride + " formDuration=" + ul.FormDuration + " state=" + ul.State;' | Out-Null
C 'A9 inf mana off' 'return Run(0, "Infinite mana", 0);' | Out-Null
Ms 200
C 'A9 activate normal' 'return Run(1, "Fill mana", 0);' | Out-Null
Ms 400
C 'A9 normal mana spend' 'string r = "state=" + ul.State + " mana=" + mn.Current.ToString("0"); return r;' | Out-Null
Ms 800
C 'A9 end normal' 'string r = Run(1, "End the form", 0); return r + " state=" + ul.State + " regenPaused=" + mn.RegenPaused;' | Out-Null

# ---- A10 inventory ----
C 'A10 clear' 'string r = Run(2, "Clear", 0); return r + " stacks=" + Inventory.Stacks.Count;' | Out-Null
C 'A10 add each' 'string r = Run(2, "Add 1", 0); var sb = new System.Text.StringBuilder(); foreach (var s in Inventory.Stacks) sb.Append(s.def.id + ":" + s.count + " "); return r + " stacks=" + Inventory.Stacks.Count + " " + sb;' | Out-Null
C 'A10 add to max' 'for (int i = 0; i < 10; i++) Run(2, "Add 1", 0); var sb = new System.Text.StringBuilder(); foreach (var s in Inventory.Stacks) sb.Append(s.def.id + ":" + s.count + " "); return "stacks=" + Inventory.Stacks.Count + " " + sb + " msg=" + ap.LastMessage;' | Out-Null
C 'A10 reset' 'string r = Run(2, "Reset", 0); var sb = new System.Text.StringBuilder(); foreach (var s in Inventory.Stacks) sb.Append(s.def.id + ":" + s.count + " "); return r + " stacks=" + Inventory.Stacks.Count + " " + sb;' | Out-Null

# ---- A11 boss ----
C 'A11 frozen start' 'SessionState.SetString("admin_bpos", bc.transform.position.x + "," + bc.transform.position.y); return "freeze=" + AdminCheats.FreezeBoss + " state=" + bc.State + " pos=" + ((UnityEngine.Vector2)bc.transform.position).ToString("F2") + " projectiles=" + UnityEngine.Object.FindObjectsByType<BossProjectile>(UnityEngine.FindObjectsSortMode.None).Length;' | Out-Null
for ($i = 1; $i -le 5; $i++) {
    Ms 1000
    C ('A11 frozen ' + $i + 's') 'return "state=" + bc.State + " pos=" + ((UnityEngine.Vector2)bc.transform.position).ToString("F2") + " start=" + SessionState.GetString("admin_bpos", "") + " vel=" + bc.GetComponent<UnityEngine.Rigidbody2D>().linearVelocity.magnitude.ToString("0.00") + " projectiles=" + UnityEngine.Object.FindObjectsByType<BossProjectile>(UnityEngine.FindObjectsSortMode.None).Length;' | Out-Null
}
C 'A11 unfreeze' 'return Run(3, "Freeze", 0);' | Out-Null
for ($i = 1; $i -le 4; $i++) {
    Ms 1000
    C ('A11 running ' + $i + 's') 'return "state=" + bc.State + " pos=" + ((UnityEngine.Vector2)bc.transform.position).ToString("F2");' | Out-Null
}
C 'A11 refreeze' 'return Run(3, "Freeze", 0);' | Out-Null
Ms 2500
C 'A11 unfreeze for phase 2' 'return Run(3, "Freeze", 0);' | Out-Null
C 'A11 hp 50' 'string r = Run(3, "Set HP 50", 0); return r + " hp=" + bh.Current + " phase2=" + bh.IsPhase2 + " bossState=" + bc.State;' | Out-Null
Ms 300
C 'A11 phase transition' 'return "bossState=" + bc.State + " inv=" + bh.Invulnerable;' | Out-Null
Ms 1500
C 'A11 refreeze 2' 'return Run(3, "Freeze", 0) + " bossState=" + bc.State;' | Out-Null
C 'A11 hp 10' 'string r = Run(3, "Set HP 10%", 0); return r + " hp=" + bh.Current + " phase2=" + bh.IsPhase2;' | Out-Null
C 'A11 hp 100' 'string r = Run(3, "Set HP 100%", 0); return r + " hp=" + bh.Current + " phase2=" + bh.IsPhase2 + " forceRow=" + Run(3, "Force", 0) + " forceValue=" + ap.RowValue("Force");' | Out-Null
C 'A11 expose' 'string r = Run(3, "Expose", 0); return r + " anyExposed=" + bw.AnyExposed + " remaining=" + bw.ExposedRemaining.ToString("0.0");' | Out-Null
C 'A11 open boss tab' 'ap.Open(); ap.SetTab(3); ap.SelectRow("Expose"); return S();' | Out-Null
Ms 600
GameShot 'admin_arena_boss'
C 'A11 close' 'ap.Close(); return S();' | Out-Null
C 'A11 kill' 'string r = Run(3, "Kill", 0); return r + " hp=" + bh.Current + " state=" + GameManager.Instance.State + " endPanel=" + hud.endPanel.activeSelf + " title=" + hud.endTitle.text + " bossState=" + bc.State;' | Out-Null
Ms 500
C 'A11 after kill' 'return "state=" + GameManager.Instance.State + " endPanel=" + hud.endPanel.activeSelf + " title=" + hud.endTitle.text + " killRow=" + Run(3, "Kill", 0) + " " + S();' | Out-Null

# ---- A12 restart scene (from the end screen) ----
C 'A12 restart' 'SessionState.SetInt("admin_frame", UnityEngine.Time.frameCount); return Run(4, "Restart", 0);' | Out-Null
Ms 2500
C 'A12 after restart' 'return "loadedAgo=" + UnityEngine.Time.timeSinceLevelLoad.ToString("0.0") + " state=" + GameManager.Instance.State + " bossHp=" + bh.Current + " god=" + AdminCheats.GodMode + " freeze=" + AdminCheats.FreezeBoss + " " + S();' | Out-Null

# ---- A13 time scale and pause ----
C 'A13 ts 0.5' 'return Run(4, "Time scale", -1);' | Out-Null
Ms 300
C 'A13 ts check' 'return "ts=" + UnityEngine.Time.timeScale + " fixedDt=" + UnityEngine.Time.fixedDeltaTime;' | Out-Null
C 'A13 pause' 'ap.Open(); string r = Run(4, "Pause", 0); return r + " paused=" + TimeController.Instance.IsPaused;' | Out-Null
Ms 300
C 'A13 paused ts' 'return "ts=" + UnityEngine.Time.timeScale + " open=" + ap.IsOpen;' | Out-Null
C 'A13 close unpauses' 'ap.Close(); return "paused=" + TimeController.Instance.IsPaused + " pausedByPanel=" + ap.PausedByPanel;' | Out-Null
Ms 300
C 'A13 after close ts' 'return "ts=" + UnityEngine.Time.timeScale;' | Out-Null
C 'A13 ts 0.25 then 2' 'string r = Run(4, "Time scale", -1) + " | "; r += Run(4, "Time scale", 1) + " | " + Run(4, "Time scale", 1) + " | " + Run(4, "Time scale", 1); return r;' | Out-Null
Ms 300
C 'A13 ts 2 check' 'return "ts=" + UnityEngine.Time.timeScale;' | Out-Null
C 'A13 ts back to 1' 'return Run(4, "Time scale", -1);' | Out-Null

# ---- A14 lights / shadows / rain ----
C 'A14 before' 'var sl = SceneLighting.Instance; return "lights=" + sl.lightsEnabled + " shadows=" + sl.shadowsEnabled + " rain=" + sl.rainEnabled + " rainGo=" + (sl.rain != null && sl.rain.gameObject.activeSelf) + " global=" + sl.globalLight.intensity.ToString("0.000");' | Out-Null
C 'A14 lights off' 'var sl = SceneLighting.Instance; string r = Run(4, "Lights", 0); int on = 0; foreach (var l in sl.lights) if (l != null && l.enabled) on++; return r + " global=" + sl.globalLight.intensity.ToString("0.000") + " pointLightsOn=" + on;' | Out-Null
C 'A14 lights on' 'var sl = SceneLighting.Instance; string r = Run(4, "Lights", 0); int on = 0; foreach (var l in sl.lights) if (l != null && l.enabled) on++; return r + " global=" + sl.globalLight.intensity.ToString("0.000") + " pointLightsOn=" + on;' | Out-Null
C 'A14 shadows off' 'var sl = SceneLighting.Instance; string r = Run(4, "Shadows", 0); int sh = 0; foreach (var l in sl.shadowLights) if (l != null && l.shadowsEnabled) sh++; return r + " shadowLightsOn=" + sh;' | Out-Null
C 'A14 shadows on' 'var sl = SceneLighting.Instance; string r = Run(4, "Shadows", 0); int sh = 0; foreach (var l in sl.shadowLights) if (l != null && l.shadowsEnabled) sh++; return r + " shadowLightsOn=" + sh;' | Out-Null
C 'A14 rain toggle' 'var sl = SceneLighting.Instance; string r = Run(4, "Rain", 0); r += " rainGo=" + sl.rain.gameObject.activeSelf + " global=" + sl.globalLight.intensity.ToString("0.000"); r += " | " + Run(4, "Rain", 0) + " rainGo=" + sl.rain.gameObject.activeSelf + " global=" + sl.globalLight.intensity.ToString("0.000"); return r;' | Out-Null

# ---- A15 overlays ----
C 'A15 overlays on' 'return Run(5, "FPS", 0) + " | " + Run(5, "Show colliders", 0) + " | " + Run(5, "Position", 0);' | Out-Null
Ms 800
C 'A15 overlay state' 'var ov = UnityEngine.Object.FindFirstObjectByType<AdminDebugOverlay>(); return "fps=" + ov.fpsText.gameObject.activeSelf + " [" + ov.fpsText.text + "] readout=" + ov.readoutText.gameObject.activeSelf + " lines=" + ov.ActiveLines + " panelOpen=" + ap.IsOpen + " readoutText=[" + ov.readoutText.text.Replace("\n", " / ") + "]";' | Out-Null
GameShot 'admin_colliders_arena'

# ---- A16 travel to the Village with cheats set ----
C 'A16 set cheats' 'string r = Run(0, "Infinite stamina", 0) + " | " + Run(0, "Move speed", 1) + " | " + Run(0, "Move speed", 1) + " | " + Run(4, "Time scale", -1) + " | " + Run(0, "Noclip", 0); return r + " colliderOn=" + pc.bodyCollider.enabled;' | Out-Null
C 'A16 travel' 'return Run(4, "Travel to Village", 0) + " traveling=" + TravelService.IsTraveling;' | Out-Null
Ms 3000
C 'V0 arrived' 'return S() + " god=" + AdminCheats.GodMode + " infSta=" + AdminCheats.InfiniteStamina + " speed=" + AdminCheats.MoveSpeedMultiplier + " tsCheat=" + AdminCheats.TimeScale + " freeze=" + AdminCheats.FreezeBoss + " fps=" + AdminCheats.ShowFps + " colliders=" + AdminCheats.ShowColliders + " noclip=" + AdminCheats.Noclip + " colliderOn=" + pc.bodyCollider.enabled + " traveling=" + TravelService.IsTraveling;' | Out-Null
C 'V0 ts back to 1' 'return Run(4, "Time scale", 1);' | Out-Null
Ms 600
GameShot 'admin_colliders_village'
C 'V1 overlays off' 'return Run(5, "Show colliders", 0) + " | " + Run(5, "FPS", 0) + " | " + Run(5, "Position", 0);' | Out-Null
C 'V1 open player tab' 'ap.Open(); ap.SetTab(0); ap.SelectRow("Move speed"); return S();' | Out-Null
Ms 600
GameShot 'admin_village_player'
C 'V1 boss tab' 'ap.SetTab(3); string r = "sel=" + ap.Selected + " hp=" + ap.RowValue("Boss HP") + " kill=" + ap.RowValue("Kill") + " selectKill=" + ap.SelectRow("Kill") + " freeze=" + ap.RowValue("Freeze"); return r;' | Out-Null
Ms 400
GameShot 'admin_village_boss_tab'
C 'V1 world tab' 'ap.SetTab(4); return "village row=" + ap.RowValue("Travel to Village") + " selectHere=" + ap.SelectRow("Travel to Village") + " rain=" + ap.RowValue("Rain");' | Out-Null
C 'V1 close' 'ap.Close(); return S();' | Out-Null

# ---- V2 dialogue exclusion ----
C 'V2 dialogue first' 'var npc = UnityEngine.Object.FindFirstObjectByType<DialogueInteractable>(); dui.Open(npc); bool b = ap.Open(); bool open = dui.IsOpen; dui.Close(); return "npc=" + npc.name + " dialogueOpen=" + open + " adminOverDialogue=" + b;' | Out-Null
Ms 200
C 'V2 admin first' 'var npc = UnityEngine.Object.FindFirstObjectByType<DialogueInteractable>(); var tp = (UnityEngine.Vector2)npc.transform.position + UnityEngine.Vector2.down * 0.6f; rb.position = tp; p.transform.position = tp; return "tp near " + npc.name;' | Out-Null
Ms 300
C 'V2 interact while closed' 'return "current=" + (pi.Current != null ? pi.Current.name : "none");' | Out-Null
C 'V2 open' 'bool o = ap.Open(); ap.SetTab(5); return "open=" + o + " tab=" + ap.Tab + " sel=" + ap.Selected;' | Out-Null
Ms 200
C 'V2 interact while open' 'bool r = pi.TryInteract(); return "interact=" + r + " dialogueOpen=" + dui.IsOpen + " current=" + (pi.Current != null ? pi.Current.name : "none");' | Out-Null
Key 'V2 E key' 'E' 'return "after E: dialogueOpen=" + dui.IsOpen + " fps=" + AdminCheats.ShowFps + " " + S();' | Out-Null
C 'V2 close' 'AdminCheats.ShowFps = false; ap.Close(); return S();' | Out-Null

# ---- V3 damage multiplier on the training dummy (token strike) ----
C 'V3 setup' 'var ro = UnityEngine.Object.FindFirstObjectByType<DamageTestReadout>(); ro.ResetStats(); var d = ro.dummy.transform.position; var tp = new UnityEngine.Vector2(d.x - 1.8f, d.y - 0.6f); rb.position = tp; p.transform.position = tp; return "dummy=" + ((UnityEngine.Vector2)d).ToString("F2") + " player=" + tp.ToString("F2") + " dmgMult=" + AdminCheats.DamageMultiplier;' | Out-Null
foreach ($step in @(@('x1', '0'), @('x2', '1'), @('x5', '1'), @('x10', '1'))) {
    if ($step[1] -ne '0') { C ('V3 set ' + $step[0]) 'return Run(0, "Damage", 1);' | Out-Null }
    Ms 900
    C ('V3 strike ' + $step[0]) 'var ro = UnityEngine.Object.FindFirstObjectByType<DamageTestReadout>(); var d = (UnityEngine.Vector2)ro.dummy.transform.position + UnityEngine.Vector2.up * 0.6f; bool s = ps.TryStrikeToward(d - ps.BodyCenter); return "strike=" + s + " mult=" + AdminCheats.DamageMultiplier;' | Out-Null
    Ms 500
    C ('V3 result ' + $step[0]) 'var ro = UnityEngine.Object.FindFirstObjectByType<DamageTestReadout>(); return "lastHit=" + ro.LastHit + " hits=" + ro.Hits + " weak=" + ro.LastWeak;' | Out-Null
}
C 'V3 damage back' 'string r = Run(0, "Damage", -1) + " | " + Run(0, "Damage", -1) + " | " + Run(0, "Damage", -1); return r + " mult=" + AdminCheats.DamageMultiplier;' | Out-Null
Ms 900
C 'V3 strike x1 again' 'var ro = UnityEngine.Object.FindFirstObjectByType<DamageTestReadout>(); var d = (UnityEngine.Vector2)ro.dummy.transform.position + UnityEngine.Vector2.up * 0.6f; bool s = ps.TryStrikeToward(d - ps.BodyCenter); return "strike=" + s;' | Out-Null
Ms 500
C 'V3 result x1 again' 'var ro = UnityEngine.Object.FindFirstObjectByType<DamageTestReadout>(); return "lastHit=" + ro.LastHit + " hits=" + ro.Hits;' | Out-Null

# ---- V4 noclip in the village (a house wall), then teleport ----
C 'V4 teleport spawn' 'var tp = rb.position + UnityEngine.Vector2.right * 3f; rb.position = tp; p.transform.position = tp; string r = Run(0, "Teleport", 0); var sp = SpawnPoint.Find(SpawnPoint.DefaultId); return r + " pos=" + rb.position.ToString("F2") + " spawn=" + ((UnityEngine.Vector2)sp.transform.position).ToString("F2");' | Out-Null

# ---- V5 travel to Sakura Falls ----
C 'V5 cheats before' 'return "god=" + AdminCheats.GodMode + " infSta=" + AdminCheats.InfiniteStamina + " speed=" + AdminCheats.MoveSpeedMultiplier + " noclip=" + AdminCheats.Noclip;' | Out-Null
C 'V5 noclip on' 'return Run(0, "Noclip", 0) + " colliderOn=" + pc.bodyCollider.enabled;' | Out-Null
C 'V5 travel' 'return Run(4, "Travel to Sakura", 0);' | Out-Null
Ms 3000
C 'S0 arrived' 'return S() + " god=" + AdminCheats.GodMode + " infSta=" + AdminCheats.InfiniteStamina + " speed=" + AdminCheats.MoveSpeedMultiplier + " noclip=" + AdminCheats.Noclip + " colliderOn=" + pc.bodyCollider.enabled + " lighting=" + (SceneLighting.Instance != null);' | Out-Null
C 'S1 dash x3 infinite' 'td.Invoke(pc, null); return "dodging=" + pc.IsDodging + " sta=" + st.Current;' | Out-Null
Ms 800
C 'S1 panel rows' 'ap.Open(); ap.SetTab(4); string r = "rain=" + ap.RowValue("Rain") + " lights=" + ap.RowValue("Lights") + " sakuraRow=" + ap.RowValue("Travel to Sakura"); ap.SetTab(3); r += " bossHp=" + ap.RowValue("Boss HP"); ap.Close(); return r;' | Out-Null
C 'S2 travel to arena' 'return Run(4, "Travel to Scarlet", 0);' | Out-Null
Ms 3000
C 'B0 arrived' 'return S() + " god=" + AdminCheats.GodMode + " speed=" + AdminCheats.MoveSpeedMultiplier + " bossHp=" + bh.Current + " state=" + GameManager.Instance.State;' | Out-Null
C 'B1 reset all' 'string r = Run(0, "Reset all", 0); return r + " god=" + AdminCheats.GodMode + " infSta=" + AdminCheats.InfiniteStamina + " speed=" + AdminCheats.MoveSpeedMultiplier + " ts=" + AdminCheats.TimeScale;' | Out-Null
Ms 400
C 'B1 after reset' 'return S();' | Out-Null
Console 'end of session' | Out-Null
StopPlay
Log 'END admin play' | Out-Null
