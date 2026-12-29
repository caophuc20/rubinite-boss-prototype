# Sakura Falls play-mode checks (adapted from forest_play.ps1): no exceptions, HP / no damage, reachability flood fill,
# blocking probes, WaterWalker.OnWater on lake / grass, on-water speed, 30 s lake walk with bounded ripple pool, Shrine
# Keeper dialogue, frame time with / without FX, and the play-mode screenshots (JPEG 1280x720, e:/Demo/Temp/Screenshots).
# Movement is driven through the real PlayerController: PlayerInputHandler is disabled and its Move value set by reflection.
# Log: e:/Demo/Temp/mcp_log_sakura.txt
param([switch]$SkipShots)
. e:/Demo/.agents/tools/art_common.ps1
$L = 'e:/Demo/Temp/mcp_log_sakura.txt' # art_common's helpers read $L at call time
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

$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var pc = p.GetComponent<PlayerController>(); var ih = p.GetComponent<PlayerInputHandler>(); var ww = p.GetComponent<WaterWalker>(); System.Func<float, float, UnityEngine.Vector2> W = (px, py) => SakuraLayout.PixelToWorld(px, py); '
function TP([string]$x, [string]$y) { return 'var tp = W(' + $x + 'f, ' + $y + 'f); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; ' }
$MOVE = 'System.Action<UnityEngine.Vector2> SetMove = (m) => { ih.enabled = false; typeof(PlayerInputHandler).GetProperty("Move").SetValue(ih, m, null); }; '
# Rigidbody walk with the controller disabled (no input); end position compared with the expected limit.
function Walk([string]$label, [string]$sx, [string]$sy, [string]$vx, [string]$vy, [int]$ms, [string]$check, [string]$expect) {
    Code ($label + ' start') ($P + (TP $sx $sy) + 'pc.enabled = false; rb.linearVelocity = new UnityEngine.Vector2(' + $vx + 'f, ' + $vy + 'f); return "start=" + rb.position;') | Out-Null
    for ($t = 0; $t -lt $ms; $t += 150) {
        McpCall 'execute_code' @{ action = 'execute'; code = 'var rb = UnityEngine.GameObject.FindWithTag("Player").GetComponent<UnityEngine.Rigidbody2D>(); rb.linearVelocity = new UnityEngine.Vector2(' + $vx + 'f, ' + $vy + 'f); return "ok";' } | Out-Null
        Start-Sleep -Milliseconds 150
    }
    Code ($label + ' end') ($P + 'rb.linearVelocity = UnityEngine.Vector2.zero; pc.enabled = true; var e = rb.position; bool pass = ' + $check + '; return (pass ? "PASS" : "FAIL") + " end=(" + e.x.ToString("0.00") + ", " + e.y.ToString("0.00") + ") expect ' + $expect + '";') | Out-Null
}
function CamShot([string]$file, [string]$x, [string]$y, [string]$size) {
    return ' var sgo = new UnityEngine.GameObject("TempShotCamera"); var scam = sgo.AddComponent<UnityEngine.Camera>(); sgo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); scam.orthographic = true; scam.orthographicSize = ' + $size + 'f; scam.transform.position = new UnityEngine.Vector3(' + $x + ', ' + $y + ', -10f); scam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; scam.backgroundColor = UnityEngine.Color.black; var srt = new UnityEngine.RenderTexture(1280, 720, 24); scam.targetTexture = srt; scam.Render(); var sprev = UnityEngine.RenderTexture.active; UnityEngine.RenderTexture.active = srt; var stex = new UnityEngine.Texture2D(1280, 720, UnityEngine.TextureFormat.RGB24, false); stex.ReadPixels(new UnityEngine.Rect(0, 0, 1280, 720), 0, 0); stex.Apply(); UnityEngine.RenderTexture.active = sprev; System.IO.File.WriteAllBytes("e:/Demo/Temp/Screenshots/' + $file + '", stex.EncodeToJPG(85)); scam.targetTexture = null; UnityEngine.Object.DestroyImmediate(stex); UnityEngine.Object.DestroyImmediate(sgo); srt.Release(); UnityEngine.Object.DestroyImmediate(srt); '
}

