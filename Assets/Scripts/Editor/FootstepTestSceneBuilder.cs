using System.Collections.Generic;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

// 메뉴 AbyssRPG > Build Footstep Test Scene
// 작은 고정 맵(Prologue_Warrior)을 복사해 Assets/Scenes/FootstepTest.unity를 만든다. 튜토리얼·스승·포탈·몬스터와 원래 지형은 뺀다.
// 바닥을 왼쪽부터 풀(초록 숲) · 돌(보라 동굴) · 얼음(파랑) · 모래(주황 사막) 네 구역으로 나란히 칠하고, 구역마다 이름표를 단다.
// 바닥 타일은 실제 맵(프롤로그·마을·던전 씬)의 Floor에서 쓰던 것을 MapCatalog 규칙으로 나눠 그대로 가져온다.
// 왼쪽 위 패널(FootstepTestDisplay)이 지금 밟은 바닥과 발소리 이름을 보여 주고, 버튼으로 발소리를 바로 들을 수 있다.
// 이미 있으면 덮어쓰기 전에 묻는다.
public static class FootstepTestSceneBuilder
{
    private const string SourceScene = "Assets/Scenes/Prologue_Warrior.unity";
    private const string ScenePath = "Assets/Scenes/FootstepTest.unity";
    private const string CatalogPath = "Assets/GameData/MapCatalog.asset";
    private const int ZoneWidth = 7;
    private const int ZoneHeight = 7;

    // 바닥 타일을 모아 올 씬들
    private static readonly string[] TileSourceScenes =
    {
        "Assets/Scenes/Prologue_Archer.unity", "Assets/Scenes/Prologue_Rogue.unity", "Assets/Scenes/Prologue_Mage.unity",
        "Assets/Scenes/Prologue_Warrior.unity", "Assets/Scenes/Town.unity", "Assets/Scenes/SlimeForest.unity",
        "Assets/Scenes/DungeonFloor01_Goblins.unity", "Assets/Scenes/DungeonFloor04_Desert.unity"
    };

    private static readonly (MapCatalog.Ground ground, string label, Color color)[] Zones =
    {
        (MapCatalog.Ground.Grass, "GRASS (forest)", new Color(0.6f, 1f, 0.6f)),
        (MapCatalog.Ground.Stone, "STONE (cave)", new Color(0.85f, 0.7f, 1f)),
        (MapCatalog.Ground.Ice, "ICE", new Color(0.65f, 0.85f, 1f)),
        (MapCatalog.Ground.Sand, "SAND (desert)", new Color(1f, 0.8f, 0.5f))
    };

