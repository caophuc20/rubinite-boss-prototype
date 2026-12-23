# Village-art edit-mode checks: compile, build both scenes, hierarchy facts and edit-mode screenshots from a temporary
# camera into e:/Demo/Temp/Screenshots. Log: e:/Demo/Temp/mcp_log_art.txt
param([switch]$SkipBuild, [switch]$SkipShots, [switch]$SkipFacts, [string]$Only = '')
. e:/Demo/.agents/tools/art_common.ps1
New-Item -ItemType Directory -Force e:/Demo/Temp/Screenshots | Out-Null

Log ('==== art editor run ' + (Get-Date -Format 's')) | Out-Null
Code 'state' 'return "playing=" + UnityEditor.EditorApplication.isPlaying;' | Out-Null
Compile | Out-Null

if (-not $SkipBuild) {
    Code 'open village' 'var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Village.unity"); return s.path + " dirty=" + s.isDirty;' | Out-Null
    McpCall 'read_console' @{ action = 'clear' } | Out-Null
    Log ('menu village: ' + (McpCall 'execute_menu_item' @{ menu_path = 'Tools/Build Village' })) | Out-Null
    WaitReady
    Code 'village dirty' 'var s = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene(); return s.path + " dirty=" + s.isDirty;' | Out-Null
    Log ('menu arena: ' + (McpCall 'execute_menu_item' @{ menu_path = 'Tools/Build Boss Arena' })) | Out-Null
    WaitReady
    Code 'arena dirty' 'var s = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene(); return s.path + " dirty=" + s.isDirty;' | Out-Null
    Log ("builder logs: " + (McpCall 'read_console' @{ action = 'get'; types = @('log'); format = 'plain'; count = 20; filter_text = 'Built' })) | Out-Null
    Console 'after builds' | Out-Null
}

$common = 'int ground = UnityEngine.SortingLayer.NameToID("Ground"); int casters = 0, badCasters = 0; foreach (var c in UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Universal.ShadowCaster2D>(UnityEngine.FindObjectsSortMode.None)) { casters++; var so = new UnityEditor.SerializedObject(c); var al = so.FindProperty("m_ApplyToSortingLayers"); if (al.arraySize != 1 || al.GetArrayElementAtIndex(0).intValue != ground || c.castingOption != UnityEngine.Rendering.Universal.ShadowCaster2D.ShadowCastingOptions.CastShadow || c.GetComponent<UnityEngine.Renderer>() != null || so.FindProperty("m_ShapePathHash").intValue == 0) badCasters++; } var sl = UnityEngine.Object.FindFirstObjectByType<SceneLighting>(); string facts = "casters=" + casters + " badCasters=" + badCasters + " toggle=" + (sl != null ? sl.lights.Length + "/" + sl.shadowLights.Length : "none");'
if (-not $SkipFacts) {
    Code 'open village' 'var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Village.unity"); return s.path + " dirty=" + s.isDirty;' | Out-Null
    $vf = $common + ' int nt = 0, nr = 0, ng = 0; foreach (UnityEngine.Transform c in UnityEngine.GameObject.Find("Village/Nature").transform) { if (c.name == "Tree") nt++; else if (c.name == "Rock") nr++; else if (c.name == "Tuft") ng++; } string placeholders = ""; foreach (var sr in UnityEngine.GameObject.Find("Buildings").GetComponentsInChildren<UnityEngine.SpriteRenderer>(true)) if (sr.sprite != null && sr.sprite.name == "Square" && sr.name != "DoorLantern") placeholders += sr.transform.parent.name + "/" + sr.name + " "; string sq = ""; foreach (var sr in UnityEngine.Object.FindObjectsByType<UnityEngine.SpriteRenderer>(UnityEngine.FindObjectsSortMode.None)) if (sr.sprite == null) sq += sr.name + " "; string npcs = ""; foreach (var d in UnityEngine.Object.FindObjectsByType<DialogueInteractable>(UnityEngine.FindObjectsSortMode.InstanceID)) npcs += d.speakerName + d.transform.position + " "; string bld = ""; foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.BoxCollider2D>(UnityEngine.FindObjectsSortMode.InstanceID)) { if (b.transform.parent == null || (b.transform.parent.name != "Buildings" && b.transform.parent.name != "Homes")) continue; var bb = b.bounds; bld += b.name + "[" + bb.min.x.ToString("0.00") + ".." + bb.max.x.ToString("0.00") + ", " + bb.min.y.ToString("0.00") + ".." + bb.max.y.ToString("0.00") + "] "; } return facts + " trees=" + nt + " rocks=" + nr + " tufts=" + ng + " dialogue=" + UnityEngine.Object.FindObjectsByType<DialogueInteractable>(UnityEngine.FindObjectsSortMode.None).Length + " dummies=" + UnityEngine.Object.FindObjectsByType<TrainingDummy>(UnityEngine.FindObjectsSortMode.None).Length + " portals=" + UnityEngine.Object.FindObjectsByType<PortalInteractable>(UnityEngine.FindObjectsSortMode.None).Length + " spawns=" + UnityEngine.Object.FindObjectsByType<SpawnPoint>(UnityEngine.FindObjectsSortMode.None).Length + " placeholderSquaresUnderBuildings=[" + placeholders + "] nullSprites=[" + sq + "] npcs=" + npcs + " buildingColliders=" + bld;'
    Code 'village facts' $vf | Out-Null
    Code 'open arena' 'var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/BossArena.unity"); return s.path + " dirty=" + s.isDirty;' | Out-Null
    Code 'arena facts' ($common + ' return facts;') | Out-Null
    Console 'after facts' | Out-Null
}

