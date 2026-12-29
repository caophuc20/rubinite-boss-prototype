# Player sprite / mouse controls / jump play-mode checks. One session: Village -> (M, Space confirm) Sakura Falls -> (M) Boss Arena,
# ending with a death and an R restart. Input goes through the REAL bindings: Input System state events are queued on
# Mouse.current / Keyboard.current with the Game view focused (LMB, RMB, Space, E, Left Shift, R), processed by the
# next player update. Timing-sensitive steps run in a frame-driven driver (EditorApplication.update) that also logs every
# PlayerAnimator state change ("t State>" / "<" = flipX). The driver runs at the end of PreUpdate (after the native input update) and writes device state with InputState.Change(device, state, Dynamic) (queued events + InputSystem.Update() were dropped intermittently while the editor app is not OS-focused; 40/40 presses fired this way in a probe); actions still fire before any MonoBehaviour Update, as with real input. Locomotion uses PlayerInputHandler.Move set by reflection.
# Screenshots: e:/Demo/Temp/Screenshots (JPEG <= 1600x900). Log: e:/Demo/Temp/mcp_log_player.txt
. e:/Demo/.agents/tools/player_common.ps1

$DRVHEAD = 'UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; var steps = new System.Collections.Generic.List<System.Tuple<float, System.Action>>(); System.Action<string> Rec = (s) => UnityEditor.SessionState.SetString("pl_log", UnityEditor.SessionState.GetString("pl_log", "") + s + "; "); System.Action<float, System.Action> At = (tt, a) => steps.Add(System.Tuple.Create(tt, a)); System.Action<float> Tick = (tt) => { }; bool stopNow = false; System.Action<UnityEngine.Vector2> SetMove = (m) => { ih.enabled = false; typeof(PlayerInputHandler).GetProperty("Move").SetValue(ih, m, null); }; var gvT = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"); System.Action Foc = () => { var fw = UnityEditor.EditorWindow.focusedWindow; if (fw == null || fw.GetType() != gvT) UnityEditor.EditorWindow.GetWindow(gvT, false, null, true).Focus(); }; int perf = 0; System.Action<object, UnityEngine.InputSystem.InputActionChange> onAct = (o, ch) => { if (ch == UnityEngine.InputSystem.InputActionChange.ActionPerformed) perf++; }; UnityEngine.InputSystem.InputSystem.onActionChange += onAct; System.Action<UnityEngine.InputSystem.Key, bool> KeyQ = (k, down) => { Foc(); for (int qa = 0; qa < 5; qa++) { int pf = perf; if (qa > 0) { UnityEngine.InputSystem.LowLevel.InputState.Change(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(), UnityEngine.InputSystem.LowLevel.InputUpdateType.Dynamic); } UnityEngine.InputSystem.LowLevel.InputState.Change(kb, down ? new UnityEngine.InputSystem.LowLevel.KeyboardState(k) : new UnityEngine.InputSystem.LowLevel.KeyboardState(), UnityEngine.InputSystem.LowLevel.InputUpdateType.Dynamic); if (!down || perf > pf) return; Inc("retry"); } Inc("lost"); }; System.Action<UnityEngine.Vector2, int> MQ = (w, btn) => { Foc(); var sp = cam.WorldToScreenPoint(new UnityEngine.Vector3(w.x, w.y, 0f)); var ms = new UnityEngine.InputSystem.LowLevel.MouseState { position = new UnityEngine.Vector2(sp.x, sp.y) }; if (btn == 1) ms = ms.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left); if (btn == 2) ms = ms.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right); var up = ms; up.buttons = 0; for (int qa = 0; qa < 5; qa++) { int pf = perf; if (qa > 0) { UnityEngine.InputSystem.LowLevel.InputState.Change(mouse, up, UnityEngine.InputSystem.LowLevel.InputUpdateType.Dynamic); } UnityEngine.InputSystem.LowLevel.InputState.Change(mouse, ms, UnityEngine.InputSystem.LowLevel.InputUpdateType.Dynamic); if (btn == 0 || perf > pf) return; Inc("retry"); } Inc("lost"); }; System.Action<UnityEngine.Vector2> TPv = (v) => { rb.position = v; p.transform.position = v; rb.linearVelocity = UnityEngine.Vector2.zero; }; var fInv = typeof(PlayerHealth).GetField("invulnUntil", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); var mDodge = typeof(PlayerController).GetMethod("TryDodge", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); System.Action<string> Shot = (n) => UnityEngine.ScreenCapture.CaptureScreenshot("e:/Demo/Temp/Screenshots/" + n + ".png"); UnityEngine.Vector2 Ctr = UnityEngine.Vector2.up * 0.6f; '
$DRVRUN = 'UnityEditor.SessionState.SetString("pl_log", ""); UnityEditor.SessionState.SetInt("pl_done", 0); float t0 = UnityEngine.Time.realtimeSinceStartup; int idx = 0; string lastState = ""; var savedLoop = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop(); bool finished = false; System.Action Finish = () => { if (finished) return; finished = true; UnityEngine.InputSystem.InputSystem.onActionChange -= onAct; UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(savedLoop); }; UnityEngine.LowLevel.PlayerLoopSystem.UpdateFunction upd = () => { if (finished) return; if (!UnityEngine.Application.isPlaying || p == null) { UnityEditor.SessionState.SetInt("pl_done", 2); Finish(); return; } float t = UnityEngine.Time.realtimeSinceStartup - t0; if (pa.CurrentState != lastState) { lastState = pa.CurrentState; Rec(t.ToString("0.00") + " " + lastState + (body.flipX ? "<" : ">")); } try { Tick(t); } catch (System.Exception ex) { Rec("TICK EXC " + ex.Message); stopNow = true; } while (idx < steps.Count && t >= steps[idx].Item1) { try { steps[idx].Item2(); } catch (System.Exception ex) { Rec("STEP EXC " + ex.Message); } idx++; } if (idx >= steps.Count || stopNow) { UnityEditor.SessionState.SetInt("pl_done", 1); Finish(); } }; var loop = savedLoop; var subs = (UnityEngine.LowLevel.PlayerLoopSystem[])loop.subSystemList.Clone(); for (int si = 0; si < subs.Length; si++) { if (subs[si].type != typeof(UnityEngine.PlayerLoop.PreUpdate)) continue; var lst = new System.Collections.Generic.List<UnityEngine.LowLevel.PlayerLoopSystem>(subs[si].subSystemList); lst.Add(new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(PlayerAnimator), updateDelegate = upd }); var s2 = subs[si]; s2.subSystemList = lst.ToArray(); subs[si] = s2; } loop.subSystemList = subs; UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(loop); return "driver started steps=" + steps.Count;'
function Drive([string]$label, [string]$body, [int]$maxSec) {
    # No polling while the driver runs: every execute_code compiles on the main thread and stalls the game ~0.5-1 s.
    Code ($label + ' start') ($FOCUSGV + $P + $HOOK + $DRVHEAD + $body + $DRVRUN) | Out-Null
    Start-Sleep -Seconds $maxSec
    for ($i = 0; $i -lt 20; $i++) {
        $r = McpCall 'execute_code' @{ action = 'execute'; code = 'return "done=" + UnityEditor.SessionState.GetInt("pl_done", 0);' }
        if ($r -match 'done=[12]') { break }
        Start-Sleep -Seconds 2
    }
    Code ($label + ' log') 'return "done=" + UnityEditor.SessionState.GetInt("pl_done", 0) + " inputRetries=" + UnityEditor.SessionState.GetInt("pl_retry", 0) + " inputLost=" + UnityEditor.SessionState.GetInt("pl_lost", 0) + " " + UnityEditor.SessionState.GetString("pl_log", "");' | Out-Null
}
function Convert-Shot([string]$name) {
    $png = 'e:/Demo/Temp/Screenshots/' + $name + '.png'
    for ($i = 0; $i -lt 10 -and -not (Test-Path $png); $i++) { Start-Sleep -Milliseconds 300 }
    if (-not (Test-Path $png)) { Log ('shot ' + $name + ': NOT WRITTEN') | Out-Null; return }
    Start-Sleep -Milliseconds 300
    Add-Type -AssemblyName System.Drawing
    $src = [System.Drawing.Image]::FromFile($png)
    $k = [math]::Min(1.0, [math]::Min(1600.0 / $src.Width, 900.0 / $src.Height))
    $w = [int]($src.Width * $k); $h = [int]($src.Height * $k)
    $bmp = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bmp); $g.InterpolationMode = 'HighQualityBicubic'; $g.DrawImage($src, 0, 0, $w, $h); $g.Dispose()
    $srcInfo = "$($src.Width)x$($src.Height)"; $src.Dispose()
    $jpg = 'e:/Demo/Temp/Screenshots/' + $name + '.jpg'
    $bmp.Save($jpg, [System.Drawing.Imaging.ImageFormat]::Jpeg); $bmp.Dispose(); Remove-Item $png
    Log ('shot ' + $name + ': ' + $srcInfo + ' -> ' + $w + 'x' + $h) | Out-Null
}
function CamShot([string]$file, [string]$x, [string]$y, [string]$size) {
    return ' var sgo = new UnityEngine.GameObject("TempShotCamera"); var scam = sgo.AddComponent<UnityEngine.Camera>(); sgo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); scam.orthographic = true; scam.orthographicSize = ' + $size + 'f; scam.transform.position = new UnityEngine.Vector3(' + $x + ', ' + $y + ', -10f); scam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; scam.backgroundColor = UnityEngine.Color.black; var srt = new UnityEngine.RenderTexture(1280, 720, 24); scam.targetTexture = srt; scam.Render(); var sprev = UnityEngine.RenderTexture.active; UnityEngine.RenderTexture.active = srt; var stex = new UnityEngine.Texture2D(1280, 720, UnityEngine.TextureFormat.RGB24, false); stex.ReadPixels(new UnityEngine.Rect(0, 0, 1280, 720), 0, 0); stex.Apply(); UnityEngine.RenderTexture.active = sprev; System.IO.File.WriteAllBytes("e:/Demo/Temp/Screenshots/' + $file + '", stex.EncodeToJPG(90)); scam.targetTexture = null; UnityEngine.Object.DestroyImmediate(stex); UnityEngine.Object.DestroyImmediate(sgo); srt.Release(); UnityEngine.Object.DestroyImmediate(srt); '
}
function Arrive([string]$scene) {
    for ($i = 0; $i -lt 30; $i++) {
        Start-Sleep -Milliseconds 500
        $r = McpCall 'execute_code' @{ action = 'execute'; code = 'return TravelService.CurrentScene + "|" + TravelService.IsTraveling;' }
        if ($r -match ($scene + '\|False')) { break }
    }
    Start-Sleep -Milliseconds 1500
    Code ('arrive ' + $scene) ($P + 'return (TravelService.CurrentScene == "' + $scene + '" ? "PASS" : "FAIL") + " scene=" + TravelService.CurrentScene + " " + S();') | Out-Null
    ConsoleCheck ('arrive ' + $scene) | Out-Null
}

