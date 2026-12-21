# Integration (fixer) edit-mode checks: compile, the three builder menus, build settings, hierarchy facts for both scenes.
# Results go to e:/Demo/Temp/mcp_log_integ.txt.
. e:/Demo/.agents/tools/mcp.ps1
$L = 'e:/Demo/Temp/mcp_log_integ.txt'
function Code([string]$label, [string]$code) { McpCode $label $code $L }
function Log([string]$s) { Add-Content $L $s }
function Console([string]$label) { $r = McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 50 }; Log ("console " + $label + ": " + $r) }
function WaitReady {
    for ($i = 0; $i -lt 120; $i++) {
        $r = McpCall 'execute_code' @{ action = 'execute'; code = 'return UnityEditor.EditorApplication.isCompiling + "|" + UnityEditor.EditorApplication.isUpdating;' }
        if ($r -match 'False\|False') { Log ("ready after " + $i + " polls"); return }
        Start-Sleep -Milliseconds 1000
    }
    Log 'WAIT TIMEOUT'
}

Log ('==== editor run ' + (Get-Date -Format 's'))
Code 'state' 'return "playing=" + UnityEditor.EditorApplication.isPlaying;'
Log ('stop: ' + (McpCall 'manage_editor' @{ action = 'stop' }))
Start-Sleep -Seconds 2
Console 'before clear'
McpCall 'read_console' @{ action = 'clear' } | Out-Null
Log ('refresh: ' + (McpCall 'refresh_unity' @{ mode = 'if_dirty'; scope = 'all'; compile = 'request'; wait_for_ready = $true }))
WaitReady
Console 'after compile'

Log ('menu dummy: ' + (McpCall 'execute_menu_item' @{ menu_path = 'Tools/Training Dummy/Rebuild Import and Animations' }))
WaitReady
Log ('menu village: ' + (McpCall 'execute_menu_item' @{ menu_path = 'Tools/Build Village' }))
WaitReady
Code 'village dirty' 'var s = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene(); return s.path + " dirty=" + s.isDirty;'
Log ('menu arena: ' + (McpCall 'execute_menu_item' @{ menu_path = 'Tools/Build Boss Arena' }))
WaitReady
Code 'arena dirty' 'var s = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene(); return s.path + " dirty=" + s.isDirty;'
$logs = McpCall 'read_console' @{ action = 'get'; types = @('log'); format = 'plain'; count = 20; filter_text = 'Built' }
Log ("builder logs: " + $logs)
$logs = McpCall 'read_console' @{ action = 'get'; types = @('log'); format = 'plain'; count = 20; filter_text = 'DummySpriteSetup' }
Log ("dummy logs: " + $logs)
Console 'after menus'

Code 'build settings' 'string s = ""; foreach (var e in UnityEditor.EditorBuildSettings.scenes) s += e.path + (e.enabled ? "" : "(off)") + ", "; return s;'

# Arena hierarchy facts (arena is the open scene after its builder).
Code 'arena facts' 'var gm = UnityEngine.Object.FindFirstObjectByType<GameManager>(); var f = UnityEngine.Object.FindFirstObjectByType<CameraFollow2D>(); var hint = UnityEngine.GameObject.Find("HUD/ControlsHint").GetComponent<UnityEngine.UI.Text>().text; var entry = UnityEngine.Object.FindFirstObjectByType<SceneEntry>(); var portal = UnityEngine.Object.FindFirstObjectByType<PortalInteractable>(); string sp = ""; foreach (var s in UnityEngine.Object.FindObjectsByType<SpawnPoint>(UnityEngine.FindObjectsSortMode.None)) sp += s.id + s.transform.position + " "; var hud = UnityEngine.Object.FindFirstObjectByType<GameHUD>(); return "mode=" + gm.mode + " boss=" + (f.boss != null) + " lookAhead=" + f.lookAhead + " title=" + entry.mapTitle + " portal=" + portal.destinationScene + "/" + portal.arrivalSpawnId + "@" + portal.transform.position + " spawns=" + sp + " hintOk=" + (hint == SceneBuilderCommon.ControlsHint) + " hint=" + hint + " bossBar=" + (hud.bossBarRoot != null) + " bossFocus=" + (UnityEngine.Object.FindFirstObjectByType<BossFocusTarget>() != null) + " weakPoints=" + UnityEngine.Object.FindObjectsByType<WeakPoint>(UnityEngine.FindObjectsSortMode.None).Length;'

# Village hierarchy facts.
Code 'open village' 'var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Village.unity"); return s.path + " dirty=" + s.isDirty;'
Code 'village facts' 'var gm = UnityEngine.Object.FindFirstObjectByType<GameManager>(); var f = UnityEngine.Object.FindFirstObjectByType<CameraFollow2D>(); var hint = UnityEngine.GameObject.Find("HUD/ControlsHint").GetComponent<UnityEngine.UI.Text>().text; var entry = UnityEngine.Object.FindFirstObjectByType<SceneEntry>(); var portal = UnityEngine.Object.FindFirstObjectByType<PortalInteractable>(); string sp = ""; foreach (var s in UnityEngine.Object.FindObjectsByType<SpawnPoint>(UnityEngine.FindObjectsSortMode.None)) sp += s.id + s.transform.position + " "; var hud = UnityEngine.Object.FindFirstObjectByType<GameHUD>(); string npcs = ""; foreach (var d in UnityEngine.Object.FindObjectsByType<DialogueInteractable>(UnityEngine.FindObjectsSortMode.None)) npcs += d.speakerName + (d.hasMenu ? "[" + d.menuTitle + "]" : "") + "; "; string bld = ""; var b = UnityEngine.GameObject.Find("Buildings"); foreach (UnityEngine.Transform c in b.transform) bld += c.name + c.position + " "; var ground = UnityEngine.GameObject.Find("Village/Ground/Grass"); var gsr = ground != null ? ground.GetComponent<UnityEngine.SpriteRenderer>() : null; var dummy = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>(); return "mode=" + gm.mode + " boss=" + (f.boss != null) + " lookAhead=" + f.lookAhead + " bounds=" + f.arenaBounds + " title=" + entry.mapTitle + " portal=" + portal.destinationScene + "/" + portal.arrivalSpawnId + "@" + portal.transform.position + " spawns=" + sp + " hintOk=" + (hint == SceneBuilderCommon.ControlsHint) + " bossBar=" + (hud.bossBarRoot != null) + " endPanel=" + (hud.endPanel != null) + " buildings=" + bld + " npcs=" + npcs + " dummy=" + dummy.transform.position + " dummyWP=" + dummy.weakPoints.points.Length + " board=" + (UnityEngine.Object.FindFirstObjectByType<DummyInteractable>() != null) + " ground=" + (gsr != null ? gsr.bounds.size.ToString() : "?");'
Console 'end editor'
