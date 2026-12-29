# Sakura Falls travel round trips + village regression (FEAT-003). One play session that starts in the Village:
#   regression: console, TryDamage, 10 NPC dialogues, Physics2D flood fill (forest_play.ps1 facts + both portals / spawns);
#   T1 Village -> SakuraFalls by the new portal (PlayerInteractor -> PortalInteractable.Interact, TravelMenuUI.Confirm) -> FromVillage;
#   T2 SakuraFalls -> Village by the entrance portal -> FromSakura;
#   T3 Village -> SakuraFalls by M (OpenList + Step + Confirm) -> FromVillage, and back by M -> FromSakura;
#   T4 SakuraFalls -> BossArena by M -> FromVillage, boss active, console empty;
#   T5 BossArena -> Village by M -> FromArena.
# Log: e:/Demo/Temp/mcp_log_sakura.txt
. e:/Demo/.agents/tools/art_common.ps1
$L = 'e:/Demo/Temp/mcp_log_sakura.txt' # art_common's helpers read $L at call time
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

$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var pc = p.GetComponent<PlayerController>(); var ph = p.GetComponent<PlayerHealth>(); var pi = p.GetComponent<PlayerInteractor>(); var tm = TravelMenuUI.Instance; '
function TP([string]$x, [string]$y) { return 'var tp = new UnityEngine.Vector2(' + $x + ', ' + $y + '); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; ' }
$STEP = 'System.Action<int> StepMenu = (d) => typeof(TravelMenuUI).GetMethod("Step", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(tm, new object[] { d }); '

# Waits until the travel finished in the expected scene, then checks the spawn, banner and (optionally) the boss.
function Arrive([string]$label, [string]$scene, [string]$spawnId, [string]$title, [bool]$boss) {
    $done = $false
    for ($i = 0; $i -lt 24 -and -not $done; $i++) {
        Start-Sleep -Milliseconds 500
        $r = McpCall 'execute_code' @{ action = 'execute'; code = 'return TravelService.CurrentScene + "|" + TravelService.IsTraveling;' }
        if ($r -match ($scene + '\|False')) { $done = $true }
    }
    Start-Sleep -Milliseconds 800
    $bossCode = if ($boss) { 'var bc = UnityEngine.Object.FindFirstObjectByType<BossController>(); bool bossOk = bc != null && bc.isActiveAndEnabled && bc.State != BossState.Dead; string bossInfo = " boss=" + (bc != null ? bc.State.ToString() + " active=" + bc.isActiveAndEnabled : "none"); ' } else { 'bool bossOk = UnityEngine.Object.FindFirstObjectByType<BossController>() == null; string bossInfo = " boss=none(" + bossOk + ")"; ' }
    Code $label ($P + $bossCode + 'var se = UnityEngine.Object.FindFirstObjectByType<SceneEntry>(); var sp = SpawnPoint.Find("' + $spawnId + '"); float d = sp != null ? UnityEngine.Vector2.Distance(p.transform.position, sp.transform.position) : 999f; string banner = se.banner != null && se.banner.title != null ? se.banner.title.text : "null"; bool pass = TravelService.CurrentScene == "' + $scene + '" && d < 0.3f && banner == "' + $title + '" && se.mapTitle == "' + $title + '" && bossOk && !TravelService.IsTraveling; return (pass ? "PASS" : "FAIL") + " scene=" + TravelService.CurrentScene + " spawn=' + $spawnId + '@" + (sp != null ? ((UnityEngine.Vector2)sp.transform.position).ToString("0.00") : "missing") + " player=" + ((UnityEngine.Vector2)p.transform.position).ToString("0.00") + " dist=" + d.ToString("0.00") + " banner=" + banner + " bannerAlpha=" + se.banner.Alpha.ToString("0.00") + bossInfo + " hp=" + ph.Current + "/" + ph.Max;') | Out-Null
    ConsoleCheck ($label + ' arrival') | Out-Null
}
# Opens the M list (no preselect), steps down until the destination is selected, then confirms.
function TravelByM([string]$label, [string]$dest) {
    Code $label ($P + $STEP + 'bool o = tm.OpenList(); string first = tm.SelectedScene; for (int n = 0; n < 4 && tm.SelectedScene != "' + $dest + '"; n++) StepMenu(1); string sel = tm.SelectedScene; string rows = ""; foreach (var r in tm.rows) if (r.gameObject.activeSelf) rows += r.text.Trim() + "/"; bool c = sel == "' + $dest + '" && tm.Confirm(); if (!c && tm.IsOpen) tm.Close(); return (o && c ? "ok" : "FAIL") + " open=" + o + " first=" + first + " selected=" + sel + " confirm=" + c + " rows=" + rows;') | Out-Null
}
# Puts the player 1 u north of the portal leading to dest, interacts through PlayerInteractor (PortalInteractable.Interact
# opens the menu with dest preselected) and confirms.
function TravelByPortal([string]$label, [string]$dest) {
    Code ($label + ' tp') ($P + 'PortalInteractable portal = null; foreach (var x in UnityEngine.Object.FindObjectsByType<PortalInteractable>(UnityEngine.FindObjectsSortMode.None)) if (x.destinationScene == "' + $dest + '") portal = x; var pp = (UnityEngine.Vector2)portal.transform.position; ' + (TP 'pp.x' '(pp.y + 1.0f)') + 'return "portal=" + pp + " arrival=" + portal.arrivalSpawnId + " player=" + rb.position;') | Out-Null
    Start-Sleep -Milliseconds 700
    Code $label ($P + 'var cur = pi.Current as PortalInteractable; string curInfo = cur != null ? cur.destinationScene + "/" + cur.arrivalSpawnId : (pi.Current != null ? pi.Current.name : "none"); bool ok = pi.TryInteract(); string sel = tm.SelectedScene; bool open = tm.IsOpen; bool c = open && sel == "' + $dest + '" && tm.Confirm(); if (!c && tm.IsOpen) tm.Close(); return (ok && c ? "ok" : "FAIL") + " current=" + curInfo + " interact=" + ok + " menuOpen=" + open + " selected=" + sel + " confirm=" + c;') | Out-Null
}

