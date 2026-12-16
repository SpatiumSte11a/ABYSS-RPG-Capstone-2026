using System;
using System.Collections.Generic;
using Abyss.UI;
using UnityEditor;
using UnityEngine;

// AbyssRPG > Save > Rebuild Player Save Catalog
// 저장 파일이 쓰는 에셋 ID 목록(PlayerSaveCatalog)을 프로젝트의 기존 에셋으로 다시 채운다. ID는 각 에셋의 GUID다.
// 에셋 파일은 바꾸지 않고(ID 필드를 새로 추가하지 않는다), 카탈로그 에셋 하나만 고친다.
// 새 아이템·장비·스킬·퀘스트·클래스·외형을 만든 뒤 실행한다. 지운 에셋은 목록에서 빠지고, 그 에셋이 든 저장 파일은 불러오지 않는다.
public static class PlayerSaveCatalogBuilder
{
    private const string CatalogPath = "Assets/GameData/PlayerSaveCatalog.asset";

    private static readonly Type[] SavedTypes =
    {
        typeof(ItemData), typeof(EquipmentItemData), typeof(UISkillData),
        typeof(QuestData), typeof(PlayerClassDefinition), typeof(CharacterAppearanceProfile)
    };

    [MenuItem("AbyssRPG/Save/Rebuild Player Save Catalog")]
    public static void Rebuild()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<PlayerSaveCatalog>(CatalogPath);
        if (catalog == null)
        {
            Debug.LogError($"{CatalogPath} is missing. Create it with Create > AbyssRPG > Player Save Catalog first.");
            return;
        }

        var entries = new List<PlayerSaveCatalog.Entry>();
        var paths = new List<string>();
        foreach (Type type in SavedTypes)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:" + type.Name))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadMainAssetAtPath(path) as ScriptableObject;
                if (asset == null || asset.GetType() != type || paths.Contains(path)) continue;
                paths.Add(path);
                entries.Add(new PlayerSaveCatalog.Entry { id = guid, asset = asset });
            }
        }

        // 경로 순서로 두어서 다시 실행해도 같은 내용이 나오게 한다
        var order = new List<int>();
        for (int i = 0; i < entries.Count; i++) order.Add(i);
        order.Sort((a, b) => string.CompareOrdinal(paths[a], paths[b]));
        var sorted = new PlayerSaveCatalog.Entry[entries.Count];
        for (int i = 0; i < order.Count; i++) sorted[i] = entries[order[i]];

        Undo.RecordObject(catalog, "Rebuild Player Save Catalog");
        catalog.SetEntries(sorted);
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        Debug.Log($"Player Save Catalog: {sorted.Length} assets. Player Inventory slots: {catalog.InventorySlotCount}.", catalog);
    }
}
