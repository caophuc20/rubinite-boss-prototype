# Village-art play-mode checks: no exceptions, Y-sort behind/in front of houses (screenshots), every NPC dialogue via
# PlayerInteractor.TryInteract(), dummy strike, reachability flood fill, house/gate collision, portal/M round trip, no death.
# Log: e:/Demo/Temp/mcp_log_art.txt
. e:/Demo/.agents/tools/art_common.ps1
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
function CamShot([string]$file, [string]$x, [string]$y, [string]$size) {
    return ' var sgo = new UnityEngine.GameObject("TempShotCamera"); var scam = sgo.AddComponent<UnityEngine.Camera>(); sgo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); scam.orthographic = true; scam.orthographicSize = ' + $size + 'f; scam.transform.position = new UnityEngine.Vector3(' + $x + ', ' + $y + ', -10f); scam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; scam.backgroundColor = UnityEngine.Color.black; var srt = new UnityEngine.RenderTexture(1280, 720, 24); scam.targetTexture = srt; scam.Render(); var sprev = UnityEngine.RenderTexture.active; UnityEngine.RenderTexture.active = srt; var stex = new UnityEngine.Texture2D(1280, 720, UnityEngine.TextureFormat.RGB24, false); stex.ReadPixels(new UnityEngine.Rect(0, 0, 1280, 720), 0, 0); stex.Apply(); UnityEngine.RenderTexture.active = sprev; System.IO.File.WriteAllBytes("e:/Demo/Temp/Screenshots/' + $file + '", stex.EncodeToPNG()); scam.targetTexture = null; UnityEngine.Object.DestroyImmediate(stex); UnityEngine.Object.DestroyImmediate(sgo); srt.Release(); UnityEngine.Object.DestroyImmediate(srt); '
}
$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var ph = p.GetComponent<PlayerHealth>(); var pc = p.GetComponent<PlayerController>(); var pi = p.GetComponent<PlayerInteractor>(); var dui = DialogueUI.Instance; var tm = TravelMenuUI.Instance; '
function TP([string]$x, [string]$y) { return 'var tp = new UnityEngine.Vector2(' + $x + ', ' + $y + '); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; ' }

Log ('==== art play run ' + (Get-Date -Format 's')) | Out-Null
McpCall 'read_console' @{ action = 'clear' } | Out-Null

if (-not (StartPlay 'Assets/Scenes/Village.unity')) { Log 'PLAY FAILED (village) - play checks unverified' | Out-Null; return }
Start-Sleep -Seconds 5
Log ('(a) console after 5 s: ' + (McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 30 })) | Out-Null
Code '(g0) no death' ($P + 'bool hit = ph.TryDamage(5); return "scene=" + TravelService.CurrentScene + " tryDamage5=" + hit + " hp=" + ph.Current + "/" + ph.Max + " inv=" + ph.Invulnerable;') | Out-Null

# (b) Y-sort: behind / in front of House_A and Home_NE1 (stairX 9.70).
Code '(b) behind A' ($P + (TP '0f' '12.5f') + 'return "pos=" + p.transform.position;') | Out-Null
Start-Sleep -Milliseconds 400
Code '(b) shot behind A' ($P + (CamShot 'art_play_behind.png' '0f' '12f' '4') + 'return "pos=" + p.transform.position;') | Out-Null
Code '(b) front A' ($P + (TP '-1.2f' '9.6f') + 'return "pos=" + p.transform.position;') | Out-Null
Start-Sleep -Milliseconds 400
Code '(b) shot front A' ($P + (CamShot 'art_play_front.png' '0f' '12f' '4') + 'return "pos=" + p.transform.position;') | Out-Null
Code '(b) behind NE1' ($P + (TP '9.7f' '11.5f') + 'return "pos=" + p.transform.position;') | Out-Null
Start-Sleep -Milliseconds 400
Code '(b) shot behind NE1' ($P + (CamShot 'art_play_behind_ne1.png' '9.7f' '11.5f' '3.5') + 'return "pos=" + p.transform.position;') | Out-Null
Code '(b) front NE1' ($P + (TP '9.0f' '9.2f') + 'return "pos=" + p.transform.position;') | Out-Null
Start-Sleep -Milliseconds 400
Code '(b) shot front NE1' ($P + (CamShot 'art_play_front_ne1.png' '9.7f' '11.5f' '3.5') + 'return "pos=" + p.transform.position;') | Out-Null