Log ('==== sakura travel run ' + (Get-Date -Format 's')) | Out-Null
McpCall 'read_console' @{ action = 'clear' } | Out-Null
if (-not (StartPlay 'Assets/Scenes/Village.unity')) { Log 'PLAY FAILED (village) - travel checks unverified' | Out-Null; return }
Start-Sleep -Seconds 4
ConsoleCheck '(v0) village after 4 s' | Out-Null

# ---- village regression (forest_play.ps1 facts) ----
Code '(v1) no damage' ($P + 'bool full = ph.Current == ph.Max; bool hit = ph.TryDamage(5); bool pass = full && !hit && ph.Current == ph.Max; return (pass ? "PASS" : "FAIL") + " scene=" + TravelService.CurrentScene + " hp=" + ph.Current + "/" + ph.Max + " tryDamage5=" + hit + " inv=" + ph.Invulnerable;') | Out-Null
$names = @('Elder Hollis', 'Brann the Smith', 'Mira the Merchant', 'Master Ren', 'Farmer Tomo', 'Little Mei', 'Grandma Lan', 'Fisher Bao', 'Old Sen', 'Thu the Net-Mender')
$PI = $P + 'var dui = DialogueUI.Instance; '
$okCount = 0
foreach ($n in $names) {
    Code ('(v2) tp ' + $n) ($PI + 'DialogueInteractable d = null; foreach (var x in UnityEngine.Object.FindObjectsByType<DialogueInteractable>(UnityEngine.FindObjectsSortMode.None)) if (x.speakerName == "' + $n + '") d = x; var np = (UnityEngine.Vector2)d.transform.position; ' + (TP 'np.x' '(np.y - 0.9f)') + 'return "npc=" + np;') | Out-Null
    Start-Sleep -Milliseconds 600
    $r = Code ('(v2) talk ' + $n) ($PI + 'bool ok = pi.TryInteract(); bool match = ok && dui.IsOpen && dui.nameText.text == "' + $n + '"; return (match ? "PASS" : "FAIL") + " interact=" + ok + " open=" + dui.IsOpen + " name=" + dui.nameText.text;')
    if ($r -match 'PASS') { $okCount++ }
    Code ('(v2) close ' + $n) 'DialogueUI.Instance.Close(); return "open=" + DialogueUI.Instance.IsOpen;' | Out-Null
    Start-Sleep -Milliseconds 300
}
Log ('(v2) dialogues ' + $okCount + '/10 -> ' + ($(if ($okCount -eq 10) { 'PASS' } else { 'FAIL' }))) | Out-Null
Code '(v3) tp default' ($P + (TP '0f' '-3f') + 'return "ok";') | Out-Null
Start-Sleep -Milliseconds 400
$flood = $P + 'float step = 0.25f; float x0 = -30f, y0 = -20f; int nx = 241, ny = 161; var free = new bool[nx, ny]; var reach = new bool[nx, ny]; var hits = new UnityEngine.Collider2D[16]; var filter = new UnityEngine.ContactFilter2D(); filter.useTriggers = false; for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) { var q = new UnityEngine.Vector2(x0 + i * step, y0 + j * step); int n = UnityEngine.Physics2D.OverlapCircle(q, 0.3f, filter, hits); bool ok = true; for (int k = 0; k < n; k++) { var c = hits[k]; if (c.attachedRigidbody == rb || c.GetComponentInParent<DialogueInteractable>() != null) continue; ok = false; break; } free[i, j] = ok; } var qu = new System.Collections.Generic.Queue<UnityEngine.Vector2Int>(); int si = UnityEngine.Mathf.RoundToInt((0f - x0) / step), sj = UnityEngine.Mathf.RoundToInt((-3f - y0) / step); if (free[si, sj]) { reach[si, sj] = true; qu.Enqueue(new UnityEngine.Vector2Int(si, sj)); } int count = 0, freeCount = 0; foreach (var f in free) if (f) freeCount++; while (qu.Count > 0) { var c = qu.Dequeue(); count++; foreach (var dd in new[] { new UnityEngine.Vector2Int(1, 0), new UnityEngine.Vector2Int(-1, 0), new UnityEngine.Vector2Int(0, 1), new UnityEngine.Vector2Int(0, -1) }) { var nb = c + dd; if (nb.x < 0 || nb.y < 0 || nb.x >= nx || nb.y >= ny || reach[nb.x, nb.y] || !free[nb.x, nb.y]) continue; reach[nb.x, nb.y] = true; qu.Enqueue(nb); } } System.Func<UnityEngine.Vector2, float> nearest = (t) => { float best = 999f; for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) if (reach[i, j]) { float dist = UnityEngine.Vector2.Distance(t, new UnityEngine.Vector2(x0 + i * step, y0 + j * step)); if (dist < best) best = dist; } return best; }; int far = 0; System.Func<float, string> ok25 = (d) => { if (d > 0.25f) far++; return d.ToString("0.00") + (d <= 0.25f ? " OK" : " FAR"); }; string r = "reachableCells=" + count + " freeCells=" + freeCount + " | "; foreach (var d in UnityEngine.Object.FindObjectsByType<DialogueInteractable>(UnityEngine.FindObjectsSortMode.None)) r += d.speakerName + "=" + ok25(nearest(d.transform.position)) + "; "; foreach (var pt in UnityEngine.Object.FindObjectsByType<PortalInteractable>(UnityEngine.FindObjectsSortMode.None)) r += "portal->" + pt.destinationScene + "=" + ok25(nearest(pt.transform.position)) + "; "; foreach (var sp in UnityEngine.Object.FindObjectsByType<SpawnPoint>(UnityEngine.FindObjectsSortMode.None)) r += "spawn " + sp.id + "=" + ok25(nearest(sp.transform.position)) + "; "; r += "pierHead=" + ok25(nearest(new UnityEngine.Vector2(13.5f, -12.25f))) + "; eastBank=" + ok25(nearest(new UnityEngine.Vector2(29f, -0.3f))) + "; pondCentre=" + nearest(new UnityEngine.Vector2(10.5f, -12f)).ToString("0.00") + "; streamCentre=" + nearest(new UnityEngine.Vector2(26.5f, 8f)).ToString("0.00"); return (far == 0 && count == freeCount ? "PASS" : "CHECK") + " " + r;'
Code '(v3) reachability' $flood | Out-Null
if (-not (Still)) { return }