    [MenuItem("AbyssRPG/Build Footstep Test Scene")]
    private static void BuildFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
            !EditorUtility.DisplayDialog("Build Footstep Test Scene", ScenePath + " already exists. Replace it?", "Replace", "Cancel"))
            return;
        Debug.Log(Build());
    }

    public static string Build()
    {
        MapCatalog catalog = AssetDatabase.LoadAssetAtPath<MapCatalog>(CatalogPath);
        if (catalog == null) return "MapCatalog not found: " + CatalogPath;

        // 1. 작은 맵을 복사해서 연다
        // 이미 있으면 파일 내용만 바꾼다 (.meta의 GUID와 버전 관리 이력을 지킨다. 지우고 새로 만들면 삭제+추가로 잡힌다)
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
        {
            System.IO.File.Copy(SourceScene, ScenePath, true);
            AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
        }
        else if (!AssetDatabase.CopyAsset(SourceScene, ScenePath)) return "Could not copy " + SourceScene;
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // 2. 실제 맵에서 바닥 타일을 재질별로 모은다 (많이 쓰인 타일일수록 자주 칠한다).
        //    씬을 Single로 열면 쓰지 않는 에셋이 메모리에서 내려가므로, 반드시 새 씬을 연 다음에 모은다
        Dictionary<MapCatalog.Ground, List<TileBase>> tiles = CollectFloorTiles(catalog);
        foreach (var zone in Zones)
            if (!tiles.ContainsKey(zone.ground)) return "No floor tiles found for " + zone.ground;

        // 3. 테스트에 필요 없는 것을 뺀다

        RemoveAll<PrologueTutorial>();
        RemoveAll<TutorialMentorNpc>();
        RemoveAll<TutorialPickup>();
        RemoveAll<TutorialMarker>();
        RemoveAll<TutorialHint>();
        RemoveAll<ScenePortal>();
        foreach (SceneEnemySpawner spawner in Object.FindObjectsByType<SceneEnemySpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var spawns = new SerializedObject(spawner);
            spawns.FindProperty("spawns").arraySize = 0;   // 몬스터 없이
            spawns.ApplyModifiedPropertiesWithoutUndo();
        }

        EntitySpawner entitySpawner = Object.FindAnyObjectByType<EntitySpawner>();
        var spawnerData = new SerializedObject(entitySpawner);
        Grid grid = (Grid)spawnerData.FindProperty("grid").objectReferenceValue;
        Tilemap floor = (Tilemap)spawnerData.FindProperty("floor").objectReferenceValue;
        Tilemap fog = grid.transform.Find("Fog")?.GetComponent<Tilemap>();

        // 안개 없이 네 구역을 한눈에 본다
        FogOfWar fogOfWar = Object.FindAnyObjectByType<FogOfWar>();
        if (fogOfWar != null)
        {
            var fogData = new SerializedObject(fogOfWar);
            fogData.FindProperty("debugRevealAll").boolValue = true;
            fogData.ApplyModifiedPropertiesWithoutUndo();
        }

        // 4. 원래 지형(바닥·벽·소품·장식)을 지우고 네 구역을 칠한다
        foreach (Tilemap map in grid.GetComponentsInChildren<Tilemap>(true))
            if (map != fog) map.ClearAllTiles();

        var random = new System.Random(2026);
        for (int z = 0; z < Zones.Length; z++)
        {
            List<TileBase> pool = tiles[Zones[z].ground];
            for (int x = 0; x < ZoneWidth; x++)
                for (int y = 0; y < ZoneHeight; y++)
                    floor.SetTile(new Vector3Int(z * ZoneWidth + x, y, 0), pool[random.Next(pool.Count)]);
        }

        // 플레이어는 첫 구역(풀) 가운데에서 시작한다
        SceneSpawnPoint start = Object.FindObjectsByType<SceneSpawnPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        if (start != null) start.transform.position = grid.GetCellCenterWorld(new Vector3Int(ZoneWidth / 2, ZoneHeight / 2, 0));

        Font font = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/TutorialHint.prefab")
            .transform.Find("Panel/Body").GetComponent<Text>().font;

        var root = new GameObject("FootstepTest");
        SceneManager.MoveGameObjectToScene(root, scene);

        // 5. 구역 이름표 (월드 공간, 구역 위쪽)
        var signs = new GameObject("Zone Labels", typeof(RectTransform), typeof(Canvas));
        signs.transform.SetParent(root.transform, false);
        var signCanvas = signs.GetComponent<Canvas>();
        signCanvas.renderMode = RenderMode.WorldSpace;
        signCanvas.sortingOrder = 50;
        for (int z = 0; z < Zones.Length; z++)
        {
            Vector3 top = grid.CellToWorld(new Vector3Int(z * ZoneWidth, ZoneHeight, 0));
            Vector3 size = grid.CellToWorld(new Vector3Int(ZoneWidth, 1, 0)) - grid.CellToWorld(Vector3Int.zero);   // 구역 폭 × 한 칸 높이
            RectTransform sign = Rect(Zones[z].ground + " Label", signs.transform);
            sign.sizeDelta = new Vector2(ZoneWidth * 40, 40);
            sign.localScale = new Vector3(size.x / (ZoneWidth * 40), size.y / 40, 1);
            sign.position = top + new Vector3(size.x * 0.5f, size.y * 0.5f, 0);
            Text text = sign.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = 24;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Zones[z].color;
            text.text = Zones[z].label;
            text.raycastTarget = false;
            sign.gameObject.AddComponent<Outline>().effectColor = Color.black;
        }

        // 6. 왼쪽 위 안내 패널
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
        panel.anchorMin = panel.anchorMax = new Vector2(0, 1);
        panel.pivot = new Vector2(0, 1);
        panel.anchoredPosition = new Vector2(8, -182); // 맵 이름과 HUD 상태 글자(왼쪽 위) 아래
        panel.sizeDelta = new Vector2(280, 0);
        var background = panel.gameObject.AddComponent<Image>();
        background.color = new Color(0.05f, 0.04f, 0.12f, 0.88f);
        var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(10, 10, 10, 10);
        layout.spacing = 5;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Label(panel, font, "FOOTSTEP TEST  (F6: hide)", 18, new Color(1f, 0.85f, 0.4f));
        Label(panel, font, "Walk across the four floors.\nThe footstep follows the tile you land on.", 13, Color.white);
        Text current = Label(panel, font, "Waiting for the player...", 16, new Color(0.7f, 1f, 0.7f));
        Label(panel, font, "PLAY ONE STEP", 15, new Color(0.7f, 0.8f, 1f));
        var buttons = Zones.Select(z => MakeButton(panel, font, z.label.Split(' ')[0], GameSfx.FootstepOf(z.ground).ToString())).ToArray();

        FootstepTestDisplay display = root.AddComponent<FootstepTestDisplay>();
        var data = new SerializedObject(display);
        data.FindProperty("entitySpawner").objectReferenceValue = entitySpawner;
        data.FindProperty("mapCatalog").objectReferenceValue = catalog;
        data.FindProperty("panel").objectReferenceValue = panel.gameObject;
        data.FindProperty("raycaster").objectReferenceValue = canvasGo.GetComponent<GraphicRaycaster>();
        data.FindProperty("currentText").objectReferenceValue = current;
        SerializedProperty buttonList = data.FindProperty("footstepButtons");
        buttonList.arraySize = buttons.Length;
        for (int i = 0; i < buttons.Length; i++)
            buttonList.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i];
        data.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return ScenePath + ": " + string.Join(", ", Zones.Select(z => z.ground + " " + tiles[z.ground].Distinct().Count() + " tiles"));
    }

    // 각 씬의 Floor에 칠해진 타일을 바닥 재질별로 모은다 (칠해진 칸 수만큼 넣어서 많이 쓰인 타일이 자주 뽑힌다)
    private static Dictionary<MapCatalog.Ground, List<TileBase>> CollectFloorTiles(MapCatalog catalog)
    {
        var result = new Dictionary<MapCatalog.Ground, List<TileBase>>();
        foreach (string path in TileSourceScenes)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
            Scene source = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            EntitySpawner spawner = source.GetRootGameObjects().Select(g => g.GetComponentInChildren<EntitySpawner>(true)).FirstOrDefault(s => s != null);
            Tilemap floor = spawner != null ? (Tilemap)new SerializedObject(spawner).FindProperty("floor").objectReferenceValue : null;
            if (floor != null)
            {
                foreach (Vector3Int cell in floor.cellBounds.allPositionsWithin)
                {
                    TileBase tile = floor.GetTile(cell);
                    // 씬 안에만 들어 있는 타일은 씬을 닫으면 사라지므로 에셋으로 저장된 타일만 쓴다
                    if (tile == null || !AssetDatabase.Contains(tile)) continue;
                    if (!catalog.TryGetTileGround(floor.GetSprite(cell), out MapCatalog.Ground ground)) continue;
                    if (!result.TryGetValue(ground, out List<TileBase> list)) result[ground] = list = new List<TileBase>();
                    list.Add(tile);
                }
            }
            EditorSceneManager.CloseScene(source, true);
        }
        return result;
    }

    private static void RemoveAll<T>() where T : Component
    {
        foreach (T found in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (found != null) Object.DestroyImmediate(found.gameObject);
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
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
        return label;
    }

    private static Button MakeButton(Transform parent, Font font, string text, string name)
    {
        RectTransform rect = Rect(name, parent);
        var background = rect.gameObject.AddComponent<Image>();
        background.color = new Color(0.22f, 0.2f, 0.42f);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        rect.gameObject.AddComponent<LayoutElement>().minHeight = 30;
        Text label = Label(rect, font, text, 14, Color.white);
        label.alignment = TextAnchor.MiddleCenter;
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        return button;
    }
}