Log ('==== sakura play run ' + (Get-Date -Format 's')) | Out-Null
McpCall 'read_console' @{ action = 'clear' } | Out-Null
if (-not (StartPlay 'Assets/Scenes/SakuraFalls.unity')) { Log 'PLAY FAILED (sakura) - play checks unverified' | Out-Null; return }
Start-Sleep -Seconds 4
$c0 = McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 30 }
Log ('(a) console after 4 s: ' + $c0 + ' -> ' + ($(if ($c0 -match 'Retrieved 0 log') { 'PASS' } else { 'CHECK' }))) | Out-Null

Code '(h) no damage' ($P + 'var ph = p.GetComponent<PlayerHealth>(); var se = UnityEngine.Object.FindFirstObjectByType<SceneEntry>(); bool full = ph.Current == ph.Max; bool hit = ph.TryDamage(5); bool pass = full && !hit && ph.Current == ph.Max; return (pass ? "PASS" : "FAIL") + " scene=" + TravelService.CurrentScene + " title=" + se.mapTitle + " pos=" + p.transform.position + " hp=" + ph.Current + "/" + ph.Max + " tryDamage5=" + hit;') | Out-Null

# (f) Reachability flood fill from the entrance spawn: 0.25 u grid over the image, OverlapCircle r 0.3, solid colliders only.
$flood = $P + 'var b = SakuraLayout.CamBounds; float step = 0.25f; float x0 = b.xMin, y0 = b.yMin; int nx = UnityEngine.Mathf.FloorToInt(b.width / step) + 1, ny = UnityEngine.Mathf.FloorToInt(b.height / step) + 1; var free = new bool[nx, ny]; var reach = new bool[nx, ny]; var hits = new UnityEngine.Collider2D[16]; var filter = new UnityEngine.ContactFilter2D(); filter.useTriggers = false; for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) { var q = new UnityEngine.Vector2(x0 + i * step, y0 + j * step); int n = UnityEngine.Physics2D.OverlapCircle(q, 0.3f, filter, hits); bool ok = true; for (int k = 0; k < n; k++) { var c = hits[k]; if (c.attachedRigidbody == rb || c.GetComponentInParent<DialogueInteractable>() != null) continue; ok = false; break; } free[i, j] = ok; } var sp = W(SakuraLayout.EntranceSpawn.x, SakuraLayout.EntranceSpawn.y); int si = UnityEngine.Mathf.RoundToInt((sp.x - x0) / step), sj = UnityEngine.Mathf.RoundToInt((sp.y - y0) / step); var qu = new System.Collections.Generic.Queue<UnityEngine.Vector2Int>(); if (free[si, sj]) { reach[si, sj] = true; qu.Enqueue(new UnityEngine.Vector2Int(si, sj)); } int count = 0, freeCount = 0; foreach (var f in free) if (f) freeCount++; var dirs = new[] { new UnityEngine.Vector2Int(1, 0), new UnityEngine.Vector2Int(-1, 0), new UnityEngine.Vector2Int(0, 1), new UnityEngine.Vector2Int(0, -1) }; while (qu.Count > 0) { var c = qu.Dequeue(); count++; foreach (var dd in dirs) { var nb = c + dd; if (nb.x < 0 || nb.y < 0 || nb.x >= nx || nb.y >= ny || reach[nb.x, nb.y] || !free[nb.x, nb.y]) continue; reach[nb.x, nb.y] = true; qu.Enqueue(nb); } } System.Func<UnityEngine.Vector2, float> nearest = (t) => { float best = 999f; for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) if (reach[i, j]) { float d = UnityEngine.Vector2.Distance(t, new UnityEngine.Vector2(x0 + i * step, y0 + j * step)); if (d < best) best = d; } return best; }; int fails = 0; var sb = new System.Text.StringBuilder(); System.Action<string, UnityEngine.Vector2, float> T = (name, px, tol) => { float d = nearest(W(px.x, px.y)); bool ok = d <= tol; if (!ok) fails++; sb.Append(name + "=" + d.ToString("0.00") + (ok ? " OK; " : " FAR; ")); }; T("lakeCentre", SakuraLayout.LakeCentre, 0.25f); T("farShore", SakuraLayout.FarShore, 0.25f); T("waterfallFoam", SakuraLayout.WaterfallBase + new UnityEngine.Vector2(0f, 20f), 0.25f); foreach (var isl in SakuraLayout.Islands) { var c = UnityEngine.Vector2.zero; foreach (var v in isl.points) c += v; c /= isl.points.Length; T(isl.name, c, 0.25f); } T("plateauTop", SakuraLayout.PlateauTop, 0.25f); T("lanternFront", SakuraLayout.LanternFront, 0.3f); T("shrineKeeper", SakuraLayout.ShrineKeeper + new UnityEngine.Vector2(0f, 43f), 0.25f); T("plateauSteps", new UnityEngine.Vector2(1477f, 600f), 0.25f); T("bottomRightPath", new UnityEngine.Vector2(1480f, 720f), 0.25f); T("bottomLeftBank", new UnityEngine.Vector2(330f, 860f), 0.25f); T("portal", SakuraLayout.EntrancePortal, 0.25f); int unreached = 0; for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) if (free[i, j] && !reach[i, j]) unreached++; return (fails == 0 ? "PASS" : "FAIL") + " reachableCells=" + count + " freeCells=" + freeCount + " freeButUnreached=" + unreached + " (inside rock bands / outside the boundary loop) | " + sb.ToString();'
Code '(f) reachability' $flood | Out-Null

