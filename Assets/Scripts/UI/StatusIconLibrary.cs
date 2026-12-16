using UnityEngine;

namespace Abyss.UI
{
    // 버프/디버프 종류(UnitStatusId) → 아이콘 그림. 보스 체력바와 핫바 위 플레이어 아이콘 줄이 같은 에셋을 쓴다.
    // 에셋: Assets/GameData/StatusIconLibrary.asset. 아이콘을 바꾸려면 Entries에서 그림만 바꾼다.
    // 목록에 없는 상태는 이름 첫 글자를 대신 그린다.
    [CreateAssetMenu(menuName = "Abyss/UI/Status Icon Library", fileName = "StatusIconLibrary")]
    public sealed class StatusIconLibrary : ScriptableObject
    {
        [System.Serializable]
        public struct Entry
        {
            public UnitStatusId status;
            public Sprite icon;
        }

        [SerializeField] private Entry[] entries = System.Array.Empty<Entry>();

        public Sprite Get(UnitStatusId status)
        {
            foreach (Entry entry in entries)
                if (entry.status == status) return entry.icon;
            return null;
        }
    }
}
