using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// UnitHealthBar 인스펙터 아래에 'Fit Height To Head' 버튼을 추가한다.
// 유닛 그림 시트의 모든 프레임에서 실제로 칠해진 가장 높은 픽셀을 찾아, 그 2픽셀 위에 체력바가 오도록 Height를 정한다.
// 같은 유닛에 EnemyAlertIcon("!")과 UnitDamageText(데미지 숫자)가 있으면 체력바보다 Overhead Gap만큼 위로 함께 맞춘다.
// 결과는 Height 칸에 저장되므로 그 뒤에 손으로 더 고칠 수 있다. Ctrl+Z로 되돌릴 수 있다.
//
// 새 몬스터를 여러 개 추가했으면 메뉴 Abyss UI > Fit Enemy Overhead Heights로 모든 프리팹을 한 번에 맞춘다.
[CustomEditor(typeof(UnitHealthBar))]
public class UnitHealthBarEditor : Editor
{
    private const int GapPixels = 2;            // 머리와 체력바 사이 간격
    private const float BarHeightPixels = 5f;   // 체력바 높이 (HealthBarFrame.png가 5픽셀)
    private const float OverheadGap = 0.25f;    // 체력바 가운데에서 "!"·데미지 숫자까지 (8픽셀, 기존 해골 프리팹과 같은 간격)

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();

        if (GUILayout.Button("Fit Height To Head"))
        {
            UnitHealthBar bar = (UnitHealthBar)target;
            if (Fit(bar, true))
                Debug.Log($"{bar.name}: Height = {HeightOf(bar)}", bar);
        }
    }

    // 프로젝트의 모든 프리팹에서 UnitHealthBar가 있는 유닛을 찾아 맞춘다. 바뀐 프리팹만 저장한다.
    [MenuItem("Abyss UI/Fit Enemy Overhead Heights")]
    private static void FitAllPrefabs()
    {
        int changed = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            UnitHealthBar bar = prefab != null ? prefab.GetComponent<UnitHealthBar>() : null;
            if (bar == null)
                continue;

            float before = HeightOf(bar);
            if (!Fit(bar, false))
                continue;

            if (!Mathf.Approximately(before, HeightOf(bar)))
            {
                changed++;
                Debug.Log($"{path}: Height {before} -> {HeightOf(bar)}", prefab);
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"Fit Enemy Overhead Heights: {changed} prefab(s) changed.");
    }

    // 체력바 높이를 그림에 맞추고, "!"와 데미지 숫자를 그 위로 맞춘다
    private static bool Fit(UnitHealthBar bar, bool undo)
    {
        if (!TryFindBarHeight(bar, out float height))
            return false;

        SetHeight(bar, height, undo);

        EnemyAlertIcon alert = bar.GetComponent<EnemyAlertIcon>();
        if (alert != null)
            SetHeight(alert, height + OverheadGap, undo);

        UnitDamageText damage = bar.GetComponent<UnitDamageText>();
        if (damage != null)
            SetHeight(damage, height + OverheadGap, undo);

        return true;
    }

    private static float HeightOf(Component component) =>
        new SerializedObject(component).FindProperty("height").floatValue;

    private static void SetHeight(Component component, float height, bool undo)
    {
        var serialized = new SerializedObject(component);
        serialized.FindProperty("height").floatValue = height;
        if (undo)
            serialized.ApplyModifiedProperties();
        else
            serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(component); // 프리팹 파일에 저장되게 표시한다
    }

    private static bool TryFindBarHeight(UnitHealthBar bar, out float height)
    {
        height = 0f;
        SpriteRenderer unitSprite = bar.GetComponentInChildren<SpriteRenderer>();

        if (unitSprite == null || unitSprite.sprite == null)
        {
            Debug.LogWarning($"{bar.name}: 자식에서 유닛 그림(SpriteRenderer)을 찾지 못했습니다.", bar);
            return false;
        }

        // 원본 PNG를 픽셀을 읽을 수 있는 복사본으로 연다 (가져오기 설정은 바꾸지 않는다)
        string path = AssetDatabase.GetAssetPath(unitSprite.sprite.texture);
        Texture2D pixels = new Texture2D(2, 2);
        pixels.LoadImage(File.ReadAllBytes(path));

        float headPixels = 0f;

        foreach (Sprite frame in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())
            headPixels = Mathf.Max(headPixels, TopAbovePivot(pixels, frame));

        DestroyImmediate(pixels);

        float pixel = 1f / unitSprite.sprite.pixelsPerUnit;
        Vector3 head = unitSprite.transform.TransformPoint(new Vector3(0f, headPixels * pixel, 0f));
        height = bar.transform.InverseTransformPoint(head).y + (GapPixels + BarHeightPixels / 2f) * pixel;
        return true;
    }

    // 한 프레임에서 칠해진 가장 높은 픽셀이 기준점(Pivot)보다 몇 픽셀 위에 있는지
    private static float TopAbovePivot(Texture2D pixels, Sprite frame)
    {
        Rect rect = frame.rect;

        for (int y = (int)rect.yMax - 1; y >= (int)rect.y; y--)
        {
            for (int x = (int)rect.x; x < (int)rect.xMax; x++)
            {
                if (pixels.GetPixel(x, y).a > 0f)
                    return y + 1 - (rect.y + frame.pivot.y);
            }
        }

        return 0f;
    }
}
