# pvfx lightning effects of the ultimate form (village, script-driven R / RMB through the real bindings).
# -Run A: cast timeline (VFX3 impact frame, thunderclap + EMP ring start on the same frame, frames advancing, then inactive),
#   storm field + overcharge aura (fade in after the cast, looping, follow the player, fade out with the de-transform,
#   gone after the dissipate), EMP ring at the de-transform start, volt steps on dashes in the form (count, on the path,
#   rotation = dash direction), none on a dash outside the form. Screenshots: ult_tf_thunderclap_emp.jpg,
#   ult_form_storm.jpg, ult_dash_volt.jpg (1280x720 JPEG, temporary world-only camera).
# -Run C: Sakura Falls, a dash in the form on the lake (volt steps alongside the ripples). Screenshot ult_dash_volt_water.jpg.
# -Run B: 20 s soak in the form with a dash every 0.7 s (pool bounded), then travel mid-form (nothing left).
# Log: e:/Demo/Temp/mcp_log_ultimate.txt
param([ValidateSet('A', 'B', 'C')][string]$Run = 'A', [float]$FormSec = 4.0)
$src = Get-Content e:/Demo/.agents/tools/ultimate_play.ps1 -Raw
Invoke-Expression $src.Substring(0, $src.IndexOf("Log ('==== ultimate play run"))

Log ('==== lightning run ' + $Run + ' ' + (Get-Date -Format 's')) | Out-Null
Code 'reset counters' 'foreach (var k in new[] { "strike", "dodge", "jump", "land", "hooked", "uhooked", "retry", "lost", "refMana", "refNR", "cast", "cancel", "ended", "laf" }) UnityEditor.SessionState.EraseInt("pl_" + k); return "ok";' | Out-Null
McpCall 'manage_editor' @{ action = 'stop' } | Out-Null; Start-Sleep -Seconds 3
McpCall 'read_console' @{ action = 'clear' } | Out-Null
$scenePath = if ($Run -eq 'C') { 'Assets/Scenes/SakuraFalls.unity' } else { 'Assets/Scenes/Village.unity' }
if (-not (StartPlay $scenePath)) { Log ('PLAY FAILED ' + $scenePath) | Out-Null; return }
Start-Sleep -Seconds 3

