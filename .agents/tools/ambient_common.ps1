# Shared helpers for the ambient VFX checks (waterfall / caustics / rain). Log: e:/Demo/Temp/mcp_log_ambient.txt
. e:/Demo/.agents/tools/art_common.ps1
$L = 'e:/Demo/Temp/mcp_log_ambient.txt'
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
# Code camera render to e:/Demo/Temp/Screenshots/<file> (JPEG). Renders like the game camera, so the rain child of the
# Main Camera is only in the shot when the temp camera sees it (it is placed at the same x/y).
function CamShot([string]$file, [string]$x, [string]$y, [string]$size, [int]$w = 1280, [int]$h = 720) {
    return ' var sgo = new UnityEngine.GameObject("TempShotCamera"); var scam = sgo.AddComponent<UnityEngine.Camera>(); sgo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); scam.orthographic = true; scam.orthographicSize = ' + $size + 'f; scam.transform.position = new UnityEngine.Vector3(' + $x + ', ' + $y + ', -10f); scam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; scam.backgroundColor = UnityEngine.Color.black; var srt = new UnityEngine.RenderTexture(' + $w + ', ' + $h + ', 24); scam.targetTexture = srt; scam.Render(); var sprev = UnityEngine.RenderTexture.active; UnityEngine.RenderTexture.active = srt; var stex = new UnityEngine.Texture2D(' + $w + ', ' + $h + ', UnityEngine.TextureFormat.RGB24, false); stex.ReadPixels(new UnityEngine.Rect(0, 0, ' + $w + ', ' + $h + '), 0, 0); stex.Apply(); UnityEngine.RenderTexture.active = sprev; System.IO.File.WriteAllBytes("e:/Demo/Temp/Screenshots/' + $file + '", stex.EncodeToJPG(85)); scam.targetTexture = null; UnityEngine.Object.DestroyImmediate(stex); UnityEngine.Object.DestroyImmediate(sgo); srt.Release(); UnityEngine.Object.DestroyImmediate(srt); '
}
# Render through the real Main Camera (includes its Rain child exactly as the player sees it, minus the overlay HUD).
function MainCamShot([string]$file, [int]$w = 1280, [int]$h = 720) {
    return ' var mcam = UnityEngine.Camera.main; var srt = new UnityEngine.RenderTexture(' + $w + ', ' + $h + ', 24); var oldT = mcam.targetTexture; mcam.targetTexture = srt; mcam.Render(); var sprev = UnityEngine.RenderTexture.active; UnityEngine.RenderTexture.active = srt; var stex = new UnityEngine.Texture2D(' + $w + ', ' + $h + ', UnityEngine.TextureFormat.RGB24, false); stex.ReadPixels(new UnityEngine.Rect(0, 0, ' + $w + ', ' + $h + '), 0, 0); stex.Apply(); UnityEngine.RenderTexture.active = sprev; System.IO.File.WriteAllBytes("e:/Demo/Temp/Screenshots/' + $file + '", stex.EncodeToJPG(85)); mcam.targetTexture = oldT; UnityEngine.Object.DestroyImmediate(stex); srt.Release(); UnityEngine.Object.DestroyImmediate(srt); '
}
$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var pc = p.GetComponent<PlayerController>(); System.Func<float, float, UnityEngine.Vector2> W = (px, py) => SakuraLayout.PixelToWorld(px, py); '
function TP([string]$x, [string]$y) { return 'var tp = W(' + $x + 'f, ' + $y + 'f); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; ' }
function TPW([string]$x, [string]$y) { return 'var tp = new UnityEngine.Vector2(' + $x + 'f, ' + $y + 'f); rb.position = tp; p.transform.position = tp; rb.linearVelocity = UnityEngine.Vector2.zero; ' }
