# Village forest-pack play-mode checks (adapted from tiles_play.ps1): no exceptions, water collision walks (pond, pier, stream,
# bridge) and the Physics2D reachability flood fill. Log: e:/Demo/Temp/mcp_log_forest.txt
. e:/Demo/.agents/tools/art_common.ps1
$L = 'e:/Demo/Temp/mcp_log_forest.txt' # art_common's helpers read $L at call time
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
$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var pc = p.GetComponent<PlayerController>(); '
function TP([string]$x, [string]$y) { return 'var tp = new UnityEngine.Vector2(' + $x + ', ' + $y + '); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; ' }
# Scripted walk: controller disabled, velocity re-applied every 100 ms, end position logged.
function Walk([string]$label, [string]$sx, [string]$sy, [string]$vx, [string]$vy, [int]$ms, [string]$expect) {
    Code ($label + ' start') ($P + (TP $sx $sy) + 'pc.enabled = false; rb.linearVelocity = new UnityEngine.Vector2(' + $vx + ', ' + $vy + '); return "start=" + rb.position;') | Out-Null
    for ($t = 0; $t -lt $ms; $t += 100) {
        McpCall 'execute_code' @{ action = 'execute'; code = 'var rb = UnityEngine.GameObject.FindWithTag("Player").GetComponent<UnityEngine.Rigidbody2D>(); rb.linearVelocity = new UnityEngine.Vector2(' + $vx + ', ' + $vy + '); return "ok";' } | Out-Null
        Start-Sleep -Milliseconds 100
    }
    Code ($label + ' end') ($P + 'rb.linearVelocity = UnityEngine.Vector2.zero; pc.enabled = true; return "end=(" + rb.position.x.ToString("0.00") + ", " + rb.position.y.ToString("0.00") + ") expect ' + $expect + '";') | Out-Null
}

Log ('==== forest play run ' + (Get-Date -Format 's')) | Out-Null
McpCall 'read_console' @{ action = 'clear' } | Out-Null

if (-not (StartPlay 'Assets/Scenes/Village.unity')) { Log 'PLAY FAILED (village) - play checks unverified' | Out-Null; return }
Start-Sleep -Seconds 4
Log ('(a) console after 4 s: ' + (McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 30 })) | Out-Null
$PG = $P + 'var ph = p.GetComponent<PlayerHealth>(); var tm = TravelMenuUI.Instance; '
Code '(g0) no death' ($PG + 'bool hit = ph.TryDamage(5); return "scene=" + TravelService.CurrentScene + " pos=" + p.transform.position + " tryDamage5=" + hit + " hp=" + ph.Current + "/" + ph.Max + " inv=" + ph.Invulnerable;') | Out-Null

# FEAT-003 (b) Y-sort: behind / in front of House_A and Home_N1 (play-mode shots, Temp/Screenshots).
function CamShot([string]$file, [string]$x, [string]$y, [string]$size) {
    return ' var sgo = new UnityEngine.GameObject("TempShotCamera"); var scam = sgo.AddComponent<UnityEngine.Camera>(); sgo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); scam.orthographic = true; scam.orthographicSize = ' + $size + 'f; scam.transform.position = new UnityEngine.Vector3(' + $x + ', ' + $y + ', -10f); scam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; scam.backgroundColor = UnityEngine.Color.black; var srt = new UnityEngine.RenderTexture(1280, 720, 24); scam.targetTexture = srt; scam.Render(); var sprev = UnityEngine.RenderTexture.active; UnityEngine.RenderTexture.active = srt; var stex = new UnityEngine.Texture2D(1280, 720, UnityEngine.TextureFormat.RGB24, false); stex.ReadPixels(new UnityEngine.Rect(0, 0, 1280, 720), 0, 0); stex.Apply(); UnityEngine.RenderTexture.active = sprev; System.IO.File.WriteAllBytes("e:/Demo/Temp/Screenshots/' + $file + '", stex.EncodeToPNG()); scam.targetTexture = null; UnityEngine.Object.DestroyImmediate(stex); UnityEngine.Object.DestroyImmediate(sgo); srt.Release(); UnityEngine.Object.DestroyImmediate(srt); '
}
$PI = $P + 'var pi = p.GetComponent<PlayerInteractor>(); var dui = DialogueUI.Instance; '
foreach ($s in @(@('behind_A', '0f', '12.3f', '0f', '12f', '3.5'), @('front_A', '-1.2f', '9.6f', '0f', '12f', '3.5'), @('behind_N1', '-9f', '17.2f', '-9f', '16.5f', '3.5'), @('front_N1', '-9.6f', '14.9f', '-9f', '16.5f', '3.5'))) {
    Code ('(b) tp ' + $s[0]) ($P + (TP $s[1] $s[2]) + 'return "pos=" + p.transform.position;') | Out-Null
    Start-Sleep -Milliseconds 500
    Code ('(b) shot ' + $s[0]) ($P + (CamShot ('forest_play_' + $s[0] + '.png') $s[3] $s[4] $s[5]) + 'return "pos=" + p.transform.position;') | Out-Null
}