# (c) every NPC: player 0.9 below, TryInteract, dialogue open with the right speaker, then close.
$names = @('Elder Hollis', 'Brann the Smith', 'Mira the Merchant', 'Master Ren', 'Farmer Tomo', 'Little Mei', 'Grandma Lan', 'Fisher Bao')
foreach ($n in $names) {
    Code ('(c) tp ' + $n) ($P + 'DialogueInteractable d = null; foreach (var x in UnityEngine.Object.FindObjectsByType<DialogueInteractable>(UnityEngine.FindObjectsSortMode.None)) if (x.speakerName == "' + $n + '") d = x; var np = (UnityEngine.Vector2)d.transform.position; ' + (TP 'np.x' '(np.y - 0.9f)') + 'return "npc=" + np + " player=" + rb.position;') | Out-Null
    Start-Sleep -Milliseconds 600
    Code ('(c) talk ' + $n) ($P + 'string cur = pi.Current != null ? pi.Current.name : "none"; bool ok = pi.TryInteract(); return "current=" + cur + " interact=" + ok + " open=" + dui.IsOpen + " name=" + dui.nameText.text + " expect=' + $n + ' match=" + (dui.IsOpen && dui.nameText.text == "' + $n + '");') | Out-Null
    Code ('(c) close ' + $n) 'DialogueUI.Instance.Close(); return "open=" + DialogueUI.Instance.IsOpen;' | Out-Null
    Start-Sleep -Milliseconds 300
}

# (d) dummy strike
Code '(d) dummy' ('var d = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>(); float before = d.Accumulated; d.ReceiveStrike(5f, false, (UnityEngine.Vector2)d.transform.position + UnityEngine.Vector2.up); float f = d.body.material.GetFloat("_FlashAmount"); var r = UnityEngine.Object.FindFirstObjectByType<DamageTestReadout>(); return "accumulated " + before + " -> " + d.Accumulated + " flash=" + f + " readout=" + r.label.text.Replace("\n", " | ");') | Out-Null

# (e) reachability flood fill from DefaultSpawn (0,-3), 0.25 u grid, OverlapCircle r 0.3 vs non-trigger colliders not on the player or an NPC.
$flood = $P + 'float step = 0.25f; float x0 = -30f, y0 = -20f; int nx = 241, ny = 161; var free = new bool[nx, ny]; var reach = new bool[nx, ny]; var hits = new UnityEngine.Collider2D[16]; var filter = new UnityEngine.ContactFilter2D(); filter.useTriggers = false; for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) { var q = new UnityEngine.Vector2(x0 + i * step, y0 + j * step); int n = UnityEngine.Physics2D.OverlapCircle(q, 0.3f, filter, hits); bool ok = true; for (int k = 0; k < n; k++) { var c = hits[k]; if (c.attachedRigidbody == rb || c.GetComponentInParent<DialogueInteractable>() != null) continue; ok = false; break; } free[i, j] = ok; } var qu = new System.Collections.Generic.Queue<UnityEngine.Vector2Int>(); int si = UnityEngine.Mathf.RoundToInt((0f - x0) / step), sj = UnityEngine.Mathf.RoundToInt((-3f - y0) / step); if (free[si, sj]) { reach[si, sj] = true; qu.Enqueue(new UnityEngine.Vector2Int(si, sj)); } int count = 0; while (qu.Count > 0) { var c = qu.Dequeue(); count++; foreach (var dd in new[] { new UnityEngine.Vector2Int(1, 0), new UnityEngine.Vector2Int(-1, 0), new UnityEngine.Vector2Int(0, 1), new UnityEngine.Vector2Int(0, -1) }) { var nb = c + dd; if (nb.x < 0 || nb.y < 0 || nb.x >= nx || nb.y >= ny || reach[nb.x, nb.y] || !free[nb.x, nb.y]) continue; reach[nb.x, nb.y] = true; qu.Enqueue(nb); } } System.Func<UnityEngine.Vector2, float> nearest = (t) => { float best = 999f; for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) if (reach[i, j]) { float dist = UnityEngine.Vector2.Distance(t, new UnityEngine.Vector2(x0 + i * step, y0 + j * step)); if (dist < best) best = dist; } return best; }; System.Func<UnityEngine.Vector2, bool> at = (t) => { int i = UnityEngine.Mathf.RoundToInt((t.x - x0) / step), j = UnityEngine.Mathf.RoundToInt((t.y - y0) / step); return reach[i, j]; }; string r = "reachableCells=" + count + " | "; foreach (var d in UnityEngine.Object.FindObjectsByType<DialogueInteractable>(UnityEngine.FindObjectsSortMode.None)) { float nd = nearest(d.transform.position); r += d.speakerName + "=" + nd.ToString("0.00") + (nd <= 0.7f ? " OK" : " FAR") + "; "; } var board = UnityEngine.Object.FindFirstObjectByType<DummyInteractable>(); var dummy = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>(); var portal = UnityEngine.Object.FindFirstObjectByType<PortalInteractable>(); float bd = nearest(board.transform.position), dmd = nearest(dummy.transform.position), pd = nearest(portal.transform.position); r += "board=" + bd.ToString("0.00") + (bd <= 0.7f ? " OK" : " FAR") + "; dummy=" + dmd.ToString("0.00") + (dmd <= 0.7f ? " OK" : " FAR") + "; portal=" + pd.ToString("0.00") + (pd <= 0.7f ? " OK" : " FAR") + " | building centres reachable: "; foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.BoxCollider2D>(UnityEngine.FindObjectsSortMode.None)) { if (b.transform.parent == null || (b.transform.parent.name != "Buildings" && b.transform.parent.name != "Homes")) continue; r += b.name + "=" + at(b.bounds.center) + " "; } return r;'
Code '(e) reachability' $flood | Out-Null

