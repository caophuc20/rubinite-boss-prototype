# Caustics toggle play-mode checks, one session: Sakura Falls -> Village -> Boss Arena (TravelService).
# Default on, SetCaustics(false/true), admin WORLD "Caustics" toggle and its label, Inspector path (SerializedObject ->
# OnValidate), per-scene reset on travel, alphas, Rain toggle and other admin rows, console. Log: e:/Demo/Temp/mcp_log_caustics.txt
. e:/Demo/.agents/tools/ambient_common.ps1
$L = 'e:/Demo/Temp/mcp_log_caustics.txt'

$C = 'var sl = SceneLighting.Instance; System.Func<string> St = () => { var sb = new System.Text.StringBuilder("causticsEnabled=" + sl.causticsEnabled + " has=" + sl.HasCaustics + " objs=" + (sl.caustics == null ? 0 : sl.caustics.Length)); int vis = 0; if (sl.caustics != null) foreach (var c in sl.caustics) { var sr = c.GetComponent<UnityEngine.SpriteRenderer>(); if (c.activeInHierarchy && sr.enabled) vis++; var gp = c.transform.parent.parent; sb.Append(" [" + (gp != null ? gp.name + "/" : "") + c.transform.parent.name + "/" + c.name + " active=" + c.activeInHierarchy + " alpha=" + sr.color.a.ToString("0.00") + "]"); } sb.Append(" visible=" + vis + " rain=" + sl.rainEnabled); return sb.ToString(); }; System.Func<bool, bool> All = (on) => { if (sl.caustics == null) return true; foreach (var c in sl.caustics) if (c.activeInHierarchy != on) return false; return true; }; '
# Admin row helper: opens the panel on WORLD, selects the row, optionally activates it, reads RowValue and the on-screen value text.
$AP = 'var ap = AdminPanel.Instance; System.Func<string, bool, string> Row = (label, act) => { bool o = ap.Open(); ap.SetTab(4); bool s = ap.SelectRow(label); if (act) ap.Activate(); string v = ap.RowValue(label); ap.Close(); return "open=" + o + " row=" + s + " value=" + v; }; '
function Pf([string]$cond) { return '(' + $cond + ' ? "PASS " : "FAIL ")' }
function Travel([string]$scene) {
    Code "travel $scene" ('return "travel=" + TravelService.Travel("' + $scene + '", SpawnPoint.DefaultId);') | Out-Null
    for ($i = 0; $i -lt 30; $i++) {
        Start-Sleep -Milliseconds 700
        $r = McpCall 'execute_code' @{ action = 'execute'; code = ('return (TravelService.CurrentScene == "' + $scene + '" && !TravelService.IsTraveling && SceneLighting.Instance != null && AdminPanel.Instance != null) + "";') }
        if ($r -match '"result":"True"') { Start-Sleep -Seconds 1; Log "arrived $scene" | Out-Null; return $true }
    }
    Log "TRAVEL TIMEOUT $scene" | Out-Null; return $false
}
function PanelText([string]$scene) {
    # Panel open on WORLD with the Caustics row selected; after a frame, read the displayed label/value Text of that row.
    Code "($scene) panel open on Caustics" ($AP + 'ap.Open(); ap.SetTab(4); ap.SelectRow("Caustics"); return "ok";') | Out-Null
    Start-Sleep -Milliseconds 400
    Code "($scene) displayed row" ('var ap = AdminPanel.Instance; for (int i = 0; i < ap.rowLabels.Length; i++) if (ap.rowLabels[i].gameObject.activeInHierarchy && ap.rowLabels[i].text.Contains("Caustics")) return "label=\"" + ap.rowLabels[i].text + "\" value=\"" + ap.rowValues[i].text + "\" prev=\"" + ap.rowLabels[i - 1].text + "\""; return "row not shown";') | Out-Null
    Code "($scene) panel close" 'AdminPanel.Instance.Close(); return "closed";' | Out-Null
}

Log ('==== caustics play ' + (Get-Date -Format 's')) | Out-Null
McpCall 'read_console' @{ action = 'clear' } | Out-Null
if (-not (StartPlay 'Assets/Scenes/SakuraFalls.unity')) { Log 'PLAY FAILED - unverified' | Out-Null; return }
Start-Sleep -Seconds 3