# (b) Blocking probes (controller off, rigidbody pushed at 4 u/s for ~1.5 s).
Walk '(b1) left rock wall' '300' '500' '-4' '0' 1500 'e.x > W(161f, 0f).x + 0.2f' 'x ~ wall (px 161) + 0.3'
Walk '(b2) plateau cliff face from the lake' '1120' '520' '4' '0' 1500 'e.x < W(1198f, 0f).x - 0.2f' 'x ~ face (px 1198) - 0.3'
Walk '(b3) plateau east face from the path' '1590' '680' '0' '4' 1500 'e.y < W(0f, 615f).y - 0.2f' 'y ~ foot (px 615) - 0.3'
Walk '(b4) waterfall column' '828' '230' '0' '4' 1500 'e.y < W(0f, 148f).y - 0.2f' 'y ~ column base (px 148) - 0.3'
Walk '(b5) steps lead up (control)' '1477' '700' '0' '4' 1800 'e.y > W(0f, 545f).y' 'reaches the plateau top (y above px 545)'
if (-not (Still)) { return }

# (w) WaterWalker.OnWater: 3 lake points true, 3 grass points (+ an island) false.
$pts = @(@('lake centre', '700', '450', 'true'), @('lake west', '400', '300', 'true'), @('lake south-east', '1000', '600', 'true'), @('entrance steps', '1085', '824', 'false'), @('bottom bank', '650', '860', 'false'), @('plateau top', '1610', '400', 'false'), @('island petals', '268', '408', 'false'))
foreach ($q in $pts) {
    Code ('(w) tp ' + $q[0]) ($P + (TP $q[1] $q[2]) + 'return "pos=" + p.transform.position;') | Out-Null
    Start-Sleep -Milliseconds 400
    Code ('(w) ' + $q[0]) ($P + 'bool exp = ' + $q[3] + '; return (ww.OnWater == exp ? "PASS" : "FAIL") + " OnWater=" + ww.OnWater + " expected=" + exp + " mult=" + pc.surfaceSpeedMultiplier + " pos=" + p.transform.position;') | Out-Null
}

