# Before-shot of the Sakura waterfall with the old scene (WaterfallStreaks overlay), play mode.
. e:/Demo/.agents/tools/ambient_common.ps1
Log ('==== ambient before-shot ' + (Get-Date -Format 's')) | Out-Null
McpCall 'read_console' @{ action = 'clear' } | Out-Null
if (-not (StartPlay 'Assets/Scenes/SakuraFalls.unity')) { Log 'PLAY FAILED (before shot)' | Out-Null; return }
Start-Sleep -Seconds 3
Code 'tp' ($P + (TP '900' '200') + 'return "pos=" + p.transform.position;') | Out-Null
Start-Sleep -Milliseconds 1500
Code 'shot before' ($P + (CamShot 'ambient_waterfall_before.jpg' 'W(828f, 120f).x' 'W(828f, 120f).y' '2.6') + 'return "streaks=" + (UnityEngine.GameObject.Find("Waterfall/Streaks") != null);') | Out-Null
StopPlay
Log 'END before' | Out-Null