# ---- Sakura Falls ----
Code '(Sakura) default' ($C + 'var lc = UnityEngine.GameObject.Find("Water/LakeCaustics"); return ' + (Pf 'sl.causticsEnabled && All(true) && sl.caustics.Length == 1 && lc != null && UnityEngine.Mathf.Abs(lc.GetComponent<UnityEngine.SpriteRenderer>().color.a - 0.1f) < 0.001f') + ' + St();') | Out-Null
Code '(Sakura) tp lake' ($P + (TP '640' '470') + 'return "pos=" + p.transform.position;') | Out-Null
Start-Sleep -Milliseconds 1500
Code '(Sakura) shot on' ($P + (CamShot 'caustics_sakura_on.jpg' 'p.transform.position.x' '(p.transform.position.y + 0.5f)' '4.5') + 'return "ok";') | Out-Null
Code '(Sakura) SetCaustics(false)' ($C + 'sl.SetCaustics(false); return ' + (Pf '!sl.causticsEnabled && All(false)') + ' + St();') | Out-Null
Start-Sleep -Milliseconds 300
Code '(Sakura) shot off' ($P + (CamShot 'caustics_sakura_off.jpg' 'p.transform.position.x' '(p.transform.position.y + 0.5f)' '4.5') + 'return "ok";') | Out-Null
Code '(Sakura) SetCaustics(true)' ($C + 'sl.SetCaustics(true); return ' + (Pf 'sl.causticsEnabled && All(true)') + ' + St();') | Out-Null
Code '(Sakura) admin row value (no act)' ($C + $AP + 'string r = Row("Caustics", false); return ' + (Pf 'r.Contains("ON")') + ' + r;') | Out-Null
Code '(Sakura) admin toggle -> off' ($C + $AP + 'string r = Row("Caustics", true); return ' + (Pf '!sl.causticsEnabled && All(false) && r.Contains("OFF")') + ' + r + " -> " + St();') | Out-Null
PanelText 'Sakura off'
Code '(Sakura) admin toggle -> on' ($C + $AP + 'string r = Row("Caustics", true); return ' + (Pf 'sl.causticsEnabled && All(true) && r.Contains("ON")') + ' + r + " -> " + St();') | Out-Null
PanelText 'Sakura on'
# Inspector path: SerializedObject edit -> ApplyModifiedProperties -> OnValidate (play mode) -> Apply.
$INSP = 'var so = new UnityEditor.SerializedObject(SceneLighting.Instance); so.FindProperty("causticsEnabled").boolValue = {0}; so.ApplyModifiedProperties(); return "set {0}";'
function Inspector([string]$scene, [string]$v, [string]$cond) {
    Code "($scene) inspector set $v" ($INSP -f $v) | Out-Null
    Start-Sleep -Milliseconds 500 # OnValidate defers Apply to the next editor update
    Code "($scene) inspector $v applied" ($C + 'return ' + (Pf $cond) + ' + St();') | Out-Null
}
Inspector 'Sakura' 'false' '!sl.causticsEnabled && All(false)'
Inspector 'Sakura' 'true' 'sl.causticsEnabled && All(true)'
Code '(Sakura) Rain toggle on' ($C + $AP + 'string r = Row("Rain", true); return ' + (Pf 'sl.rainEnabled && sl.rain.gameObject.activeSelf && sl.causticsEnabled') + ' + r;') | Out-Null
Code '(Sakura) Rain toggle off' ($C + $AP + 'string r = Row("Rain", true); return ' + (Pf '!sl.rainEnabled && !sl.rain.gameObject.activeSelf && sl.causticsEnabled') + ' + r;') | Out-Null
Code '(Sakura) caustics off before travel' ($C + $AP + 'string r = Row("Caustics", true); return ' + (Pf '!sl.causticsEnabled && All(false)') + ' + r;') | Out-Null
Console 'Sakura' | Out-Null