Log ('==== player play run ' + (Get-Date -Format 's')) | Out-Null
Code 'reset counters' 'foreach (var k in new[] { "strike", "dodge", "jump", "land", "hooked", "retry", "lost" }) UnityEditor.SessionState.EraseInt("pl_" + k); return "ok";' | Out-Null
McpCall 'read_console' @{ action = 'clear' } | Out-Null
if (-not (StartPlay 'Assets/Scenes/Village.unity')) { Log 'PLAY FAILED (village) - play checks unverified' | Out-Null; return }
Start-Sleep -Seconds 3
ConsoleCheck 'village start' | Out-Null
Code 'cursor' 'return "Cursor.visible=" + UnityEngine.Cursor.visible + " lockState=" + UnityEngine.Cursor.lockState;' | Out-Null

# ---- (a) animator sequence + (d) jump curve/shadow + dash shot + mid-jump shot ----
$A = 'UnityEngine.Vector2 home = new UnityEngine.Vector2(0f, -3f); float maxY = 0f, maxYt = -1f, js = -1f, jEnd = -1f, sMin = 9f, aMin = 9f, sx0 = shadow.transform.localScale.x, a0 = shadow.color.a, rootMin = 1e9f, rootMax = -1e9f; UnityEngine.Vector3 sh0 = shadow.transform.localPosition; bool shMoved = false, shotJ = false, shotD = false, shotA = false; float sAfter = 0f, aAfter = 0f; int s0 = 0, d0 = 0; ' +
    'Tick = (tt) => { if (pc.IsJumping) { if (js < 0f) js = tt; float y = vis.localPosition.y; if (y > maxY) { maxY = y; maxYt = tt - js; } rootMin = UnityEngine.Mathf.Min(rootMin, p.transform.position.y); rootMax = UnityEngine.Mathf.Max(rootMax, p.transform.position.y); sMin = UnityEngine.Mathf.Min(sMin, shadow.transform.localScale.x / sx0); aMin = UnityEngine.Mathf.Min(aMin, shadow.color.a / a0); if ((shadow.transform.localPosition - sh0).sqrMagnitude > 1e-8f) shMoved = true; if (!shotJ && pc.JumpT01 >= 0.45f) { shotJ = true; Shot("player_midjump_shadow"); } } else if (js >= 0f && jEnd < 0f) jEnd = tt - js; if (pc.IsDodging && !shotD) { shotD = true; Shot("player_dash"); } }; ' +
    'At(0f, () => { TPv(home); SetMove(new UnityEngine.Vector2(0.5f, 0f)); }); ' +
    'At(0.6f, () => Rec("walk check state=" + pa.CurrentState + " flipX=" + body.flipX + " v=" + rb.linearVelocity.magnitude.ToString("0.0"))); ' +
    'At(0.65f, () => SetMove(new UnityEngine.Vector2(-1f, 0f))); ' +
    'At(1.2f, () => Rec("run check state=" + pa.CurrentState + " flipX=" + body.flipX + " v=" + rb.linearVelocity.magnitude.ToString("0.0"))); ' +
    'At(1.25f, () => SetMove(UnityEngine.Vector2.right * 0.0f)); ' +
    'At(1.4f, () => { ih.enabled = true; }); ' +
    'At(1.7f, () => { Rec("idle check state=" + pa.CurrentState); s0 = C("strike"); MQ(rb.position + Ctr + new UnityEngine.Vector2(3f, 0f), 0); }); ' +
    'At(1.8f, () => MQ(rb.position + Ctr + new UnityEngine.Vector2(3f, 0f), 1)); At(1.85f, () => MQ(rb.position + Ctr + new UnityEngine.Vector2(3f, 0f), 0)); ' +
    'At(2.0f, () => Rec("LMB cursor RIGHT strikes+" + (C("strike") - s0) + " facing=" + pc.Facing.ToString("F2") + " flipX=" + body.flipX)); ' +
    'At(2.8f, () => { s0 = C("strike"); MQ(rb.position + Ctr + new UnityEngine.Vector2(-3f, 0.5f), 1); }); At(2.85f, () => MQ(rb.position + Ctr + new UnityEngine.Vector2(-3f, 0.5f), 0)); ' +
    'At(3.0f, () => Rec("LMB cursor LEFT strikes+" + (C("strike") - s0) + " facing=" + pc.Facing.ToString("F2") + " flipX=" + body.flipX)); ' +
    'At(3.9f, () => { d0 = C("dodge"); MQ(rb.position + Ctr + new UnityEngine.Vector2(3f, 0f), 2); }); At(3.95f, () => MQ(rb.position + Ctr + new UnityEngine.Vector2(3f, 0f), 0)); ' +
    'At(4.1f, () => Rec("RMB still, cursor RIGHT dodges+" + (C("dodge") - d0) + " facing=" + pc.Facing.ToString("F2") + " flipX=" + body.flipX)); ' +
    'At(4.9f, () => { s0 = C("jump"); d0 = C("land"); KeyQ(UnityEngine.InputSystem.Key.Space, true); }); At(4.95f, () => KeyQ(UnityEngine.InputSystem.Key.Space, false)); ' +
    'At(6.3f, () => { bool pass = maxY > 0.85f && maxY <= 0.901f && maxYt > 0.18f && maxYt < 0.32f && rootMax - rootMin < 0.001f && !shMoved && sMin < 0.6f && aMin < 0.5f && UnityEngine.Mathf.Abs(shadow.transform.localScale.x / sx0 - 1f) < 0.01f && UnityEngine.Mathf.Abs(shadow.color.a / a0 - 1f) < 0.01f && vis.localPosition.y == 0f && C("jump") - s0 == 1 && C("land") - d0 == 1; Rec((pass ? "PASS" : "FAIL") + " jump(Space) jumps+" + (C("jump") - s0) + " lands+" + (C("land") - d0) + " peak=" + maxY.ToString("0.000") + " at " + maxYt.ToString("0.00") + "s duration~" + jEnd.ToString("0.00") + " rootYrange=" + (rootMax - rootMin).ToString("0.0000") + " shadowMoved=" + shMoved + " shadowScaleMin=" + sMin.ToString("0.00") + " shadowAlphaMin=" + aMin.ToString("0.00") + " after: scale=" + (shadow.transform.localScale.x / sx0).ToString("0.00") + " alpha=" + (shadow.color.a / a0).ToString("0.00") + " visY=" + vis.localPosition.y + " state=" + pa.CurrentState); }); '