# (b2) Y-sort against a broadleaf tree: 1.5 u north of the trunk (hidden by the canopy) and 0.6 u south (in front of the trunk).
$TR = 'UnityEngine.Transform tree = null; foreach (UnityEngine.Transform c in UnityEngine.GameObject.Find("Village/Nature").transform) { if (c.name != "Tree") continue; foreach (var sr in c.GetComponentsInChildren<UnityEngine.SpriteRenderer>()) if (sr.sprite != null && sr.sprite.name == "F_Tree_Broadleaf" && tree == null) tree = c; } var tpos = (UnityEngine.Vector2)tree.position; '
Code '(b2) tree' ($TR + 'return "broadleaf at " + tpos;') | Out-Null
foreach ($s2 in @(@('behind_tree', '1.5f'), @('front_tree', '-0.6f'))) {
    Code ('(b2) tp ' + $s2[0]) ($P + $TR + (TP 'tpos.x' ('(tpos.y + ' + $s2[1] + ')')) + 'return "pos=" + p.transform.position + " tree=" + tpos;') | Out-Null
    Start-Sleep -Milliseconds 500
    Code ('(b2) shot ' + $s2[0]) ($P + $TR + (CamShot ('forest_play_' + $s2[0] + '.png') 'tpos.x' '(tpos.y + 2.5f)' '3.5') + 'return "pos=" + p.transform.position;') | Out-Null
}

# (e) evening look in play mode: dim the Global Light 2D, shoot the plaza and a forest edge, restore.
Code '(e) dim' 'var sl = UnityEngine.Object.FindFirstObjectByType<SceneLighting>(); var g = sl.globalLight; UnityEditor.SessionState.SetFloat("fe_i", g.intensity); UnityEditor.SessionState.SetString("fe_c", UnityEngine.JsonUtility.ToJson(g.color)); g.intensity = 0.35f; g.color = new UnityEngine.Color(0.55f, 0.6f, 0.85f); return "global " + g.name + " -> " + g.intensity + " " + g.color;' | Out-Null
Code '(e) tp' ($P + (TP '1.5f' '-6.5f') + 'return "pos=" + p.transform.position;') | Out-Null
Start-Sleep -Milliseconds 800
Code '(e) shot plaza' ($P + (CamShot 'forest_play_evening_plaza.png' '0f' '0f' '6') + 'return "ok";') | Out-Null
Code '(e) shot forest edge' ($P + (CamShot 'forest_play_evening_forest.png' '-4f' '-13.5f' '5') + 'return "ok";') | Out-Null
Code '(e) restore' 'var g = UnityEngine.Object.FindFirstObjectByType<SceneLighting>().globalLight; g.intensity = UnityEditor.SessionState.GetFloat("fe_i", 1f); g.color = UnityEngine.JsonUtility.FromJson<UnityEngine.Color>(UnityEditor.SessionState.GetString("fe_c", "{}")); return "global -> " + g.intensity + " " + g.color;' | Out-Null

# FEAT-003 (c) every NPC: player 0.9 below, TryInteract, dialogue open with the right speaker, then close.
$names = @('Elder Hollis', 'Brann the Smith', 'Mira the Merchant', 'Master Ren', 'Farmer Tomo', 'Little Mei', 'Grandma Lan', 'Fisher Bao', 'Old Sen', 'Thu the Net-Mender')
foreach ($n in $names) {
    Code ('(c) tp ' + $n) ($PI + 'DialogueInteractable d = null; foreach (var x in UnityEngine.Object.FindObjectsByType<DialogueInteractable>(UnityEngine.FindObjectsSortMode.None)) if (x.speakerName == "' + $n + '") d = x; var np = (UnityEngine.Vector2)d.transform.position; ' + (TP 'np.x' '(np.y - 0.9f)') + 'return "npc=" + np + " player=" + rb.position;') | Out-Null
    Start-Sleep -Milliseconds 600
    Code ('(c) talk ' + $n) ($PI + 'string cur = pi.Current != null ? pi.Current.name : "none"; bool ok = pi.TryInteract(); return "current=" + cur + " interact=" + ok + " open=" + dui.IsOpen + " name=" + dui.nameText.text + " expect=' + $n + ' match=" + (dui.IsOpen && dui.nameText.text == "' + $n + '");') | Out-Null
    Code ('(c) close ' + $n) 'DialogueUI.Instance.Close(); return "open=" + DialogueUI.Instance.IsOpen;' | Out-Null
    Start-Sleep -Milliseconds 300
}