# Collider debug overlay (pre/post): translucent unlit quads over every non-trigger BoxCollider2D / CircleCollider2D.
$dbgPre = 'var dbg = new UnityEngine.GameObject("TempColliderDebug"); foreach (var col in UnityEngine.Object.FindObjectsByType<UnityEngine.Collider2D>(UnityEngine.FindObjectsSortMode.None)) { if (col.isTrigger) continue; var b = col.bounds; var q = SpriteLibrary.CreateShape("dbg", dbg.transform, col is UnityEngine.CircleCollider2D ? SpriteLibrary.Instance.Circle : SpriteLibrary.Instance.Square, new UnityEngine.Color(1f, 0f, 1f, 0.45f), new UnityEngine.Vector2(b.size.x, b.size.y), 500, true); q.transform.position = b.center; q.sortingLayerName = "Default"; }'
$dbgPost = 'UnityEngine.Object.DestroyImmediate(dbg);'

function Shot([string]$file, [float]$x, [float]$y, [float]$size, [string]$pre = '', [string]$post = '') {
    if ($Only -and ($file -notlike $Only)) { return }
    Code 'pump' 'UnityEditor.EditorApplication.QueuePlayerLoopUpdate(); UnityEditor.SceneView.RepaintAll(); return "ok";' | Out-Null
    Start-Sleep -Milliseconds 1200
    $code = $pre + ' var um = typeof(UnityEngine.Rendering.Universal.Light2D).GetMethod("UpdateMesh", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); var ub = typeof(UnityEngine.Rendering.Universal.Light2D).GetMethod("UpdateBoundingSphere", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); foreach (var l2 in UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Universal.Light2D>(UnityEngine.FindObjectsSortMode.None)) { um.Invoke(l2, new object[] { true }); ub.Invoke(l2, null); } foreach (var sc in UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Universal.ShadowCaster2D>(UnityEngine.FindObjectsSortMode.None)) sc.Update(); var prevAsync = UnityEditor.ShaderUtil.allowAsyncCompilation; UnityEditor.ShaderUtil.allowAsyncCompilation = false; var go = new UnityEngine.GameObject("TempShotCamera"); var cam = go.AddComponent<UnityEngine.Camera>(); go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); cam.orthographic = true; cam.orthographicSize = ' + $size + 'f; cam.transform.position = new UnityEngine.Vector3(' + $x + 'f, ' + $y + 'f, -10f); cam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; cam.backgroundColor = new UnityEngine.Color(0.05f, 0.05f, 0.07f, 1f); var rt = new UnityEngine.RenderTexture(1920, 1080, 24); cam.targetTexture = rt; cam.Render(); cam.Render(); var prev = UnityEngine.RenderTexture.active; UnityEngine.RenderTexture.active = rt; var tex = new UnityEngine.Texture2D(1920, 1080, UnityEngine.TextureFormat.RGB24, false); tex.ReadPixels(new UnityEngine.Rect(0, 0, 1920, 1080), 0, 0); tex.Apply(); UnityEngine.RenderTexture.active = prev; System.IO.File.WriteAllBytes("e:/Demo/Temp/Screenshots/' + $file + '", tex.EncodeToPNG()); cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(go); rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEditor.ShaderUtil.allowAsyncCompilation = prevAsync; ' + $post + ' return "saved ' + $file + ' dirty=" + UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().isDirty;'
    Code ('shot ' + $file) $code | Out-Null
}

if (-not $SkipShots) {
    Code 'open village' 'var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Village.unity"); return s.path + " dirty=" + s.isDirty;' | Out-Null
    Shot 'art_overview.png' 0 0 21
    Shot 'art_overview_colliders.png' 0 0 21 $dbgPre $dbgPost
    Shot 'art_plaza_head.png' 0 8.5 6
    # Filter comparison: same frame (dojo hall, gate, dummy, Ren) at the game's ortho 7, with the sheet texture's sampler
    # switched to Point in memory only (no reimport; the postprocessor enforces VillageArtSetup.Filter on import).
    $ptPre = 'var sheet = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Texture2D>(VillageArtSetup.SheetPath); var oldFilter = sheet.filterMode; sheet.filterMode = UnityEngine.FilterMode.Point;'
    $ptPost = 'sheet.filterMode = oldFilter;'
    Shot 'art_filter_bilinear.png' -15 -10.5 7
    Shot 'art_filter_point.png' -15 -10.5 7 $ptPre $ptPost
    Shot 'art_shop.png' 19 4 5
    Shot 'art_blacksmith.png' -16 4 5
    Shot 'art_blacksmith_colliders.png' -16 4 5 $dbgPre $dbgPost
    $dojoPre = 'var d = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>();'
    Shot 'art_dojo.png' -16 -12 6 $dojoPre ''
    Shot 'art_dojo_colliders.png' -16 -12 6 $dbgPre $dbgPost
    Shot 'art_homes_nw.png' -16 10 6
    Shot 'art_homes_ne.png' 12 10 6
    Shot 'art_homes_colliders.png' 0 10 8 $dbgPre $dbgPost
    Shot 'art_pond.png' 14 -12 6
    Shot 'art_portal.png' 3 -15 5
    Code 'reopen village' 'var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Village.unity"); return s.path + " dirty=" + s.isDirty;' | Out-Null
    if (Test-Path e:/Demo/Assets/Screenshots) { Log 'Assets/Screenshots exists' | Out-Null } else { Log 'no Assets/Screenshots folder' | Out-Null }
    Console 'after shots' | Out-Null
}
Log 'END editor' | Out-Null
