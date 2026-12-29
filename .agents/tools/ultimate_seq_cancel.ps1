# Cleanup when the scene changes mid-cast (village -> Sakura) and mid-dissipate (Sakura -> arena), plus Cancel() mid-dissipate.
# Log: e:/Demo/Temp/mcp_log_ultimate.txt
$src = Get-Content e:/Demo/.agents/tools/ultimate_play.ps1 -Raw
Invoke-Expression $src.Substring(0, $src.IndexOf("Log ('==== ultimate play run"))
Log ('==== ultimate cancel run ' + (Get-Date -Format 's')) | Out-Null
Code 'reset counters' 'foreach (var k in new[] { "strike", "dodge", "jump", "land", "hooked", "uhooked", "retry", "lost", "refMana", "refNR", "cast", "cancel", "ended", "laf" }) UnityEditor.SessionState.EraseInt("pl_" + k); return "ok";' | Out-Null
McpCall 'manage_editor' @{ action = 'stop' } | Out-Null; Start-Sleep -Seconds 3
McpCall 'read_console' @{ action = 'clear' } | Out-Null
if (-not (StartPlay 'Assets/Scenes/Village.unity')) { Log 'PLAY FAILED (village)' | Out-Null; return }
Start-Sleep -Seconds 3
$ON = 'System.Func<string> OnNow = () => { string s = ""; foreach (UnityEngine.Transform c in fxr) if (c.gameObject.activeSelf) s += c.name + ","; foreach (UnityEngine.Transform c in ufx.PoolRoot) if (c.gameObject.activeSelf) s += c.name + ","; return s; }; System.Action<string> Go = (scene) => { var mStep = typeof(TravelMenuUI).GetMethod("Step", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); tm.OpenList(); for (int k = 0; k < 4 && tm.SelectedScene != scene; k++) mStep.Invoke(tm, new object[] { 1 }); bool cf = tm.SelectedScene == scene && tm.Confirm(); Rec("travel to " + scene + " confirm=" + cf + " state=" + ul.State); }; '
$C1 = $ON + 'At(0f, () => { TPv(new UnityEngine.Vector2(0f, -6f)); mn.Add(100f); }); At(0.2f, () => KeyQ(UnityEngine.InputSystem.Key.R, true)); At(0.25f, () => KeyQ(UnityEngine.InputSystem.Key.R, false)); ' +
    'At(0.55f, () => { Rec("mid-cast: state=" + ul.State + " on=" + OnNow()); Go("SakuraFalls"); }); At(0.7f, () => Rec("during fade: state=" + ul.State + " on=" + (OnNow() == "" ? "none" : OnNow()) + " cancelled=" + C("cancel"))); '
DriveU 'mid-cast travel' $C1 2
Arrive 'SakuraFalls'
UC 'sakura after mid-cast travel' ('bool pass = Pools() == 1 && AllOff() == "none" && ul.State == UltimateState.Idle && pc.buffSpeedMultiplier == 1f && !mn.RegenPaused; return (pass ? "PASS" : "FAIL") + " pools=" + Pools() + " fxOn=" + AllOff() + " " + U();')
$C2 = $ON + 'System.Func<float, float, UnityEngine.Vector2> W = (x, y) => SakuraLayout.PixelToWorld(new UnityEngine.Vector2(x, y)); ' +
    'At(0f, () => { TPv(W(520f, 520f)); mn.Add(100f); ul.formDuration = 0.5f; }); At(0.2f, () => KeyQ(UnityEngine.InputSystem.Key.R, true)); At(0.25f, () => KeyQ(UnityEngine.InputSystem.Key.R, false)); ' +
    'At(1.65f, () => { Rec("mid-dissipate: state=" + ul.State + " on=" + OnNow()); ul.Cancel(); Rec(((AllOff() == "none" && ul.State == UltimateState.Idle && !FX("UltimateLight").activeSelf) ? "PASS" : "FAIL") + " Cancel() mid-dissipate: fxOn=" + AllOff() + " " + U()); }); ' +
    'At(1.9f, () => { mn.Add(100f); KeyQ(UnityEngine.InputSystem.Key.R, true); }); At(1.95f, () => KeyQ(UnityEngine.InputSystem.Key.R, false)); ' +
    'At(3.35f, () => { Rec("mid-dissipate 2: state=" + ul.State + " on=" + OnNow()); Go("BossArena"); }); At(3.5f, () => Rec("during fade: state=" + ul.State + " on=" + (OnNow() == "" ? "none" : OnNow()))); '
DriveU 'mid-dissipate' $C2 5
Arrive 'BossArena'
UC 'arena after mid-dissipate travel' ('bool pass = Pools() == 1 && AllOff() == "none" && ul.State == UltimateState.Idle && pc.buffSpeedMultiplier == 1f && !mn.RegenPaused && UnityEngine.Object.FindObjectsByType<UltimateFx>(UnityEngine.FindObjectsSortMode.None).Length == 1; return (pass ? "PASS" : "FAIL") + " pools=" + Pools() + " fxOn=" + AllOff() + " " + U();')
ConsoleCheck 'cancel run' | Out-Null
StopPlay
Code 'restore input setting' 'UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.PointersAndKeyboardsRespectGameViewFocus; return "ed=" + UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode;' | Out-Null
Log 'END ultimate cancel' | Out-Null