Walk '(w1) pond from north' '10f' '-7f' '0f' '-4f' 1500 'y ~ -9.15 (pond box top -9.45 + r 0.3)'
Walk '(w1b) pond from north, clear of Pot_Jar' '9.4f' '-8.2f' '0f' '-4f' 1200 'y ~ -9.15'
Walk '(w2) pier' '13.5f' '-8.5f' '0f' '-4f' 1800 'y <= -12.2 (pier head box top -12.6 + 0.3 = -12.3)'
Walk '(w3) stream from west' '23f' '5f' '4f' '0f' 1500 'x ~ 25.15 (stream box -0.3)'
Walk '(w4) bridge' '23f' '-0.3f' '4f' '0f' 2600 'x >= 28.5 (crosses; hedge stops at ~29.7)'
Walk '(w5) stream from east' '29f' '5f' '-4f' '0f' 1200 'x ~ 27.85'

# Reachability flood fill from DefaultSpawn (0,-3), 0.25 u grid, OverlapCircle r 0.3 vs non-trigger colliders not on the player or an NPC.
$flood = $P + 'float step = 0.25f; float x0 = -30f, y0 = -20f; int nx = 241, ny = 161; var free = new bool[nx, ny]; var reach = new bool[nx, ny]; var hits = new UnityEngine.Collider2D[16]; var filter = new UnityEngine.ContactFilter2D(); filter.useTriggers = false; for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) { var q = new UnityEngine.Vector2(x0 + i * step, y0 + j * step); int n = UnityEngine.Physics2D.OverlapCircle(q, 0.3f, filter, hits); bool ok = true; for (int k = 0; k < n; k++) { var c = hits[k]; if (c.attachedRigidbody == rb || c.GetComponentInParent<DialogueInteractable>() != null) continue; ok = false; break; } free[i, j] = ok; } var qu = new System.Collections.Generic.Queue<UnityEngine.Vector2Int>(); int si = UnityEngine.Mathf.RoundToInt((0f - x0) / step), sj = UnityEngine.Mathf.RoundToInt((-3f - y0) / step); if (free[si, sj]) { reach[si, sj] = true; qu.Enqueue(new UnityEngine.Vector2Int(si, sj)); } int count = 0, freeCount = 0; foreach (var f in free) if (f) freeCount++; while (qu.Count > 0) { var c = qu.Dequeue(); count++; foreach (var dd in new[] { new UnityEngine.Vector2Int(1, 0), new UnityEngine.Vector2Int(-1, 0), new UnityEngine.Vector2Int(0, 1), new UnityEngine.Vector2Int(0, -1) }) { var nb = c + dd; if (nb.x < 0 || nb.y < 0 || nb.x >= nx || nb.y >= ny || reach[nb.x, nb.y] || !free[nb.x, nb.y]) continue; reach[nb.x, nb.y] = true; qu.Enqueue(nb); } } System.Func<UnityEngine.Vector2, float> nearest = (t) => { float best = 999f; for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) if (reach[i, j]) { float dist = UnityEngine.Vector2.Distance(t, new UnityEngine.Vector2(x0 + i * step, y0 + j * step)); if (dist < best) best = dist; } return best; }; System.Func<float, string> ok25 = (d) => d.ToString("0.00") + (d <= 0.25f ? " OK" : " FAR"); string r = "reachableCells=" + count + " freeCells=" + freeCount + " | "; foreach (var d in UnityEngine.Object.FindObjectsByType<DialogueInteractable>(UnityEngine.FindObjectsSortMode.None)) r += d.speakerName + "=" + ok25(nearest(d.transform.position)) + "; "; var board = UnityEngine.Object.FindFirstObjectByType<DummyInteractable>(); var dummy = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>(); var portal = UnityEngine.Object.FindFirstObjectByType<PortalInteractable>(); r += "board=" + ok25(nearest(board.transform.position + UnityEngine.Vector3.down * 0.5f)) + " (0.5 below its base); dummyYard(-16,-12)=" + ok25(nearest(new UnityEngine.Vector2(-16f, -12f))) + "; portal=" + ok25(nearest(portal.transform.position)) + "; pierHead(13.5,-12.25)=" + ok25(nearest(new UnityEngine.Vector2(13.5f, -12.25f))) + "; eastBank(29,-0.3)=" + ok25(nearest(new UnityEngine.Vector2(29f, -0.3f))) + "; eastBankN(29,15)=" + ok25(nearest(new UnityEngine.Vector2(29f, 15f))) + "; eastBankS(29,-15)=" + ok25(nearest(new UnityEngine.Vector2(29f, -15f))) + "; pondCentre(10.5,-12)=" + nearest(new UnityEngine.Vector2(10.5f, -12f)).ToString("0.00") + "; streamCentre(26.5,8)=" + nearest(new UnityEngine.Vector2(26.5f, 8f)).ToString("0.00"); return r;'
Code '(f) reachability' $flood | Out-Null

