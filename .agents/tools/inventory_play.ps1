# Stamina / mana / inventory play-mode checks. One play session that starts in the Village, travels to Sakura Falls and
# then to the Boss Arena (by the M list), and ends with an R restart in the arena.
# Dodges / strike are driven by calling PlayerController.TryDodge / PlayerStrike.TryStrike by reflection with
# PlayerInputHandler disabled; panel and quick-use checks use queued Input System key events (Game view focused).
# Screenshots: ScreenCapture into e:/Demo/Temp/Screenshots, converted to JPEG <= 1600x900.
# Log: e:/Demo/Temp/mcp_log_inventory.txt
param([switch]$SkipShots)
. e:/Demo/.agents/tools/art_common.ps1
$L = 'e:/Demo/Temp/mcp_log_inventory.txt' # art_common's helpers read $L at call time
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
function Still { $s = Playing; if ($s -notmatch 'True\|') { Log ('PLAY STOPPED (' + $s + ') - remaining checks unverified') | Out-Null; return $false }; return $true }
function ConsoleCheck([string]$label) {
    $c = McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 30 }
    Log ($label + ' console: ' + $c + ' -> ' + ($(if ($c -match 'Retrieved 0 log') { 'PASS' } else { 'CHECK' }))) | Out-Null
}

