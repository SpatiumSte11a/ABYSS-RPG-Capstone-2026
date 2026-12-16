using System;
using System.Collections.Generic;
using UnityEngine;

// 저장 파일이 에셋을 가리킬 때 쓰는 ID 목록. ID는 각 에셋의 GUID 문자열이고, 에디터 메뉴
// AbyssRPG > Save > Rebuild Player Save Catalog가 아이템·장비·스킬·퀘스트·클래스·외형 에셋으로 채운다.
// 실행 중에는 이 목록만 읽는다 (UnityEditor를 쓰지 않는다). 새 에셋을 만들면 메뉴를 다시 실행한다.
// 목록에 없는 에셋이 들어 있으면 저장하지 않고, 파일의 ID를 찾지 못하면 불러오지 않는다.
[CreateAssetMenu(menuName = "AbyssRPG/Player Save Catalog", fileName = "PlayerSaveCatalog")]
public sealed class PlayerSaveCatalog : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public string id;
        public ScriptableObject asset;
    }

    [Tooltip("가방 칸 수를 확인할 Player 프리팹의 PlayerInventory. 불러오기 전에 저장 파일의 칸 수와 비교한다")]
    [SerializeField] private PlayerInventory playerInventory;

    [SerializeField] private Entry[] entries = Array.Empty<Entry>();

    private Dictionary<string, ScriptableObject> byId;
    private Dictionary<ScriptableObject, string> byAsset;

    public int InventorySlotCount => playerInventory != null ? playerInventory.SlotCount : 0;
    public IReadOnlyList<Entry> Entries => entries;

    // 에셋의 저장 ID. 목록에 없거나 비어 있으면 false
    public bool TryGetId(ScriptableObject asset, out string id)
    {
        id = null;
        if (asset == null) return false;
        BuildLookup();
        return byAsset.TryGetValue(asset, out id);
    }

    // 저장 ID로 에셋을 찾는다. 없거나(삭제된 에셋 포함) 종류가 다르면 false
    public bool TryGet<T>(string id, out T asset) where T : ScriptableObject
    {
        asset = null;
        if (string.IsNullOrEmpty(id)) return false;
        BuildLookup();
        if (!byId.TryGetValue(id, out ScriptableObject found) || found == null) return false;
        asset = found as T;
        return asset != null;
    }

#if UNITY_EDITOR
    // 에디터 메뉴(PlayerSaveCatalogBuilder)만 쓴다
    public void SetEntries(Entry[] newEntries)
    {
        entries = newEntries ?? Array.Empty<Entry>();
        byId = null;
        byAsset = null;
    }
#endif

    private void OnEnable()
    {
        byId = null;
        byAsset = null;
    }

    private void BuildLookup()
    {
        if (byId != null) return;
        byId = new Dictionary<string, ScriptableObject>();
        byAsset = new Dictionary<ScriptableObject, string>();
        foreach (Entry entry in entries)
        {
            if (string.IsNullOrEmpty(entry.id) || entry.asset == null || byId.ContainsKey(entry.id)) continue;
            byId.Add(entry.id, entry.asset);
            if (!byAsset.ContainsKey(entry.asset)) byAsset.Add(entry.asset, entry.id);
        }
    }
}