Drive '(a) sequence' $A 8
Convert-Shot 'player_midjump_shadow'; Convert-Shot 'player_dash'

# ---- (d2) mid-air refusals: LMB, RMB, Shift (real events) and direct calls; stamina unchanged ----
$D = 'float sta0 = 0f; int s0 = 0, d0 = 0; bool focusAir = false, focusAfter = false; string direct = ""; ' +
    'Tick = (tt) => { if (pc.IsJumping && fs.IsFocusing) focusAir = true; if (!pc.IsJumping && tt > 0.75f && fs.IsFocusing) focusAfter = true; }; ' +
    'At(0f, () => { st.Fill(); TPv(new UnityEngine.Vector2(0f, -3f)); }); ' +
    'At(0.8f, () => KeyQ(UnityEngine.InputSystem.Key.Space, true)); At(0.84f, () => KeyQ(UnityEngine.InputSystem.Key.Space, false)); ' +
    'At(0.95f, () => { sta0 = st.Current; s0 = C("strike"); d0 = C("dodge"); KeyQ(UnityEngine.InputSystem.Key.LeftShift, true); MQ(rb.position + Ctr + UnityEngine.Vector2.right * 3f, 1); }); ' +
    'At(1.0f, () => MQ(rb.position + Ctr + UnityEngine.Vector2.right * 3f, 0)); At(1.04f, () => MQ(rb.position + Ctr + UnityEngine.Vector2.right * 3f, 2)); At(1.08f, () => MQ(rb.position + Ctr + UnityEngine.Vector2.right * 3f, 0)); ' +
    'At(1.12f, () => { direct = "airborne=" + pc.IsAirborne + " direct TryStrikeToward=" + ps.TryStrikeToward(UnityEngine.Vector2.right); mDodge.Invoke(pc, null); direct += " TryDodge->dodging=" + pc.IsDodging + " TryJump=" + pc.TryJump(); }); ' +
    'At(1.9f, () => { KeyQ(UnityEngine.InputSystem.Key.LeftShift, false); bool pass = C("strike") == s0 && C("dodge") == d0 && st.Current == sta0 && !focusAir && direct.Contains("airborne=True") && direct.Contains("TryStrikeToward=False") && direct.Contains("dodging=False") && direct.Contains("TryJump=False"); Rec((pass ? "PASS" : "FAIL") + " mid-air LMB/RMB/Shift: strikes+" + (C("strike") - s0) + " dodges+" + (C("dodge") - d0) + " sta " + sta0 + "->" + st.Current + " focusWhileAirborne=" + focusAir + " focusAfterLanding(Shift still held)=" + focusAfter + " " + direct); }); '
