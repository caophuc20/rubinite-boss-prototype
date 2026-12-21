# Lighting edit-mode checks: compile, (optionally) re-create the Ground layer, rebuild both scenes, hierarchy facts,
# and edit-mode screenshots from a temporary camera into e:/Demo/Temp/Screenshots. Log: e:/Demo/Temp/mcp_log_lighting.txt
param([switch]$RecreateLayer, [switch]$SkipBuild, [switch]$SkipShots)
. e:/Demo/.agents/tools/lighting_common.ps1
New-Item -ItemType Directory -Force e:/Demo/Temp/Screenshots | Out-Null

Log ('==== lighting editor run ' + (Get-Date -Format 's'))
Code 'state' 'return "playing=" + UnityEditor.EditorApplication.isPlaying;' | Out-Null
Compile | Out-Null

if ($RecreateLayer) {
    # Removes the Ground sorting layer so the builder's EnsureSortingLayer path runs again (both scenes are rebuilt right after).
    Code 'remove Ground layer' 'var tm = new UnityEditor.SerializedObject(UnityEditor.AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]); var a = tm.FindProperty("m_SortingLayers"); for (int i = a.arraySize - 1; i >= 0; i--) if (a.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == "Ground") a.DeleteArrayElementAtIndex(i); tm.ApplyModifiedPropertiesWithoutUndo(); string s = ""; foreach (var l in UnityEngine.SortingLayer.layers) s += l.name + " "; return s;' | Out-Null
}

if (-not $SkipBuild) {
    McpCall 'read_console' @{ action = 'clear' } | Out-Null
    Log ('menu village: ' + (McpCall 'execute_menu_item' @{ menu_path = 'Tools/Build Village' })) | Out-Null
    WaitReady
    Code 'village dirty' 'var s = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene(); return s.path + " dirty=" + s.isDirty;' | Out-Null
    Log ('menu arena: ' + (McpCall 'execute_menu_item' @{ menu_path = 'Tools/Build Boss Arena' })) | Out-Null
    WaitReady
    Code 'arena dirty' 'var s = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene(); return s.path + " dirty=" + s.isDirty;' | Out-Null
    Log ("builder logs: " + (McpCall 'read_console' @{ action = 'get'; types = @('log'); format = 'plain'; count = 20; filter_text = 'Built' })) | Out-Null
    Log ("common logs: " + (McpCall 'read_console' @{ action = 'get'; types = @('log'); format = 'plain'; count = 20; filter_text = 'SceneBuilderCommon' })) | Out-Null
    Console 'after builds' | Out-Null
    if ($RecreateLayer) { Start-Sleep -Seconds 15; WaitReady } # the builder requested a domain reload after adding the layer
}

Code 'layers' 'string s = ""; foreach (var l in UnityEngine.SortingLayer.layers) s += l.name + "#" + l.id + " "; return s;' | Out-Null
Code 'build settings' 'string s = ""; foreach (var e in UnityEditor.EditorBuildSettings.scenes) s += e.path + (e.enabled ? "" : "(off)") + ", "; return s;' | Out-Null
Code 'soft shadow' 'var ti = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath("Assets/Art/Generated/SoftShadow.png"); var sp = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Sprite>("Assets/Art/Generated/SoftShadow.png"); return "type=" + ti.textureType + " ppu=" + ti.spritePixelsPerUnit + " filter=" + ti.filterMode + " wrap=" + ti.wrapMode + " mips=" + ti.mipmapEnabled + " comp=" + ti.textureCompression + " tex=" + sp.texture.width + "x" + sp.texture.height + " pivot=" + sp.pivot + " bounds=" + sp.bounds.size;' | Out-Null

