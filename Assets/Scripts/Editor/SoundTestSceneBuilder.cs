using System;
using System.Collections.Generic;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 메뉴 AbyssRPG > Build Sound Test Scene
// 작은 고정 맵(Prologue_Warrior)을 복사해 Assets/Scenes/SoundTest.unity를 만들고, 튜토리얼·스승·포탈·원래 몬스터를 뺀 뒤
// 왼쪽에 개발자 패널(SoundTestDirector)을 붙인다. 이미 있으면 덮어쓰기 전에 묻는다.
// 패널 버튼 목록(직업·몬스터·음악·효과음)은 지금 프로젝트에 있는 에셋으로 채운다. 새 몬스터·음악을 넣었으면 다시 실행한다.
public static class SoundTestSceneBuilder
{
    private const string SourceScene = "Assets/Scenes/Prologues/Prologue_Warrior.unity";
    private const string ScenePath = "Assets/Scenes/SoundTest.unity";

    [MenuItem("AbyssRPG/Build Sound Test Scene")]
    private static void BuildFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
            !EditorUtility.DisplayDialog("Build Sound Test Scene", ScenePath + " already exists. Replace it?", "Replace", "Cancel"))
            return;
        Debug.Log(Build());
    }

    public static string Build()
    {
        // 이미 있으면 파일 내용만 바꾼다 (.meta의 GUID와 버전 관리 이력을 지킨다. 지우고 새로 만들면 삭제+추가로 잡힌다)
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
        {
            System.IO.File.Copy(SourceScene, ScenePath, true);
            AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
        }
        else if (!AssetDatabase.CopyAsset(SourceScene, ScenePath)) return "Could not copy " + SourceScene;
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // 튜토리얼에만 쓰던 것 빼기
        RemoveAll<PrologueTutorial>();
        RemoveAll<TutorialMentorNpc>();
        RemoveAll<TutorialPickup>();
        RemoveAll<TutorialMarker>();
        RemoveAll<TutorialHint>();
        RemoveAll<ScenePortal>();
        foreach (SceneEnemySpawner spawner in UnityEngine.Object.FindObjectsByType<SceneEnemySpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(spawner);
            so.FindProperty("spawns").arraySize = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        EntitySpawner entitySpawner = UnityEngine.Object.FindAnyObjectByType<EntitySpawner>();
        Font font = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/TutorialHint.prefab")
            .transform.Find("Panel/Body").GetComponent<Text>().font;

        var root = new GameObject("SoundTest");
        SceneManager.MoveGameObjectToScene(root, scene);
        SoundTestDirector director = root.AddComponent<SoundTestDirector>();

        // 캔버스와 왼쪽 패널 (스크롤)
        var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.layer = LayerMask.NameToLayer("UI");
        canvasGo.transform.SetParent(root.transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform panel = Rect("Panel", canvasGo.transform);
        panel.anchorMin = new Vector2(0, 0);
        panel.anchorMax = new Vector2(0, 1);
        panel.pivot = new Vector2(0, 0.5f);
        panel.offsetMin = new Vector2(8, 110);
        panel.offsetMax = new Vector2(268, -182); // 맵 이름과 HUD 상태 글자(왼쪽 위, 위에서 146~174) 아래부터
        AddImage(panel, new Color(0.05f, 0.04f, 0.12f, 0.88f), true);
        var scroll = panel.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.scrollSensitivity = 30;
        panel.gameObject.AddComponent<RectMask2D>();

        RectTransform content = Rect("Content", panel);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(8, 8, 8, 8);
        layout.spacing = 4;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = content;
        scroll.viewport = panel;

        Label(content, font, "SOUND TEST  (F6: hide)", 18, new Color(1f, 0.85f, 0.4f));
        Text status = Label(content, font, "Pick a class, then spawn monsters.", 13, Color.white);

        Label(content, font, "PLAYER (Lv 30, strong)", 15, new Color(0.7f, 0.8f, 1f));
        PlayerClassDefinition[] classes = new[] { "WarriorClass", "ArcherClass", "MageClass", "RogueClass" }
            .Select(n => AssetDatabase.LoadAssetAtPath<PlayerClassDefinition>("Assets/Data/PlayerClasses/" + n + ".asset"))
            .Where(c => c != null).ToArray();
        Button[] classButtons = classes.Select(c => MakeButton(content, font, c.displayName.ToUpperInvariant(), c.name)).ToArray();

        Label(content, font, "MONSTERS (1 HP)", 15, new Color(0.7f, 0.8f, 1f));
        EnemyController[] monsters = FindEnemyPrefabs();
        Button spawn = MakeButton(content, font, "SPAWN ALL MONSTERS (" + monsters.Length + ")", "Spawn");
        Button clear = MakeButton(content, font, "CLEAR MONSTERS", "Clear");

        Label(content, font, "MUSIC", 15, new Color(0.7f, 0.8f, 1f));
        AudioClip[] music = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio/Music" })
            .Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(c => c != null).OrderBy(c => c.name).ToArray();
        Button[] musicButtons = music.Select(c => MakeButton(content, font, c.name, c.name)).ToArray();
        Button stopMusic = MakeButton(content, font, "STOP MUSIC", "StopMusic");

        Label(content, font, "SOUND EFFECTS", 15, new Color(0.7f, 0.8f, 1f));
        var sfxButtons = new List<Button>();
        foreach (SfxId id in (SfxId[])Enum.GetValues(typeof(SfxId)))
            if (id != SfxId.None) sfxButtons.Add(MakeButton(content, font, id.ToString(), id.ToString()));

        // 무기 종류마다 조건이 가장 낮은 무기 하나 (테스트 플레이어는 능력치가 높아서 모두 낄 수 있다)
        ItemData[] weapons = AssetDatabase.FindAssets("t:ItemData", new[] { "Assets/GameData/Items/Weapons" })
            .Select(g => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(i => i != null && i.equipment != null && i.equipment.slot == EquipmentSlot.Weapon)
            .GroupBy(i => i.equipment.weaponFamily)
            .Select(g => g.OrderBy(i => i.equipment.requiredBaseAttribute + i.equipment.requiredSecondaryBaseAttribute).ThenBy(i => i.name).First())
            .ToArray();

        var data = new SerializedObject(director);
        data.FindProperty("entitySpawner").objectReferenceValue = entitySpawner;
        data.FindProperty("panel").objectReferenceValue = panel.gameObject;
        data.FindProperty("raycaster").objectReferenceValue = canvasGo.GetComponent<GraphicRaycaster>();
        data.FindProperty("statusText").objectReferenceValue = status;
        SetArray(data.FindProperty("classes"), classes);
        SetArray(data.FindProperty("classButtons"), classButtons);
        SetArray(data.FindProperty("testWeapons"), weapons);
        SetArray(data.FindProperty("monsters"), monsters);
        data.FindProperty("spawnButton").objectReferenceValue = spawn;
        data.FindProperty("clearButton").objectReferenceValue = clear;
        SetArray(data.FindProperty("music"), music);
        SetArray(data.FindProperty("musicButtons"), musicButtons);
        data.FindProperty("stopMusicButton").objectReferenceValue = stopMusic;
        SetArray(data.FindProperty("sfxButtons"), sfxButtons.ToArray());
        data.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"{ScenePath}: {classes.Length} classes, {monsters.Length} monsters, {weapons.Length} weapons, {music.Length} music, {sfxButtons.Count} sound effects";
    }

    private static EnemyController[] FindEnemyPrefabs()
    {
        return AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Enemies" })
            .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p)
            .Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p).GetComponent<EnemyController>())
            .Where(e => e != null).ToArray();
    }

    private static void RemoveAll<T>() where T : Component
    {
        foreach (T found in UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (found != null) UnityEngine.Object.DestroyImmediate(found.gameObject);
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static Image AddImage(RectTransform rect, Color color, bool raycast)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    private static Text Label(Transform parent, Font font, string text, int size, Color color)
    {
        RectTransform rect = Rect("Label", parent);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.color = color;
        label.text = text;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        rect.gameObject.AddComponent<LayoutElement>().minHeight = size + 8;
        return label;
    }

    private static Button MakeButton(Transform parent, Font font, string text, string name)
    {
        RectTransform rect = Rect(name, parent);
        Image background = AddImage(rect, new Color(0.22f, 0.2f, 0.42f), true);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        rect.gameObject.AddComponent<LayoutElement>().minHeight = 26;
        Text label = Label(rect, font, text, 13, Color.white);
        label.alignment = TextAnchor.MiddleCenter;
        UnityEngine.Object.DestroyImmediate(label.GetComponent<LayoutElement>());
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        return button;
    }

    private static void SetArray<T>(SerializedProperty property, T[] values) where T : UnityEngine.Object
    {
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
}
