# Caustics toggle editor run: compile, the three builders, scene facts (causticsEnabled, registered caustics, alpha).
# Log: e:/Demo/Temp/mcp_log_caustics.txt
param([switch]$NoBuild)
. e:/Demo/.agents/tools/ambient_common.ps1
$L = 'e:/Demo/Temp/mcp_log_caustics.txt'
Log ('==== caustics editor run ' + (Get-Date -Format 's')) | Out-Null
Compile | Out-Null
$p = Playing
if ($p -match 'True\|') { Log 'EDITOR IS PLAYING - builds skipped' | Out-Null; return }
if (-not $NoBuild) {
    foreach ($b in @(@('Village', 'Tools/Build Village'), @('BossArena', 'Tools/Build Boss Arena'), @('SakuraFalls', 'Tools/Build Sakura Falls'))) {
        McpCall 'read_console' @{ action = 'clear' } | Out-Null
        Log ('menu ' + $b[0] + ': ' + (McpCall 'execute_menu_item' @{ menu_path = $b[1] })) | Out-Null
        WaitReady
        Code ($b[0] + ' dirty') 'var s = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene(); return s.path + " dirty=" + s.isDirty;' | Out-Null
        Log ('build log ' + $b[0] + ': ' + (McpCall 'read_console' @{ action = 'get'; types = @('log', 'error', 'warning'); format = 'plain'; count = 20 })) | Out-Null
    }
}
$facts = 'var sb = new System.Text.StringBuilder(); foreach (var path in new[] { "Assets/Scenes/Village.unity", "Assets/Scenes/BossArena.unity", "Assets/Scenes/SakuraFalls.unity" }) { var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path); var sl = UnityEngine.Object.FindFirstObjectByType<SceneLighting>(); sb.Append(path + ": causticsEnabled=" + sl.causticsEnabled + " registered=" + (sl.caustics == null ? -1 : sl.caustics.Length) + " ["); if (sl.caustics != null) foreach (var c in sl.caustics) { if (c == null) { sb.Append("null; "); continue; } var sr = c.GetComponent<UnityEngine.SpriteRenderer>(); sb.Append(c.transform.parent.name + "/" + c.name + " active=" + c.activeSelf + " alpha=" + sr.color.a.ToString("0.00") + "; "); } int all = 0; foreach (var l in UnityEngine.Object.FindObjectsByType<AmbientSpriteLoop>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.InstanceID)) if (l.name == "LakeCaustics" || l.name == "Tiles") all++; sb.Append("] causticsLoopsInScene=" + all + " rainEnabled=" + sl.rainEnabled + " dirty=" + s.isDirty + " | "); } return sb.ToString();'
Code 'scene facts' $facts | Out-Null
Console 'end' | Out-Null
Log 'END caustics editor' | Out-Null