# ---- travel round trips ----
McpCall 'read_console' @{ action = 'clear' } | Out-Null
TravelByPortal '(T1) village portal -> SakuraFalls' 'SakuraFalls'
Arrive '(T1) arrive SakuraFalls' 'SakuraFalls' 'FromVillage' 'Sakura Falls' $false
if (-not (Still)) { return }
Code '(T1) peaceful' ($P + 'bool hit = ph.TryDamage(5); var gm = UnityEngine.Object.FindFirstObjectByType<GameManager>(); return (!hit && ph.Current == ph.Max ? "PASS" : "FAIL") + " mode=" + gm.mode + " tryDamage5=" + hit + " hp=" + ph.Current + "/" + ph.Max;') | Out-Null

TravelByPortal '(T2) sakura portal -> Village' 'Village'
Arrive '(T2) arrive Village' 'Village' 'FromSakura' 'Village of Ashvale' $false
if (-not (Still)) { return }

TravelByM '(T3a) M Village -> SakuraFalls' 'SakuraFalls'
Arrive '(T3a) arrive SakuraFalls' 'SakuraFalls' 'FromVillage' 'Sakura Falls' $false
TravelByM '(T3b) M SakuraFalls -> Village' 'Village'
Arrive '(T3b) arrive Village' 'Village' 'FromSakura' 'Village of Ashvale' $false
if (-not (Still)) { return }

