# Electrified paralysis (ultimate form strikes paralyse the boss / the dojo dummy). Script-driven play-mode checks.
# -Run A (arena, real PlayerStrike hits): strike during a telegraph in the form -> paralysed 1.2 s: state + telegraph TimeToHit
#   hold, position holds, no new projectiles, animator speed 0, tint pulsing, EMP field under the feet for the whole stun then
#   fading out; resumes the same state; re-hit during the stun does not extend it; hit during the 2.5 s immunity = damage, no
#   paralysis; after the immunity it paralyses again; outside the form never. Screenshot para_boss.jpg.
# -Run B (arena, direct TryParalyze at chosen moments): charge halts (position) and resumes, burst telegraph -> no projectile
#   during the stun, phase 2 ends the stun (EMP fades, refused during the transition), admin freeze + paralysis stack,
#   death clears it, 20 s soak (pool bounded).
# -Run C (village dojo): dummy paralysed by a strike in the form (tint, EMP field, sparks, label), not outside it. Screenshot para_dummy.jpg.
# Log: e:/Demo/Temp/mcp_log_para.txt
param([ValidateSet('A', 'B', 'C')][string]$Run = 'A')
$src = Get-Content e:/Demo/.agents/tools/ultimate_play.ps1 -Raw
Invoke-Expression $src.Substring(0, $src.IndexOf("Log ('==== ultimate play run"))
$L = 'e:/Demo/Temp/mcp_log_para.txt'

Log ('==== paralysis run ' + $Run + ' ' + (Get-Date -Format 's')) | Out-Null
Code 'reset counters' 'foreach (var k in new[] { "strike", "dodge", "jump", "land", "hooked", "uhooked", "retry", "lost", "refMana", "refNR", "cast", "cancel", "ended", "laf" }) UnityEditor.SessionState.EraseInt("pl_" + k); return "ok";' | Out-Null
McpCall 'manage_editor' @{ action = 'stop' } | Out-Null; Start-Sleep -Seconds 3
McpCall 'read_console' @{ action = 'clear' } | Out-Null
$scenePath = if ($Run -eq 'C') { 'Assets/Scenes/Village.unity' } else { 'Assets/Scenes/BossArena.unity' }
if (-not (StartPlay $scenePath)) { Log ('PLAY FAILED ' + $scenePath) | Out-Null; return }
Start-Sleep -Seconds 2

