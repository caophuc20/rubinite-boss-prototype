# Importing overcharge-aura

Exported by pvfx with profile `profile.web-studio`. `recipe.json` reproduces this export;
`manifest.json` (when present) is the full description of every frame.
Use nearest-neighbour filtering and no compression: these are pixel-art textures.

## Unity

`overcharge-aura.unity.json` lists every sprite rectangle (origin bottom-left) and
its pivot (normalized, bottom-left). Put the sheet and the JSON in one
folder, add this editor script, select the JSON and run
*Assets > PVFX > Slice Sheet*:

```csharp
// Assets/Editor/PvfxSlice.cs
using System.IO;
using UnityEditor;
using UnityEngine;

public static class PvfxSlice
{
    [System.Serializable] class Rect4 { public float x, y, width, height; }
    [System.Serializable] class Point { public float x, y; }
    [System.Serializable] class Sprite { public string name; public Rect4 rect; public Point pivot; }
    [System.Serializable] class Sheet { public string texture; public Sprite[] sprites; }

    [MenuItem("Assets/PVFX/Slice Sheet")]
    static void Slice()
    {
        var json = (TextAsset)Selection.activeObject;
        var sheet = JsonUtility.FromJson<Sheet>(json.text);
        var folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(json));
        var importer = (TextureImporter)AssetImporter.GetAtPath(Path.Combine(folder, sheet.texture));
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var sprites = new SpriteMetaData[sheet.sprites.Length];
        for (var i = 0; i < sprites.Length; i++)
        {
            var s = sheet.sprites[i];
            sprites[i] = new SpriteMetaData
            {
                name = s.name,
                rect = new Rect(s.rect.x, s.rect.y, s.rect.width, s.rect.height),
                alignment = (int)SpriteAlignment.Custom,
                pivot = new Vector2(s.pivot.x, s.pivot.y),
            };
        }
        importer.spritesheet = sprites;
        importer.SaveAndReimport();
    }
}
```
