using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 화면 가운데 위 보스 체력바 + 그 아래 보스 버프/디버프 아이콘 (AbyssHUD 프리팹의 'Boss Health').
    //  - 보스(EnemyController.IsBoss)가 처음 시야에 들어오면 나타나고, 죽으면 빈 바를 잠깐 보여 준 뒤 사라진다.
    //  - 전투가 끝나고 보스가 시야 밖이면 숨긴다. 다시 보이면 다시 나타난다.
    //  - 체력은 UnitStats에서, 상태는 UnitStatusReader에서 읽기만 한다. 상태 아이콘은 보스가 지금 보일 때만 표시한다.
    //  - 보스가 둘 이상이면 아래로 쌓는다(Max Bosses).
    // 위치는 이 오브젝트의 RectTransform(위 가운데 기준), 크기·색은 아래 Inspector 값으로 고친다. 막대와 글자는 실행 중에 만든다.
    public sealed class BossHealthDisplay : MonoBehaviour
    {
        [System.Serializable]
        public struct NameOverride
        {
            [Tooltip("적 프리팹 이름 ((Clone) 제외)")] public string prefabName;
            [Tooltip("화면에 보일 이름 (영어. 한국어는 Localization/Korean/ko_ui.txt)")] public string displayName;
        }

        [SerializeField] private StatusIconLibrary statusIcons;

        [Header("Boss names")]
        [SerializeField] private NameOverride[] names =
        {
            new NameOverride { prefabName = "Gob5", displayName = "Goblin Boss" },
            new NameOverride { prefabName = "DragonBoss", displayName = "Great Dragon" },
            new NameOverride { prefabName = "LizardChief", displayName = "Lizard Chief" },
            new NameOverride { prefabName = "GiantSlimeBoss", displayName = "Giant Slime" },
        };

        [Header("Layout")]
        [SerializeField, Min(100f)] private float barWidth = 560f;
        [SerializeField, Min(8f)] private float barHeight = 22f;
        [SerializeField, Min(8)] private int nameFontSize = 22;
        [SerializeField, Min(8)] private int valueFontSize = 16;
        [SerializeField, Min(16f)] private float iconSize = 34f;
        [SerializeField, Min(0f)] private float iconSpacing = 6f;
        [SerializeField, Min(0f)] private float rowSpacing = 12f;
        [SerializeField, Range(1, 4)] private int maxBosses = 2;

        [Header("Colors")]
        [SerializeField] private Color nameColor = new Color(1f, 0.86f, 0.55f, 1f);
        [SerializeField] private Color frameColor = new Color(0f, 0f, 0f, 0.95f);
        [SerializeField] private Color backgroundColor = new Color(0.12f, 0.05f, 0.06f, 0.92f);
        [SerializeField] private Color fillColor = new Color(0.8f, 0.15f, 0.18f, 1f);
        [SerializeField] private Color lowFillColor = new Color(1f, 0.35f, 0.12f, 1f);
        [SerializeField, Range(0f, 1f)] private float lowHealthRatio = 0.3f;
        [Tooltip("방금 깎인 체력. 잠깐 남았다가 따라 줄어든다")]
        [SerializeField] private Color damageTrailColor = new Color(1f, 0.85f, 0.55f, 0.9f);
        [SerializeField] private Color buffColor = new Color(0.36f, 0.85f, 0.55f, 1f);
        [SerializeField] private Color debuffColor = new Color(0.95f, 0.32f, 0.32f, 1f);

        [Header("Timing (seconds)")]
        [SerializeField, Min(0f)] private float trailDelay = 0.35f;
        [Tooltip("1초에 줄어드는 비율 (0.6 = 체력바 60%)")]
        [SerializeField, Min(0.05f)] private float trailSpeed = 0.6f;
        [SerializeField, Min(0f)] private float deathHold = 2f;
        [SerializeField, Min(0.01f)] private float fadeTime = 0.35f;

        private sealed class Row
        {
            public EnemyController Enemy;
            public UnitStats Stats;
            public RectTransform Rect;
            public CanvasGroup Group;
            public Text Name, Value;
            public RectTransform Fill, Trail;
            public Image FillImage;
            public RectTransform IconParent;
            public StatusIconRow Icons;
            public float Trail01 = 1f, TrailWait;
            public int ShownHealth = -1, ShownMax = -1;
            public float DeadSince = -1f;
            public float Alpha;
            public bool Leaving;
        }

        private readonly List<Row> rows = new();
        private readonly List<UnitStatusEntry> statuses = new();
        private FogOfWar fog;
        private float nextFogLookup;

        private void LateUpdate()
        {
            if (fog == null && Time.unscaledTime >= nextFogLookup)
            {
                fog = FindAnyObjectByType<FogOfWar>();
                nextFogLookup = Time.unscaledTime + 1f;
            }

            // 새로 보인 보스를 추가한다
            foreach (EnemyController enemy in EnemyController.AllEnemies)
            {
                if (rows.Count >= maxBosses) break;
                if (enemy == null || !enemy.IsBoss || enemy.IsDead || !IsSeen(enemy) || Tracking(enemy)) continue;
                rows.Add(CreateRow(enemy));
            }

            bool inCombat = TurnManager.Instance != null && TurnManager.Instance.IsInCombat;
            float y = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                if (!UpdateRow(row, inCombat))
                {
                    Destroy(row.Rect.gameObject);
                    rows.RemoveAt(i--);
                    continue;
                }
                row.Rect.anchoredPosition = new Vector2(0f, -y);
                y += RowHeight(row) + rowSpacing;
            }
        }

        private bool Tracking(EnemyController enemy)
        {
            foreach (Row row in rows) if (row.Enemy == enemy) return true;
            return false;
        }

        private bool IsSeen(EnemyController enemy) =>
            enemy.isActiveAndEnabled && ((fog != null && fog.isActiveAndEnabled && fog.DebugRevealAll) || enemy.IsVisibleToPlayer(fog));

        private float RowHeight(Row row) => nameFontSize + 6f + barHeight + (row.Icons.Width > 0f ? 6f + iconSize : 0f);

        // false를 돌려주면 줄을 지운다
        private bool UpdateRow(Row row, bool inCombat)
        {
            float dt = Time.unscaledDeltaTime;
            // 보스 오브젝트가 죽자마자 삭제돼도 '죽음'으로 보고 빈 바를 Death Hold 동안 보여 준 뒤 흐려지게 한다
            bool gone = row.Enemy == null || row.Stats == null;
            bool dead = gone || row.Stats.IsDead;
            bool seen = !dead && IsSeen(row.Enemy);
            if (dead && row.DeadSince < 0f) row.DeadSince = Time.unscaledTime;
            // 죽었으면 잠깐 뒤, 살아 있으면 전투 밖에서 시야를 벗어났을 때 사라진다
            row.Leaving = dead ? Time.unscaledTime - row.DeadSince > deathHold : !seen && !inCombat;
            row.Alpha = Mathf.MoveTowards(row.Alpha, row.Leaving ? 0f : 1f, dt / fadeTime);
            row.Group.alpha = row.Alpha;
            if (row.Leaving && row.Alpha <= 0f) return false;

            int max = gone ? Mathf.Max(1, row.ShownMax) : Mathf.Max(1, row.Stats.MaxHealth);
            int health = dead ? 0 : Mathf.Clamp(row.Stats.CurrentHealth, 0, max);
            float ratio = (float)health / max;
            if (health != row.ShownHealth || max != row.ShownMax)
            {
                if (health < row.ShownHealth) row.TrailWait = trailDelay;
                row.ShownHealth = health;
                row.ShownMax = max;
                row.Value.text = dead ? "DEFEATED" : health + " / " + max;
                SetWidth(row.Fill, ratio);
                row.FillImage.color = ratio <= lowHealthRatio ? lowFillColor : fillColor;
            }

            // 깎인 부분: 잠깐 기다렸다가 따라 줄어든다. 회복하면 바로 맞춘다
            if (row.Trail01 < ratio) row.Trail01 = ratio;
            else if (row.TrailWait > 0f) row.TrailWait -= dt;
            else row.Trail01 = Mathf.MoveTowards(row.Trail01, ratio, trailSpeed * dt);
            SetWidth(row.Trail, row.Trail01);

            if (seen) UnitStatusReader.Collect(row.Stats, statuses);
            else statuses.Clear();
            row.Icons.Show(statuses);
            return true;
        }

        private static void SetWidth(RectTransform bar, float ratio)
        {
            bar.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
            bar.offsetMax = Vector2.zero;
        }

        private Row CreateRow(EnemyController enemy)
        {
            var row = new Row { Enemy = enemy, Stats = enemy.GetComponent<UnitStats>() };
            row.Rect = StatusIconRow.NewRect("Boss " + enemy.name, transform);
            row.Rect.anchorMin = row.Rect.anchorMax = new Vector2(0.5f, 1f);
            row.Rect.pivot = new Vector2(0.5f, 1f);
            row.Rect.sizeDelta = new Vector2(barWidth, nameFontSize + 6f + barHeight);
            row.Group = row.Rect.gameObject.AddComponent<CanvasGroup>();
            row.Group.alpha = 0f;
            row.Group.blocksRaycasts = true;
            row.Group.interactable = false;

            // 이름(왼쪽)과 체력 숫자(오른쪽)
            row.Name = StatusIconRow.NewText("Name", row.Rect, nameFontSize, TextAnchor.LowerLeft);
            Top(row.Name.rectTransform, 0f, nameFontSize + 4f);
            row.Name.text = BossName(enemy);
            row.Name.color = nameColor;
            row.Name.fontStyle = FontStyle.Bold;
            AddShadow(row.Name.gameObject);
            row.Value = StatusIconRow.NewText("Value", row.Rect, valueFontSize, TextAnchor.LowerRight);
            Top(row.Value.rectTransform, 0f, nameFontSize + 4f);
            AddShadow(row.Value.gameObject);

            // 막대: 테두리 > 바탕 > 깎인 부분 > 남은 체력
            RectTransform frame = StatusIconRow.NewRect("Bar", row.Rect);
            Top(frame, nameFontSize + 6f, barHeight);
            frame.gameObject.AddComponent<Image>().color = frameColor;
            RectTransform back = StatusIconRow.NewRect("Background", frame);
            StatusIconRow.Stretch(back, 2f);
            Image backImage = back.gameObject.AddComponent<Image>();
            backImage.color = backgroundColor;
            row.Trail = FillRect("Damage Trail", back, damageTrailColor, out _);
            row.Fill = FillRect("Fill", back, fillColor, out row.FillImage);
            RectTransform shine = StatusIconRow.NewRect("Shine", row.Fill);
            shine.anchorMin = new Vector2(0f, 0.6f);
            shine.anchorMax = Vector2.one;
            shine.offsetMin = shine.offsetMax = Vector2.zero;
            Image shineImage = shine.gameObject.AddComponent<Image>();
            shineImage.color = new Color(1f, 1f, 1f, 0.16f);
            shineImage.raycastTarget = false;
            for (int q = 1; q < 4; q++) // 25% 눈금
            {
                RectTransform tick = StatusIconRow.NewRect("Tick", back);
                tick.anchorMin = new Vector2(q / 4f, 0f);
                tick.anchorMax = new Vector2(q / 4f, 1f);
                tick.sizeDelta = new Vector2(1f, 0f);
                Image tickImage = tick.gameObject.AddComponent<Image>();
                tickImage.color = new Color(0f, 0f, 0f, 0.45f);
                tickImage.raycastTarget = false;
            }
            foreach (Image image in frame.GetComponentsInChildren<Image>()) image.raycastTarget = false;

            // 상태 아이콘: 막대 바로 아래, 막대 왼쪽 끝에 맞춰 왼쪽부터 나열
            row.IconParent = StatusIconRow.NewRect("Status Icons", row.Rect);
            row.IconParent.anchorMin = row.IconParent.anchorMax = new Vector2(0f, 1f);
            row.IconParent.pivot = new Vector2(0f, 1f);
            row.IconParent.sizeDelta = new Vector2(0f, iconSize);
            row.IconParent.anchoredPosition = new Vector2(0f, -(nameFontSize + 6f + barHeight + 6f));
            row.Icons = new StatusIconRow(row.IconParent)
            {
                Icons = statusIcons,
                Alignment = StatusIconRow.Align.Left,
                Size = iconSize,
                Spacing = iconSpacing,
                BuffColor = buffColor,
                DebuffColor = debuffColor,
            };
            return row;
        }

        private static RectTransform FillRect(string name, RectTransform parent, Color color, out Image image)
        {
            RectTransform rect = StatusIconRow.NewRect(name, parent);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        // 줄 맨 위에서 top만큼 내려온 곳에 높이 height로 가로 전체를 채운다
        private static void Top(RectTransform rect, float top, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(0f, -top - height);
            rect.offsetMax = new Vector2(0f, -top);
        }

        private static void AddShadow(GameObject go)
        {
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        internal string BossName(EnemyController enemy)
        {
            string prefab = enemy.name.Replace("(Clone)", "").Trim();
            foreach (NameOverride entry in names)
                if (!string.IsNullOrEmpty(entry.displayName) && entry.prefabName == prefab) return entry.displayName;
            // "LizardChief" → "Lizard Chief"
            var result = new System.Text.StringBuilder();
            for (int i = 0; i < prefab.Length; i++)
            {
                if (i > 0 && char.IsUpper(prefab[i]) && !char.IsUpper(prefab[i - 1])) result.Append(' ');
                result.Append(prefab[i]);
            }
            return result.ToString();
        }

        private void OnDisable()
        {
            foreach (Row row in rows) if (row.Rect != null) Destroy(row.Rect.gameObject);
            rows.Clear();
        }
    }
}