# (s) Speed through the real controller: Move = right, on water then on land.
Code '(s) tp lake' ($P + (TP '600' '450') + 'return "ok";') | Out-Null
Start-Sleep -Milliseconds 300
Code '(s) move' ($P + $MOVE + 'SetMove(UnityEngine.Vector2.right); return "move set";') | Out-Null
Start-Sleep -Milliseconds 500
Code '(s) water speed' ($P + 'float v = rb.linearVelocity.magnitude; float exp = pc.moveSpeed * ww.waterSpeedMultiplier; return (UnityEngine.Mathf.Abs(v - exp) < 0.01f && ww.OnWater ? "PASS" : "FAIL") + " onWater=" + ww.OnWater + " v=" + v.ToString("0.000") + " expected=" + exp.ToString("0.000");') | Out-Null
Code '(s) tp land' ($P + (TP '700' '855') + 'return "ok";') | Out-Null
Start-Sleep -Milliseconds 400
Code '(s) land speed' ($P + 'float v = rb.linearVelocity.magnitude; return (UnityEngine.Mathf.Abs(v - pc.moveSpeed) < 0.01f && !ww.OnWater ? "PASS" : "FAIL") + " onWater=" + ww.OnWater + " v=" + v.ToString("0.000") + " expected=" + pc.moveSpeed + " mult=" + pc.surfaceSpeedMultiplier;') | Out-Null
Code '(s) stop' ($P + $MOVE + 'SetMove(UnityEngine.Vector2.zero); return "stopped";') | Out-Null

# (p) 30 s lake walk: circle of radius 3.5 u around the lake centre, a dodge every ~3 s; pool counters sampled.
$POOL = 'var pool = WaterFxPool.Instance; '
Code '(p) start' ($P + $POOL + (TP '700' '282') + 'UnityEditor.SessionState.SetInt("sk_maxR", 0); UnityEditor.SessionState.SetInt("sk_maxD", 0); return "cap=" + pool.RippleCapacity + "+" + pool.DropletCapacity + " total=" + pool.TotalInstantiated + " children=" + pool.transform.childCount;') | Out-Null
$sw = [Diagnostics.Stopwatch]::StartNew(); $n = 0
while ($sw.Elapsed.TotalSeconds -lt 30) {
    $dodge = if ($n % 12 -eq 11) { 'typeof(PlayerController).GetMethod("TryDodge", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(pc, null); ' } else { '' }
    McpCall 'execute_code' @{ action = 'execute'; code = ($P + $MOVE + $POOL + 'var c = W(700f, 450f); var d = (UnityEngine.Vector2)p.transform.position - c; var tan = new UnityEngine.Vector2(-d.y, d.x).normalized; var radial = -d.normalized * UnityEngine.Mathf.Clamp((d.magnitude - 3.5f) * 0.8f, -0.8f, 0.8f); SetMove((tan + radial).normalized); ' + $dodge + 'if (pool.ActiveRipples > UnityEditor.SessionState.GetInt("sk_maxR", 0)) UnityEditor.SessionState.SetInt("sk_maxR", pool.ActiveRipples); if (pool.ActiveDroplets > UnityEditor.SessionState.GetInt("sk_maxD", 0)) UnityEditor.SessionState.SetInt("sk_maxD", pool.ActiveDroplets); return "ok";') } | Out-Null
    $n++
    Start-Sleep -Milliseconds 250
}
Code '(p) result' ($P + $MOVE + $POOL + 'SetMove(UnityEngine.Vector2.zero); int maxR = UnityEditor.SessionState.GetInt("sk_maxR", 0), maxD = UnityEditor.SessionState.GetInt("sk_maxD", 0); int sum = pool.RippleCapacity + pool.DropletCapacity; bool pass = maxR <= pool.RippleCapacity && maxD <= pool.DropletCapacity && pool.TotalInstantiated == sum && pool.transform.childCount == sum && maxR > 0; return (pass ? "PASS" : "FAIL") + " updates=' + $n + ' maxActiveRipples=" + maxR + "/" + pool.RippleCapacity + " maxActiveDroplets=" + maxD + "/" + pool.DropletCapacity + " totalInstantiated=" + pool.TotalInstantiated + " children=" + pool.transform.childCount + " expected=" + sum + " pos=" + p.transform.position + " onWater=" + ww.OnWater;') | Out-Null
if (-not (Still)) { return }

