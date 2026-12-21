# Diagnostic: portal prompt detection over several frames after teleporting next to the portal.
. e:/Demo/.agents/tools/mcp.ps1
$L = 'e:/Demo/Temp/mcp_log3.txt'
function Code([string]$label, [string]$code) { McpCode $label $code $L }
function Playing { McpCall 'execute_code' @{ action = 'execute'; code = 'return UnityEditor.EditorApplication.isPlaying + "|" + UnityEngine.Time.frameCount;' } }
$ok = (Playing) -match 'True\|'
for ($attempt = 0; $attempt -lt 2 -and -not $ok; $attempt++) {
    if ($attempt -gt 0) { Start-Sleep 5 }
    McpCall 'manage_editor' @{ action = 'play' } | Out-Null
    Start-Sleep 1
    $stable = 0
    for ($i = 0; $i -lt 10; $i++) { Start-Sleep 0.5; $s = Playing; if ($s -match 'True\|') { $stable++ } else { $stable = 0 }; if ($stable -ge 2) { $ok = $true; break } }
}
if (-not $ok) { Add-Content $L 'PLAY FAILED'; return }
$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var ph = p.GetComponent<PlayerHealth>(); var pi = p.GetComponent<PlayerInteractor>(); var portal = UnityEngine.Object.FindFirstObjectByType<PortalInteractable>(); var bc = UnityEngine.Object.FindFirstObjectByType<BossController>(); '
$D = 'return "frame=" + UnityEngine.Time.frameCount + " pos=" + p.transform.position + " rb=" + rb.position + " dist=" + UnityEngine.Vector2.Distance(p.transform.position, portal.transform.position).ToString("0.00") + " all=" + Interactable.All.Count + " portalEnabled=" + portal.isActiveAndEnabled + " can=" + portal.CanInteract + " blocked=" + InputGate.IsBlocked + " dead=" + ph.IsDead + " current=" + (pi.Current != null) + " prompt=" + pi.promptRoot.activeSelf + " piEnabled=" + pi.isActiveAndEnabled + " boss=" + bc.State + " ts=" + UnityEngine.Time.timeScale;'
Code 'D0' ($P + $D)
Start-Sleep 3
Code 'D0b' ($P + $D)
Code 'D1 teleport' ($P + 'ph.Invulnerable = true; var pos = new UnityEngine.Vector2(0f, -7.5f); rb.position = pos; p.transform.position = pos; rb.linearVelocity = UnityEngine.Vector2.zero; ' + $D)
for ($i = 0; $i -lt 6; $i++) { Start-Sleep 0.4; Code ('D' + (2 + $i)) ($P + $D) }
McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 20 } | ForEach-Object { Add-Content $L ('console: ' + $_) }
McpCall 'manage_editor' @{ action = 'stop' } | Out-Null