# Shared C#: object lists, the per-frame watcher of the new effects, the volt-step checker.
$COMMON = 'var castS = fxr.Find("SummonStrike").GetComponent<SpriteFramePlayer>(); var clap = ufx.Thunderclap; var storm = ufx.StormField; var over = ufx.Overcharge; ' +
    'var emps = new System.Collections.Generic.List<SpriteFramePlayer>(); var volts = new System.Collections.Generic.List<SpriteFramePlayer>(); foreach (UnityEngine.Transform c in ufx.PoolRoot) { if (c.name.StartsWith("EmpRing_")) emps.Add(c.GetComponent<SpriteFramePlayer>()); if (c.name.StartsWith("VoltStep_")) volts.Add(c.GetComponent<SpriteFramePlayer>()); } ' +
    'float tc = -1f; System.Func<float> T = () => UnityEngine.Time.time - tc; System.Func<string> TS = () => T().ToString("0.000"); ' +
    'string lastU = "Idle"; int prevCastF = -9; bool prevClap = false, prevStorm = false, prevOver = false; int prevClapF = -9; string clapSeq = ""; var prevEmp = new bool[emps.Count]; var empSeq = new string[emps.Count]; var empPrevF = new int[emps.Count]; for (int i = 0; i < emps.Count; i++) { empSeq[i] = ""; empPrevF[i] = -9; } ' +
    'var stormFrames = new System.Collections.Generic.HashSet<int>(); var overFrames = new System.Collections.Generic.HashSet<int>(); int stormWraps = 0, overWraps = 0, stormPrevF = -1, overPrevF = -1; float stormFollowErr = 0f, overFollowErr = 0f; string alphaLog = ""; float nextAlphaAt = 0f; ' +
    'int maxPool = 0, maxVolt = 0, maxEmp = 0, prevVoltN = ufx.VoltSpawned; bool wasDodging = false; UnityEngine.Vector2 dashA = UnityEngine.Vector2.zero, prevPos = p.transform.position; var dashPts = new System.Collections.Generic.List<UnityEngine.Vector2>(); var dashRot = new System.Collections.Generic.List<float>(); string dashLog = ""; int dashN = 0; ' +
    'System.Func<int> ActiveVolts = () => { int n = 0; foreach (var v in volts) if (v.gameObject.activeSelf) n++; return n; }; System.Func<int> ActiveEmps = () => { int n = 0; foreach (var e in emps) if (e.gameObject.activeSelf) n++; return n; }; ' +
    'System.Func<UnityEngine.Vector2, UnityEngine.Vector2, UnityEngine.Vector2, float> DSeg = (q, a, b) => { var ab = b - a; float k = ab.sqrMagnitude < 1e-8f ? 0f : UnityEngine.Mathf.Clamp01(UnityEngine.Vector2.Dot(q - a, ab) / ab.sqrMagnitude); return (q - (a + ab * k)).magnitude; }; ' +
    # A dash ended: check the volt steps spawned during it against the path from the dash start to the dash end.
    'System.Action<UnityEngine.Vector2> DashDone = (dashB) => { dashN++; var dir = (dashB - dashA); float len = dir.magnitude; dir = len > 1e-4f ? dir / len : UnityEngine.Vector2.right; float expRot = UnityEngine.Mathf.Atan2(dir.y, dir.x) * UnityEngine.Mathf.Rad2Deg; float maxOff = 0f, maxRotErr = 0f; string pts = ""; foreach (var q in dashPts) { maxOff = UnityEngine.Mathf.Max(maxOff, DSeg(q - UnityEngine.Vector2.up * ufx.voltYOffset, dashA, dashB)); pts += ((q - dashA).magnitude).ToString("0.00") + ","; } foreach (var r in dashRot) maxRotErr = UnityEngine.Mathf.Max(maxRotErr, UnityEngine.Mathf.Abs(UnityEngine.Mathf.DeltaAngle(r, expRot))); int expN = 1 + UnityEngine.Mathf.FloorToInt(len / ufx.voltSpacing + 0.001f); dashLog += "dash" + dashN + "(" + ul.State + ") len=" + len.ToString("0.00") + " dir=" + dir.ToString("F2") + " volts=" + dashPts.Count + " (expected " + expN + "..." + (expN + 1) + ") distFromStart=" + pts + " maxOffPath=" + maxOff.ToString("0.000") + " expRotZ=" + expRot.ToString("0") + " maxRotErr=" + maxRotErr.ToString("0.0") + "; "; dashPts.Clear(); dashRot.Clear(); }; ' +
    'Tick = (tt) => { ' +
    '  maxPool = UnityEngine.Mathf.Max(maxPool, ufx.PoolRoot.childCount); maxVolt = UnityEngine.Mathf.Max(maxVolt, ActiveVolts()); maxEmp = UnityEngine.Mathf.Max(maxEmp, ActiveEmps()); ' +
    '  int nNew = ufx.VoltSpawned - prevVoltN; prevVoltN = ufx.VoltSpawned; for (int k = 0; k < nNew; k++) { var v = volts[((ufx.VoltSpawned - 1 - k) % volts.Count + volts.Count) % volts.Count]; dashPts.Add(v.transform.position); dashRot.Add(v.transform.eulerAngles.z); } ' +
    '  bool dg = pc.IsDodging; if (dg && !wasDodging) { dashA = prevPos; } if (!dg && wasDodging) DashDone(p.transform.position); wasDodging = dg; prevPos = p.transform.position; ' +
    '  if (tc < 0f) return; ' +
    '  if (ul.State.ToString() != lastU) { lastU = ul.State.ToString(); Rec(TS() + " ult>" + lastU + " stormOn=" + storm.gameObject.activeSelf + " overOn=" + over.gameObject.activeSelf + " empSpawned=" + ufx.EmpSpawned + (lastU == "Idle" ? " fxOn=" + AllOff() : "")); } ' +
    '  if (castS.gameObject.activeSelf && castS.CurrentFrame != prevCastF) { prevCastF = castS.CurrentFrame; if (!castS.Reversed && castS.CurrentFrame == ufx.castImpactFrame) Rec(TS() + " VFX3 impact frame " + castS.CurrentFrame + " (castImpactFrame) clapOn=" + clap.gameObject.activeSelf + " empActive=" + ActiveEmps()); } ' +
    '  bool cOn = clap.gameObject.activeSelf; if (cOn && !prevClap) Rec(TS() + " THUNDERCLAP start frame=" + clap.CurrentFrame + " local=" + clap.transform.localPosition.ToString("F2") + " order=" + clap.Renderer.sortingOrder + " (body " + body.sortingOrder + ") size=" + clap.Renderer.bounds.size.ToString("F2") + " mat=" + clap.Renderer.sharedMaterial.name + " empActive=" + ActiveEmps()); if (!cOn && prevClap) Rec(TS() + " THUNDERCLAP end frames=" + clapSeq); prevClap = cOn; if (cOn && clap.CurrentFrame != prevClapF) clapSeq += clap.CurrentFrame + ","; prevClapF = cOn ? clap.CurrentFrame : -9; ' +
    '  for (int i = 0; i < emps.Count; i++) { var e = emps[i]; bool on = e.gameObject.activeSelf; if (on && !prevEmp[i]) { empSeq[i] = ""; Rec(TS() + " EMP " + e.name + " start state=" + ul.State + " frame=" + e.CurrentFrame + " offFromFeet=" + ((UnityEngine.Vector2)e.transform.position - (UnityEngine.Vector2)p.transform.position).ToString("F2") + " order=" + e.Renderer.sortingOrder + " layer=" + e.Renderer.sortingLayerName + " size=" + e.Renderer.bounds.size.ToString("F2") + " clapOn=" + cOn); } if (!on && prevEmp[i]) Rec(TS() + " EMP " + e.name + " end frames=" + empSeq[i]); if (on && e.CurrentFrame != empPrevF[i]) empSeq[i] += e.CurrentFrame + ","; empPrevF[i] = on ? e.CurrentFrame : -9; prevEmp[i] = on; } ' +
    '  bool sOn = storm.gameObject.activeSelf, oOn = over.gameObject.activeSelf; if (sOn && !prevStorm) Rec(TS() + " STORM start state=" + ul.State + " alpha=" + storm.Renderer.color.a.ToString("0.00") + " order=" + storm.Renderer.sortingOrder + " local=" + storm.transform.localPosition.ToString("F2") + " width=" + storm.Renderer.bounds.size.x.ToString("0.00")); if (!sOn && prevStorm) Rec(TS() + " STORM off state=" + ul.State + " framesSeen=" + stormFrames.Count + " wraps=" + stormWraps); if (oOn && !prevOver) Rec(TS() + " OVERCHARGE start state=" + ul.State + " alpha=" + over.Renderer.color.a.ToString("0.00") + " order=" + over.Renderer.sortingOrder + " local=" + over.transform.localPosition.ToString("F2") + " width=" + over.Renderer.bounds.size.x.ToString("0.00")); if (!oOn && prevOver) Rec(TS() + " OVERCHARGE off state=" + ul.State + " framesSeen=" + overFrames.Count + " wraps=" + overWraps); prevStorm = sOn; prevOver = oOn; ' +
    '  if (sOn) { int f = storm.CurrentFrame; if (f < stormPrevF) stormWraps++; stormPrevF = f; stormFrames.Add(f); stormFollowErr = UnityEngine.Mathf.Max(stormFollowErr, ((UnityEngine.Vector2)storm.transform.position - ((UnityEngine.Vector2)p.transform.position + ufx.stormOffset)).magnitude); } ' +
    '  if (oOn) { int f = over.CurrentFrame; if (f < overPrevF) overWraps++; overPrevF = f; overFrames.Add(f); overFollowErr = UnityEngine.Mathf.Max(overFollowErr, ((UnityEngine.Vector2)over.transform.position - ((UnityEngine.Vector2)p.transform.position + ufx.overchargeOffset + UnityEngine.Vector2.up * pc.JumpHeightNow)).magnitude); } ' +
    '  if ((sOn || oOn) && T() >= nextAlphaAt) { nextAlphaAt = T() + 0.1f; alphaLog += T().ToString("0.0") + ":" + ul.State.ToString().Substring(0, 1) + storm.Renderer.color.a.ToString("0.00") + "/" + over.Renderer.color.a.ToString("0.00") + ","; } ' +
    '}; ' +
    'System.Action<UnityEngine.Vector2> Dash = (dir) => { st.Fill(); MQ(rb.position + Ctr + dir * 3f, 2); }; System.Action<UnityEngine.Vector2> DashUp = (dir) => MQ(rb.position + Ctr + dir * 3f, 0); ' +
    'UnityEngine.Vector2 home = new UnityEngine.Vector2(0f, -6f); ' +
    'System.Action Setup = () => { TPv(home); st.Fill(); foreach (var nw in UnityEngine.Object.FindObjectsByType<NPCWander>(UnityEngine.FindObjectsSortMode.None)) { nw.enabled = false; var np = nw.transform.position; if (np.y > -14f && np.y < 2f && np.x < 9f && np.x > -9f) nw.transform.position = np + new UnityEngine.Vector3(30f, 0f, 0f); } }; '

