using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 플레이어의 게임 데이터와 HUD를 연결한다.
    //  - UnitStats: 하단 HP/MP 바
    //  - PlayerFoodRecovery: HP/MP 바 뒤의 회복 예고 (표시만 한다. 실제 HP/MP는 회복 턴에만 바뀐다)
    //  - CharacterAttributes, EquipmentManager, PlayerProgression, PlayerSkills: STATS [C] 창(StatsWindow)
    // 값이 바뀌었다는 이벤트를 받을 때만 화면을 갱신한다.
    [RequireComponent(typeof(AbyssHUD))]
    public sealed class UnitStatsUIBridge : MonoBehaviour
    {
        [Tooltip("STATS [C] 창의 StatsWindow. 비워 두면 HP/MP 바만 갱신한다")]
        [SerializeField] private StatsWindow statsWindow;

        [Tooltip("HP 바 Fill 바로 뒤의 회복 예고 이미지. 색은 이 Image의 Color에서 바꾼다")]
        [SerializeField] private Image healthForecast;
        [Tooltip("MP 바 Fill 바로 뒤의 회복 예고 이미지. 색은 이 Image의 Color에서 바꾼다")]
        [SerializeField] private Image manaForecast;

        private AbyssHUD hud;
        private UnitStats bound;
        private CharacterAttributes attributes;
        private EquipmentManager equipment;
        private PlayerProgression progression;
        private PlayerFoodRecovery foodRecovery;
        private PlayerSkills skills;

        // 지금 HUD에 연결된 플레이어 체력. 아직 플레이어가 없으면 null
        public UnitStats Bound => bound;

        private void OnEnable()
        {
            hud = GetComponent<AbyssHUD>();
            StartCoroutine(FindPlayer());
        }

        // EntitySpawner가 플레이어를 생성할 때까지 기다립니다.

        private IEnumerator FindPlayer()
        {
            while (true)
            {
                if (bound == null)
                {
                    var player = FindAnyObjectByType<PlayerController>();

                    if (player != null)
                        Bind(player.GetComponent<UnitStats>());
                    else
                        RefreshForecast();
                }

                yield return new WaitForSecondsRealtime(0.5f);
            }
        }

        public void Bind(UnitStats stats)
        {
            Unbind();

            bound = stats;

            if (bound == null)
                return;

            attributes = bound.GetComponent<CharacterAttributes>();
            equipment = bound.GetComponent<EquipmentManager>();
            progression = bound.GetComponent<PlayerProgression>();
            foodRecovery = bound.GetComponent<PlayerFoodRecovery>();
            skills = bound.GetComponent<PlayerSkills>();

            bound.HealthChanged += OnHealthChanged;
            bound.ManaChanged += OnManaChanged;

            if (attributes != null)
                attributes.AttributesChanged += RefreshStatsWindow;

            if (equipment != null)
                equipment.EquipmentChanged += RefreshStatsWindow;

            if (progression != null)
            {
                progression.ProgressChanged += RefreshStatsWindow;
                progression.LevelChanged += OnLevelChanged;
            }

            if (foodRecovery != null)
                foodRecovery.Changed += RefreshForecast;

            // 패시브는 TryLearn이 스킬을 추가한 뒤에 반영된다 (ProgressChanged는 그보다 먼저 온다)
            if (skills != null)
                skills.LearnedChanged += RefreshStatsWindow;

            hud.SetHealth(bound.CurrentHealth, bound.MaxHealth);
            hud.SetMana(bound.CurrentMana, bound.MaxMana);
            RefreshForecast();

            if (statsWindow != null)
                statsWindow.Bind(bound, attributes, equipment, progression);
        }

        private void OnHealthChanged(int current, int maximum)
        {
            hud.SetHealth(current, maximum);
            RefreshForecast();
            RefreshStatsWindow();
        }

        private void OnManaChanged(int current, int maximum)
        {
            hud.SetMana(current, maximum);
            RefreshForecast();
            RefreshStatsWindow();
        }

        private void OnLevelChanged(int level)
        {
            AbyssHUD.Notify("Level Up!  LV. " + level);
        }

        // 회복이 없거나 죽었거나 플레이어가 없으면 0. 불투명한 Fill이 현재 값까지 덮으므로 그 뒤만 흐리게 보인다
        private void LateUpdate() => RefreshForecast();

        private void RefreshForecast()
        {
            bool active = bound != null && !bound.IsDead;
            PlayerTimedBuffStatus recovery = active ? bound.GetComponent<PlayerTimedBuffStatus>() : null;
            SetForecast(healthForecast, active ? bound.CurrentHealth : 0, active ? (foodRecovery != null ? foodRecovery.RemainingHealth : 0) + (recovery != null ? recovery.PendingHealing : 0) : 0, active ? bound.MaxHealth : 0);
            SetForecast(manaForecast, active ? bound.CurrentMana : 0, active && foodRecovery != null ? foodRecovery.RemainingMana : 0, active ? bound.MaxMana : 0);
        }

        private static void SetForecast(Image forecast, int current, int pending, int maximum)
        {
            if (forecast != null)
                forecast.fillAmount = pending > 0 && maximum > 0 ? Mathf.Clamp01((float)(current + pending) / maximum) : 0f;
        }

        private void RefreshStatsWindow()
        {
            if (statsWindow != null)
                statsWindow.Refresh();
        }

        private void Unbind()
        {
            // 플레이어가 이미 파괴됐어도 구독은 해제한다 (Unity의 == null 대신 ReferenceEquals)
            if (!ReferenceEquals(bound, null))
            {
                bound.HealthChanged -= OnHealthChanged;
                bound.ManaChanged -= OnManaChanged;
            }

            if (!ReferenceEquals(attributes, null))
                attributes.AttributesChanged -= RefreshStatsWindow;

            if (!ReferenceEquals(equipment, null))
                equipment.EquipmentChanged -= RefreshStatsWindow;

            if (!ReferenceEquals(progression, null))
            {
                progression.ProgressChanged -= RefreshStatsWindow;
                progression.LevelChanged -= OnLevelChanged;
            }

            if (!ReferenceEquals(foodRecovery, null))
                foodRecovery.Changed -= RefreshForecast;

            if (!ReferenceEquals(skills, null))
                skills.LearnedChanged -= RefreshStatsWindow;

            bound = null;
            attributes = null;
            equipment = null;
            progression = null;
            foodRecovery = null;
            skills = null;
            RefreshForecast();
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            Unbind();
        }
    }
}
