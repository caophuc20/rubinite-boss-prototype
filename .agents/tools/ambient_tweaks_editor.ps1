# Ambient tweaks editor run: compile, the three builders, scene facts (rain default, rain / caustics settings).
# Log: e:/Demo/Temp/mcp_log_ambient_tweaks.txt
param([switch]$NoBuild)
. e:/Demo/.agents/tools/ambient_common.ps1
$L = 'e:/Demo/Temp/mcp_log_ambient_tweaks.txt'
Log ('==== ambient tweaks editor run ' + (Get-Date -Format 's')) | Out-Null
Compile | Out-Null
if (-not $NoBuild) {
    foreach ($b in @(@('Village', 'Tools/Build Village'), @('BossArena', 'Tools/Build Boss Arena'), @('SakuraFalls', 'Tools/Build Sakura Falls'))) {
        McpCall 'read_console' @{ action = 'clear' } | Out-Null
        Log ('menu ' + $b[0] + ': ' + (McpCall 'execute_menu_item' @{ menu_path = $b[1] })) | Out-Null
        WaitReady
        Code ($b[0] + ' dirty') 'var s = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene(); return s.path + " dirty=" + s.isDirty;' | Out-Null
        Log ('build log ' + $b[0] + ': ' + (McpCall 'read_console' @{ action = 'get'; types = @('log', 'error', 'warning'); format = 'plain'; count = 20 })) | Out-Null
    }
}
$facts = 'var sb = new System.Text.StringBuilder(); foreach (var path in new[] { "Assets/Scenes/Village.unity", "Assets/Scenes/BossArena.unity", "Assets/Scenes/SakuraFalls.unity" }) { var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path); var sl = UnityEngine.Object.FindFirstObjectByType<SceneLighting>(); var rain = UnityEngine.Object.FindFirstObjectByType<RainWeather>(UnityEngine.FindObjectsInactive.Include); sb.Append(path + ": rainEnabled=" + sl.rainEnabled + " rainActive=" + (rain != null && rain.gameObject.activeSelf) + " litGlobal=" + sl.litGlobalIntensity + " rainMul=" + sl.rainGlobalMultiplier + (rain != null ? " rain speed=" + rain.playbackSpeed + " tileScale=" + rain.tileScale + " alpha=" + rain.tint.a : "") + " loops:"); foreach (var l in UnityEngine.Object.FindObjectsByType<AmbientSpriteLoop>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.InstanceID)) { var sr = l.GetComponent<UnityEngine.SpriteRenderer>(); sb.Append(" [" + l.transform.parent.name + "/" + l.name + " speed=" + l.playbackSpeed + " scale=" + l.transform.lossyScale.x.ToString("0.##") + " size=" + sr.size + " world=" + (sr.drawMode == UnityEngine.SpriteDrawMode.Tiled ? (sr.size * l.transform.lossyScale.x).ToString() : "-") + " tile=" + (sr.sprite != null ? (sr.sprite.bounds.size.x * l.transform.lossyScale.x).ToString("0.00") : "?") + " alpha=" + sr.color.a + "]"); } sb.Append(" dirty=" + s.isDirty + " | "); } return sb.ToString();'
Code 'scene facts' $facts | Out-Null
Console 'end' | Out-Null
Log 'END ambient tweaks editor' | Out-Null
