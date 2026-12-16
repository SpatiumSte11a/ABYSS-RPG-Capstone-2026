using System;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

// Explicitly invoked after reviewed Claude artwork is copied into Assets. No automatic postprocessor.
public static class WarriorClaudeArtSetup
{
    private const string Fx = "Assets/Art/AbyssDungeon/Effects/Skills/WarriorRework/";
    private const string Icons = "Assets/Art/AbyssDungeon/Skills_Icons(32x32)/WarriorRework/";
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play Mode first.");
        foreach (string name in new[] {"WarriorHeaterShield"}) Single(Fx + name + ".png");
        foreach (string name in new[] {"WarriorShieldBashIcon", "WarriorShieldChargeIcon", "WarriorIronWallIcon", "WarriorStunStatus"}) Single(Icons + name + ".png");
        Sprite[] arc = Slice(Fx + "WarriorSkyCleaveArc.png", new Vector2(40f/128f, 32f/128f));
        Sprite[] judgment = Slice(Fx + "WarriorExecutionJudgment.png", new Vector2(.5f, 28f/128f));
        Animation("WarriorSkyCleaveArcClaudeFX", arc, 18, true);
        Animation("WarriorExecutionJudgmentClaudeFX", judgment, 16, false);
        SetDirectionalHeavy();
        SetOverhead("Assets/Prefabs/Effects/Skills/Weapon/WarriorSkyCleaveArcClaudeFX.prefab");
        ApplyStunBadge();
        WarriorBranchSetup.Install();
        Debug.Log("WARRIOR_CLAUDE_ART_APPLIED: heater shield, 3 icons, 2 twelve-frame effects.");
    }
    private static void SetOverhead(string path)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var data = new SerializedObject(root.GetComponent<SkillEffectView>());
            data.FindProperty("keepOverheadArc").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
    private static void SetDirectionalHeavy()
    {
        string[] directions = { "Right", "Left", "Up", "Down" };
        var frames = directions.Select(d => Slice(Fx + "WarriorHeavy" + d + ".png", new Vector2(.5f, .25f))).ToArray();
        const string path = "Assets/Prefabs/Effects/Skills/Weapon/WarriorHeavySlashSwingPolishedFX.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var data = new SerializedObject(root.GetComponent<SkillEffectView>());
            for (int d = 0; d < directions.Length; d++)
            {
                var list = data.FindProperty("swing" + directions[d]); list.arraySize = frames[d].Length;
                for (int i = 0; i < frames[d].Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = frames[d][i];
            }
            var fallback = data.FindProperty("frames"); fallback.arraySize = frames[0].Length;
            for (int i = 0; i < frames[0].Length; i++) fallback.GetArrayElementAtIndex(i).objectReferenceValue = frames[0][i];
            data.FindProperty("keepOverheadArc").boolValue = false;
            data.FindProperty("alignToDirection").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
            var renderer = root.GetComponentInChildren<SpriteRenderer>();
            renderer.sprite = frames[0][0]; renderer.flipX = renderer.flipY = false;
            root.transform.localScale = Vector3.one * .65f;
            root.transform.rotation = Quaternion.identity;
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
    private static void ApplyStunBadge()
    {
        const string path = "Assets/Prefabs/UnitHealthBar.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var data = new SerializedObject(root.GetComponentInChildren<UnitStatusView>(true));
            var badges = data.FindProperty("badges");
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Icons + "WarriorStunStatus.png");
            if (sprite == null) throw new Exception("Reviewed stun art missing.");
            bool found = false;
            for (int i = 0; i < badges.arraySize; i++)
            {
                var badge = badges.GetArrayElementAtIndex(i);
                if (badge.FindPropertyRelative("status").enumValueIndex != (int)UnitStatusView.StatusKind.Stun) continue;
                var icon = badge.FindPropertyRelative("icon").objectReferenceValue as GameObject;
                icon.GetComponent<UnityEngine.UI.Image>().sprite = sprite;
                found = true;
            }
            if (!found) throw new Exception("Stun badge not found.");
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
    private static TextureImporter Importer(string path, SpriteImportMode mode)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new Exception("Missing reviewed art: " + path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = mode;
        importer.spritePixelsPerUnit = 32;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 2048;
        importer.SaveAndReimport();
        return importer;
    }
    private static void Single(string path) => Importer(path, SpriteImportMode.Single);
    private static Sprite[] Slice(string path, Vector2 pivot)
    {
        var importer = Importer(path, SpriteImportMode.Multiple);
        var factory = new SpriteDataProviderFactories(); factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        if (provider == null) throw new Exception("Sprite data provider unavailable: " + path);
        provider.InitSpriteEditorDataProvider();
        var edit = provider.GetDataProvider<ISpriteFrameEditCapability>();
        if (edit == null || !edit.GetEditCapability().HasCapability(EEditCapability.CreateAndDeleteSprite) || !edit.GetEditCapability().HasCapability(EEditCapability.EditPivot))
            throw new Exception("Importer cannot safely slice or set pivots: " + path);
        var old = provider.GetSpriteRects();
        var rects = new SpriteRect[12];
        string name = System.IO.Path.GetFileNameWithoutExtension(path);
        for (int i = 0; i < rects.Length; i++)
        {
            string frame = name + "_" + i.ToString("00");
            var previous = old.FirstOrDefault(r => r.name == frame);
            rects[i] = new SpriteRect {name=frame, rect=new Rect(i*128, 0, 128, 128), alignment=SpriteAlignment.Custom, pivot=pivot, spriteID=previous != null ? previous.spriteID : UnityEngine.GUID.Generate()};
        }
        provider.SetSpriteRects(rects);
        var fileIds = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
        if (fileIds == null) throw new Exception("Sprite name/file ID provider unavailable: " + path);
        fileIds.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
        provider.Apply(); importer.SaveAndReimport();
        var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
        if (sprites.Length != 12) throw new Exception("Expected 12 frames: " + path);
        return sprites;
    }
    private static void Animation(string name, Sprite[] frames, float fps, bool align)
    {
        string path = "Assets/Prefabs/Effects/Skills/Weapon/" + name + ".prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var root = existing != null ? PrefabUtility.LoadPrefabContents(path) : new GameObject(name);
        try
        {
            var view = root.GetComponent<SkillEffectView>();
            if (view == null) view = root.AddComponent<SkillEffectView>();
            var renderer = root.GetComponent<SpriteRenderer>();
            if (renderer == null) renderer = root.AddComponent<SpriteRenderer>();
            var original = AssetDatabase.LoadAssetAtPath<SkillEffectView>("Assets/Prefabs/Effects/Skills/Weapon/WarriorCrushingBlowSwingPolishedFX.prefab");
            var source = original.GetComponentInChildren<SpriteRenderer>();
            renderer.sharedMaterial = source.sharedMaterial;
            renderer.sortingLayerName = "Effects"; renderer.sortingOrder = 200;
            renderer.sprite = frames[0];
            root.transform.localScale = Vector3.one; root.transform.rotation = Quaternion.identity;
            var data = new SerializedObject(view);
            data.FindProperty("visual").objectReferenceValue = renderer;
            var list = data.FindProperty("frames"); list.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            data.FindProperty("framesPerSecond").floatValue = fps;
            data.FindProperty("projectile").boolValue = false;
            data.FindProperty("directedProjectile").boolValue = false;
            data.FindProperty("alignToDirection").boolValue = align;
            data.FindProperty("useElapsedTime").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            if (existing != null) PrefabUtility.UnloadPrefabContents(root);
            else UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