Drive '(d2) mid-air refusals' $D 3

# ---- (c) RMB dash x5: 25 each with i-frames, 5th refused; still + cursor left dashes left ----
$Cd = 'string log = ""; int d0 = 0, att = 0; bool rel = false; var fNext = typeof(PlayerController).GetField("nextDodgeAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); ' +
    'Tick = (tt) => { if (rel) { MQ(rb.position + Ctr + new UnityEngine.Vector2(-3f, 0f), 0); rel = false; return; } if (att < 5 && tt >= 0.6f && !pc.IsDodging && UnityEngine.Time.time >= (float)fNext.GetValue(pc)) { att++; float b = st.Current; int dd = C("dodge"); MQ(rb.position + Ctr + new UnityEngine.Vector2(-3f, 0f), 2); rel = true; log += " #" + att + " t=" + tt.ToString("0.00") + " sta " + b.ToString("0.0") + "->" + st.Current.ToString("0.0") + " started+" + (C("dodge") - dd) + (att == 1 ? " facing=" + pc.Facing.ToString("F2") : "") + " iframes=" + pc.IsInvulnerable + ";"; } }; ' +
    'At(0f, () => { st.Fill(); TPv(new UnityEngine.Vector2(0f, -3f)); d0 = C("dodge"); }); ' +
    'At(4.0f, () => { bool pass = C("dodge") - d0 == 4 && att == 5 && log.Contains("#1 t=") && log.Contains("sta 100.0->75.0 started+1 facing=(-1.00, 0.00) iframes=True") && log.Contains("started+0 iframes=False;") && !log.Contains("#4 t=") == false; Rec((pass ? "PASS" : "FAIL") + " RMB dashes=" + (C("dodge") - d0) + log); }); '
Drive '(c) dash x5' $Cd 5