# Arena facts (open after its builder).
Code 'open arena' 'var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/BossArena.unity"); return s.path + " dirty=" + s.isDirty;' | Out-Null
$common = 'int ground = UnityEngine.SortingLayer.NameToID("Ground"); string lights = ""; int lightsMissingGround = 0; foreach (var l in UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Universal.Light2D>(UnityEngine.FindObjectsSortMode.InstanceID)) { if (System.Array.IndexOf(l.targetSortingLayers, ground) < 0) lightsMissingGround++; lights += l.name + (l.lightType == UnityEngine.Rendering.Universal.Light2D.LightType.Global ? "(global " + l.intensity + " " + l.color + ")" : "(" + l.intensity + "/" + l.pointLightOuterRadius + (l.shadowsEnabled ? " SHADOW" : "") + (l.GetComponent<LightFlicker>() != null ? " flicker" : "") + ")") + "; "; } int casters = 0, badCasters = 0; foreach (var c in UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Universal.ShadowCaster2D>(UnityEngine.FindObjectsSortMode.None)) { casters++; var so = new UnityEditor.SerializedObject(c); var al = so.FindProperty("m_ApplyToSortingLayers"); if (al.arraySize != 1 || al.GetArrayElementAtIndex(0).intValue != ground || c.castingOption != UnityEngine.Rendering.Universal.ShadowCaster2D.ShadowCastingOptions.CastShadow || c.GetComponent<UnityEngine.Renderer>() != null || so.FindProperty("m_ShapePathHash").intValue == 0) badCasters++; } var sl = UnityEngine.Object.FindFirstObjectByType<SceneLighting>(); string facts = "lights=" + lights + " missingGround=" + lightsMissingGround + " casters=" + casters + " badCasters=" + badCasters + " toggle=" + (sl != null ? sl.lights.Length + "/" + sl.shadowLights.Length + " global=" + (sl.globalLight != null) : "none") + " colliders=" + UnityEngine.Object.FindObjectsByType<UnityEngine.Collider2D>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Length;'
Code 'arena facts' ($common + ' var boss = UnityEngine.GameObject.Find("Boss"); var bc = boss.GetComponent<BossController>(); var flame = UnityEngine.GameObject.Find("Boss/Body/Anchors/Light_BossFlame"); var sh = boss.transform.Find("Shadow"); var hop = sh.GetComponent<HopShadow>(); var core = boss.GetComponentInChildren<WeakPoint>(true).core; var player = UnityEngine.GameObject.Find("Player"); var grd = UnityEngine.GameObject.Find("Arena/Ground").GetComponent<UnityEngine.SpriteRenderer>(); return facts + " bodyShader=" + bc.bodyRenderer.sharedMaterial.shader.name + " flameUnderAnchors=" + (flame != null) + " hop=" + (hop != null && hop.body == bc.body) + " shadowSprite=" + sh.GetComponent<UnityEngine.SpriteRenderer>().sprite.name + " shadowPos=" + sh.localPosition + " coreMat=" + core.sharedMaterial.name + " groundLayer=" + grd.sortingLayerName + " facing=" + player.transform.Find("FacingIndicator").GetComponent<UnityEngine.SpriteRenderer>().sharedMaterial.name + " playerCaster=" + player.transform.Find("ShadowCaster").GetComponent<UnityEngine.Rendering.Universal.ShadowCaster2D>().shapePath.Length + " lib=" + (new UnityEditor.SerializedObject(UnityEngine.Object.FindFirstObjectByType<SpriteLibrary>()).FindProperty("unlitMaterial").objectReferenceValue != null);') | Out-Null

# Village facts.
Code 'open village' 'var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Village.unity"); return s.path + " dirty=" + s.isDirty;' | Out-Null
Code 'village facts' ($common + ' string trees = ""; int nt = 0, nr = 0; foreach (UnityEngine.Transform c in UnityEngine.GameObject.Find("Village/Nature").transform) { if (c.name == "Tree") { if (nt < 5) trees += c.position + " "; nt++; } else if (c.name == "Rock") nr++; } string rocks = ""; int k = 0; foreach (UnityEngine.Transform c in UnityEngine.GameObject.Find("Village/Nature").transform) if (c.name == "Rock" && k++ < 3) rocks += c.position + " "; var dummy = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>(); var grass = UnityEngine.GameObject.Find("Village/Ground/Grass").GetComponent<UnityEngine.SpriteRenderer>(); return facts + " trees=" + nt + " rocks=" + nr + " first5Trees=" + trees + " first3Rocks=" + rocks + " dialogue=" + UnityEngine.Object.FindObjectsByType<DialogueInteractable>(UnityEngine.FindObjectsSortMode.None).Length + " dummyShader=" + dummy.body.sharedMaterial.shader.name + " dummyCoreMat=" + dummy.weakPoints.points[0].core.sharedMaterial.name + " grass=" + grass.sortingLayerName + " hedge=" + UnityEngine.GameObject.Find("Village/Ground/Hedges/Hedge_Top").GetComponent<UnityEngine.SpriteRenderer>().sortingLayerName;') | Out-Null
Console 'after facts' | Out-Null