# ---- Village (caustics were off in Sakura: per scene, so the Village starts at its default, on) ----
if (Travel 'Village') {
    Code '(Village) arrival default' ($C + 'return ' + (Pf 'sl.causticsEnabled && All(true) && sl.caustics.Length == 2 && sl.rainEnabled') + ' + St();') | Out-Null
    Code '(Village) alphas' ($C + 'bool ok = true; foreach (var c in sl.caustics) ok &= UnityEngine.Mathf.Abs(c.GetComponent<UnityEngine.SpriteRenderer>().color.a - 0.2f) < 0.001f; return ' + (Pf 'ok') + ' + St();') | Out-Null
    Code '(Village) SetCaustics(false)' ($C + 'sl.SetCaustics(false); return ' + (Pf '!sl.causticsEnabled && All(false)') + ' + St();') | Out-Null
    Code '(Village) SetCaustics(true)' ($C + 'sl.SetCaustics(true); return ' + (Pf 'sl.causticsEnabled && All(true)') + ' + St();') | Out-Null
    Code '(Village) admin toggle -> off' ($C + $AP + 'string r = Row("Caustics", true); return ' + (Pf '!sl.causticsEnabled && All(false) && r.Contains("OFF")') + ' + r + " -> " + St();') | Out-Null
    PanelText 'Village off'
    Code '(Village) admin toggle -> on' ($C + $AP + 'string r = Row("Caustics", true); return ' + (Pf 'sl.causticsEnabled && All(true) && r.Contains("ON")') + ' + r + " -> " + St();') | Out-Null
    Inspector 'Village' 'false' '!sl.causticsEnabled && All(false)'
    Inspector 'Village' 'true' 'sl.causticsEnabled && All(true)'
    Code '(Village) Rain toggle off' ($C + $AP + 'string r = Row("Rain", true); return ' + (Pf '!sl.rainEnabled && !sl.rain.gameObject.activeSelf && sl.causticsEnabled && All(true)') + ' + r;') | Out-Null
    Code '(Village) Rain toggle on' ($C + $AP + 'string r = Row("Rain", true); return ' + (Pf 'sl.rainEnabled && sl.rain.gameObject.activeSelf') + ' + r;') | Out-Null
    Code '(Village) Lights off/on' ($C + $AP + 'string a = Row("Lights", true); float g = sl.globalLight.intensity; string b = Row("Lights", true); return ' + (Pf 'sl.lightsEnabled && UnityEngine.Mathf.Abs(g - 1f) < 0.001f') + ' + a + " / " + b + " offGlobal=" + g;') | Out-Null
    Code '(Village) other tabs' ('var ap = AdminPanel.Instance; ap.Open(); ap.SetTab(0); bool s = ap.SelectRow("God mode"); ap.Activate(); bool god = AdminCheats.GodMode; ap.Activate(); bool god2 = AdminCheats.GodMode; ap.SetTab(5); ap.SelectRow("FPS"); ap.Activate(); bool fps = AdminCheats.ShowFps; ap.Activate(); ap.SetTab(2); string slots = ap.RowValue("Slots"); ap.Close(); return ((s && god && !god2 && fps && !AdminCheats.ShowFps) ? "PASS " : "FAIL ") + "god=" + god + "->" + god2 + " fps=" + fps + " slots=" + slots;') | Out-Null
    Code '(Village) caustics off before travel' ($C + $AP + 'string r = Row("Caustics", true); return ' + (Pf '!sl.causticsEnabled && All(false)') + ' + r;') | Out-Null
    Console 'Village' | Out-Null
}

# ---- Boss Arena (no caustics: row greyed, SetCaustics is a no-op) ----
if (Travel 'BossArena') {
    Code '(Arena) default' ($C + $AP + 'string r = Row("Caustics", false); return ' + (Pf 'sl.causticsEnabled && !sl.HasCaustics && r.Contains("no caustics")') + ' + r + " " + St();') | Out-Null
    Code '(Arena) SetCaustics no-op' ($C + 'sl.SetCaustics(false); bool a = !sl.causticsEnabled; sl.SetCaustics(true); return ' + (Pf 'a && sl.causticsEnabled') + ' + St();') | Out-Null
    Code '(Arena) Rain toggle on/off' ($C + $AP + 'string a = Row("Rain", true); bool wasOn = sl.rainEnabled && sl.rain.gameObject.activeSelf; string b = Row("Rain", true); return ' + (Pf 'wasOn && !sl.rainEnabled && !sl.rain.gameObject.activeSelf') + ' + a + " / " + b;') | Out-Null
    Code '(Arena) boss tab' ('var ap = AdminPanel.Instance; ap.Open(); ap.SetTab(3); string hp = ap.RowValue("Boss HP"); bool s = ap.SelectRow("Freeze"); ap.Activate(); bool fr = AdminCheats.FreezeBoss; ap.Activate(); ap.Close(); return ((s && fr && !AdminCheats.FreezeBoss) ? "PASS " : "FAIL ") + "hp=" + hp + " freeze=" + fr;') | Out-Null
    Start-Sleep -Seconds 1
    Console 'Arena' | Out-Null
}
# ---- back to Sakura: per-scene reset again (caustics were left off there) ----
if (Travel 'SakuraFalls') {
    Code '(Sakura again) arrival default' ($C + 'return ' + (Pf 'sl.causticsEnabled && All(true)') + ' + St();') | Out-Null
}
$c1 = McpCall 'read_console' @{ action = 'get'; types = @('error', 'warning'); format = 'plain'; count = 50 }
Log ('console at end: ' + $c1 + ' -> ' + ($(if ($c1 -match 'Retrieved 0 log') { 'PASS' } else { 'CHECK' }))) | Out-Null
StopPlay
Log 'END caustics play' | Out-Null