# (d) dummy strike updates the readout.
Code '(d) dummy' ('var d = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>(); float before = d.Accumulated; d.ReceiveStrike(5f, false, (UnityEngine.Vector2)d.transform.position + UnityEngine.Vector2.up); var r = UnityEngine.Object.FindFirstObjectByType<DamageTestReadout>(); return "accumulated " + before + " -> " + d.Accumulated + " readout=" + r.label.text.Replace("\n", " | ");') | Out-Null

# (l) lights and shadows on the tile ground in play mode (plaza lamp + forge, shadow-casting lights).
Code '(l) tp plaza' ($P + (TP '-3f' '-2.5f') + 'return "pos=" + p.transform.position;') | Out-Null
Start-Sleep -Milliseconds 500
Code '(l) shot plaza' ($P + (CamShot 'forest_play_plaza_light.png' '-3f' '1f' '5') + 'return "ok";') | Out-Null
Code '(l) shot forge' ($P + (CamShot 'forest_play_forge_light.png' '-15f' '4f' '4') + 'return "ok";') | Out-Null

# (g) M travel round trip (OpenList + Confirm both ways), no death back in the village, portal prompt.
Code '(g) open list to arena' ($PG + 'bool o = tm.OpenList("BossArena", "FromVillage"); string sel = tm.SelectedScene; bool c = tm.Confirm(); return "open=" + o + " selected=" + sel + " confirm=" + c;') | Out-Null
Start-Sleep -Seconds 4
Code '(g) in arena' ($PG + 'return "scene=" + TravelService.CurrentScene + " pos=" + p.transform.position;') | Out-Null
Log ('(g) arena console: ' + (McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 20 })) | Out-Null
Code '(g) back to village' ($PG + 'bool o = tm.OpenList("Village", "FromArena"); string sel = tm.SelectedScene; bool c = tm.Confirm(); return "open=" + o + " selected=" + sel + " confirm=" + c;') | Out-Null
Start-Sleep -Seconds 4
Code '(g) in village' ($PG + 'SpawnPoint fa = null; foreach (var s in UnityEngine.Object.FindObjectsByType<SpawnPoint>(UnityEngine.FindObjectsSortMode.None)) if (s.id == "FromArena") fa = s; bool hit = ph.TryDamage(5); return "scene=" + TravelService.CurrentScene + " pos=" + p.transform.position + " fromArenaSpawn=" + (fa != null ? fa.transform.position.ToString() : "none") + " tryDamage5=" + hit + " hp=" + ph.Current + "/" + ph.Max;') | Out-Null
Code '(g) portal tp' ($P + (TP '0f' '-16.6f') + 'return "ok";') | Out-Null
Start-Sleep -Milliseconds 800
Code '(g) portal prompt' ($PG + 'var pi = p.GetComponent<PlayerInteractor>(); bool isPortal = pi.Current is PortalInteractable; bool ok = pi.TryInteract(); string sel = tm.SelectedScene; bool open = tm.IsOpen; tm.Close(); return "currentIsPortal=" + isPortal + " interact=" + ok + " menuOpen=" + open + " selected=" + sel;') | Out-Null

StopPlay
Log ('console after session: ' + (McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 20 })) | Out-Null
if (Test-Path e:/Demo/Assets/Screenshots) { Log 'Assets/Screenshots exists' | Out-Null } else { Log 'no Assets/Screenshots folder' | Out-Null }
Log 'END play' | Out-Null
