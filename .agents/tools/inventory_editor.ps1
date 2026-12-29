# Stamina / mana / inventory edit-mode checks: compile, rebuild Village, BossArena, SakuraFalls (in that order), console
# empty after each, Built log line, scene not dirty, Build Settings order, and per-scene wiring facts.
# Log: e:/Demo/Temp/mcp_log_inventory.txt
param([switch]$SkipBuild)
. e:/Demo/.agents/tools/art_common.ps1
$L = 'e:/Demo/Temp/mcp_log_inventory.txt' # art_common's helpers read $L at call time

Log ('==== inventory editor run ' + (Get-Date -Format 's')) | Out-Null
Code 'state' 'return "playing=" + UnityEditor.EditorApplication.isPlaying;' | Out-Null
Compile | Out-Null

$builds = @(@('Village', 'Tools/Build Village', 'Assets/Scenes/Village.unity'), @('BossArena', 'Tools/Build Boss Arena', 'Assets/Scenes/BossArena.unity'), @('SakuraFalls', 'Tools/Build Sakura Falls', 'Assets/Scenes/SakuraFalls.unity'))
if (-not $SkipBuild) {
    foreach ($b in $builds) {
        McpCall 'read_console' @{ action = 'clear' } | Out-Null
        Log ('menu ' + $b[0] + ': ' + (McpCall 'execute_menu_item' @{ menu_path = $b[1] })) | Out-Null
        WaitReady
        Code ($b[0] + ' dirty') 'var s = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene(); return s.path + " dirty=" + s.isDirty;' | Out-Null
        Log ($b[0] + ' builder log: ' + (McpCall 'read_console' @{ action = 'get'; types = @('log'); format = 'plain'; count = 10; filter_text = 'Built' })) | Out-Null
        Console ($b[0] + ' after build (must be empty)') | Out-Null
    }
    Code 'build settings' 'string s = ""; foreach (var e in UnityEditor.EditorBuildSettings.scenes) s += System.IO.Path.GetFileNameWithoutExtension(e.path) + (e.enabled ? "" : "(off)") + ","; s = s.TrimEnd(new[] { char.Parse(",") }); return "[" + s + "] PASS=" + (s == "Village,BossArena,SakuraFalls,SampleScene");' | Out-Null
}

$facts = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var pc = p.GetComponent<PlayerController>(); var st = p.GetComponent<PlayerStamina>(); var mn = p.GetComponent<PlayerMana>(); var hudGo = UnityEngine.GameObject.Find("HUD"); var hud = hudGo.GetComponent<GameHUD>(); var inv = hudGo.GetComponentInChildren<InventoryUI>(true); var hint = hudGo.transform.Find("ControlsHint").GetComponent<UnityEngine.UI.Text>().text; string last = hudGo.transform.GetChild(hudGo.transform.childCount - 1).name; var so = new UnityEditor.SerializedObject(st); float cost = so.FindProperty("dodgeCost").floatValue, max = so.FindProperty("max").floatValue, regen = so.FindProperty("regenPerSecond").floatValue, delay = so.FindProperty("regenDelay").floatValue; var som = new UnityEditor.SerializedObject(mn); float mmax = som.FindProperty("max").floatValue, mregen = som.FindProperty("regenPerSecond").floatValue; bool pass = st != null && mn != null && pc.stamina == st && inv != null && inv.slotBgs.Length == 12 && inv.slotNames.Length == 12 && inv.slotCounts.Length == 12 && inv.health == p.GetComponent<PlayerHealth>() && inv.stamina == st && inv.mana == mn && !inv.box.activeSelf && inv.gameObject.activeSelf && hud.staminaFill != null && hud.manaFill != null && hud.stamina == st && hud.mana == mn && last == "Flash" && hint.Contains("I Inventory") && hint.Contains("1/2/3 Quick use") && cost == 25f && max == 100f && regen == 30f && delay == 0.6f && mmax == 100f && mregen == 5f; var hp = hudGo.transform.Find("Pip_0").GetComponent<UnityEngine.RectTransform>().anchoredPosition; var sb = hudGo.transform.Find("StaminaBar").GetComponent<UnityEngine.RectTransform>(); var mb = hudGo.transform.Find("ManaBar").GetComponent<UnityEngine.RectTransform>(); return (pass ? "PASS" : "FAIL") + " stamina=" + (st != null) + " mana=" + (mn != null) + " ctrl.stamina=" + (pc.stamina == st) + " inv=" + (inv != null) + " slots=" + inv.slotBgs.Length + " invRefs=" + (inv.health != null) + "/" + (inv.stamina == st) + "/" + (inv.mana == mn) + " boxActive=" + inv.box.activeSelf + " hudRefs=" + (hud.staminaFill != null) + "/" + (hud.manaFill != null) + "/" + (hud.stamina == st) + "/" + (hud.mana == mn) + " lastChild=" + last + " sta(max/cost/regen/delay)=" + max + "/" + cost + "/" + regen + "/" + delay + " mana(max/regen)=" + mmax + "/" + mregen + " pip0=" + hp + " staBar=" + sb.anchoredPosition + " " + sb.sizeDelta + " manaBar=" + mb.anchoredPosition + " hint=" + hint;'
foreach ($b in $builds) {
    Code ('open ' + $b[0]) ('var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("' + $b[2] + '"); return s.path + " dirty=" + s.isDirty;') | Out-Null
    Code ($b[0] + ' facts') $facts | Out-Null
}
Code 'reopen village' 'var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Village.unity"); return s.path + " dirty=" + s.isDirty;' | Out-Null
Console 'end editor' | Out-Null
Log 'END inventory editor' | Out-Null