# ---- (b) dummy: Focus exposes, LMB on the weak point = 15, LMB on the body = 0.25 ----
$B = 'var dm = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>(); string amounts = ""; dm.OnStruck += (amt, weak) => amounts += amt.ToString("0.##") + (weak ? "(weak)" : "") + ","; UnityEngine.Vector2 dp = dm.transform.position; ' +
    'At(0f, () => { TPv(dp + new UnityEngine.Vector2(-1.6f, 0f)); st.Fill(); }); ' +
    'At(0.5f, () => { fs.AddObservation(1f); WeakPoint wp = null; foreach (var w in dm.GetComponentsInChildren<WeakPoint>()) if (w.IsExposed) wp = w; Rec("exposed=" + (wp != null)); if (wp != null) MQ(wp.transform.position, 1); }); ' +
    'At(0.55f, () => MQ(dp + UnityEngine.Vector2.up * 0.8f, 0)); ' +
    'At(1.6f, () => { foreach (var w in dm.GetComponentsInChildren<WeakPoint>()) w.Close(); TPv(dp + new UnityEngine.Vector2(-1.6f, 0f)); }); ' +
    'At(1.9f, () => MQ(dp + UnityEngine.Vector2.up * 0.8f, 1)); At(1.95f, () => MQ(dp + UnityEngine.Vector2.up * 0.8f, 0)); ' +
    'At(3.0f, () => { bool pass = amounts == "15(weak),0.25,"; Rec((pass ? "PASS" : "FAIL") + " dummy strikes amounts=" + amounts); }); '
Drive '(b) dummy' $B 4

# ---- (g) NPC reach (every villager) + Y-sort shots ----
$names = @('Elder Hollis', 'Brann the Smith', 'Mira the Merchant', 'Master Ren', 'Farmer Tomo', 'Little Mei', 'Grandma Lan', 'Fisher Bao', 'Old Sen', 'Thu the Net-Mender')
$ok = 0
foreach ($n in $names) {
    Code ('(g) tp ' + $n) ($P + 'DialogueInteractable d = null; foreach (var x in UnityEngine.Object.FindObjectsByType<DialogueInteractable>(UnityEngine.FindObjectsSortMode.None)) if (x.speakerName == "' + $n + '") d = x; var np = (UnityEngine.Vector2)d.transform.position; ' + (TP 'np.x' '(np.y - 0.9f)') + 'return "npc=" + np;') | Out-Null
    Start-Sleep -Milliseconds 400
    $r = Code ('(g) talk ' + $n) ($P + 'bool t = pi.TryInteract(); string spk = dui.IsOpen && dui.Speaker != null ? dui.Speaker.speakerName : "-"; dui.Close(); return (t && spk == "' + $n + '" ? "PASS" : "FAIL") + " interact=" + t + " speaker=" + spk;')
    if ($r -match 'PASS') { $ok++ }
    Start-Sleep -Milliseconds 300
}
Log ("(g) NPC reach: $ok / $($names.Count) " + $(if ($ok -eq $names.Count) { 'PASS' } else { 'FAIL' })) | Out-Null
Code '(g) behind house A' ($P + (TP '0f' '12.3f') + 'return "pos=" + p.transform.position;') | Out-Null
Start-Sleep -Milliseconds 500
Code '(g) shot behind' ($P + (CamShot 'player_ysort_behind.jpg' '0f' '12f' '3.5') + 'return "pos=" + p.transform.position;') | Out-Null
Code '(g) front house A' ($P + (TP '-1.2f' '9.6f') + 'return "pos=" + p.transform.position;') | Out-Null
Start-Sleep -Milliseconds 500
Code '(g) shot front' ($P + (CamShot 'player_ysort_front.jpg' '0f' '12f' '3.5') + 'return "pos=" + p.transform.position;') | Out-Null

# ---- idle beside an NPC (game view, HUD incl. hint) ----
Code 'idle npc tp' ($P + 'DialogueInteractable d = null; foreach (var x in UnityEngine.Object.FindObjectsByType<DialogueInteractable>(UnityEngine.FindObjectsSortMode.None)) if (x.speakerName == "Elder Hollis") d = x; var np = (UnityEngine.Vector2)d.transform.position; ' + (TP '(np.x + 1.1f)' 'np.y') + 'return "npc=" + np;') | Out-Null
Start-Sleep -Milliseconds 1500
Code 'idle state' ($P + 'return "state=" + pa.CurrentState + " " + S();') | Out-Null
GameShot 'player_village_idle_npc'

# ---- (e) dialogue: E opens, Space advances/closes without jumping; then a Space jumps ----
$E = 'DialogueInteractable d = null; foreach (var x in UnityEngine.Object.FindObjectsByType<DialogueInteractable>(UnityEngine.FindObjectsSortMode.None)) if (x.speakerName == "Elder Hollis") d = x; var np = (UnityEngine.Vector2)d.transform.position; int j0 = 0; float maxVis = 0f; string lines = ""; bool closedSeen = false; float closedAt = -1f; ' +
    'Tick = (tt) => { if (dui.IsOpen || (closedAt >= 0f && tt < closedAt + 0.3f)) maxVis = UnityEngine.Mathf.Max(maxVis, vis.localPosition.y); }; ' +
    'At(0f, () => TPv(np + new UnityEngine.Vector2(0f, -0.9f))); ' +
    'At(0.4f, () => { j0 = C("jump"); KeyQ(UnityEngine.InputSystem.Key.E, true); }); At(0.45f, () => KeyQ(UnityEngine.InputSystem.Key.E, false)); ' +
    'At(0.7f, () => lines += "open=" + dui.IsOpen + " line=" + dui.LineIndex); ' +
    'for (int i = 0; i < 8; i++) { float tt = 1.0f + i * 0.45f; At(tt, () => { if (dui.IsOpen) KeyQ(UnityEngine.InputSystem.Key.Space, true); }); At(tt + 0.05f, () => KeyQ(UnityEngine.InputSystem.Key.Space, false)); At(tt + 0.3f, () => { if (!closedSeen) { lines += " | Space-> open=" + dui.IsOpen + " line=" + dui.LineIndex + " jumps+" + (C("jump") - j0); if (!dui.IsOpen) { closedSeen = true; closedAt = tt + 0.3f; } } }); } ' +
    'At(5.0f, () => { int jd = C("jump") - j0; KeyQ(UnityEngine.InputSystem.Key.Space, true); Rec("dialogue: " + lines + " maxVisYWhileOpen=" + maxVis + " jumpsDuringDialogue=" + jd); }); At(5.05f, () => KeyQ(UnityEngine.InputSystem.Key.Space, false)); ' +
    'At(5.4f, () => { int after = C("jump") - j0; bool pass = closedSeen && maxVis == 0f && lines.Contains("open=True line=0") && after == 1 && !lines.Contains("jumps+1"); Rec((pass ? "PASS" : "FAIL") + " Space during dialogue never jumped; Space after close jumps+" + after); }); '
