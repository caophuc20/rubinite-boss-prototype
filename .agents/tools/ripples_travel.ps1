# Short checks after the ripple change: ultimate on the Sakura lake (form + ripples + trail sparks on water), then a
# TravelService round trip Sakura -> Village -> BossArena -> Sakura with ripples working again on return.
# Log: e:/Demo/Temp/mcp_log_ripples.txt
. e:/Demo/.agents/tools/art_common.ps1
$L = 'e:/Demo/Temp/mcp_log_ripples.txt'
function Playing { McpCall 'execute_code' @{ action = 'execute'; code = 'return UnityEditor.EditorApplication.isPlaying + "|" + UnityEngine.Time.frameCount;' } }
Log ('==== ripples travel run ' + (Get-Date -Format 's')) | Out-Null
McpCall 'read_console' @{ action = 'clear' } | Out-Null
WaitReady
Code 'open' 'var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/SakuraFalls.unity"); return s.path;' | Out-Null
McpCall 'manage_editor' @{ action = 'play' } | Out-Null
Start-Sleep -Seconds 5
Log ('playing: ' + (Playing)) | Out-Null
$P = 'var p = UnityEngine.GameObject.FindWithTag("Player"); var rb = p.GetComponent<UnityEngine.Rigidbody2D>(); var pc = p.GetComponent<PlayerController>(); var ih = p.GetComponent<PlayerInputHandler>(); var ww = p.GetComponent<WaterWalker>(); var pool = WaterFxPool.Instance; var ul = p.GetComponent<PlayerUltimate>(); var ufx = p.GetComponent<UltimateFx>(); var mn = p.GetComponent<PlayerMana>(); System.Action<UnityEngine.Vector2> SetMove = (m) => { ih.enabled = false; typeof(PlayerInputHandler).GetProperty("Move").SetValue(ih, m, null); }; '
Code '(u) cast on lake' ($P + 'var tp = SakuraLayout.PixelToWorld(520f, 520f); rb.position = tp; p.transform.position = tp; mn.Add(100f); bool ok = ul.TryActivate(); return "activate=" + ok + " state=" + ul.State + " onWater=" + ww.OnWater;') | Out-Null
Start-Sleep -Milliseconds 1500
Code '(u) move' ($P + 'UnityEditor.SessionState.SetInt("rt_t0", ufx.TrailSpawned); SetMove(new UnityEngine.Vector2(1f, 0.15f).normalized); return "state=" + ul.State;') | Out-Null
Start-Sleep -Milliseconds 1200
Code '(u) result' ($P + 'int n = ufx.TrailSpawned - UnityEditor.SessionState.GetInt("rt_t0", 0); int anim = 0; foreach (UnityEngine.Transform c in pool.transform) if (c.gameObject.activeSelf && c.GetComponent<UnityEngine.SpriteRenderer>().sprite.name.StartsWith("water-surface-ripples")) anim++; bool pass = ul.State == UltimateState.Active && ww.OnWater && n > 0 && anim > 0; SetMove(UnityEngine.Vector2.zero); ih.enabled = true; return (pass ? "PASS" : "FAIL") + " state=" + ul.State + " onWater=" + ww.OnWater + " trailSparks=" + n + " animatedRipples=" + anim + " speed=" + rb.linearVelocity.magnitude.ToString("0.000");') | Out-Null
foreach ($hop in @(@('Village', 'FromSakura'), @('BossArena', 'FromVillage'), @('SakuraFalls', 'FromVillage'))) {
    Code ('(t) travel ' + $hop[0]) ('bool ok = TravelService.Travel("' + $hop[0] + '", "' + $hop[1] + '"); return "travel=" + ok;') | Out-Null
    Start-Sleep -Seconds 4
    Code ('(t) arrived ' + $hop[0]) ('var s = UnityEngine.SceneManagement.SceneManager.GetActiveScene(); var p = UnityEngine.GameObject.FindWithTag("Player"); return (s.name == "' + $hop[0] + '" && p != null && !TravelService.IsTraveling ? "PASS" : "FAIL") + " scene=" + s.name + " traveling=" + TravelService.IsTraveling + " player=" + (p != null ? p.transform.position.ToString() : "none") + " pool=" + (WaterFxPool.Instance != null ? WaterFxPool.Instance.ActiveRipples + "/" + WaterFxPool.Instance.RippleCapacity : "none");') | Out-Null
    Console ('after ' + $hop[0]) | Out-Null
}
Code '(t) sakura ripples again' ($P + 'var tp = SakuraLayout.PixelToWorld(600f, 450f); rb.position = tp; p.transform.position = tp; return "tp";') | Out-Null
Start-Sleep -Milliseconds 1500
Code '(t) sakura ripples result' ($P + 'int anim = 0; foreach (UnityEngine.Transform c in pool.transform) if (c.gameObject.activeSelf && c.GetComponent<UnityEngine.SpriteRenderer>().sprite.name.StartsWith("water-surface-ripples") && ((UnityEngine.Vector2)c.position - (UnityEngine.Vector2)p.transform.position).magnitude < 0.3f) anim++; return (ww.OnWater && anim > 0 ? "PASS" : "FAIL") + " onWater=" + ww.OnWater + " feetRipples=" + anim + " total=" + pool.TotalInstantiated;') | Out-Null
Log ('playing at end: ' + (Playing)) | Out-Null
Console 'end' | Out-Null
Log ('stop: ' + (McpCall 'manage_editor' @{ action = 'stop' })) | Out-Null
Start-Sleep -Seconds 2
Console 'after stop' | Out-Null
Log 'END ripples travel' | Out-Null