$SHOT = { param($f, $dy, $size) (CamShot $f 'p.transform.position.x' ('(p.transform.position.y + ' + $dy + 'f)') $size) }

if ($Run -eq 'A') {
    $F = [string]$FormSec
    $A = $COMMON +
        'At(0f, () => { Setup(); ul.formDuration = ' + $F + 'f; Rec("setup poolChildren=" + ufx.PoolRoot.childCount + " PoolSize=" + ufx.PoolSize + " emps=" + emps.Count + " volts=" + volts.Count + " castImpactFrame=" + ufx.castImpactFrame + " castStrikeFps=" + ufx.castStrikeFps + " burstAt=" + ufx.burstAt + " clapFrames=" + ufx.vfx.thunderclap.Length + " empFrames=" + ufx.vfx.empRing.Length + " stormFrames=" + ufx.vfx.stormField.Length + " voltFrames=" + ufx.vfx.voltStep.Length + " overFrames=" + ufx.vfx.overcharge.Length + " fps=" + LightningVfxSet.Fps(ufx.vfx.stormFieldMs).ToString("0.00") + "/" + LightningVfxSet.Fps(ufx.vfx.overchargeMs).ToString("0.00") + " glowAlpha=" + ufx.ringGlowAlpha); }); ' +
        # dash outside the form first: no volt steps
        'At(0.3f, () => Dash(UnityEngine.Vector2.right)); At(0.35f, () => DashUp(UnityEngine.Vector2.right)); ' +
        'At(0.9f, () => { bool pass = C("dodge") >= 1 && ufx.VoltSpawned == 0 && ActiveVolts() == 0; Rec((pass ? "PASS" : "FAIL") + " dash outside the form: dodges=" + C("dodge") + " voltSpawned=" + ufx.VoltSpawned + " " + dashLog); dashLog = ""; TPv(home); }); ' +
        # transform
        'At(1.2f, () => { mn.Add(100f); tc = UnityEngine.Time.time; KeyQ(UnityEngine.InputSystem.Key.R, true); Rec("0.000 R pressed state=" + ul.State); }); At(1.25f, () => KeyQ(UnityEngine.InputSystem.Key.R, false)); ' +
        'At(1.2f + 0.36f, () => { ' + (& $SHOT 'ult_tf_thunderclap_emp.jpg' '0.4' '2.6') + ' Rec(TS() + " shot ult_tf_thunderclap_emp.jpg clapF=" + clap.CurrentFrame + " empActive=" + ActiveEmps()); }); ' +
        'At(1.2f + 0.95f, () => { bool pass = ul.State == UltimateState.Active && storm.gameObject.activeSelf && over.gameObject.activeSelf && storm.IsPlaying && over.IsPlaying; Rec((pass ? "PASS" : "FAIL") + " loops on after the cast: storm=" + storm.gameObject.activeSelf + " over=" + over.gameObject.activeSelf + " stormAlpha=" + storm.Renderer.color.a.ToString("0.00") + " overAlpha=" + over.Renderer.color.a.ToString("0.00")); }); ' +
        'At(1.2f + 1.6f, () => { Rec(TS() + " standing: storm bounds y " + (storm.Renderer.bounds.min.y - p.transform.position.y).ToString("0.00") + ".." + (storm.Renderer.bounds.max.y - p.transform.position.y).ToString("0.00") + " w=" + storm.Renderer.bounds.size.x.ToString("0.00") + " alpha=" + storm.Renderer.color.a.ToString("0.00") + " order=" + storm.Renderer.sortingOrder + "; over bounds y " + (over.Renderer.bounds.min.y - p.transform.position.y).ToString("0.00") + ".." + (over.Renderer.bounds.max.y - p.transform.position.y).ToString("0.00") + " w=" + over.Renderer.bounds.size.x.ToString("0.00") + " alpha=" + over.Renderer.color.a.ToString("0.00") + " order=" + over.Renderer.sortingOrder + "; ring order=" + ufx.ringOrder + " glow order=" + ufx.ringGlowOrder + " glowAlpha=" + (ufx.RingGlow != null ? ufx.RingGlow.color.a.ToString("0.00") : "-") + " body=" + body.sortingOrder + " sameGroup=" + (storm.Renderer.GetComponentInParent<UnityEngine.Rendering.SortingGroup>() == p.GetComponent<UnityEngine.Rendering.SortingGroup>())); ' + (& $SHOT 'ult_form_storm.jpg' '0.7' '2.6') + ' Rec(TS() + " shot ult_form_storm.jpg"); }); ' +
        # follows the player: walk right 0.6 s
        'At(1.2f + 1.8f, () => { stormFollowErr = 0f; overFollowErr = 0f; SetMove(UnityEngine.Vector2.right); }); At(1.2f + 2.4f, () => { SetMove(UnityEngine.Vector2.zero); ih.enabled = true; Rec(((stormFollowErr < 0.01f && overFollowErr < 0.01f) ? "PASS" : "FAIL") + " loops follow the player while walking: maxErr storm=" + stormFollowErr.ToString("0.0000") + " over=" + overFollowErr.ToString("0.0000") + " pos=" + p.transform.position.ToString("F2")); }); ' +
        # dashes in the form: right (shot mid-dash), then up, then left
        'At(1.2f + 2.5f, () => TPv(home)); At(1.2f + 2.6f, () => { dashLog = ""; Dash(UnityEngine.Vector2.right); }); At(1.2f + 2.65f, () => DashUp(UnityEngine.Vector2.right)); ' +
        'At(1.2f + 2.6f + 0.17f, () => { ' + (& $SHOT 'ult_dash_volt.jpg' '0.4' '2.6') + ' Rec(TS() + " shot ult_dash_volt.jpg activeVolts=" + ActiveVolts() + " dodging=" + pc.IsDodging); }); ' +
        'At(1.2f + 3.3f, () => TPv(home)); At(1.2f + 3.4f, () => Dash(UnityEngine.Vector2.up)); At(1.2f + 3.45f, () => DashUp(UnityEngine.Vector2.up)); ' +
        'At(1.2f + 4.1f, () => TPv(home + new UnityEngine.Vector2(2f, 0f))); At(1.2f + 4.2f, () => Dash(UnityEngine.Vector2.left)); At(1.2f + 4.25f, () => DashUp(UnityEngine.Vector2.left)); ' +
        'At(1.2f + 4.7f, () => { Rec("in-form dashes: " + dashLog + " voltSpawned=" + ufx.VoltSpawned + " activeNow=" + ActiveVolts() + " order=" + volts[0].Renderer.sortingOrder + " layer=" + volts[0].Renderer.sortingLayerName + " width=" + volts[0].Renderer.bounds.size.ToString("F2")); }); ' +
        # de-transform + after
        'At(1.2f + 0.75f + ' + $F + 'f + 0.25f, () => Rec(TS() + " mid de-transform: storm alpha=" + storm.Renderer.color.a.ToString("0.00") + " over alpha=" + over.Renderer.color.a.ToString("0.00") + " empActive=" + ActiveEmps())); ' +
        'At(1.2f + 0.75f + ' + $F + 'f + 1.3f, () => { bool pass = ul.State == UltimateState.Idle && AllOff() == "none" && !storm.gameObject.activeSelf && !over.gameObject.activeSelf && !clap.gameObject.activeSelf && ActiveEmps() == 0 && ActiveVolts() == 0 && ufx.EmpSpawned == 2 && stormWraps >= 1 && overWraps >= 1 && ufx.PoolRoot.childCount == ufx.PoolSize; Rec((pass ? "PASS" : "FAIL") + " after the dissipate: fxOn=" + AllOff() + " empSpawned=" + ufx.EmpSpawned + " stormFramesSeen=" + stormFrames.Count + "/" + ufx.vfx.stormField.Length + " wraps=" + stormWraps + " overFramesSeen=" + overFrames.Count + "/" + ufx.vfx.overcharge.Length + " wraps=" + overWraps + " poolChildren=" + ufx.PoolRoot.childCount + " (PoolSize " + ufx.PoolSize + ") maxActive volt=" + maxVolt + " emp=" + maxEmp + " " + U()); Rec("alpha storm/over by time: " + alphaLog); dashLog = ""; TPv(home); }); ' +
        'At(1.2f + 0.75f + ' + $F + 'f + 1.5f, () => Dash(UnityEngine.Vector2.right)); At(1.2f + 0.75f + ' + $F + 'f + 1.55f, () => DashUp(UnityEngine.Vector2.right)); ' +
        'At(1.2f + 0.75f + ' + $F + 'f + 2.1f, () => { int before = ufx.VoltSpawned; Rec(((ActiveVolts() == 0 && dashLog.Contains("volts=0")) ? "PASS" : "FAIL") + " dash after the form: " + dashLog + " voltSpawned total=" + ufx.VoltSpawned); }); '
    DriveU 'lightning A' $A ([int]($FormSec + 6))
    ConsoleCheck 'lightning A' | Out-Null
}
elseif ($Run -eq 'C') {
    $Cs = $COMMON + 'System.Func<float, float, UnityEngine.Vector2> W = (x, y) => SakuraLayout.PixelToWorld(new UnityEngine.Vector2(x, y)); var wpool = WaterFxPool.Instance; var ww = p.GetComponent<WaterWalker>(); ' +
        'At(0f, () => { TPv(W(520f, 520f)); st.Fill(); ul.formDuration = 3f; }); ' +
        'At(0.4f, () => { mn.Add(100f); tc = UnityEngine.Time.time; KeyQ(UnityEngine.InputSystem.Key.R, true); }); At(0.45f, () => KeyQ(UnityEngine.InputSystem.Key.R, false)); ' +
        'At(1.6f, () => { dashLog = ""; Rec("on the lake: onWater=" + ww.OnWater + " state=" + ul.State + " storm=" + storm.gameObject.activeSelf); Dash(UnityEngine.Vector2.right); }); At(1.65f, () => DashUp(UnityEngine.Vector2.right)); ' +
        'At(1.77f, () => { ' + (& $SHOT 'ult_dash_volt_water.jpg' '0.4' '2.6') + ' Rec(TS() + " shot ult_dash_volt_water.jpg activeVolts=" + ActiveVolts() + " ripples=" + wpool.ActiveRipples + " onWater=" + ww.OnWater); }); ' +
        'At(2.3f, () => { bool pass = dashLog.Contains("volts=") && !dashLog.Contains("volts=0") && ww.OnWater && ufx.VoltSpawned >= 4; Rec((pass ? "PASS" : "FAIL") + " dash on the lake in the form: " + dashLog + " voltSpawned=" + ufx.VoltSpawned + " onWater=" + ww.OnWater + " ripplesActive=" + wpool.ActiveRipples); }); ' +
        'At(5.4f, () => { bool pass = ul.State == UltimateState.Idle && AllOff() == "none" && ufx.PoolRoot.childCount == ufx.PoolSize; Rec((pass ? "PASS" : "FAIL") + " sakura after the form: fxOn=" + AllOff() + " poolChildren=" + ufx.PoolRoot.childCount + " " + U()); }); '
    DriveU 'lightning C' $Cs 8
    ConsoleCheck 'lightning C' | Out-Null
}
else {
    $B = $COMMON + 'System.Action<string> Go = (scene) => { var mStep = typeof(TravelMenuUI).GetMethod("Step", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); tm.OpenList(); for (int k = 0; k < 4 && tm.SelectedScene != scene; k++) mStep.Invoke(tm, new object[] { 1 }); bool cf = tm.SelectedScene == scene && tm.Confirm(); Rec("travel to " + scene + " confirm=" + cf + " state=" + ul.State); }; ' +
        'At(0f, () => { Setup(); ul.formDuration = 30f; mn.Add(100f); tc = UnityEngine.Time.time; KeyQ(UnityEngine.InputSystem.Key.R, true); }); At(0.05f, () => KeyQ(UnityEngine.InputSystem.Key.R, false)); '
    # 20 s of dashes alternating right / left every 0.7 s (cooldown 0.45 + 0.18 dash), from 1.0 s to 21 s.
    for ($i = 0; $i -lt 28; $i++) {
        $t = 1.0 + 0.7 * $i; $d = if ($i % 2 -eq 0) { 'right' } else { 'left' }
        $B += ('At(' + $t.ToString([Globalization.CultureInfo]::InvariantCulture) + 'f, () => Dash(UnityEngine.Vector2.' + $d + ')); At(' + ($t + 0.05).ToString([Globalization.CultureInfo]::InvariantCulture) + 'f, () => DashUp(UnityEngine.Vector2.' + $d + ')); ')
    }
    $B += 'At(21.0f, () => { bool pass = maxPool == ufx.PoolSize && ufx.PoolRoot.childCount == ufx.PoolSize && maxVolt <= ufx.voltPool && ul.State == UltimateState.Active && storm.gameObject.activeSelf && over.gameObject.activeSelf; Rec((pass ? "PASS" : "FAIL") + " 20 s soak in the form: dashes=" + dashN + " voltSpawned=" + ufx.VoltSpawned + " poolChildren max=" + maxPool + " (PoolSize " + ufx.PoolSize + ") maxActive volt=" + maxVolt + "/" + ufx.voltPool + " emp=" + maxEmp + "/" + ufx.empPool + " stormWraps=" + stormWraps + " overWraps=" + overWraps + " state=" + ul.State); Rec("soak dashes (first 3): " + (dashLog.Length > 900 ? dashLog.Substring(0, 900) : dashLog)); }); ' +
        'At(21.3f, () => { Dash(UnityEngine.Vector2.right); }); At(21.35f, () => DashUp(UnityEngine.Vector2.right)); ' +
        'At(21.42f, () => { Rec("mid-form, mid-dash: on=" + AllOff() + " state=" + ul.State); Go("SakuraFalls"); }); At(21.6f, () => Rec("during fade: state=" + ul.State + " on=" + AllOff() + " cancelled=" + C("cancel"))); '
    DriveU 'lightning B' $B 24
    Arrive 'SakuraFalls'
    UC 'sakura after mid-form travel' ('bool pass = Pools() == 1 && AllOff() == "none" && ul.State == UltimateState.Idle && pc.buffSpeedMultiplier == 1f && !mn.RegenPaused && ufx.PoolRoot.childCount == ufx.PoolSize && !ufx.StormField.gameObject.activeSelf && !ufx.Overcharge.gameObject.activeSelf; return (pass ? "PASS" : "FAIL") + " after travel mid-form: pools=" + Pools() + " fxOn=" + AllOff() + " poolChildren=" + ufx.PoolRoot.childCount + " " + U();')
    ConsoleCheck 'lightning B' | Out-Null
}
StopPlay
Code 'restore input setting' 'UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.PointersAndKeyboardsRespectGameViewFocus; return "ed=" + UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode;' | Out-Null
Log ('END lightning ' + $Run) | Out-Null