Drive '(e) dialogue' $E 7

# ---- (e2) inventory / travel menu open: LMB / RMB do nothing; Space confirms travel without jumping ----
$E2 = 'int s0 = 0, d0 = 0, j0 = 0; float sta0 = 0f; string r = ""; var mStep = typeof(TravelMenuUI).GetMethod("Step", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); ' +
    'At(0f, () => { TPv(new UnityEngine.Vector2(0f, -3f)); st.Fill(); }); ' +
    'At(0.6f, () => { inv.Open(); s0 = C("strike"); d0 = C("dodge"); sta0 = st.Current; }); ' +
    'At(0.8f, () => MQ(rb.position + Ctr + UnityEngine.Vector2.right * 3f, 1)); At(0.85f, () => MQ(rb.position + Ctr + UnityEngine.Vector2.right * 3f, 0)); At(0.95f, () => MQ(rb.position + Ctr + UnityEngine.Vector2.right * 3f, 2)); At(1.0f, () => MQ(rb.position + Ctr + UnityEngine.Vector2.right * 3f, 0)); ' +
    'At(1.2f, () => { r += "inventory open=" + inv.IsOpen + " strikes+" + (C("strike") - s0) + " dodges+" + (C("dodge") - d0) + " sta " + sta0 + "->" + st.Current + " striking=" + ps.IsStriking; inv.Close(); }); ' +
    'At(1.5f, () => { tm.OpenList(); s0 = C("strike"); d0 = C("dodge"); }); ' +
    'At(1.7f, () => MQ(rb.position + Ctr + UnityEngine.Vector2.right * 3f, 1)); At(1.75f, () => MQ(rb.position + Ctr + UnityEngine.Vector2.right * 3f, 0)); At(1.85f, () => MQ(rb.position + Ctr + UnityEngine.Vector2.right * 3f, 2)); At(1.9f, () => MQ(rb.position + Ctr + UnityEngine.Vector2.right * 3f, 0)); ' +
    'At(2.1f, () => { r += " | travel menu open=" + tm.IsOpen + " strikes+" + (C("strike") - s0) + " dodges+" + (C("dodge") - d0); for (int n = 0; n < 4 && tm.SelectedScene != "SakuraFalls"; n++) mStep.Invoke(tm, new object[] { 1 }); r += " selected=" + tm.SelectedScene; j0 = C("jump"); KeyQ(UnityEngine.InputSystem.Key.Space, true); }); At(2.15f, () => KeyQ(UnityEngine.InputSystem.Key.Space, false)); ' +
    'At(2.4f, () => { bool pass = r.Contains("inventory open=True strikes+0 dodges+0") && r.Contains("travel menu open=True strikes+0 dodges+0") && TravelService.IsTraveling && C("jump") == j0 && vis.localPosition.y == 0f; Rec((pass ? "PASS" : "FAIL") + " " + r + " | Space confirm: traveling=" + TravelService.IsTraveling + " jumps+" + (C("jump") - j0) + " visY=" + vis.localPosition.y); }); '
Drive '(e2) panels + travel' $E2 3
Arrive 'SakuraFalls'