if (-not $SkipShots) {
    # Edit mode is not ticked while the editor is unfocused, so each shot first rebuilds the Light2D meshes (internal UpdateMesh(true) + UpdateBoundingSphere,
    # normally done in Light2D.LateUpdate) and runs ShadowCaster2D.Update (mesh + caster-group registration).
    # Shot helper: temporary camera + 1920x1080 RT, PNG straight to Temp/Screenshots, camera and RT destroyed.
    function Shot([string]$file, [float]$x, [float]$y, [float]$size, [string]$pre = '', [string]$post = '') {
        Code 'pump' 'UnityEditor.EditorApplication.QueuePlayerLoopUpdate(); UnityEditor.SceneView.RepaintAll(); return "ok";' | Out-Null
        Start-Sleep -Milliseconds 1200
        Code 'pump2' 'UnityEditor.EditorApplication.QueuePlayerLoopUpdate(); return "ok";' | Out-Null
        Start-Sleep -Milliseconds 800
        $code = $pre + ' var um = typeof(UnityEngine.Rendering.Universal.Light2D).GetMethod("UpdateMesh", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); var ub = typeof(UnityEngine.Rendering.Universal.Light2D).GetMethod("UpdateBoundingSphere", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); foreach (var l2 in UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Universal.Light2D>(UnityEngine.FindObjectsSortMode.None)) { um.Invoke(l2, new object[] { true }); ub.Invoke(l2, null); } foreach (var sc in UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Universal.ShadowCaster2D>(UnityEngine.FindObjectsSortMode.None)) sc.Update(); var prevAsync = UnityEditor.ShaderUtil.allowAsyncCompilation; UnityEditor.ShaderUtil.allowAsyncCompilation = false; var go = new UnityEngine.GameObject("TempShotCamera"); var cam = go.AddComponent<UnityEngine.Camera>(); go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); cam.orthographic = true; cam.orthographicSize = ' + $size + 'f; cam.transform.position = new UnityEngine.Vector3(' + $x + 'f, ' + $y + 'f, -10f); cam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; cam.backgroundColor = new UnityEngine.Color(0.05f, 0.05f, 0.07f, 1f); var rt = new UnityEngine.RenderTexture(1920, 1080, 24); cam.targetTexture = rt; cam.Render(); cam.Render(); var prev = UnityEngine.RenderTexture.active; UnityEngine.RenderTexture.active = rt; var tex = new UnityEngine.Texture2D(1920, 1080, UnityEngine.TextureFormat.RGB24, false); tex.ReadPixels(new UnityEngine.Rect(0, 0, 1920, 1080), 0, 0); tex.Apply(); UnityEngine.RenderTexture.active = prev; System.IO.File.WriteAllBytes("e:/Demo/Temp/Screenshots/' + $file + '", tex.EncodeToPNG()); cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(go); rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEditor.ShaderUtil.allowAsyncCompilation = prevAsync; ' + $post + ' return "saved ' + $file + ' dirty=" + UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().isDirty;'
        Code ('shot ' + $file) $code | Out-Null
    }

    Shot 'light_village_plaza.png' 0 0 7
    Shot 'light_village_forge.png' -14 4 4
    $dojoPre = 'var d = UnityEngine.Object.FindFirstObjectByType<TrainingDummy>(); foreach (var p in d.weakPoints.points) { p.core.enabled = true; p.ring.enabled = true; } foreach (var m in d.marks) m.enabled = true;'
    $dojoPost = 'foreach (var p in d.weakPoints.points) { p.core.enabled = false; p.ring.enabled = false; } foreach (var m in d.marks) m.enabled = false;'
    Shot 'light_village_dojo.png' -16 -12.5 4 $dojoPre $dojoPost
    Code 'reopen village' 'var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Village.unity"); return s.path + " dirty=" + s.isDirty;' | Out-Null

    Code 'open arena' 'var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/BossArena.unity"); return s.path + " dirty=" + s.isDirty;' | Out-Null
    $arenaPre = 'var b = UnityEngine.Object.FindFirstObjectByType<BossWeakPoints>(); foreach (var p in b.points) { p.core.enabled = true; p.ring.enabled = true; } var ft = UnityEngine.Object.FindFirstObjectByType<BossFocusTarget>(); foreach (var m in ft.marks) m.enabled = true; var tel = SpriteLibrary.CreateShape("TempTelegraph", null, SpriteLibrary.Instance.Circle, new UnityEngine.Color(1f, 0.15f, 0.15f, 0.35f), UnityEngine.Vector2.one * 3f, -50, true); tel.transform.position = new UnityEngine.Vector3(-4f, -1f, 0f);'
    $arenaPost = 'foreach (var p in b.points) { p.core.enabled = false; p.ring.enabled = false; } foreach (var m in ft.marks) m.enabled = false; UnityEngine.Object.DestroyImmediate(tel.gameObject);'
    Shot 'light_arena_boss.png' 0 1 7 $arenaPre $arenaPost
    Shot 'light_arena_corner.png' -10 5 4.5
    $offPre = 'var sl = UnityEngine.Object.FindFirstObjectByType<SceneLighting>(); sl.SetLights(false);'
    $offPost = 'sl.SetLights(true);'
    Shot 'light_arena_off.png' 0 1 7 $offPre $offPost
    Code 'reopen arena' 'var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/BossArena.unity"); return s.path + " dirty=" + s.isDirty;' | Out-Null
    if (Test-Path e:/Demo/Assets/Screenshots) { Log 'Assets/Screenshots exists' | Out-Null } else { Log 'no Assets/Screenshots folder' | Out-Null }
    Console 'after shots' | Out-Null
}
Log 'END editor'
