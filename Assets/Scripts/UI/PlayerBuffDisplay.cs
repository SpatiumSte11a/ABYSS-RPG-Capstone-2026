using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // Reads the current HUD player; never stores a reference to a previous scene's player.
    public sealed class PlayerBuffDisplay : MonoBehaviour
    {
        [SerializeField] private UnitStatsUIBridge statsBridge;
        [SerializeField] private GameObject adrenalineRow;
        [SerializeField] private Text adrenalineText;
        [SerializeField] private GameObject evasionRow;
        [SerializeField] private Text evasionText;
        [SerializeField] private GameObject lifestealRow;
        [SerializeField] private Text lifestealText;
        public int ShownLifestealTurns { get; private set; }
        public int ShownEvasionTurns { get; private set; }
        public int ShownTurns { get; private set; } = -1;
        private int shownBonus = -1;

        private void LateUpdate() => Refresh(statsBridge != null ? statsBridge.Bound : null);

        public void Refresh(UnitStats owner)
        {
            WarriorLifestealStatus leech = owner != null && !owner.IsDead ? owner.GetComponent<WarriorLifestealStatus>() : null;
            ShownLifestealTurns = leech != null && leech.isActiveAndEnabled ? leech.TurnsLeft : 0;
            if(lifestealRow != null) lifestealRow.SetActive(ShownLifestealTurns > 0);
            if(lifestealText != null) lifestealText.text = ShownLifestealTurns > 0 ? $"BLOODTHIRST  {ShownLifestealTurns}T   LIFE STEAL {leech.Percent}%" : "";
            RogueEvasionStatus evasion = owner != null && !owner.IsDead ? owner.GetComponent<RogueEvasionStatus>() : null;
            ShownEvasionTurns = evasion != null && evasion.isActiveAndEnabled ? evasion.TurnsLeft : 0;
            if(evasionRow != null) evasionRow.SetActive(ShownEvasionTurns > 0);
            if(evasionText != null) evasionText.text = ShownEvasionTurns > 0 ? $"EVASIVE STEP  {ShownEvasionTurns}T   DODGE +{evasion.DodgePercent}%" : "";
            WarriorBuffStatus buff = owner != null && !owner.IsDead ? owner.GetComponent<WarriorBuffStatus>() : null;
            int turns = buff != null && buff.isActiveAndEnabled ? buff.AdrenalineTurns : 0;
            int bonus = turns > 0 ? buff.AdrenalineHealthPercent : 0;
            if (turns == ShownTurns && bonus == shownBonus) return;
            ShownTurns = turns; shownBonus = bonus;
            if (adrenalineRow != null) adrenalineRow.SetActive(turns > 0);
            if (adrenalineText != null)
                adrenalineText.text = turns > 0 ? $"ADRENALINE  {turns}T   HP +{bonus}% / MP 0" : "";
        }

        private void OnDisable()
        {
            ShownLifestealTurns = 0;
            if(lifestealRow != null) lifestealRow.SetActive(false);
            if(lifestealText != null) lifestealText.text = "";
            ShownEvasionTurns = 0;
            if(evasionRow != null) evasionRow.SetActive(false);
            if(evasionText != null) evasionText.text = "";
            if (adrenalineRow != null) adrenalineRow.SetActive(false);
            if (adrenalineText != null) adrenalineText.text = "";
            ShownTurns = shownBonus = -1;
        }
    }
}