TravelByM '(T4 setup) M Village -> SakuraFalls' 'SakuraFalls'
Arrive '(T4 setup) arrive SakuraFalls' 'SakuraFalls' 'FromVillage' 'Sakura Falls' $false
McpCall 'read_console' @{ action = 'clear' } | Out-Null
TravelByM '(T4) M SakuraFalls -> BossArena' 'BossArena'
Arrive '(T4) arrive BossArena' 'BossArena' 'FromVillage' 'Scarlet Arena' $true
Start-Sleep -Seconds 2
Code '(T4) boss running' ($P + 'var bc = UnityEngine.Object.FindFirstObjectByType<BossController>(); var gm = UnityEngine.Object.FindFirstObjectByType<GameManager>(); return "boss state=" + bc.State + " active=" + bc.isActiveAndEnabled + " mode=" + gm.mode + " gameState=" + gm.State + " hp=" + ph.Current + "/" + ph.Max;') | Out-Null
ConsoleCheck '(T4) arena after 2 s' | Out-Null
if (-not (Still)) { return }

TravelByM '(T5) M BossArena -> Village' 'Village'
Arrive '(T5) arrive Village' 'Village' 'FromArena' 'Village of Ashvale' $false

ConsoleCheck '(end) session' | Out-Null
StopPlay
Log ('console after session: ' + (McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 20 })) | Out-Null
if (Test-Path e:/Demo/Assets/Screenshots) { Log 'Assets/Screenshots exists' | Out-Null } else { Log 'no Assets/Screenshots folder' | Out-Null }
Log 'END sakura travel' | Out-Null