# ---- (f) Sakura lake: ripples, reflection = body frame every frame, jump splashes, dash splash ----
$F = 'System.Func<float, float, UnityEngine.Vector2> W = (x, y) => SakuraLayout.PixelToWorld(new UnityEngine.Vector2(x, y)); var pool = WaterFxPool.Instance; var ww = p.GetComponent<WaterWalker>(); int frames = 0, bad = 0, mism = 0, maxRip = 0, rip0 = 0, prevDrop = 0, prevJ = 0, prevL = 0; float maxErr = 0f; string splash = ""; bool wasJ = false; ' +
    'Tick = (tt) => { var refl = p.transform.Find("Reflection"); if (refl != null && refl.gameObject.activeInHierarchy) { var cs = refl.GetComponentsInChildren<UnityEngine.SpriteRenderer>(true); frames++; if (cs.Length != 1) bad++; else { if (cs[0].sprite != body.sprite || cs[0].flipX != body.flipX) mism++; float e = UnityEngine.Mathf.Abs((cs[0].transform.position.y - p.transform.position.y) + vis.localPosition.y); if (e > maxErr) maxErr = e; } } maxRip = UnityEngine.Mathf.Max(maxRip, pool.ActiveRipples); int dr = pool.ActiveDroplets; if (pc.IsJumping && !wasJ) splash += " takeoff droplets " + prevDrop + "->" + dr + " onWater=" + ww.OnWater; if (C("land") > prevL) splash += " landing droplets " + prevDrop + "->" + dr + " onWater=" + ww.OnWater; wasJ = pc.IsJumping; prevL = C("land"); prevDrop = dr; }; ' +
    'At(0f, () => { TPv(W(520f, 520f)); rip0 = pool.ActiveRipples; prevL = C("land"); }); ' +
    'At(0.3f, () => SetMove(new UnityEngine.Vector2(1f, 0.15f).normalized * 0.9f)); ' +
    'At(1.6f, () => { Rec("moving on water: onWater=" + ww.OnWater + " ripples max=" + maxRip + " state=" + pa.CurrentState); SetMove(UnityEngine.Vector2.zero); }); ' +
    'At(1.8f, () => { ih.enabled = true; }); ' +
    'At(2.2f, () => KeyQ(UnityEngine.InputSystem.Key.Space, true)); At(2.25f, () => KeyQ(UnityEngine.InputSystem.Key.Space, false)); ' +
    'At(3.2f, () => { prevDrop = pool.ActiveDroplets; splash += " | dash: before=" + pool.ActiveDroplets; MQ(rb.position + Ctr + UnityEngine.Vector2.left * 3f, 2); }); At(3.25f, () => MQ(rb.position + Ctr + UnityEngine.Vector2.left * 3f, 0)); ' +
    'At(3.35f, () => splash += " after=" + pool.ActiveDroplets + " dodging=" + pc.IsDodging); ' +
    'At(4.2f, () => { bool pass = frames > 30 && bad == 0 && mism == 0 && maxErr < 0.02f && maxRip > rip0 && splash.Contains("takeoff") && splash.Contains("landing"); Rec((pass ? "PASS" : "FAIL") + " reflection frames=" + frames + " copiesNot1=" + bad + " spriteOrFlipMismatch=" + mism + " mirrorErrMax=" + maxErr.ToString("0.0000") + " ripples " + rip0 + "->max " + maxRip + splash); }); '
Drive '(f) sakura lake' $F 5
Code '(f) tp lake idle' ($P + 'var lw = SakuraLayout.PixelToWorld(new UnityEngine.Vector2(700f, 450f)); ' + (TP 'lw.x' 'lw.y') + 'return "ok";') | Out-Null
Start-Sleep -Milliseconds 2500
Code '(f) shot reflection' ($P + (CamShot 'player_sakura_reflection.jpg' 'p.transform.position.x' '(p.transform.position.y + 0.3f)' '2.2') + 'var refl = p.transform.Find("Reflection"); return "pos=" + p.transform.position + " reflCopies=" + refl.childCount + " reflSprite=" + refl.GetChild(0).GetComponent<UnityEngine.SpriteRenderer>().sprite.name + " body=" + body.sprite.name;') | Out-Null

# ---- travel to the arena by the M list ----
Code 'M -> arena' ($P + 'var mStep = typeof(TravelMenuUI).GetMethod("Step", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); bool o = tm.OpenList(); for (int n = 0; n < 4 && tm.SelectedScene != "BossArena"; n++) mStep.Invoke(tm, new object[] { 1 }); bool c = tm.SelectedScene == "BossArena" && tm.Confirm(); return "open=" + o + " confirm=" + c;') | Out-Null
Arrive 'BossArena'

# ---- (h1) LMB toward the cursor on an exposed boss weak point = 15 ----
$H1 = 'var boss = UnityEngine.Object.FindFirstObjectByType<BossController>(); var bh = boss.GetComponent<BossHealth>(); string dmg = ""; bh.OnDamaged += (a) => dmg += a.ToString("0.##") + ","; bool shotA = false; string info = ""; ' +
    'Tick = (tt) => { if (!shotA && pa.CurrentState == "Attack") { shotA = true; Shot("player_arena_attack_cursor"); } if (ph.Current <= 2 && !ph.IsDead) ph.Heal(5); }; ' +
    'At(0.2f, () => { TPv((UnityEngine.Vector2)boss.transform.position + new UnityEngine.Vector2(-2.2f, -0.3f)); fs.AddObservation(1f); }); ' +
    'At(0.3f, () => { WeakPoint wp = null; foreach (var w in boss.GetComponentsInChildren<WeakPoint>()) if (w.IsExposed) wp = w; info = "exposed=" + (wp != null); if (wp == null) return; UnityEngine.Vector2 wpos = wp.transform.position; TPv(wpos + new UnityEngine.Vector2(-1.8f, -0.8f)); ShapeFX.Spawn(SpriteLibrary.Instance.Ring, wpos, new UnityEngine.Color(1f, 0.9f, 0.2f, 1f), 0.5f, 0.5f, 0.8f, 40); MQ(wpos, 1); info += " cursorAt=" + wpos.ToString("F2") + " player=" + rb.position.ToString("F2"); }); ' +
    'At(0.35f, () => MQ(rb.position, 0)); ' +
    'At(1.2f, () => { bool pass = dmg.StartsWith("15"); Rec((pass ? "PASS" : "FAIL") + " boss " + info + " damage=" + dmg + " flipX=" + body.flipX); }); '
Drive '(h1) boss weak point' $H1 2
Convert-Shot 'player_arena_attack_cursor'