# (n) Shrine Keeper dialogue.
Code '(n) tp' ($P + 'var k = UnityEngine.GameObject.Find("NPC_ShrineKeeper"); var kp = (UnityEngine.Vector2)k.transform.position; var tp = kp + UnityEngine.Vector2.down * 0.9f; rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; return "npc=" + kp + " player=" + tp;') | Out-Null
Start-Sleep -Milliseconds 600
Code '(n) talk' ($P + 'var pi = p.GetComponent<PlayerInteractor>(); var dui = DialogueUI.Instance; string cur = pi.Current != null ? pi.Current.name : "none"; bool ok = pi.TryInteract(); bool pass = ok && dui.IsOpen && dui.nameText.text == "Shrine Keeper"; return (pass ? "PASS" : "FAIL") + " current=" + cur + " interact=" + ok + " open=" + dui.IsOpen + " name=" + dui.nameText.text;') | Out-Null
Code '(n) close' 'DialogueUI.Instance.Close(); return "open=" + DialogueUI.Instance.IsOpen;' | Out-Null

# (x) Screenshots (camera rendered by code; JPEG 1280x720).
if (-not $SkipShots) {
    $IH = $P + $MOVE
    # Lake idle: standing still ~2.5 s so idle ripples are out.
    Code '(x) tp lake idle' ($IH + 'SetMove(UnityEngine.Vector2.zero); ' + (TP '700' '450') + 'return "ok";') | Out-Null
    Start-Sleep -Milliseconds 2500
    Code '(x) shot lake idle' ($P + (CamShot 'sakura_play_lake_idle.jpg' 'p.transform.position.x' '(p.transform.position.y + 0.6f)' '2.6') + 'return "pos=" + p.transform.position + " ripples=" + WaterFxPool.Instance.ActiveRipples;') | Out-Null
    # Moving on water (wake + footstep droplets), then during a dodge.
    Code '(x) move' ($IH + (TP '520' '520') + 'SetMove(new UnityEngine.Vector2(1f, 0.15f).normalized); return "ok";') | Out-Null
    Start-Sleep -Milliseconds 1600
    Code '(x) shot lake move' ($P + (CamShot 'sakura_play_lake_move.jpg' 'p.transform.position.x' '(p.transform.position.y + 0.6f)' '2.6') + 'return "pos=" + p.transform.position + " v=" + rb.linearVelocity.magnitude + " ripples=" + WaterFxPool.Instance.ActiveRipples + " droplets=" + WaterFxPool.Instance.ActiveDroplets;') | Out-Null
    Code '(x) dodge' ($P + 'typeof(PlayerController).GetMethod("TryDodge", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(pc, null); return "dodging=" + pc.IsDodging;') | Out-Null
    Start-Sleep -Milliseconds 120
    Code '(x) shot lake dodge' ($P + (CamShot 'sakura_play_lake_dodge.jpg' 'p.transform.position.x' '(p.transform.position.y + 0.6f)' '2.6') + 'return "pos=" + p.transform.position + " ripples=" + WaterFxPool.Instance.ActiveRipples + " droplets=" + WaterFxPool.Instance.ActiveDroplets;') | Out-Null
    Code '(x) stop' ($IH + 'SetMove(UnityEngine.Vector2.zero); return "ok";') | Out-Null
    # Behind the big tree (on the water under the low canopy, north of the trunk base) and in front of the trunk.
    Code '(x) tp behind tree' ($P + (TP '1175' '282') + 'var occ = UnityEngine.GameObject.Find("Occluders/Occ_BigTree"); return "pos=" + p.transform.position + " occluderPivotY=" + occ.transform.position.y + " playerBehind=" + (p.transform.position.y > occ.transform.position.y);') | Out-Null
    Start-Sleep -Milliseconds 500
    Code '(x) shot behind tree' ($P + (CamShot 'sakura_play_behind_tree.jpg' 'W(1240f, 280f).x' 'W(1240f, 280f).y' '3') + 'return "pos=" + p.transform.position;') | Out-Null
    Code '(x) tp front trunk' ($P + (TP '1470' '462') + 'var occ = UnityEngine.GameObject.Find("Occluders/Occ_BigTree"); return "pos=" + p.transform.position + " playerInFront=" + (p.transform.position.y < occ.transform.position.y);') | Out-Null
    Start-Sleep -Milliseconds 500
    Code '(x) shot front trunk' ($P + (CamShot 'sakura_play_front_trunk.jpg' 'W(1490f, 380f).x' 'W(1490f, 380f).y' '3') + 'return "pos=" + p.transform.position;') | Out-Null
    # Waterfall base with foam / mist, player standing in the foam.
    Code '(x) tp waterfall' ($P + (TP '900' '200') + 'return "pos=" + p.transform.position;') | Out-Null
    Start-Sleep -Milliseconds 1500
    Code '(x) shot waterfall' ($P + (CamShot 'sakura_play_waterfall.jpg' 'W(835f, 140f).x' 'W(835f, 140f).y' '3') + 'return "pos=" + p.transform.position;') | Out-Null
    # Falling petals over the lake (wide).
    Code '(x) tp petals' ($P + (TP '700' '500') + 'return "pos=" + p.transform.position;') | Out-Null
    Start-Sleep -Milliseconds 800
    Code '(x) shot petals' ($P + (CamShot 'sakura_play_petals.jpg' 'p.transform.position.x' 'p.transform.position.y' '7') + 'int alive = 0; foreach (var ps in UnityEngine.Object.FindObjectsByType<UnityEngine.ParticleSystem>(UnityEngine.FindObjectsSortMode.None)) if (ps.name == "FallingPetals") alive = ps.particleCount; return "fallingPetalsAlive=" + alive;') | Out-Null
}