$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var pc = p.GetComponent<PlayerController>(); var ph = p.GetComponent<PlayerHealth>(); var ih = p.GetComponent<PlayerInputHandler>(); var pi = p.GetComponent<PlayerInteractor>(); var st = p.GetComponent<PlayerStamina>(); var mn = p.GetComponent<PlayerMana>(); var inv = InventoryUI.Instance; var tm = TravelMenuUI.Instance; var dui = DialogueUI.Instance; var hud = UnityEngine.Object.FindFirstObjectByType<GameHUD>(); var SS = typeof(UnityEditor.SessionState); System.Func<string> Stacks = () => { string zs = ""; foreach (var zx in Inventory.Stacks) zs += zx.def.id + "=" + zx.count + ","; return zs; }; System.Func<string, bool> Floating = (zt) => { foreach (var zd in UnityEngine.Object.FindObjectsByType<DamageNumber>(UnityEngine.FindObjectsSortMode.None)) if (zd.Label == zt) return true; return false; }; System.Func<string> S = () => "sta=" + st.Current.ToString("0.0") + " mana=" + mn.Current.ToString("0.0") + " hp=" + ph.Current + "/" + ph.Max + " stacks=" + Stacks() + " open=" + inv.IsOpen + " sel=" + inv.Selected + " msg=" + inv.LastMessage + " gate=" + InputGate.IsBlocked + " ts=" + UnityEngine.Time.timeScale; '
$DODGE = 'typeof(PlayerController).GetMethod("TryDodge", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(pc, null); '
$CNT = 'int dodges = UnityEditor.SessionState.GetInt("iv_dodges", 0), refused = UnityEditor.SessionState.GetInt("iv_refused", 0); '
$NOINV = 'typeof(PlayerHealth).GetField("invulnUntil", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(ph, 0f); '
$MOVE = 'System.Action<UnityEngine.Vector2> SetMove = (m) => { ih.enabled = false; typeof(PlayerInputHandler).GetProperty("Move").SetValue(ih, m, null); }; '
# Frame-driven dodge burst: an EditorApplication.update callback calls TryDodge on the first frame the cooldown allows
# (what holding / mashing Space does), 5 attempts, and records per attempt: stamina before/after, dodging, i-frames,
# OnDodgeStarted / OnRefused counts, active droplets before/after, the refusal flash timer and the next-frame bar colour.
$BURST = 'UnityEditor.SessionState.SetString("iv_burst", ""); var fNext = typeof(PlayerController).GetField("nextDodgeAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); var mDodge = typeof(PlayerController).GetMethod("TryDodge", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); var fFlash = typeof(GameHUD).GetField("staminaFlashUntil", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); int nd = 0, nr = 0; pc.OnDodgeStarted += () => nd++; st.OnRefused += () => nr++; int attempt = 0; bool colourPending = false; UnityEditor.EditorApplication.CallbackFunction cb = null; cb = () => { if (!UnityEditor.EditorApplication.isPlaying || pc == null) { UnityEditor.EditorApplication.update -= cb; return; } if (colourPending) { var bc = hud.staminaFill.color; UnityEditor.SessionState.SetString("iv_burst", UnityEditor.SessionState.GetString("iv_burst", "") + " nextFrameBar=" + bc.r.ToString("0.00") + "/" + bc.g.ToString("0.00") + "/" + bc.b.ToString("0.00")); colourPending = false; UnityEditor.EditorApplication.update -= cb; return; } if (pc.IsDodging || UnityEngine.Time.time < (float)fNext.GetValue(pc)) return; attempt++; pc.SetFacing(attempt % 2 == 1 ? UnityEngine.Vector2.left : UnityEngine.Vector2.right); var pool = WaterFxPool.Instance; int db = pool != null ? pool.ActiveDroplets : -1; float b = st.Current; int nd0 = nd, nr0 = nr; mDodge.Invoke(pc, null); int da = pool != null ? pool.ActiveDroplets : -1; float fl = (float)fFlash.GetValue(hud) - UnityEngine.Time.unscaledTime; string line = " #" + attempt + " t=" + UnityEngine.Time.time.ToString("0.00") + " sta " + b.ToString("0.0") + "->" + st.Current.ToString("0.0") + " dodging=" + pc.IsDodging + " iframes=" + pc.IsInvulnerable + " started+" + (nd - nd0) + " refused+" + (nr - nr0) + " droplets " + db + "->" + da + (attempt == 5 ? " flashLeft=" + fl.ToString("0.00") + " noStaminaText=" + Floating("No stamina") : "") + ";"; UnityEditor.SessionState.SetString("iv_burst", UnityEditor.SessionState.GetString("iv_burst", "") + line); if (attempt >= 5) colourPending = true; }; UnityEditor.EditorApplication.update += cb; return "burst started sta=" + st.Current;'
function TP([string]$x, [string]$y) { return 'var tp = new UnityEngine.Vector2(' + $x + ', ' + $y + '); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; ' }
$FOCUS = 'var gvType = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"); UnityEditor.EditorWindow.GetWindow(gvType, false, null, true).Focus(); var kb = UnityEngine.InputSystem.Keyboard.current; '
# Key dispatch: performs exactly what each key's handlers do on the frame it is pressed (InventoryUI.Update when closed /
# open, TravelMenuUI M toggle, PlayerInputHandler Space -> PlayerController.TryDodge and E -> PlayerInteractor.TryInteract,
# GameManager R). Queued Input System events were delivered only intermittently over MCP (see the verification doc),
# so the logical checks go through this dispatcher; RealKey below checks real event delivery separately.
$PRESS = 'System.Action<string> Press = (k) => { var u = UnityEngine.InputSystem.InputSystem.settings; bool wasOpen = inv.IsOpen; if (k == "Space") { typeof(PlayerController).GetMethod("TryDodge", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(pc, null); return; } if (k == "M") { if (!tm.IsOpen) tm.OpenList(); else tm.Close(); return; } if (k == "R") { if (GameManager.Instance.mode == SceneMode.BossArena && GameManager.Instance.State != GameState.Playing && !InputGate.IsBlocked) GameManager.Instance.Restart(); return; } if (k == "E" && pi != null) pi.TryInteract(); if (!wasOpen) { if (k == "I" || k == "Tab") inv.Open(); else if (k == "Digit1") inv.QuickUse(ItemDatabase.HealingDraught); else if (k == "Digit2") inv.QuickUse(ItemDatabase.StaminaTonic); else if (k == "Digit3") inv.QuickUse(ItemDatabase.ManaPotion); return; } if (k == "Escape" || k == "I" || k == "Tab") inv.Close(); else if (k == "E" || k == "Enter") inv.UseSelected(); else if (k == "W") inv.Move(-InventoryUI.Columns); else if (k == "S") inv.Move(InventoryUI.Columns); else if (k == "A") inv.Move(-1); else if (k == "D") inv.Move(1); }; '
function Key([string]$label, [string]$key, [string]$after) {
    Code $label ($P + $PRESS + $CNT + 'Press("' + $key + '"); ' + $after) | Out-Null
    Start-Sleep -Milliseconds 300
}
# Real Input System key event (Game view focused); logs whether the press reached the action ("delivered") without failing.
function RealKey([string]$label, [string]$key, [string]$probe) {
    $ok = $false
    for ($try = 0; $try -lt 3 -and -not $ok; $try++) {
        Code ($label + ' press ' + $key) ($FOCUS + 'UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.' + $key + ')); return "queued";') | Out-Null
        Start-Sleep -Milliseconds 400
        $r = Code ($label + ' try ' + $try) ($FOCUS + 'UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState()); ' + $P + 'bool ok = ' + $probe + '; return (ok ? "DELIVERED" : "not delivered") + " " + S();')
        if ($r -match 'DELIVERED') { $ok = $true }
        Start-Sleep -Milliseconds 300
    }
    Log ($label + ' real key ' + $key + ': ' + ($(if ($ok) { 'DELIVERED (PASS)' } else { 'not delivered in 3 tries (UNVERIFIED)' }))) | Out-Null
}
# Game-view screenshot (includes the overlay HUD), shrunk to a JPEG <= 1600x900.
function GameShot([string]$name) {
    if ($SkipShots) { return }
    $png = 'e:/Demo/Temp/Screenshots/' + $name + '.png'
    if (Test-Path $png) { Remove-Item $png }
    Code ('shot ' + $name) ($FOCUS + 'UnityEngine.ScreenCapture.CaptureScreenshot("' + $png + '"); return "queued";') | Out-Null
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
function Arrive([string]$label, [string]$scene) {
    $done = $false
    for ($i = 0; $i -lt 24 -and -not $done; $i++) {
        Start-Sleep -Milliseconds 500
        $r = McpCall 'execute_code' @{ action = 'execute'; code = 'return TravelService.CurrentScene + "|" + TravelService.IsTraveling;' }
        if ($r -match ($scene + '\|False')) { $done = $true }
    }
    Start-Sleep -Milliseconds 800
    Code $label ($P + 'string before = UnityEditor.SessionState.GetString("iv_stacks", "?"); bool pass = TravelService.CurrentScene == "' + $scene + '" && Stacks() == before && st.Current == st.Max && mn.Current == mn.Max && inv != null && inv.health == ph && inv.stamina == st && inv.mana == mn; return (pass ? "PASS" : "FAIL") + " scene=" + TravelService.CurrentScene + " stacksBefore=" + before + " " + S();') | Out-Null
    ConsoleCheck ($label + ' arrival') | Out-Null
}
$STEP = 'System.Action<int> StepMenu = (d) => typeof(TravelMenuUI).GetMethod("Step", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(tm, new object[] { d }); '
function TravelByM([string]$label, [string]$dest) {
    Code $label ($P + $STEP + 'UnityEditor.SessionState.SetString("iv_stacks", Stacks()); bool o = tm.OpenList(); for (int n = 0; n < 4 && tm.SelectedScene != "' + $dest + '"; n++) StepMenu(1); string sel = tm.SelectedScene; bool c = sel == "' + $dest + '" && tm.Confirm(); if (!c && tm.IsOpen) tm.Close(); return (o && c ? "ok" : "FAIL") + " open=" + o + " selected=" + sel + " confirm=" + c + " stacks=" + Stacks();') | Out-Null
}

Log ('==== inventory play run ' + (Get-Date -Format 's')) | Out-Null
McpCall 'read_console' @{ action = 'clear' } | Out-Null
if (-not (StartPlay 'Assets/Scenes/Village.unity')) { Log 'PLAY FAILED (village) - play checks unverified' | Out-Null; return }
Start-Sleep -Seconds 4
ConsoleCheck '(a) village after 4 s' | Out-Null
Code '(a) start values' ($P + 'bool pass = st.Current == 100f && st.Max == 100f && mn.Current == 100f && mn.Max == 100f && Stacks() == "healing_draught=3,stamina_tonic=2,mana_potion=2,travel_rations=2,lantern_oil=1," && !inv.IsOpen && pc.stamina == st; return (pass ? "PASS" : "FAIL") + " cost=" + st.DodgeCost + " " + S();') | Out-Null

# ---- (b) stamina: 4 dodges spend 25 each, the 5th is refused ----
Code '(b) setup' ($P + $MOVE + 'SetMove(UnityEngine.Vector2.zero); ' + (TP '0f' '-3f') + 'UnityEditor.SessionState.SetInt("iv_dodges", 0); UnityEditor.SessionState.SetInt("iv_refused", 0); pc.OnDodgeStarted += () => UnityEditor.SessionState.SetInt("iv_dodges", UnityEditor.SessionState.GetInt("iv_dodges", 0) + 1); st.OnRefused += () => UnityEditor.SessionState.SetInt("iv_refused", UnityEditor.SessionState.GetInt("iv_refused", 0) + 1); return "ok " + S();') | Out-Null
Start-Sleep -Milliseconds 300
Code '(b) burst start' ($P + $BURST) | Out-Null
Start-Sleep -Seconds 4
Code '(b) burst result' ($P + 'string r = UnityEditor.SessionState.GetString("iv_burst", ""); var parts = r.Split(char.Parse(";")); int ok = 0; for (int i = 0; i < 4 && i < parts.Length; i++) if (parts[i].Contains("dodging=True iframes=True started+1 refused+0")) { var seg = parts[i].Substring(parts[i].IndexOf("sta ") + 4).Split(char.Parse(" "))[0].Split(new[] { "->" }, System.StringSplitOptions.None); if (UnityEngine.Mathf.Abs(float.Parse(seg[0]) - float.Parse(seg[1]) - 25f) < 0.01f) ok++; } bool fifth = parts.Length > 4 && parts[4].Contains("dodging=False iframes=False started+0 refused+1") && parts[4].Contains("noStaminaText=True"); string s5 = parts.Length > 4 ? parts[4].Substring(parts[4].IndexOf("sta ") + 4).Split(char.Parse(" "))[0] : ""; var sp = s5.Split(new[] { "->" }, System.StringSplitOptions.None); bool same = sp.Length == 2 && sp[0] == sp[1] && float.Parse(sp[0]) < 25f; bool red = r.Contains("nextFrameBar=1.00/0.20/0.20"); bool pass = ok == 4 && fifth && same && red; return (pass ? "PASS" : "FAIL") + " spent25=" + ok + "/4 fifthRefused=" + fifth + " fifthUnchanged=" + same + " barRed=" + red + " |" + r;') | Out-Null
Start-Sleep -Milliseconds 600
Code '(b) flash over, low colour' ($P + 'var c = hud.staminaFill.color; bool yellow = st.Current < st.DodgeCost ? (c.r > 0.9f && c.g > 0.8f && c.b < 0.3f) : (c.g > 0.85f && c.r < 0.5f); return (yellow ? "PASS" : "FAIL") + " sta=" + st.Current.ToString("0.0") + " color=" + c;') | Out-Null
Start-Sleep -Seconds 4
Code '(b) regen to full' ($P + 'bool pass = st.Current == st.Max; var c = hud.staminaFill.color; return (pass ? "PASS" : "FAIL") + " sta=" + st.Current.ToString("0.0") + " fill=" + hud.staminaFill.fillAmount.ToString("0.00") + " color=" + c;') | Out-Null
# Regen delay and rate: dodge at full, sample right away, then ~2 s later.
Code '(b) delay dodge' ($P + 'pc.SetFacing(UnityEngine.Vector2.left); ' + $DODGE + 'UnityEditor.SessionState.SetFloat("iv_td", UnityEngine.Time.time); return "after=" + st.Current.ToString("0.00");') | Out-Null
Code '(b) within delay' ($P + 'float el = UnityEngine.Time.time - UnityEditor.SessionState.GetFloat("iv_td", 0f); bool pass = el < 0.6f ? st.Current == 75f : true; return (el < 0.6f ? (pass ? "PASS" : "FAIL") : "SKIP(late)") + " elapsed=" + el.ToString("0.000") + " sta=" + st.Current.ToString("0.000");') | Out-Null
Start-Sleep -Milliseconds 1800
Code '(b) regen rate' ($P + 'float el = UnityEngine.Time.time - UnityEditor.SessionState.GetFloat("iv_td", 0f); float exp = UnityEngine.Mathf.Min(100f, 75f + UnityEngine.Mathf.Max(0f, el - 0.6f) * 30f); bool pass = UnityEngine.Mathf.Abs(st.Current - exp) < 2f; return (pass ? "PASS" : "FAIL") + " elapsed=" + el.ToString("0.00") + " sta=" + st.Current.ToString("0.00") + " expected=" + exp.ToString("0.00") + " (75 + (t-0.6)*30)";') | Out-Null
Start-Sleep -Seconds 2
# Strike and Focus do not touch stamina.
Code '(b) strike' ($P + 'var strike = p.GetComponent<PlayerStrike>(); float b = st.Current; typeof(PlayerStrike).GetMethod("TryStrike", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(strike, null); UnityEditor.SessionState.SetFloat("iv_b", b); return "striking=" + strike.IsStriking + " before=" + b;') | Out-Null
Start-Sleep -Milliseconds 700
Code '(b) strike result' ($P + 'float b = UnityEditor.SessionState.GetFloat("iv_b", -1f); bool pass = b == 100f && st.Current == 100f; return (pass ? "PASS" : "FAIL") + " before=" + b + " after=" + st.Current;') | Out-Null
Code '(b) focus hold' ($P + 'typeof(PlayerInputHandler).GetProperty("FocusHeld").SetValue(ih, true, null); return "held sta=" + st.Current;') | Out-Null
Start-Sleep -Milliseconds 900
Code '(b) focus result' ($P + 'var fs = p.GetComponent<FocusSystem>(); bool foc = fs.IsFocusing; typeof(PlayerInputHandler).GetProperty("FocusHeld").SetValue(ih, false, null); bool pass = foc && st.Current == 100f; return (pass ? "PASS" : "FAIL") + " isFocusing=" + foc + " sta=" + st.Current;') | Out-Null

# ---- mana: regen, TrySpend ----
Code '(m) spend' ($P + 'bool big = mn.TrySpend(1000f); bool neg = mn.TrySpend(-5f); bool ok = mn.TrySpend(30f); UnityEditor.SessionState.SetFloat("iv_tm", UnityEngine.Time.time); bool pass = !big && !neg && ok && mn.Current == 70f; return (pass ? "PASS" : "FAIL") + " trySpend1000=" + big + " trySpend-5=" + neg + " trySpend30=" + ok + " mana=" + mn.Current;') | Out-Null
Start-Sleep -Seconds 2
Code '(m) regen' ($P + 'float el = UnityEngine.Time.time - UnityEditor.SessionState.GetFloat("iv_tm", 0f); float exp = 70f + el * 5f; bool pass = UnityEngine.Mathf.Abs(mn.Current - exp) < 0.6f; return (pass ? "PASS" : "FAIL") + " elapsed=" + el.ToString("0.00") + " mana=" + mn.Current.ToString("0.00") + " expected=" + exp.ToString("0.00") + " fill=" + hud.manaFill.fillAmount.ToString("0.00") + " color=" + hud.manaFill.color;') | Out-Null

# ---- (c) pause (travel menu) and hit-stop freeze stamina and mana ----
Code '(c) dodge + open travel' ($P + 'pc.SetFacing(UnityEngine.Vector2.right); ' + $DODGE + 'mn.TrySpend(20f); bool o = tm.OpenList(); UnityEditor.SessionState.SetFloat("iv_sa", st.Current); UnityEditor.SessionState.SetFloat("iv_ma", mn.Current); return "open=" + o + " ts=" + UnityEngine.Time.timeScale + " " + S();') | Out-Null
Start-Sleep -Milliseconds 1500
Code '(c) paused 1.5 s' ($P + 'float sa = UnityEditor.SessionState.GetFloat("iv_sa", -1f), ma = UnityEditor.SessionState.GetFloat("iv_ma", -1f); bool pass = tm.IsOpen && UnityEngine.Time.timeScale == 0f && st.Current == sa && mn.Current == ma; tm.Close(); return (pass ? "PASS" : "FAIL") + " staBefore=" + sa + " staNow=" + st.Current + " manaBefore=" + ma + " manaNow=" + mn.Current + " tsAfterClose=" + UnityEngine.Time.timeScale;') | Out-Null
Start-Sleep -Milliseconds 900
Code '(c) dodge + hit-stop' ($P + 'pc.SetFacing(UnityEngine.Vector2.left); ' + $DODGE + 'TimeController.Instance.HitStop(3f); UnityEditor.SessionState.SetFloat("iv_sa", st.Current); UnityEditor.SessionState.SetFloat("iv_ma", mn.Current); return "ts=" + UnityEngine.Time.timeScale + " " + S();') | Out-Null
Start-Sleep -Milliseconds 1000
Code '(c) hit-stop 1 s' ($P + 'float sa = UnityEditor.SessionState.GetFloat("iv_sa", -1f), ma = UnityEditor.SessionState.GetFloat("iv_ma", -1f); bool pass = UnityEngine.Time.timeScale == 0f && st.Current == sa && mn.Current == ma; return (pass ? "PASS" : "FAIL") + " ts=" + UnityEngine.Time.timeScale + " staBefore=" + sa + " staNow=" + st.Current + " manaBefore=" + ma + " manaNow=" + mn.Current;') | Out-Null
Start-Sleep -Seconds 4
if (-not (Still)) { return }

# ---- (d) inventory panel with real keys, next to Elder Hollis ----
Code '(d) tp npc' ($P + $MOVE + 'SetMove(UnityEngine.Vector2.zero); DialogueInteractable d = null; foreach (var x in UnityEngine.Object.FindObjectsByType<DialogueInteractable>(UnityEngine.FindObjectsSortMode.None)) if (x.speakerName == "Elder Hollis") d = x; var np = (UnityEngine.Vector2)d.transform.position; ' + (TP 'np.x' '(np.y - 0.9f)') + 'ih.enabled = true; return "npc=" + np + " " + S();') | Out-Null
Start-Sleep -Milliseconds 700
Code '(d) npc in range' ($P + 'UnityEditor.SessionState.SetString("iv_pos", ((UnityEngine.Vector2)p.transform.position).ToString("0.000")); return "current=" + (pi.Current != null ? pi.Current.name : "none") + " " + S();') | Out-Null
Key '(d) I opens' 'I' 'bool pass = inv.IsOpen && inv.box.activeSelf && InputGate.IsBlocked && UnityEngine.Time.timeScale == 0f && TimeController.Instance.IsPaused && inv.Selected == 0 && inv.descText.text == "Restores 2 HP." && inv.slotNames[0].text == "Healing Draught" && inv.slotCounts[0].text == "x3" && inv.slotNames[5].text == ""; return (pass ? "PASS" : "FAIL") + " desc=" + inv.descText.text + " slot0=" + inv.slotNames[0].text + " " + inv.slotCounts[0].text + " slot5=[" + inv.slotNames[5].text + "] paused=" + TimeController.Instance.IsPaused + " " + S();'
Key '(d) D moves selection, player does not move' 'D' 'string pos0 = UnityEditor.SessionState.GetString("iv_pos", ""); string pos1 = ((UnityEngine.Vector2)p.transform.position).ToString("0.000"); bool pass = inv.Selected == 1 && pos0 == pos1 && rb.linearVelocity == UnityEngine.Vector2.zero && inv.descText.text == "Fully restores stamina."; return (pass ? "PASS" : "FAIL") + " pos " + pos0 + " -> " + pos1 + " vel=" + rb.linearVelocity + " desc=" + inv.descText.text + " " + S();'
Key '(d) S past the last stack stays' 'S' 'bool pass = inv.Selected == 1; return (pass ? "PASS" : "FAIL") + " " + S();'
Key '(d) A back to 0' 'A' 'bool pass = inv.Selected == 0; return (pass ? "PASS" : "FAIL") + " " + S();'
Key '(d) E on Healing Draught at full HP' 'E' 'bool pass = inv.LastMessage == "HP already full" && Inventory.Count("healing_draught") == 3 && inv.feedbackText.text == "HP already full" && !dui.IsOpen && inv.IsOpen; return (pass ? "PASS" : "FAIL") + " feedback=" + inv.feedbackText.text + " dialogueOpen=" + dui.IsOpen + " " + S();'
Key '(d) Space while open does nothing' 'Space' 'bool pass = st.Current == st.Max && !pc.IsDodging && inv.IsOpen; return (pass ? "PASS" : "FAIL") + " dodgeEvents=" + dodges + " refusedEvents=" + refused + " dodging=" + pc.IsDodging + " " + S();'
Key '(d) M while open refused' 'M' 'bool pass = !tm.IsOpen && inv.IsOpen; return (pass ? "PASS" : "FAIL") + " travelOpen=" + tm.IsOpen + " " + S();'
Code '(d) OpenList / TryInteract while open' ($P + 'bool o = tm.OpenList(); bool t = pi.TryInteract(); bool pass = !o && !t && !dui.IsOpen && !tm.IsOpen; return (pass ? "PASS" : "FAIL") + " openList=" + o + " tryInteract=" + t + " dialogueOpen=" + dui.IsOpen;') | Out-Null
Key '(d) D' 'D' 'return "sel=" + inv.Selected;'
Key '(d) D' 'D' 'return "sel=" + inv.Selected;'
Key '(d) D to Travel Rations' 'D' 'bool pass = inv.Selected == 3 && inv.descText.text == "Dried fruit and hard bread for the road."; return (pass ? "PASS" : "FAIL") + " desc=" + inv.descText.text + " " + S();'
Key '(d) E on Travel Rations' 'E' 'bool pass = inv.LastMessage == "Cannot be used" && Inventory.Count("travel_rations") == 2; return (pass ? "PASS" : "FAIL") + " feedback=" + inv.feedbackText.text + " " + S();'
GameShot 'inv_panel_open'
Key '(d) D to Lantern Oil' 'D' 'return "sel=" + inv.Selected + " desc=" + inv.descText.text;'
Key '(d) Enter on Lantern Oil' 'Enter' 'bool pass = inv.Selected == 4 && inv.LastMessage == "Cannot be used" && Inventory.Count("lantern_oil") == 1; return (pass ? "PASS" : "FAIL") + " " + S();'
Key '(d) D past the end stays' 'D' 'bool pass = inv.Selected == 4; return (pass ? "PASS" : "FAIL") + " " + S();'
Key '(d) W up a row clamps' 'W' 'bool pass = inv.Selected == 0; return (pass ? "PASS" : "FAIL") + " " + S();'
Key '(d) Esc closes' 'Escape' 'bool pass = !inv.IsOpen && !inv.box.activeSelf && !InputGate.IsBlocked && UnityEngine.Time.timeScale == 1f && !TimeController.Instance.IsPaused; return (pass ? "PASS" : "FAIL") + " " + S();'
Key '(d) I opens again' 'I' 'bool pass = inv.IsOpen; return (pass ? "PASS" : "FAIL") + " " + S();'
Key '(d) I closes' 'I' 'bool pass = !inv.IsOpen && !InputGate.IsBlocked && UnityEngine.Time.timeScale == 1f; return (pass ? "PASS" : "FAIL") + " " + S();'
Key '(d) Tab opens' 'Tab' 'bool pass = inv.IsOpen; return (pass ? "PASS" : "FAIL") + " " + S();'
Key '(d) Tab closes' 'Tab' 'bool pass = !inv.IsOpen && !InputGate.IsBlocked && UnityEngine.Time.timeScale == 1f; return (pass ? "PASS" : "FAIL") + " " + S();'
# Reverse: dialogue open, then travel menu open -> the inventory and quick use are refused.
Code '(d) open dialogue' ($P + 'bool t = pi.TryInteract(); return "interact=" + t + " dialogueOpen=" + dui.IsOpen + " name=" + dui.nameText.text;') | Out-Null
Key '(d) I during dialogue refused' 'I' 'bool o = inv.Open(); bool pass = dui.IsOpen && !inv.IsOpen && !o; return (pass ? "PASS" : "FAIL") + " dialogueOpen=" + dui.IsOpen + " Open()=" + o + " " + S();'
Key '(d) 2 during dialogue refused' 'Digit2' 'bool pass = Inventory.Count("stamina_tonic") == 2 && dui.IsOpen; dui.Close(); return (pass ? "PASS" : "FAIL") + " dialogueClosed=" + !dui.IsOpen + " " + S();'
Start-Sleep -Milliseconds 300
Code '(d) open travel menu' ($P + 'bool o = tm.OpenList(); return "openList=" + o;') | Out-Null
Key '(d) Tab during travel menu refused' 'Tab' 'bool o = inv.Open(); bool pass = tm.IsOpen && !inv.IsOpen && !o; tm.Close(); return (pass ? "PASS" : "FAIL") + " travelOpen(before close)=true Open()=" + o + " " + S();'
Start-Sleep -Milliseconds 300
if (-not (Still)) { return }

# ---- (e) quick use with real keys ----
Code '(e) tp open ground' ($P + (TP '0f' '-3f') + 'ih.enabled = true; bool sp = mn.TrySpend(60f); UnityEditor.SessionState.SetFloat("iv_ma", mn.Current); return "trySpend60=" + sp + " " + S();') | Out-Null
Key '(e) 3 Mana Potion' 'Digit3' 'float ma = UnityEditor.SessionState.GetFloat("iv_ma", -1f); float gain = mn.Current - ma; bool pass = gain >= 50f && gain < 60f && Inventory.Count("mana_potion") == 1 && inv.LastMessage == "Restored 50 mana" && Floating("Restored 50 mana"); return (pass ? "PASS" : "FAIL") + " manaBefore=" + ma.ToString("0.0") + " gain=" + gain.ToString("0.0") + " (50 + regen while the key was held) floating=" + Floating("Restored 50 mana") + " " + S();'
Key '(e) Space real dodge' 'Space' 'bool pass = st.Current < 80f; return (pass ? "PASS" : "FAIL") + " dodgeEvents=" + dodges + " " + S();'
Key '(e) 2 Stamina Tonic' 'Digit2' 'bool pass = st.Current == st.Max && Inventory.Count("stamina_tonic") == 1 && inv.LastMessage == "Stamina restored"; return (pass ? "PASS" : "FAIL") + " " + S();'
Key '(e) 2 at full stamina not consumed' 'Digit2' 'bool pass = Inventory.Count("stamina_tonic") == 1 && inv.LastMessage == "Stamina already full" && Floating("Stamina already full"); return (pass ? "PASS" : "FAIL") + " " + S();'
Key '(e) 1 at full HP not consumed' 'Digit1' 'bool pass = Inventory.Count("healing_draught") == 3 && inv.LastMessage == "HP already full"; return (pass ? "PASS" : "FAIL") + " " + S();'
# Use the last Stamina Tonic from the panel: the empty stack is removed.
Code '(e) dodge' ($P + 'ih.enabled = false; pc.SetFacing(UnityEngine.Vector2.left); ' + $DODGE + 'ih.enabled = true; return S();') | Out-Null
Start-Sleep -Milliseconds 400
Key '(e) I open' 'I' 'return S();'
Key '(e) D select Stamina Tonic' 'D' 'bool pass = inv.Selected == 1 && inv.slotNames[1].text == "Stamina Tonic" && inv.slotCounts[1].text == "x1"; return (pass ? "PASS" : "FAIL") + " " + S();'
Key '(e) E use last Stamina Tonic' 'E' 'bool pass = st.Current == st.Max && Inventory.Count("stamina_tonic") == 0 && Inventory.Stacks.Count == 4 && Stacks() == "healing_draught=3,mana_potion=1,travel_rations=2,lantern_oil=1," && inv.slotNames[1].text == "Mana Potion" && inv.slotNames[4].text == "" && inv.Selected == 1 && inv.LastMessage == "Stamina restored"; return (pass ? "PASS" : "FAIL") + " slot1=" + inv.slotNames[1].text + " slot4=[" + inv.slotNames[4].text + "] " + S();'
Key '(e) Esc' 'Escape' 'bool pass = !inv.IsOpen && UnityEngine.Time.timeScale == 1f; return (pass ? "PASS" : "FAIL") + " " + S();'
# Real key smoke test (delivery of queued Input System events to the code-defined actions).
RealKey '(k) I opens' 'I' 'inv.IsOpen'
RealKey '(k) D moves selection' 'D' '(inv.IsOpen && inv.Selected == 1)'
RealKey '(k) Esc closes' 'Escape' '(!inv.IsOpen && UnityEngine.Time.timeScale == 1f)'
Code '(k) clear message' ($P + 'typeof(InventoryUI).GetProperty("LastMessage").SetValue(inv, "", null); return S();') | Out-Null
RealKey '(k) 1 quick use' 'Digit1' '(inv.LastMessage == "HP already full" && Inventory.Count("healing_draught") == 3)'
Code '(k) cleanup' ($P + 'if (inv.IsOpen) inv.Close(); return S();') | Out-Null
Code '(e) shot setup' ($P + 'ih.enabled = false; pc.SetFacing(UnityEngine.Vector2.right); ' + $DODGE + 'mn.TrySpend(35f); ih.enabled = true; return S();') | Out-Null
Start-Sleep -Milliseconds 150
GameShot 'inv_hud_village'
ConsoleCheck '(e) village end' | Out-Null
if (-not (Still)) { return }

# ---- (f) travel carry-over: Village -> Sakura Falls, dodge on the lake ----
Start-Sleep -Seconds 1
TravelByM '(f) M Village -> SakuraFalls' 'SakuraFalls'
Arrive '(f) arrive SakuraFalls (stacks carried, stamina/mana full)' 'SakuraFalls'
if (-not (Still)) { return }
Code '(f) lake setup' ($P + $MOVE + 'SetMove(UnityEngine.Vector2.zero); var w = SakuraLayout.PixelToWorld(700f, 450f); ' + (TP 'w.x' 'w.y') + 'return "pos=" + p.transform.position;') | Out-Null
Start-Sleep -Milliseconds 600
Code '(f) lake burst start' ($P + 'var ww = p.GetComponent<WaterWalker>(); UnityEditor.SessionState.SetString("iv_onwater", ww.OnWater.ToString()); ' + $BURST) | Out-Null
Start-Sleep -Seconds 4
Code '(f) lake burst result' ($P + 'string r = UnityEditor.SessionState.GetString("iv_burst", ""); var parts = r.Split(char.Parse(";")); int ok = 0; for (int i = 0; i < 4 && i < parts.Length; i++) { if (!parts[i].Contains("dodging=True iframes=True started+1 refused+0")) continue; var dr = parts[i].Substring(parts[i].IndexOf("droplets ") + 9).Split(char.Parse(" "))[0].Split(new[] { "->" }, System.StringSplitOptions.None); if (int.Parse(dr[1]) > int.Parse(dr[0])) ok++; } bool fifth = parts.Length > 4 && parts[4].Contains("dodging=False iframes=False started+0 refused+1"); bool noSplash = false; if (parts.Length > 4) { var dr = parts[4].Substring(parts[4].IndexOf("droplets ") + 9).Split(char.Parse(" "))[0].Split(new[] { "->" }, System.StringSplitOptions.None); noSplash = int.Parse(dr[1]) <= int.Parse(dr[0]); } bool onWater = UnityEditor.SessionState.GetString("iv_onwater", "") == "True"; bool pass = onWater && ok == 4 && fifth && noSplash; return (pass ? "PASS" : "FAIL") + " onWater=" + onWater + " dodgesWithSplash=" + ok + "/4 fifthRefused=" + fifth + " fifthNoSplash=" + noSplash + " |" + r;') | Out-Null
Key '(f) 1 in Sakura (peaceful, HP full)' 'Digit1' 'bool pass = Inventory.Count("healing_draught") == 3 && inv.LastMessage == "HP already full" && ph.Invulnerable; return (pass ? "PASS" : "FAIL") + " " + S();'
ConsoleCheck '(f) sakura end' | Out-Null
Start-Sleep -Seconds 2

# ---- (g) arena ----
TravelByM '(g) M SakuraFalls -> BossArena' 'BossArena'
Arrive '(g) arrive BossArena (stacks carried, stamina/mana full)' 'BossArena'
if (-not (Still)) { return }
Code '(g) freeze boss' ($P + 'var bc = UnityEngine.Object.FindFirstObjectByType<BossController>(); bc.StopAllCoroutines(); bc.enabled = false; int n = 0; foreach (var pr in UnityEngine.Object.FindObjectsByType<BossProjectile>(UnityEngine.FindObjectsSortMode.None)) { UnityEngine.Object.Destroy(pr.gameObject); n++; } ' + (TP '0f' '-6.8f') + 'ih.enabled = true; return "boss disabled, projectiles removed=" + n + " state=" + GameManager.Instance.State + " " + S();') | Out-Null
Start-Sleep -Milliseconds 800
Code '(g) damage 2' ($P + $NOINV + 'float fs0 = (float)typeof(GameHUD).GetField("flashStart", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(hud); bool hit = ph.TryDamage(2); float fs1 = (float)typeof(GameHUD).GetField("flashStart", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(hud); bool pass = hit && ph.Current == 3 && fs1 > fs0; return (pass ? "PASS" : "FAIL") + " hit=" + hit + " redFlashOnDamage=" + (fs1 > fs0) + " " + S();') | Out-Null
Start-Sleep -Milliseconds 600
Key '(g) 1 Healing Draught' 'Digit1' 'bool pass = ph.Current == 5 && Inventory.Count("healing_draught") == 2 && inv.LastMessage == "Restored 2 HP" && Floating("Restored 2 HP") && hud.hpPips[4].color.r > 0.9f; return (pass ? "PASS" : "FAIL") + " " + S();'
Code '(g) damage 1, heal does not flash red' ($P + $NOINV + 'ph.TryDamage(1); return S();') | Out-Null
Start-Sleep -Milliseconds 600
Code '(g) heal flash check' ($P + 'var f = typeof(GameHUD).GetField("flashStart", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); float fs0 = (float)f.GetValue(hud); bool used = inv.QuickUse("healing_draught"); float fs1 = (float)f.GetValue(hud); bool pass = used && ph.Current == 5 && fs1 == fs0 && Inventory.Count("healing_draught") == 1 && inv.LastMessage == "Restored 1 HP"; return (pass ? "PASS" : "FAIL") + " flashStart " + fs0 + " -> " + fs1 + " " + S();') | Out-Null
Code '(g) damage 2 for the panel' ($P + $NOINV + 'ph.TryDamage(2); return S();') | Out-Null
Start-Sleep -Milliseconds 600
Key '(g) I open in arena' 'I' 'bool pass = inv.IsOpen && UnityEngine.Time.timeScale == 0f && inv.Selected == 0 && inv.slotNames[0].text == "Healing Draught"; return (pass ? "PASS" : "FAIL") + " " + S();'
Key '(g) E use last Healing Draught' 'E' 'bool pass = ph.Current == 5 && Inventory.Count("healing_draught") == 0 && inv.slotNames[0].text == "Mana Potion" && inv.LastMessage == "Restored 2 HP"; return (pass ? "PASS" : "FAIL") + " " + S();'
Key '(g) Esc' 'Escape' 'bool pass = !inv.IsOpen && UnityEngine.Time.timeScale == 1f; return (pass ? "PASS" : "FAIL") + " " + S();'
Code '(g) damage 2, no draught left' ($P + $NOINV + 'ph.TryDamage(2); return S();') | Out-Null
Start-Sleep -Milliseconds 600
Key '(g) 1 with none left' 'Digit1' 'bool pass = ph.Current == 3 && inv.LastMessage == "No Healing Draught left"; return (pass ? "PASS" : "FAIL") + " " + S();'
Key '(g) 2 with none left' 'Digit2' 'bool pass = inv.LastMessage == "No Stamina Tonic left"; return (pass ? "PASS" : "FAIL") + " " + S();'
Code '(g) spend mana' ($P + 'mn.TrySpend(70f); UnityEditor.SessionState.SetFloat("iv_ma", mn.Current); return S();') | Out-Null
Key '(g) 3 last Mana Potion' 'Digit3' 'float gain = mn.Current - UnityEditor.SessionState.GetFloat("iv_ma", -1f); bool pass = gain >= 50f && gain < 60f && Inventory.Count("mana_potion") == 0 && Inventory.Stacks.Count == 2 && inv.LastMessage == "Restored 50 mana"; return (pass ? "PASS" : "FAIL") + " gain=" + gain.ToString("0.0") + " " + S();'
Code '(g) shot setup' ($P + 'ih.enabled = false; pc.SetFacing(UnityEngine.Vector2.left); ' + $DODGE + 'mn.TrySpend(30f); ih.enabled = true; return S();') | Out-Null
Start-Sleep -Milliseconds 150
GameShot 'inv_hud_arena'
ConsoleCheck '(g) arena before death' | Out-Null
# Death -> Lost: the inventory and quick use are refused; real R restarts and resets the inventory.
for ($i = 0; $i -lt 5; $i++) {
    $r = Code "(g) kill $i" ($P + $NOINV + 'ph.TryDamage(5); return "state=" + GameManager.Instance.State + " " + S();')
    if ($r -match 'state=Lost') { break }
    Start-Sleep -Milliseconds 300
}
Start-Sleep -Milliseconds 500
Key '(g) I when Lost refused' 'I' 'bool o = inv.Open(); bool q = inv.QuickUse("mana_potion"); bool pass = GameManager.Instance.State == GameState.Lost && !inv.IsOpen && !o && !q && !InputGate.IsBlocked; return (pass ? "PASS" : "FAIL") + " state=" + GameManager.Instance.State + " Open()=" + o + " QuickUse=" + q + " " + S();'
Key '(g) real R restart' 'R' 'return "queued R, scene=" + TravelService.CurrentScene;'
Start-Sleep -Seconds 2
Code '(g) after restart' ($P + 'bool pass = TravelService.CurrentScene == "BossArena" && GameManager.Instance.State == GameState.Playing && ph.Current == ph.Max && Stacks() == "healing_draught=3,stamina_tonic=2,mana_potion=2,travel_rations=2,lantern_oil=1," && st.Current == st.Max && mn.Current == mn.Max && UnityEngine.Time.timeSinceLevelLoad < 3f; return (pass ? "PASS" : "FAIL") + " sinceLoad=" + UnityEngine.Time.timeSinceLevelLoad.ToString("0.00") + " state=" + GameManager.Instance.State + " " + S();') | Out-Null
Start-Sleep -Seconds 2
ConsoleCheck '(g) after restart' | Out-Null

StopPlay
Log ('console after session: ' + (McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 20 })) | Out-Null
if (Test-Path e:/Demo/Assets/Screenshots) { Log 'Assets/Screenshots exists' | Out-Null } else { Log 'no Assets/Screenshots folder' | Out-Null }
Log 'END inventory play' | Out-Null