$INV = 'fInv.SetValue(ph, 1e9f); ih.enabled = false; '
# Boss prelude: references, telegraph / projectile helpers, a per-frame stun recorder.
$BOSS = 'var boss = UnityEngine.Object.FindFirstObjectByType<BossController>(); var bh = boss.health; var para = boss.GetComponent<Paralyzable>(); var brb = boss.GetComponent<UnityEngine.Rigidbody2D>(); var ban = boss.animator; var bsr = boss.bodyRenderer; ' +
    'System.Func<AttackTelegraph> Tele = () => { var a = UnityEngine.Object.FindObjectsByType<AttackTelegraph>(UnityEngine.FindObjectsSortMode.None); return a.Length > 0 ? a[0] : null; }; ' +
    'System.Func<int> Proj = () => UnityEngine.Object.FindObjectsByType<BossProjectile>(UnityEngine.FindObjectsSortMode.None).Length; ' +
    'var projIds = new System.Collections.Generic.HashSet<int>(); System.Action SnapProj = () => { projIds.Clear(); foreach (var q in UnityEngine.Object.FindObjectsByType<BossProjectile>(UnityEngine.FindObjectsSortMode.None)) projIds.Add(q.GetInstanceID()); }; System.Func<int> NewProj = () => { int n = 0; foreach (var q in UnityEngine.Object.FindObjectsByType<BossProjectile>(UnityEngine.FindObjectsSortMode.None)) if (!projIds.Contains(q.GetInstanceID())) n++; return n; }; ' +
    'System.Func<float> Flash = () => bsr.material.GetFloat("_FlashAmount"); System.Func<UnityEngine.Color> FlashC = () => bsr.material.GetColor("_FlashColor"); ' +
    'System.Func<string> B = () => "boss=" + boss.State + " hp=" + bh.Current.ToString("0.000") + " pos=" + brb.position.ToString("F3") + " para=" + para.IsParalyzed + " rem=" + para.Remaining.ToString("0.00") + " immune=" + para.ImmuneRemaining.ToString("0.00") + " count=" + para.ParalyzeCount + " refused=" + para.RefusedCount + " anim=" + (ban != null ? ban.speed.ToString("0.0") : "-") + " field=" + (para.Field != null && para.Field.gameObject.activeSelf) + "/" + para.FieldFrame; ' +
    'System.Func<string> FieldInfo = () => { var f = para.Field; return "fieldOffFeet=" + ((UnityEngine.Vector2)f.transform.position - brb.position).ToString("F2") + " size=" + f.bounds.size.ToString("F2") + " order=" + f.sortingOrder + " layer=" + f.sortingLayerName + " bossOrder=" + bsr.sortingOrder + " inGroup=" + (f.GetComponentInParent<UnityEngine.Rendering.SortingGroup>() != null); }; ' +
    'System.Func<bool> StrikeBoss = () => { var bp = brb.position; TPv(bp + new UnityEngine.Vector2(-2.6f, 0.25f)); return ps.TryStrikeToward(UnityEngine.Vector2.right); }; ' +
    # stun recorder: call Watch() every frame; it accumulates the deviations while paralysed
    'bool wOn = false; float wStart = 0f, wTth = 0f, wTthDev = 0f, wPosDev = 0f, wAnimMax = 0f, wTintMin = 9f, wTintMax = 0f, wEndPlanned = 0f, wEndDev = 0f, wDur = 0f; int wFieldOffFrames = 0, wFrames = 0, wNewProj = 0, wStateChanges = 0; string wState = ""; UnityEngine.Vector2 wPos = UnityEngine.Vector2.zero; AttackTelegraph wTele = null; var wFieldFrames = new System.Collections.Generic.List<int>(); ' +
    'System.Action WatchStart = () => { wOn = true; wStart = UnityEngine.Time.time - (para.duration - para.Remaining); wTele = Tele(); wTth = wTele != null ? wTele.TimeToHit + UnityEngine.Time.deltaTime : -1f; wTthDev = 0f; wPosDev = 0f; wAnimMax = 0f; wTintMin = 9f; wTintMax = 0f; wEndPlanned = UnityEngine.Time.time + para.Remaining; wEndDev = 0f; wFieldOffFrames = 0; wFrames = 0; wNewProj = 0; wStateChanges = 0; wState = boss.State.ToString(); wPos = brb.position; wFieldFrames.Clear(); SnapProj(); }; ' +
    'System.Action Watch = () => { if (!wOn) return; if (!para.IsParalyzed) { wOn = false; wDur = UnityEngine.Time.time - wStart; return; } wFrames++; if (wTele != null && wTele) wTthDev = UnityEngine.Mathf.Max(wTthDev, UnityEngine.Mathf.Abs(wTele.TimeToHit + UnityEngine.Time.deltaTime - wTth)); wPosDev = UnityEngine.Mathf.Max(wPosDev, (brb.position - wPos).magnitude); if (ban != null) wAnimMax = UnityEngine.Mathf.Max(wAnimMax, ban.speed); float fl = Flash(); if (fl < 0.99f) { wTintMin = UnityEngine.Mathf.Min(wTintMin, fl); wTintMax = UnityEngine.Mathf.Max(wTintMax, fl); } if (!para.Field.gameObject.activeSelf) wFieldOffFrames++; if (wFieldFrames.Count == 0 || wFieldFrames[wFieldFrames.Count - 1] != para.FieldFrame) wFieldFrames.Add(para.FieldFrame); wNewProj = UnityEngine.Mathf.Max(wNewProj, NewProj()); if (boss.State.ToString() != wState) wStateChanges++; wEndDev = UnityEngine.Mathf.Max(wEndDev, UnityEngine.Mathf.Abs(UnityEngine.Time.time + para.Remaining - wEndPlanned)); }; ' +
    'System.Func<string> WatchRep = () => "dur=" + wDur.ToString("0.000") + " frames=" + wFrames + " state=" + wState + " stateChanges=" + wStateChanges + " tth0=" + wTth.ToString("0.000") + " tthMaxDev=" + wTthDev.ToString("0.0000") + " posMaxDev=" + wPosDev.ToString("0.0000") + " animMax=" + wAnimMax.ToString("0.0") + " tint=" + wTintMin.ToString("0.00") + ".." + wTintMax.ToString("0.00") + " fieldOffFrames=" + wFieldOffFrames + " fieldFrames=" + string.Join(",", wFieldFrames.ConvertAll(x => x.ToString()).ToArray()) + " newProj=" + wNewProj + " endDev=" + wEndDev.ToString("0.000"); '

