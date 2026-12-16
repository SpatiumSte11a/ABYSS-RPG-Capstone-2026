using UnityEngine;
using UnityEngine.UI;

// 체력바 위 상태 아이콘. 남은 턴은 실제 상태 컴포넌트에서 읽고 UI에서는 세지 않는다.
public class UnitStatusView : MonoBehaviour
{
    public enum StatusKind { Root, Poison, Mark, Exposed, Stun, ArmorBreak }

    [System.Serializable]
    public sealed class Badge
    {
        public StatusKind status;
        public GameObject icon;
        public Text turns;
        [System.NonSerialized] public int shown = -1;
    }

    [SerializeField] private GameObject burnIcon;
    [SerializeField] private Text burnTurns;
    [SerializeField] private GameObject frozenIcon;
    [SerializeField] private Text frozenTurns;
    [Tooltip("속박·독·표식·노출의 아이콘과 남은 턴 글자")]
    [SerializeField] private Badge[] badges = System.Array.Empty<Badge>();
    [Tooltip("상태 표시 사이 간격(체력바 Status Canvas의 픽셀 단위)")]
    [SerializeField, Min(1)] private float spacing = 18f;

    private UnitStats stats;
    private EnemyController enemy;
    private FrozenStatus frozen;
    private RootedStatus rooted;
    private StunnedStatus stunned;
    private ArmorBreakStatus armorBreak;
    private SkillPoisonStatus poison;
    private SkillTargetStatus targetStatus;
    private BattlefieldFire fire;
    private FogOfWar fog;
    private int shownBurn = -1, shownFrozen = -1;

    public void Bind(UnitStats owner)
    {
        stats = owner;
        enemy = owner != null ? owner.GetComponent<EnemyController>() : null;
        frozen = null;
        rooted = null;
        stunned = null;
        armorBreak = null;
        poison = null;
        targetStatus = null;
        shownBurn = shownFrozen = -1;
        foreach (Badge badge in badges) badge.shown = -1;
        fire = FindAnyObjectByType<BattlefieldFire>();
        fog = FindAnyObjectByType<FogOfWar>();
        Refresh();
    }

    private void LateUpdate() => Refresh();

    public void Refresh()
    {
        bool visible = stats != null && !stats.IsDead && enemy != null && enemy.isActiveAndEnabled &&
            ((fog != null && fog.isActiveAndEnabled && fog.DebugRevealAll) || enemy.IsVisibleToPlayer(fog));
        if (visible)
        {
            // 상태는 처음 걸릴 때 붙으므로 없으면 찾고, 찾은 참조는 유지한다.
            if (frozen == null) frozen = enemy.GetComponent<FrozenStatus>();
            if (rooted == null) rooted = enemy.GetComponent<RootedStatus>();
            if (poison == null) poison = enemy.GetComponent<SkillPoisonStatus>();
            if (targetStatus == null) targetStatus = enemy.GetComponent<SkillTargetStatus>();
        }
        int burn = visible && fire != null ? fire.BurnTurns(stats) : 0;
        // 동결은 남은 턴(2, 1)을 보여준다. 마지막 턴까지 소비했으면 아이콘만 잠깐 남는다
        int freeze = visible && frozen != null && frozen.ShowIcon ? Mathf.Max(1, frozen.TurnsLeft) : 0;
        bool changed = Show(burnIcon, burnTurns, burn, ref shownBurn);
        changed |= Show(frozenIcon, frozenTurns, freeze, ref shownFrozen);
        // 턴을 이미 소비했다면 아이콘만 마저 보여주고 남은 턴 숫자는 숨긴다.
        if (frozenTurns != null) frozenTurns.text = visible && frozen != null && frozen.IsFrozen ? frozen.TurnsLeft.ToString() : "";
        foreach (Badge badge in badges)
            changed |= Show(badge.icon, badge.turns, visible ? Remaining(badge.status) : 0, ref badge.shown);
        if (changed) Arrange();
    }

    private int Remaining(StatusKind status)
    {
        switch (status)
        {
            case StatusKind.ArmorBreak:
                if (armorBreak == null && enemy != null) armorBreak = enemy.GetComponent<ArmorBreakStatus>();
                return armorBreak != null && armorBreak.IsActive ? armorBreak.TurnsLeft : 0;
            case StatusKind.Stun:
                if (stunned == null && enemy != null) stunned = enemy.GetComponent<StunnedStatus>();
                return stunned != null && stunned.ShowIcon ? Mathf.Max(1, stunned.TurnsLeft) : 0;
            case StatusKind.Root: return rooted != null ? rooted.TurnsLeft : 0;
            case StatusKind.Poison: return poison != null ? poison.TurnsLeft : 0;
            case StatusKind.Mark: return targetStatus != null ? targetStatus.MarkTurns : 0;
            case StatusKind.Exposed: return targetStatus != null ? targetStatus.ExposedTurns : 0;
            default: return 0;
        }
    }

    private static bool Show(GameObject icon, Text turns, int value, ref int shown)
    {
        if (value == shown) return false;
        shown = value;
        if (icon != null) icon.SetActive(value > 0);
        if (turns != null) turns.text = value > 0 ? value.ToString() : "";
        return true;
    }

    // 현재 켜진 상태만 유닛 가운데를 기준으로 나란히 놓는다.
    private void Arrange()
    {
        int count = shownBurn > 0 ? 1 : 0;
        if (shownFrozen > 0) count++;
        foreach (Badge badge in badges) if (badge.shown > 0 && badge.icon != null) count++;
        float x = -(count - 1) * spacing * 0.5f;
        Place(burnIcon, ref x);
        Place(frozenIcon, ref x);
        foreach (Badge badge in badges) Place(badge.icon, ref x);
    }

    private void Place(GameObject icon, ref float x)
    {
        if (icon == null || !icon.activeSelf) return;
        if (icon.transform is RectTransform rect)
            rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
        x += spacing;
    }

    private void OnDisable()
    {
        Show(burnIcon, burnTurns, 0, ref shownBurn);
        Show(frozenIcon, frozenTurns, 0, ref shownFrozen);
        shownBurn = shownFrozen = -1;
        foreach (Badge badge in badges)
        {
            Show(badge.icon, badge.turns, 0, ref badge.shown);
            badge.shown = -1;
        }
    }
}