# ---- (h2) projectile still hits while airborne ----
$H2 = 'var boss = UnityEngine.Object.FindFirstObjectByType<BossController>(); int hp0 = 0; string hit = ""; int last = ph.Current; ' +
    'Tick = (tt) => { if (ph.Current < last) hit += " hpDrop " + last + "->" + ph.Current + " airborne=" + pc.IsAirborne + " h=" + pc.JumpHeightNow.ToString("0.00") + ";"; last = ph.Current; }; ' +
    'At(0f, () => { ph.Heal(5); last = ph.Current; TPv((UnityEngine.Vector2)boss.transform.position + new UnityEngine.Vector2(-5f, -2.5f)); }); ' +
    'At(0.4f, () => { fInv.SetValue(ph, 0f); hp0 = ph.Current; KeyQ(UnityEngine.InputSystem.Key.Space, true); }); At(0.44f, () => KeyQ(UnityEngine.InputSystem.Key.Space, false)); ' +
    'At(0.56f, () => { BossProjectile.Spawn(rb.position + new UnityEngine.Vector2(-0.8f, 0f), UnityEngine.Vector2.right, 10f); hit += " spawnedWhileAirborne=" + pc.IsAirborne + ";"; }); ' +
    'At(1.3f, () => { bool pass = hit.Contains("spawnedWhileAirborne=True") && hit.Contains("airborne=True"); Rec((pass ? "PASS" : "FAIL") + " projectile while airborne:" + hit); }); '
Drive '(h2) projectile airborne' $H2 2

# ---- (h3) live boss slam: jump timed from the telegraph -> no damage; next slam on the ground -> damage ----
$H3 = 'var boss = UnityEngine.Object.FindFirstObjectByType<BossController>(); var seen = new System.Collections.Generic.HashSet<int>(); AttackTelegraph cur = null; bool curJump = false, jumped = false; int slamN = 0, hpLast = ph.Current; ' +
    'Tick = (tt) => { if (!ph.IsDead && ph.Current <= 2) ph.Heal(5); foreach (var tele in UnityEngine.Object.FindObjectsByType<AttackTelegraph>(UnityEngine.FindObjectsSortMode.None)) { if (tele.name != "Telegraph_Circle" || seen.Contains(tele.GetInstanceID())) continue; seen.Add(tele.GetInstanceID()); float dB = UnityEngine.Vector2.Distance(tele.transform.position, boss.transform.position); if (dB > 0.8f || tele.TimeToHit < 0.45f) continue; slamN++; int n = slamN; bool jumpThis = n == 1; float r = tele.transform.Find("Area").localScale.x * 0.5f; UnityEngine.Vector2 c = tele.transform.position; TPv(c + new UnityEngine.Vector2(r * 0.55f, 0f)); cur = tele; curJump = jumpThis; jumped = false; tele.OnHit += () => { Rec("slam#" + n + " jumped=" + jumpThis + " airborneAtResolve=" + pc.IsAirborne + " h=" + pc.JumpHeightNow.ToString("0.00") + " hp " + hpLast + "->" + ph.Current + " dist=" + UnityEngine.Vector2.Distance(p.transform.position, c).ToString("0.00") + "/r" + r.ToString("0.00")); if (!jumpThis) stopNow = true; }; } if (cur != null && cur.TimeToHit <= 0.3f) fInv.SetValue(ph, 0f); if (cur != null && curJump && !jumped && cur.TimeToHit <= 0.25f) { jumped = true; Rec("TryJump=" + pc.TryJump() + " tth=" + cur.TimeToHit.ToString("0.00")); } hpLast = ph.Current; }; ' +
    'At(75f, () => Rec("timeout slams=" + slamN)); '
Drive '(h3) live slam' $H3 40

# ---- (h4) death pose, then R restart ----
$H4 = 'string r = ""; ' +
    'At(0.1f, () => { fInv.SetValue(ph, 0f); ph.TryDamage(10); }); ' +
    'At(0.6f, () => { r = "dead=" + ph.IsDead + " state=" + pa.CurrentState + " sprite=" + body.sprite.name + " animatorEnabled=" + body.GetComponent<UnityEngine.Animator>().enabled + " rotZ=" + vis.localEulerAngles.z.ToString("0") + " rootScale=" + p.transform.localScale + " gm=" + GameManager.Instance.State; Rec(r); }); ' +
    'At(1.5f, () => KeyQ(UnityEngine.InputSystem.Key.R, true)); At(1.55f, () => KeyQ(UnityEngine.InputSystem.Key.R, false)); At(3f, () => Rec("R not handled")); '
Drive '(h4) death' $H4 4
Start-Sleep -Seconds 3
Code '(h4) after R' ($P + 'return (!ph.IsDead && pa.CurrentState != "Dead" && vis.localEulerAngles.z == 0f && body.sprite.name != "Static_0" && GameManager.Instance.State == GameState.Playing ? "PASS" : "FAIL") + " restarted gm=" + GameManager.Instance.State + " " + S();') | Out-Null
ConsoleCheck 'end of session' | Out-Null
StopPlay
Code 'scene after stop' 'var s = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene(); return s.path + " dirty=" + s.isDirty + " playing=" + UnityEditor.EditorApplication.isPlaying;' | Out-Null
if (Test-Path e:/Demo/Assets/Screenshots) { Log 'Assets/Screenshots exists' | Out-Null } else { Log 'no Assets/Screenshots folder' | Out-Null }
Code 'restore input setting' 'UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.PointersAndKeyboardsRespectGameViewFocus; return "asset=" + UnityEditor.AssetDatabase.GetAssetPath(UnityEngine.InputSystem.InputSystem.settings) + " ed=" + UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode;' | Out-Null
Log 'END player play' | Out-Null