$SHOTB = { param($f) (CamShot $f 'brb.position.x' '(brb.position.y + 0.6f)' '3.2') }

if ($Run -eq 'A') {
    $A = $INV + $BOSS +
        'int stage = 0; float sAt = 0f, endAt = -1f, hpA = 0f; int cntA = 0, refA = 0; bool rehit = false, shot = false, bolt = false, fieldTailSeen = false; float tthAfter = -1f; string after = ""; ' +
        'At(0f, () => { ul.formDuration = 40f; mn.Add(100f); bool ok = ul.TryActivate(); Rec("setup form=" + ok + " gm=" + (GameManager.Instance != null ? GameManager.Instance.State.ToString() : "-") + " duration=" + para.duration + " immunity=" + para.immunity + " PoolSize=" + para.PoolSize + " " + B()); }); ' +
        'At(1.2f, () => { Rec("form " + ul.State + " dmg=" + ps.damageMultiplier); stage = 1; }); ' +
        'Tick = (tt) => { Watch(); float now = UnityEngine.Time.time; ' +
        '  if (stage == 1 && boss.State == BossState.Telegraph && !para.IsParalyzed && !para.IsImmune && Tele() != null && Tele().TimeToHit > 0.45f && !ps.IsStriking) { hpA = bh.Current; bool ok = StrikeBoss(); if (ok) Rec("strike in a telegraph ok=" + ok + " tth=" + Tele().TimeToHit.ToString("0.000") + " " + B()); if (ok) { stage = 2; sAt = now; } } ' +
        '  else if (stage == 2 && para.IsParalyzed) { WatchStart(); stage = 3; Rec("PARALYSED after " + (now - sAt).ToString("0.000") + " s " + B() + " hpDelta=" + (hpA - bh.Current).ToString("0.000") + " " + FieldInfo() + " light=" + para.StunLight.gameObject.activeSelf + " sparks=" + para.transform.Find("ParalysisFX").childCount); } ' +
        '  else if (stage == 2 && now - sAt > 0.6f) { Rec("FAIL no paralysis 0.6 s after the strike " + B()); stage = 1; } ' +
        '  if (stage == 3) { ' +
        '    if (!shot && now - wStart >= 0.45f) { shot = true; ' + (& $SHOTB 'para_boss.jpg') + ' Rec("shot para_boss.jpg " + B()); } ' +
        '    if (!rehit && now - wStart >= 0.7f) { rehit = true; cntA = para.ParalyzeCount; refA = para.RefusedCount; float h0 = bh.Current; bool ok = StrikeBoss(); Rec("re-hit during the stun ok=" + ok + " " + B()); } ' +
        '    if (!para.IsParalyzed) { endAt = now; stage = 4; Rec(((wDur > 1.18f && wDur < 1.26f && wStateChanges == 0 && wTthDev < 0.001f && wPosDev < 0.001f && wAnimMax == 0f && wTintMin >= 0.19f && wTintMax <= 0.41f && wTintMax - wTintMin > 0.1f && wFieldOffFrames == 0 && wNewProj == 0 && wEndDev < 0.02f && para.ParalyzeCount == cntA && para.RefusedCount > refA) ? "PASS" : "FAIL") + " stun: " + WatchRep() + " reHitRefused=" + (para.RefusedCount - refA) + " countAfterReHit=" + para.ParalyzeCount); } } ' +
        '  if (stage == 4) { ' +
        '    if (para.Field.gameObject.activeSelf && para.FieldFrame > para.fieldHoldEnd) fieldTailSeen = true; ' +
        '    if (tthAfter < 0f && now - endAt >= 0.1f) { var te = Tele(); tthAfter = te != null ? te.TimeToHit : -2f; after = boss.State.ToString(); Rec("0.1 s after the stun: state=" + after + " (was " + wState + ") tth=" + tthAfter.ToString("0.000") + " (held " + wTth.ToString("0.000") + ") anim=" + (ban != null ? ban.speed.ToString("0.0") : "-") + " flash=" + Flash().ToString("0.00") + " flashColor=" + FlashC().ToString() + " " + B()); } ' +
        '    if (now - endAt >= 0.6f && stage == 4) { stage = 5; Rec(((after == wState && !para.Field.gameObject.activeSelf && fieldTailSeen && !para.StunLight.gameObject.activeSelf && Flash() < 0.99f && (Flash() == 0f || Flash() == 1f)) ? "PASS" : "FAIL") + " resumed same state, field faded out (tail seen=" + fieldTailSeen + ") and gone, light off, tint cleared: " + B()); stage = 45; } } ' +
        '  if (stage == 45 && !ps.IsStriking) { hpA = bh.Current; cntA = para.ParalyzeCount; refA = para.RefusedCount; if (StrikeBoss()) { sAt = now; stage = 5; Rec("strike during the immunity immuneLeft=" + para.ImmuneRemaining.ToString("0.00")); } } ' +
        '  if (stage == 5) foreach (UnityEngine.Transform c in ufx.PoolRoot) if (c.name.StartsWith("HitBolt_") && c.gameObject.activeSelf) bolt = true; ' +
        '  if (stage == 5 && now - sAt >= 0.45f) { stage = 6; Rec(((para.ParalyzeCount == cntA && para.RefusedCount > refA && bh.Current < hpA && bolt && !para.Field.gameObject.activeSelf) ? "PASS" : "FAIL") + " hit during the immunity: damage=" + (hpA - bh.Current).ToString("0.000") + " paralysed=" + (para.ParalyzeCount - cntA) + " refused=" + (para.RefusedCount - refA) + " hitBoltActive=" + bolt + " field=" + para.Field.gameObject.activeSelf); } ' +
        '  if (stage == 6 && now - endAt >= 2.6f && boss.State != BossState.PhaseTransition && !ps.IsStriking) { cntA = para.ParalyzeCount; if (StrikeBoss()) { sAt = now; stage = 7; Rec("strike after the immunity " + B()); } } ' +
        '  if (stage == 7 && now - sAt >= 0.4f) { stage = 8; Rec(((para.ParalyzeCount == cntA + 1) ? "PASS" : "FAIL") + " paralyses again after the 2.5 s immunity: " + B()); } ' +
        '  if (stage == 8 && !para.IsParalyzed) { stage = 9; ul.Cancel(); para.Clear(); sAt = now; Rec("form cancelled: " + ul.State + " dmg=" + ps.damageMultiplier); } ' +
        '  if (stage == 9 && now - sAt >= 0.7f && !ps.IsStriking) { hpA = bh.Current; cntA = para.ParalyzeCount; if (StrikeBoss()) { stage = 10; sAt = now; } } ' +
        '  if (stage == 10 && now - sAt >= 0.5f) { stage = 11; Rec(((para.ParalyzeCount == cntA && bh.Current < hpA && !para.IsParalyzed && !para.Field.gameObject.activeSelf) ? "PASS" : "FAIL") + " strike outside the form: damage=" + (hpA - bh.Current).ToString("0.000") + " paralysed=" + (para.ParalyzeCount - cntA) + " " + B()); stopNow = true; } ' +
        '}; ' +
        'At(30f, () => Rec("TIMEOUT stage=" + stage + " " + B())); '
    DriveU 'para A' $A 16
    ConsoleCheck 'para A' | Out-Null
}
elseif ($Run -eq 'B') {
    $Bs = $INV + $BOSS +
        'int stage = 0; float sAt = 0f; float bestDist = 0f; int maxChildren = 0, rootFields = 0, soakCount = 0; UnityEngine.Vector2 pp0 = UnityEngine.Vector2.zero; string chargeLog = ""; ' +
        'System.Func<int> Fields = () => { int n = 0; foreach (var g in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (g.name.StartsWith("ParalysisField_")) n++; return n; }; ' +
        'At(0f, () => { ul.formDuration = 60f; mn.Add(100f); ul.TryActivate(); TPv(brb.position + new UnityEngine.Vector2(0f, -5f)); Rec("setup " + B()); }); ' +
        'At(1.0f, () => { stage = 1; sAt = UnityEngine.Time.time; }); ' +
        'Tick = (tt) => { Watch(); float now = UnityEngine.Time.time; ' +
        # 1: charge in flight -> paralyse directly; position must hold; then the dash resumes
        '  if (stage == 1 && boss.State == BossState.Execute && brb.linearVelocity.magnitude > 5f) { para.Clear(); pp0 = brb.position; bool ok = para.TryParalyze(); WatchStart(); stage = 2; sAt = now; chargeLog = "charge paralysed ok=" + ok + " v=" + brb.linearVelocity.magnitude.ToString("0.0") + " pos=" + pp0.ToString("F3"); } ' +
        '  else if (stage == 1 && now - sAt > 40f) { Rec("FAIL no charge seen"); stage = 3; sAt = now; } ' +
        '  if (stage == 2 && !para.IsParalyzed && !wOn) { float moved = (brb.position - pp0).magnitude; Rec(((wPosDev < 0.001f && wStateChanges == 0 && wAnimMax == 0f) ? "PASS" : "FAIL") + " " + chargeLog + " | " + WatchRep()); stage = 21; sAt = now; } ' +
        '  if (stage == 21 && now - sAt >= 0.15f) { Rec((((brb.position - pp0).magnitude > 0.3f || boss.State != BossState.Execute) ? "PASS" : "FAIL") + " charge resumes after the stun: moved=" + (brb.position - pp0).magnitude.ToString("0.00") + " " + B()); stage = 3; } ' +
        # 3: burst telegraph close to release -> paralyse; no projectile from the boss during the stun, then the burst fires
        '  if (stage == 3 && boss.State == BossState.Telegraph && Tele() != null && Tele().transform.name == "Telegraph_Circle" && Tele().transform.Find("Area").localScale.x < 4f && Tele().TimeToHit < 0.15f) { para.Clear(); bool ok = para.TryParalyze(); WatchStart(); stage = 4; sAt = now; Rec("burst paralysed at tth=" + wTth.ToString("0.000") + " ok=" + ok + " proj=" + Proj()); } ' +
        '  else if (stage == 3 && now - sAt > 40f) { Rec("FAIL no burst seen"); stage = 5; } ' +
        '  if (stage == 4 && !para.IsParalyzed && !wOn) { Rec(((wNewProj == 0 && wTthDev < 0.001f && wStateChanges == 0) ? "PASS" : "FAIL") + " burst held during the stun: " + WatchRep()); stage = 41; sAt = now; SnapProj(); } ' +
        '  if (stage == 41 && now - sAt >= 0.4f) { Rec(((NewProj() > 0) ? "PASS" : "FAIL") + " burst fires after the stun: newProj=" + NewProj() + " " + B()); stage = 5; } ' +
        # 5: admin freeze + paralysis stack
        '  if (stage == 5 && boss.State == BossState.Idle) { AdminPanel.Enabled = true; AdminCheats.FreezeBoss = true; para.Clear(); bool ok = para.TryParalyze(); stage = 6; sAt = now; Rec("freeze on + paralysed ok=" + ok + " frozen=" + boss.Frozen + " " + B()); pp0 = brb.position; } ' +
        '  if (stage == 6 && !para.IsParalyzed && now - sAt > 2.0f) { Rec(((boss.State == BossState.Idle && (brb.position - pp0).magnitude < 0.01f && Tele() == null && (ban == null || ban.speed > 0f)) ? "PASS" : "FAIL") + " paralysis ended under the admin freeze: still frozen in Idle, no move, no attack, anim running: " + B()); AdminCheats.FreezeBoss = false; stage = 7; sAt = now; } ' +
        # 7: phase 2 ends the stun; refused during the transition
        '  if (stage == 7 && boss.State == BossState.Idle && now - sAt > 0.3f) { para.Clear(); para.TryParalyze(); bh.AdminSetHealth01(0.45f); stage = 8; sAt = now; Rec("paralysed in Idle then HP 45%: " + B()); } ' +
        '  if (stage == 8 && boss.State == BossState.PhaseTransition) { bool refused = !para.TryParalyze(); Rec(((!para.IsParalyzed && refused && para.ImmuneRemaining > 2f && (ban == null || ban.speed > 0f)) ? "PASS" : "FAIL") + " phase transition ended the stun after " + (now - sAt).ToString("0.000") + " s, re-paralyse refused=" + refused + " " + B()); stage = 9; } ' +
        '  if (stage == 8 && now - sAt > 3f) { Rec("FAIL no phase transition " + B()); stage = 9; } ' +
        # 9: 20 s soak: paralyse whenever allowed; fields stay one per enemy
        '  if (stage == 9 && boss.State != BossState.PhaseTransition) { stage = 10; sAt = now; } ' +
        '  if (stage == 10) { if (para.TryParalyze()) soakCount++; maxChildren = UnityEngine.Mathf.Max(maxChildren, para.transform.Find("ParalysisFX").childCount); rootFields = UnityEngine.Mathf.Max(rootFields, Fields()); if (now - sAt >= 20f) { Rec(((maxChildren == para.PoolSize - 1 && rootFields == 1 && soakCount >= 5) ? "PASS" : "FAIL") + " 20 s soak: paralyses=" + soakCount + " fxChildren max=" + maxChildren + " (PoolSize " + para.PoolSize + " incl. the field) rootFields max=" + rootFields + " " + B()); stage = 11; } } ' +
        # 11: death clears it
        '  if (stage == 11 && !para.IsParalyzed) { para.Clear(); para.TryParalyze(); bh.AdminSetHealth01(0f); stage = 12; sAt = now; } ' +
        '  if (stage == 12 && now - sAt > 0.2f) { bool refused = !para.TryParalyze(); Rec(((boss.State == BossState.Dead && !para.IsParalyzed && refused && !para.Field.gameObject.activeSelf && !para.StunLight.gameObject.activeSelf && Flash() == 0f) ? "PASS" : "FAIL") + " death clears it: refused=" + refused + " flash=" + Flash().ToString("0.00") + " " + B()); stopNow = true; } ' +
        '}; ' +
        'At(110f, () => Rec("TIMEOUT stage=" + stage + " " + B())); '
    DriveU 'para B' $Bs 50
    ConsoleCheck 'para B' | Out-Null
    Code 'admin reset' 'AdminCheats.ResetAll(); return "ok";' | Out-Null
}
else {
    $Cs = $INV + 'var dm = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>(); var para = dm.GetComponent<Paralyzable>(); var dsr = dm.body; System.Func<float> Flash = () => dsr.material.GetFloat("_FlashAmount"); ' +
        'System.Func<string> D = () => "para=" + para.IsParalyzed + " rem=" + para.Remaining.ToString("0.00") + " count=" + para.ParalyzeCount + " refused=" + para.RefusedCount + " field=" + para.Field.gameObject.activeSelf + "/" + para.FieldFrame + " flash=" + Flash().ToString("0.00") + " acc=" + dm.Accumulated.ToString("0.000"); ' +
        'System.Func<bool> StrikeDummy = () => { TPv((UnityEngine.Vector2)dm.transform.position + new UnityEngine.Vector2(-1.6f, 0f)); return ps.TryStrikeToward(new UnityEngine.Vector2(1f, 0.45f)); }; ' +
        'int stage = 0; float sAt = 0f, tMin = 9f, tMax = 0f; int c0 = 0, offF = 0, labels = 0; ' +
        'At(0f, () => { ul.formDuration = 20f; mn.Add(100f); bool ok = ul.TryActivate(); Rec("setup form=" + ok + " " + D()); }); ' +
        'At(1.2f, () => { bool ok = StrikeDummy(); sAt = UnityEngine.Time.time; stage = 1; Rec("strike dummy in the form ok=" + ok); }); ' +
        'Tick = (tt) => { float now = UnityEngine.Time.time; ' +
        '  if (stage == 1 && para.IsParalyzed) { stage = 2; sAt = now; foreach (var d in UnityEngine.Object.FindObjectsByType<DamageNumber>(UnityEngine.FindObjectsSortMode.None)) if (d.Label == "PARALYZED") labels++; var f = para.Field; Rec("dummy PARALYSED " + D() + " labels=" + labels + " fieldOffFeet=" + ((UnityEngine.Vector2)f.transform.position - (UnityEngine.Vector2)dm.transform.position).ToString("F2") + " size=" + f.bounds.size.ToString("F2") + " order=" + f.sortingOrder + " light=" + para.StunLight.gameObject.activeSelf); } ' +
        '  if (stage == 1 && now - sAt > 0.6f) { Rec("FAIL dummy not paralysed " + D()); stage = 4; } ' +
        '  if (stage == 2) { if (para.IsParalyzed) { float fl = Flash(); if (fl < 0.99f) { tMin = UnityEngine.Mathf.Min(tMin, fl); tMax = UnityEngine.Mathf.Max(tMax, fl); } if (!para.Field.gameObject.activeSelf) offF++; if (now - sAt >= 0.5f && tMax > 0f && sAt > 0f) { ' + (CamShot 'para_dummy.jpg' 'dm.transform.position.x' '(dm.transform.position.y + 0.6f)' '2.4') + ' Rec("shot para_dummy.jpg " + D()); sAt = -100f; } } else { stage = 3; sAt = now; Rec(((tMin >= 0.19f && tMax <= 0.41f && offF == 0 && labels == 1) ? "PASS" : "FAIL") + " dummy stun visuals: tint=" + tMin.ToString("0.00") + ".." + tMax.ToString("0.00") + " fieldOffFrames=" + offF + " labels=" + labels + " " + D()); } } ' +
        '  if (stage == 3 && now - sAt >= 0.7f) { Rec(((!para.Field.gameObject.activeSelf && Flash() == 0f) ? "PASS" : "FAIL") + " dummy recovered: " + D()); ul.Cancel(); para.Clear(); stage = 4; sAt = now; } ' +
        '  if (stage == 4 && now - sAt >= 0.6f && !ps.IsStriking) { c0 = para.ParalyzeCount; StrikeDummy(); stage = 5; sAt = now; } ' +
        '  if (stage == 5 && now - sAt >= 0.5f) { Rec(((para.ParalyzeCount == c0 && !para.IsParalyzed) ? "PASS" : "FAIL") + " dummy outside the form: " + D()); stopNow = true; } ' +
        '}; ' +
        'At(15f, () => Rec("TIMEOUT stage=" + stage + " " + D())); '
    DriveU 'para C' $Cs 6
    ConsoleCheck 'para C' | Out-Null
}
StopPlay
Code 'restore input setting' 'UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.PointersAndKeyboardsRespectGameViewFocus; return "ed=" + UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode;' | Out-Null
Log ('END paralysis ' + $Run) | Out-Null
