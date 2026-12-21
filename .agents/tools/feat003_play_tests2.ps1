# FEAT-003 follow-up checks: dummy close-up with both weak points, damage-number screenshot, break -> rebuild timing,
# flash reset, Y-sort partly behind the Blacksmith. Results go to e:/Demo/Temp/mcp_log3.txt.
# Note: Windows PowerShell 5.1 Start-Sleep -Seconds takes an int (0.5 rounds to 0), so this script uses -Milliseconds.
. e:/Demo/.agents/tools/mcp.ps1
$L = 'e:/Demo/Temp/mcp_log3.txt'
$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var pc = p.GetComponent<PlayerController>(); '
$D = 'var dummy = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>(); var readout = UnityEngine.Object.FindFirstObjectByType<DamageTestReadout>(); var anim = dummy.animator; System.Func<string> st = () => { var h = anim.GetCurrentAnimatorStateInfo(0).shortNameHash; return h == UnityEngine.Animator.StringToHash("Idle") ? "Idle" : h == UnityEngine.Animator.StringToHash("Hit") ? "Hit" : h == UnityEngine.Animator.StringToHash("Breaking") ? "Breaking" : "?"; }; System.Func<string> fl = () => dummy.body.material.HasProperty("_FlashAmount") ? dummy.body.material.GetFloat("_FlashAmount").ToString("0.##") : "n/a"; '
function TP([string]$x, [string]$y) { return 'var tp = new UnityEngine.Vector2(' + $x + 'f, ' + $y + 'f); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; ' }
function Code([string]$label, [string]$code) { McpCode $label $code $L }
function Shot([string]$name) { $r = McpCall 'manage_camera' @{ action = 'screenshot'; screenshot_file_name = $name }; Add-Content $L ("shot " + $name + ": " + $r) }
function Playing { McpCall 'execute_code' @{ action = 'execute'; code = 'return UnityEditor.EditorApplication.isPlaying + "|" + UnityEngine.Time.frameCount;' } }

Add-Content $L ('==== run2 ' + (Get-Date -Format 's'))
Code 'open village' 'if (UnityEditor.EditorApplication.isPlaying) return "already playing"; var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Village.unity"); return s.path + " dirty=" + s.isDirty;'
$ok = (Playing) -match 'True\|'
for ($attempt = 0; $attempt -lt 2 -and -not $ok; $attempt++) {
    if ($attempt -gt 0) { Start-Sleep -Seconds 5 }
    McpCall 'manage_editor' @{ action = 'play' } | Out-Null
    Start-Sleep -Seconds 1
    $stable = 0
    for ($i = 0; $i -lt 10; $i++) {
        Start-Sleep -Milliseconds 500
        $s = Playing
        if ($s -match 'True\|') { $stable++ } else { $stable = 0 }
        if ($stable -ge 2) { $ok = $true; break }
    }
    Add-Content $L "attempt $attempt stable=$ok last=$s"
}
if (-not $ok) { Add-Content $L 'PLAY FAILED'; return }

Code 'Y1 partly behind blacksmith' ($P + (TP '-13.5' '6.6') + 'return "ok";')
Start-Sleep -Milliseconds 1200
Shot 'feat003_ysort_behind2'

Code 'C1 dojo close-up' ($P + $D + (TP '-14.6' '-13.5') + 'pc.SetFacing(UnityEngine.Vector2.left); UnityEngine.Camera.main.orthographicSize = 2.5f; dummy.weakPoints.Expose(2, 4.5f); string w = ""; foreach (var x in dummy.weakPoints.points) w += x.transform.position.ToString("F2") + " exposed=" + x.IsExposed + " inSprite=" + dummy.body.bounds.Contains(new UnityEngine.Vector3(x.transform.position.x, x.transform.position.y, dummy.body.bounds.center.z)) + "; "; return w + " sprite=" + dummy.body.bounds;')
Start-Sleep -Milliseconds 1200
Shot 'feat003_dummy_weakpoints'
Start-Sleep -Milliseconds 300
Code 'C2 shatter' ($P + $D + 'readout.ResetStats(); var w = dummy.weakPoints.points[0]; w.Shatter(); return "flash=" + fl() + " " + readout.label.text.Replace("\n", " | ");')
Start-Sleep -Milliseconds 120
Shot 'feat003_dojo_damage2'
Code 'C3 after shot' ($P + $D + 'string labels = ""; foreach (var dn in UnityEngine.Object.FindObjectsByType<DamageNumber>(UnityEngine.FindObjectsSortMode.None)) labels += "[" + dn.Label.Replace("\n", "\\n") + "]"; return "numbers=" + labels + " anim=" + st() + " flash=" + fl();')
Code 'C4 camera back' 'UnityEngine.Camera.main.orthographicSize = 7f; foreach (var x in UnityEngine.Object.FindFirstObjectByType<TrainingDummy>().weakPoints.points) x.Close(); return "ok";'
Start-Sleep -Milliseconds 800
Code 'B1 break' ($P + $D + 'float need = 100f - dummy.Accumulated; dummy.ReceiveStrike(need, false, dummy.transform.position); return "dealt=" + need.ToString("0.##") + " broken=" + dummy.IsBroken + " canBeStruck=" + dummy.CanBeStruck + " t=" + UnityEngine.Time.time.ToString("0.00");')
$t0 = Get-Date
$seen = @()
for ($i = 0; $i -lt 40; $i++) {
    Start-Sleep -Milliseconds 250
    $r = McpCall 'execute_code' @{ action = 'execute'; code = ($D + 'return "broken=" + dummy.IsBroken + " anim=" + st() + " flash=" + fl() + " acc=" + dummy.Accumulated + " t=" + UnityEngine.Time.time.ToString("0.00");') }
    if ($r -match '"result":"([^"]+)"') { $seen += $matches[1] }
    if ($r -match 'broken=False') { break }
}
Add-Content $L ("B2 wall " + ((Get-Date) - $t0).TotalSeconds.ToString('0.0') + " s samples: " + ($seen -join ' || '))
Code 'B3 after rebuild' ($P + $D + 'return "anim=" + st() + " canBeStruck=" + dummy.CanBeStruck + " observable=" + dummy.Observable + " acc=" + dummy.Accumulated;')

McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 50 } | ForEach-Object { Add-Content $L ('console: ' + $_) }
McpCall 'manage_editor' @{ action = 'stop' } | ForEach-Object { Add-Content $L ('stop: ' + $_) }
