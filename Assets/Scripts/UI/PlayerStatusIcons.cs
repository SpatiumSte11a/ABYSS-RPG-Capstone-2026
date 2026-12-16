using System.Collections.Generic;
using UnityEngine;

namespace Abyss.UI
{
    // 핫바 왼쪽 위(HP 바 바로 위)에 플레이어의 버프/디버프 아이콘을 왼쪽부터 나란히 보여 준다 (AbyssHUD 프리팹의 'Player Status Icons').
    // 보스 체력바 아래 아이콘과 같은 모양: 네모 테두리(버프 초록 / 디버프 빨강), 왼쪽 아래 남은 턴, 마우스를 올리면 설명.
    // 플레이어는 UnitStatsUIBridge.Bound(지금 HUD에 연결된 플레이어)에서 읽는다. 이전 씬의 플레이어를 붙잡아 두지 않는다.
    // 상태 목록과 남은 턴은 UnitStatusReader가 실제 상태 컴포넌트에서 읽는다. 위치는 이 오브젝트의 RectTransform에서 고친다.
    public sealed class PlayerStatusIcons : MonoBehaviour
    {
        [SerializeField] private UnitStatsUIBridge statsBridge;
        [SerializeField] private StatusIconLibrary statusIcons;
        [SerializeField, Min(16f)] private float iconSize = 34f;
        [SerializeField, Min(0f)] private float spacing = 6f;
        [SerializeField] private Color buffColor = new Color(0.36f, 0.85f, 0.55f, 1f);
        [SerializeField] private Color debuffColor = new Color(0.95f, 0.32f, 0.32f, 1f);

        private readonly List<UnitStatusEntry> statuses = new();
        private StatusIconRow row;
        private readonly List<UnitStatusEntry> permanent = new();

        private void Awake()
        {
            if (statsBridge == null) statsBridge = GetComponentInParent<UnitStatsUIBridge>(true);
            row = new StatusIconRow((RectTransform)transform)
            {
                Icons = statusIcons,
                Alignment = StatusIconRow.Align.Left,
                Size = iconSize,
                Spacing = spacing,
                BuffColor = buffColor,
                DebuffColor = debuffColor,
            };
        }

        private void LateUpdate()
        {
            UnitStats owner = statsBridge != null ? statsBridge.Bound : null;
            if (owner != null) BuffAuraView.Ensure(owner);   // 버프가 켜진 동안 발밑 원
            // ABYSS V23 S5: permanent traits always precede dynamic and timed effects in the same row.
            ClassBalanceTalents.CollectPermanent(owner, permanent);
            UnitStatusReader.Collect(owner, statuses);
            permanent.AddRange(statuses);
            row.Show(permanent);
        }
        private void OnDisable() { row?.Clear(); }
    }
}