# (f) walking into House_A's base (x -1.5, inside the span; Elder stands at x 0) and through the dojo gate / against the fence.
function Walk([string]$label, [string]$sx, [string]$sy, [string]$vx, [string]$vy, [int]$ms, [string]$expect) {
    Code ($label + ' start') ($P + (TP $sx $sy) + 'pc.enabled = false; rb.linearVelocity = new UnityEngine.Vector2(' + $vx + ', ' + $vy + '); return "start=" + rb.position;') | Out-Null
    for ($t = 0; $t -lt $ms; $t += 100) {
        McpCall 'execute_code' @{ action = 'execute'; code = 'var rb = UnityEngine.GameObject.FindWithTag("Player").GetComponent<UnityEngine.Rigidbody2D>(); rb.linearVelocity = new UnityEngine.Vector2(' + $vx + ', ' + $vy + '); return "ok";' } | Out-Null
        Start-Sleep -Milliseconds 100
    }
    Code ($label + ' end') ($P + 'rb.linearVelocity = UnityEngine.Vector2.zero; pc.enabled = true; return "end=" + rb.position + " expect ' + $expect + '";') | Out-Null
}
Walk '(f) into A' '-1.5f' '9.3f' '0f' '4f' 800 'y < 10.0 (blocked at ~9.7)'
Walk '(f) into NE2' '15.5f' '9.0f' '0f' '4f' 800 'y < 9.4'
Walk '(f) through dojo gate' '-12.2f' '-6.5f' '0f' '-4f' 1200 'y < -9 (passes the gate)'
Walk '(f) into dojo fence' '-15.5f' '-6.5f' '0f' '-4f' 1000 'y > -8 (blocked by the north fence)'
Walk '(f) into dojo hall' '-17.0f' '-12.0f' '0f' '4f' 1000 'y < -10.6 (blocked by the hall base)'

# (g) portal / M round trip.
Code '(g) open list to arena' ($P + 'bool o = tm.OpenList("BossArena", "FromVillage"); string sel = tm.SelectedScene; bool c = tm.Confirm(); return "open=" + o + " selected=" + sel + " confirm=" + c;') | Out-Null
Start-Sleep -Seconds 4
Code '(g) in arena' ($P + 'return "scene=" + TravelService.CurrentScene + " pos=" + p.transform.position;') | Out-Null
Log ('(g) arena console: ' + (McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 20 })) | Out-Null
Code '(g) back to village' ($P + 'bool o = tm.OpenList("Village", "FromArena"); string sel = tm.SelectedScene; bool c = tm.Confirm(); return "open=" + o + " selected=" + sel + " confirm=" + c;') | Out-Null
Start-Sleep -Seconds 4
Code '(g) in village' ($P + 'bool hit = ph.TryDamage(5); return "scene=" + TravelService.CurrentScene + " pos=" + p.transform.position + " tryDamage5=" + hit + " hp=" + ph.Current + "/" + ph.Max;') | Out-Null
Code '(g) portal interact' ($P + (TP '0f' '-16.6f') + 'return "ok";') | Out-Null
Start-Sleep -Milliseconds 800
Code '(g) portal prompt' ($P + 'bool isPortal = pi.Current is PortalInteractable; bool ok = pi.TryInteract(); string sel = tm.SelectedScene; bool open = tm.IsOpen; tm.Close(); return "currentIsPortal=" + isPortal + " interact=" + ok + " menuOpen=" + open + " selected=" + sel;') | Out-Null
StopPlay
Log ('console after session: ' + (McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 20 })) | Out-Null
if (Test-Path e:/Demo/Assets/Screenshots) { Log 'Assets/Screenshots exists' | Out-Null } else { Log 'no Assets/Screenshots folder' | Out-Null }
Log 'END play' | Out-Null