# (perf) Average frame time over 3 s with the FX roots active, then inactive.
$perfStart = 'UnityEditor.SessionState.SetFloat("sk_t0", UnityEngine.Time.realtimeSinceStartup); UnityEditor.SessionState.SetInt("sk_f0", UnityEngine.Time.frameCount); '
$perfEnd = 'float dt = UnityEngine.Time.realtimeSinceStartup - UnityEditor.SessionState.GetFloat("sk_t0", 0f); int fr = UnityEngine.Time.frameCount - UnityEditor.SessionState.GetInt("sk_f0", 0); '
$fx = 'var roots = new System.Collections.Generic.List<UnityEngine.GameObject>(); foreach (var g in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (g.name == "Water" || g.name == "WaterFX" || g.name == "Waterfall" || g.name == "Ambient") roots.Add(g); '
Code '(perf) tp lake' ($P + $MOVE + 'SetMove(UnityEngine.Vector2.zero); ' + (TP '700' '450') + 'return "ok";') | Out-Null
Code '(perf) on start' ($fx + 'foreach (var g in roots) g.SetActive(true); ' + $perfStart + 'return "roots=" + roots.Count;') | Out-Null
Start-Sleep -Seconds 3
Code '(perf) on' ($perfEnd + 'return "FX on: frames=" + fr + " avgMs=" + (dt * 1000f / UnityEngine.Mathf.Max(1, fr)).ToString("0.00");') | Out-Null
Code '(perf) off start' ($fx + 'foreach (var g in roots) g.SetActive(false); ' + $perfStart + 'return "roots=" + roots.Count;') | Out-Null
Start-Sleep -Seconds 3
Code '(perf) off' ($perfEnd + 'return "FX off: frames=" + fr + " avgMs=" + (dt * 1000f / UnityEngine.Mathf.Max(1, fr)).ToString("0.00");') | Out-Null
Code '(perf) restore' ($fx + 'foreach (var g in roots) g.SetActive(true); return "restored " + roots.Count;') | Out-Null

$c1 = McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 50 }
Log ('(a) console at end of session: ' + $c1 + ' -> ' + ($(if ($c1 -match 'Retrieved 0 log') { 'PASS' } else { 'CHECK' }))) | Out-Null
StopPlay
Log ('console after session: ' + (McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 20 })) | Out-Null
Add-Type -AssemblyName System.Drawing
foreach ($f in Get-ChildItem e:/Demo/Temp/Screenshots/sakura_play_*.jpg) { $i = [System.Drawing.Image]::FromFile($f.FullName); Log ("image " + $f.Name + " " + $i.Width + "x" + $i.Height + " " + [math]::Round($f.Length / 1KB) + "KB") | Out-Null; $i.Dispose() }
if (Test-Path e:/Demo/Assets/Screenshots) { Log 'Assets/Screenshots exists' | Out-Null } else { Log 'no Assets/Screenshots folder' | Out-Null }
Log 'END sakura play' | Out-Null
