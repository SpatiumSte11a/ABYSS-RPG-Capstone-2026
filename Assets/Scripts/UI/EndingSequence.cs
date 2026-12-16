using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 마지막 퀘스트 보상 후 캐릭터 후일담 → 크레딧 → 순차 기록과 계속하기/메인 메뉴.
    // 배경에는 현재 마을이 어둡게 비치고, 선택한 캐릭터의 대기 동작과 불씨를 비시간제로 재생한다.
    // 엔딩 동안 게임 시간과 플레이어 입력을 멈춘다. 저장 후 나가기는 기존 일시정지 메뉴를 사용한다.
    public sealed class EndingSequence : MonoBehaviour
    {
        private static readonly Color Ink = new Color(0.035f, 0.03f, 0.08f, 1f);
        private static readonly Color Navy = new Color(22f / 255f, 20f / 255f, 45f / 255f, 1f);
        private static readonly Color Cream = new Color(235f / 255f, 206f / 255f, 179f / 255f, 1f);
        private static readonly Color Tan = new Color(213f / 255f, 179f / 255f, 147f / 255f, 1f);
        private static readonly Color Slate = new Color(81f / 255f, 91f / 255f, 152f / 255f, 1f);
        private static readonly Color Gold = new Color(1f, 0.86f, 0.45f, 1f);
        private static readonly Color Faded = new Color(0.72f, 0.7f, 0.88f, 1f);

        private const float Width = 1600f, Height = 900f;
        // 키를 누른 채로 들어왔을 때(대화창의 E) 바로 넘어가지 않게, 단계마다 처음 잠깐은 키를 받지 않는다
        private const float InputDelay = 0.45f;

        private static EndingSequence current;
        public static bool IsOpen => current != null;

        private EndingCreditsSettings settings;
        private PlayerController player;
        private QuestData quest;
        private float previousTimeScale = 1f;
        private RectTransform root;
        private CanvasGroup rootGroup;
        private bool exiting;
        private bool skipReward;
        private System.Action rewardFinished;

        // 엔딩을 시작한다. 이미 떠 있으면 true만 돌려준다
        public static bool Show(PlayerController player, QuestData quest, bool skipReward = false, System.Action rewardFinished = null)
        {
            if (current != null) return true;
            // 엔딩이 열렸다고 표시되기 전에 닫아야 한다 (CloseWindows는 엔딩이 떠 있으면 아무것도 안 한다)
            AbyssHUD.Active?.CloseWindows();
            var go = new GameObject("Ending Sequence", typeof(RectTransform));
            current = go.AddComponent<EndingSequence>();
            current.player = player;
            current.quest = quest;
            current.skipReward = skipReward;
            current.rewardFinished = rewardFinished;
            current.settings = EndingCreditsSettings.Current;
            current.Begin();
            return true;
        }

        private void Begin()
        {
            previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            PlayerInputLock.Lock(player);
            Time.timeScale = 0f;
            BuildCanvas();
            GameSfx.PlayUi(SfxId.Victory);
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            if (!skipReward) yield return RewardStrip();
            if (rewardFinished != null)
            {
                var callback = rewardFinished;
                Finish();
                callback();
                yield break;
            }
            yield return WinScreen();
            yield return CharacterResponse();
            yield return Credits();
            yield return PlayLog();
        }

        // ---------- 1) 보상 띠 ----------
        private IEnumerator RewardStrip()
        {
            RectTransform strip = Rect("Reward Strip", root);
            strip.anchorMin = new Vector2(0f, 0.5f);
            strip.anchorMax = new Vector2(1f, 0.5f);
            strip.pivot = new Vector2(0.5f, 0.5f);
            strip.sizeDelta = new Vector2(0f, 96f);
            strip.anchoredPosition = new Vector2(0f, 180f);
            Image band = strip.gameObject.AddComponent<Image>();
            band.color = Color.white;
            HorizontalGradient(band, new Color(Navy.r, Navy.g, Navy.b, 0f), new Color(Navy.r, Navy.g, Navy.b, 0.96f));
            AddLine(strip, true);
            AddLine(strip, false);

            Text title = NewText("Quest", strip, 30, TextAnchor.MiddleCenter, Gold);
            title.text = quest != null ? "Quest complete: " + quest.displayName : "Quest complete";
            title.fontStyle = FontStyle.Bold;
            Place(title.rectTransform, 0f, 16f, 1200f, 40f);
            AddShadow(title.gameObject, 2f);
            Text reward = NewText("Reward", strip, 20, TextAnchor.MiddleCenter, Cream);
            reward.text = quest != null ? "Reward received: " + quest.RewardText("  /  ") : "";
            Place(reward.rectTransform, 0f, -22f, 1200f, 30f);
            AddShadow(reward.gameObject, 2f);

            CanvasGroup group = strip.gameObject.AddComponent<CanvasGroup>();
            // 왼쪽에서 밀려 들어와 잠깐 머문 뒤 사라진다. 아무 키나 누르면 바로 넘어간다
            yield return Animate(0.45f, t =>
            {
                group.alpha = t;
                strip.anchoredPosition = new Vector2(Mathf.Lerp(-260f, 0f, Smooth(t)), 180f);
            });
            yield return WaitForKeyOrTime(2.6f);
            // 띠를 지우는 순간 WIN 화면이 바로 덮는다
            Destroy(strip.gameObject);
        }

        // ---------- 2) WIN ----------
        private PlayerClassDefinition EndingCharacter => player != null &&
            player.TryGetComponent(out PlayerClassSetup setup) && setup.Definition != null
                ? setup.Definition : PlayerClassSession.Selected;

        private string[] EndingLetterPages()
        {
            // ABYSS NARRATIVE FINAL V3: one paragraph per letter page
            switch (EndingCharacter != null ? EndingCharacter.classId : SkillClass.Warrior)
            {
                case SkillClass.Warrior: return new[] {
                    "Aldric, your latest shipment reached the garrison. We have replenished our food supplies, restored our equipment and organized patrols along the trade routes again.",
                    "Word has reached us that you even managed to defeat a dragon. I admit, when I sent you on reconnaissance, I was expecting somewhat less impressive results.",
                    "Your comrades are waiting for your return. I have already set aside a cup for you. I think you will have plenty to tell us at our table.",
                    "Good work, soldier. — Gorrak"
                };
                case SkillClass.Archer: return new[] {
                    "Gareth, your latest supplies reached Hunter's Hollow safely. We have enough food for the coming season, and the hunters can prepare for the next expedition.",
                    "Your accounts of the monsters and their weaknesses have proved invaluable. Our hunters are already learning to recognize their tracks and avoid the most dangerous places.",
                    "We heard that you even defeated a dragon. I never imagined our little hunter would go quite that far.",
                    "When you return, let us walk the old hunting trail again. There will always be a place for you by our fire. — Sylwen"
                };
                case SkillClass.Mage: return new[] {
                    "Elias, we have received your latest notes and samples. I must admit that some of your observations have provoked rather lively debates among our researchers.",
                    "Thanks to the gold you sent, we have restored some of our laboratories, purchased the materials we need and resumed our research.",
                    "Your notes have already found a place in our library. Several young students have even asked for permission to continue working on your theories.",
                    "We have also heard news of the defeated dragon. I hope the many scorch marks on the pages of your journal really do have a scientific explanation.",
                    "I left a new research journal on your desk. Return when you are ready. I am afraid we now have far more questions than answers.",
                    "Your research has only just begun. — Hollis"
                };
                case SkillClass.Rogue: return new[] {
                    "Raven, thanks to your latest shipments we have finally paid off the guild's debts. Our old comrades are gathering in the hall again, and some are already asking for equipment for new expeditions.",
                    "The minerals you sent have attracted considerable interest from local merchants. It seems the Abyss really does hold more riches than we could have imagined.",
                    "By the way, we have heard rumors about the dragon. I always said a good treasure hunter should know how to avoid trouble. I see you chose to interpret my words in your own way.",
                    "Yesterday I opened a new expedition journal. By morning, it already held twelve names.",
                    "I saved the first line for you. Return when you are ready. I think there is still plenty of interest for us to discover. — Vesk"
                };
                default: return System.Array.Empty<string>();
            }
        }

        private RectTransform CharacterScene(string name)
        {
            RectTransform screen = FullScreen(name);
            Image shade = screen.gameObject.AddComponent<Image>();
            shade.color = new Color(Navy.r, Navy.g, Navy.b, 0.92f);
            var definition = EndingCharacter;
            var hero = CharacterPresentationCatalog.Get(definition);
            RectTransform art = Rect("Character", screen);
            Place(art, -440f, -10f, 440f, 440f);
            Image image = art.gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            var frames = definition != null ? definition.previewFrames : null;
            image.sprite = frames != null && frames.Length > 0 ? frames[0] :
                player != null && player.TryGetComponent(out PlayerAppearance appearance) ? appearance.CurrentSprite : null;
            image.enabled = image.sprite != null;
            var ambience = screen.gameObject.AddComponent<EndingAmbience>();
            ambience.hero = image;
            ambience.frames = frames;
            ambience.motes = new RectTransform[14];
            for (int i = 0; i < ambience.motes.Length; i++)
            {
                RectTransform mote = Rect("Ember", screen);
                Place(mote, -730f + i * 109f, -270f + i % 5 * 65f, 3f, 3f);
                Image glow = mote.gameObject.AddComponent<Image>();
                glow.color = new Color(Gold.r, Gold.g, Gold.b, 0.22f);
                glow.raycastTarget = false;
                ambience.motes[i] = mote;
            }
            Text characterName = NewText("Character Name", screen, 32, TextAnchor.MiddleCenter, Gold);
            characterName.text = hero != null ? Abyss.Localization.Translate(hero.name) : "";
            Place(characterName.rectTransform, -440f, -225f, 450f, 55f);
            Text epithet = NewText("Epithet", screen, 19, TextAnchor.MiddleCenter, Faded);
            epithet.text = hero != null ? Abyss.Localization.Translate(hero.epithet) : "";
            Place(epithet.rectTransform, -440f, -270f, 520f, 45f);
            return screen;
        }

        private IEnumerator WinScreen()
        {
            RectTransform screen = FullScreen("Letter");
            Image shade = screen.gameObject.AddComponent<Image>();
            shade.color = new Color(Navy.r, Navy.g, Navy.b, 0.94f);
            CanvasGroup group = screen.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            RectTransform paper = Rect("Letter Panel", screen);
            Place(paper, 0f, 0f, 1160f, 716f);
            Image paperImage = paper.gameObject.AddComponent<Image>();
            paperImage.color = Navy;
            Outline paperBorder = paper.gameObject.AddComponent<Outline>();
            paperBorder.effectColor = Slate;
            paperBorder.effectDistance = new Vector2(2f, -2f);
            Text title = NewText("Title", paper, 42, TextAnchor.MiddleLeft, Gold);
            title.text = Abyss.Localization.Translate("A letter from home");
            Place(title.rectTransform, 0f, 288f, 1040f, 70f);
            AddShadow(title.gameObject, 3f);
            string sender;
            switch (EndingCharacter != null ? EndingCharacter.classId : SkillClass.Warrior)
            {
                case SkillClass.Archer: sender = "Ranger Sylwen"; break;
                case SkillClass.Mage: sender = "Archmage Hollis"; break;
                case SkillClass.Rogue: sender = "Guildmaster Vesk"; break;
                default: sender = "Drillmaster Gorrak"; break;
            }
            Text speaker = NewText("Sender", paper, 25, TextAnchor.MiddleLeft, Gold);
            speaker.text = Abyss.Localization.Translate(sender);
            Place(speaker.rectTransform, 0f, 227f, 1040f, 45f);
            Text body = NewText("Letter Paragraph", paper, 30, TextAnchor.UpperLeft, Cream);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Truncate;
            body.lineSpacing = 1.3f;
            body.gameObject.AddComponent<LocalizationIgnore>();
            Place(body.rectTransform, 0f, -15f, 1040f, 390f);
            AddShadow(body.gameObject, 2f);
            Text page = NewText("Page Number", paper, 23, TextAnchor.MiddleCenter, Faded);
            Place(page.rectTransform, 0f, -280f, 300f, 40f);
            Text hint = AnyKeyHint(screen, "E  -  Next paragraph");
            hint.text = "";
            yield return Animate(0.6f, t => group.alpha = t);
            string[] paragraphs = EndingLetterPages();
            for (int i = 0; i < paragraphs.Length; i++)
            {
                // Show each localized paragraph separately; never accumulate the entire letter.
                string paragraph = Abyss.Localization.Translate(paragraphs[i]);
                page.text = (i + 1) + " / " + paragraphs.Length;
                body.text = "";
                hint.text = Abyss.Localization.Translate("E  -  Finish paragraph");
                float elapsed = 0f;
                int visible = 0;
                while (visible < paragraph.Length)
                {
                    if (LetterAdvancePressed()) visible = paragraph.Length;
                    else
                    {
                        elapsed += Time.unscaledDeltaTime;
                        visible = Mathf.Min(paragraph.Length, Mathf.FloorToInt(elapsed * 38f));
                    }
                    body.text = paragraph.Substring(0, visible);
                    yield return null;
                }
                body.text = paragraph;
                hint.text = Abyss.Localization.Translate(i + 1 < paragraphs.Length
                    ? "E  -  Next paragraph" : "E  -  Continue");
                while (!LetterAdvancePressed())
                {
                    Blink(hint);
                    yield return null;
                }
                GameSfx.PlayUi(SfxId.UiMove);
                yield return null;
            }
            screen.gameObject.SetActive(false);
            Destroy(screen.gameObject);
        }

        private static bool LetterAdvancePressed() =>
            Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;

        private string CharacterResponseText(bool staying)
        {
            switch (EndingCharacter != null ? EndingCharacter.classId : SkillClass.Warrior)
            {
                case SkillClass.Archer: return staying ? "The forest can wait a little. There are still creatures here I need to understand." : "They are learning to read the new tracks. Good. I wonder how the old forest trail looks now.";
                case SkillClass.Mage: return staying ? "As long as the Abyss exists, I have more to investigate. I will send another research journal when I fill it." : "More questions than answers... Then the journey was not in vain.";
                case SkillClass.Rogue: return staying ? "Keep the first line for me, Vesk. I have not finished searching for treasures yet." : "Twelve names? I hope they at least left me the right to choose the route.";
                default: return staying ? "Keep my cup safe a little longer. There is still work for me here." : "Rumors do travel faster than caravans. I hope nobody has taken my cup yet.";
            }
        }

        private IEnumerator CharacterResponse()
        {
            RectTransform screen = CharacterScene("After the Letter");
            Text response = NewText("Response", screen, 30, TextAnchor.MiddleLeft, Cream);
            response.text = Abyss.Localization.Translate(CharacterResponseText(false));
            response.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(response.rectTransform, 220f, 0f, 750f, 230f);
            AddShadow(response.gameObject, 2f);
            CanvasGroup group = response.gameObject.AddComponent<CanvasGroup>();
            yield return Animate(0.7f, t => group.alpha = t);
            yield return WaitForKeyOrTime(3f);
            yield return Animate(0.7f, t => group.alpha = 1f - t);
            Destroy(screen.gameObject);
        }

        private sealed class EndingAmbience : MonoBehaviour
        {
            public Image hero;
            public Sprite[] frames;
            public RectTransform[] motes;
            private void Update()
            {
                if (hero != null && frames != null && frames.Length > 0)
                    hero.sprite = frames[Mathf.FloorToInt(Time.unscaledTime * 8f) % frames.Length];
                if (motes == null) return;
                for (int i = 0; i < motes.Length; i++)
                {
                    float time = Time.unscaledTime * (8f + i % 4 * 2f);
                    motes[i].anchoredPosition = new Vector2(-730f + i * 109f +
                        Mathf.Sin(Time.unscaledTime * 0.4f + i) * 12f, Mathf.Repeat(time + i * 53f, 720f) - 360f);
                }
            }
        }

        // ---------- 3) 크레딧 ----------
        // 제작진 명단이 모두 지나가면 기록으로 넘어간다. 키를 누르면 건너뛴다.
        private IEnumerator Credits()
        {
            // ABYSS_CREDITS_V2
            RectTransform screen = FullScreen("Credits");
            Image back = screen.gameObject.AddComponent<Image>();
            back.color = new Color(0.01f, 0f, 0.03f, 1f);
            screen.gameObject.AddComponent<RectMask2D>();

            RectTransform column = Rect("Column", screen);
            column.anchorMin = column.anchorMax = new Vector2(0.5f, 0f);
            column.pivot = new Vector2(0.5f, 1f);
            float y = 0f;
            y = CreditLine(column, settings.gameTitle, 72, Gold, y, 1200f, 16f, true, true);
            y = CreditLine(column, "A game by", 27, Faded, y, 1200f, 4f, false, false);
            y = CreditLine(column, "Who is .JSON?", 46, Cream, y, 1200f, 80f, true, true);

            if (settings.sections != null)
                foreach (EndingCreditsSettings.Section section in settings.sections)
                {
                    if (section == null || string.IsNullOrWhiteSpace(section.heading)) continue;
                    y = CreditLine(column, section.heading, 29, Gold, y, 1200f, 20f, true, false);
                    var names = new List<string>();
                    if (section.names != null)
                        foreach (string name in section.names)
                            if (!string.IsNullOrWhiteSpace(name)) names.Add(name);
                    bool testers = section.heading == "PLAYTESTERS";
                    if (testers)
                    {
                        for (int i = 0; i < names.Count; i += 2)
                        {
                            if (i + 1 < names.Count)
                            {
                                CreditLabel(column, names[i], 32, Cream, -300f, y, 560f, 52f, false, true);
                                CreditLabel(column, names[i + 1], 32, Cream, 300f, y, 560f, 52f, false, true);
                            }
                            else CreditLabel(column, names[i], 32, Cream, 0f, y, 1120f, 52f, false, true);
                            y -= 64f;
                        }
                    }
                    else
                        foreach (string name in names)
                            y = CreditLine(column, name, 34, Cream, y, 1200f, 10f, false, false);
                    y -= 70f;
                }

            if (!string.IsNullOrWhiteSpace(settings.thanksMessage))
            {
                y = CreditLine(column, "SPECIAL THANKS", 29, Gold, y, 1200f, 16f, true, false);
                // A separate taller box allows long localized sentences to wrap.
                Text thanks = CreditLabel(column, settings.thanksMessage, 32, Cream, 0f, y, 1120f, 100f, false, false);
                thanks.horizontalOverflow = HorizontalWrapMode.Wrap;
                y -= 165f;
            }
            if (!string.IsNullOrWhiteSpace(settings.winMessage))
                y = CreditLine(column, settings.winMessage, 48, Gold, y, 1200f, 24f, true, false);
            if (settings.footerLines != null)
                foreach (string line in settings.footerLines)
                    if (!string.IsNullOrWhiteSpace(line) && !line.Contains("(link)"))
                        y = CreditLine(column, line, 25, Faded, y, 1200f, 12f, false, true);
            y = CreditLine(column, "whois.json · 2026", 24, Faded, y, 1200f, 36f, false, true);

            float contentHeight = -y;
            column.sizeDelta = new Vector2(1200f, contentHeight);
            Text hint = AnyKeyHint(screen, "Press any key to continue");
            float end = Height + contentHeight;
            float pos = 0f, opened = Time.unscaledTime;
            while (pos < end)
            {
                pos = Mathf.Min(end, pos + Mathf.Max(1f, settings.creditsScrollSpeed) * Time.unscaledDeltaTime);
                Blink(hint);
                if (Time.unscaledTime - opened > InputDelay && AnyKeyPressed())
                {
                    column.anchoredPosition = new Vector2(0f, end);
                    yield return null;
                    break;
                }
                column.anchoredPosition = new Vector2(0f, pos);
                yield return null;
            }
            Destroy(screen.gameObject);
        }

        private static float CreditLine(RectTransform column, string value, int size, Color color,
            float y, float width, float gap, bool bold, bool raw)
        {
            float height = size * 1.55f;
            CreditLabel(column, value, size, color, 0f, y, width, height, bold, raw);
            return y - height - gap;
        }

        private static Text CreditLabel(RectTransform column, string value, int size, Color color,
            float x, float y, float width, float height, bool bold, bool raw)
        {
            Text text = NewText("Credit Line", column, size, TextAnchor.MiddleCenter, color);
            text.text = value ?? "";
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.supportRichText = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Max(14, size / 2);
            text.resizeTextMaxSize = size;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            // Ignore translation, not the project's shared font, for exact nicknames and URLs.
            if (raw) text.gameObject.AddComponent<LocalizationIgnore>();
            AddShadow(text.gameObject, 2f);
            return text;
        }

        private static float AddEndingFooter(RectTransform column, string line, float y)
        {
            if (string.IsNullOrWhiteSpace(line) || line.Contains("(link)")) return y;
            if (!line.StartsWith("https://", System.StringComparison.Ordinal))
                return AddLineText(column, line, 20, Faded, y, FontStyle.Normal, 8f);
            Text text = CreditLabel(column, line, 22, Gold, 0f, y, 720f, 38f, false, true);
            text.raycastTarget = true;
            Button link = text.gameObject.AddComponent<Button>();
            link.targetGraphic = text;
            link.onClick.AddListener(() => Application.OpenURL(line));
            return y - 46f;
        }

#if UNITY_EDITOR
        // Preview only the real credits from the main menu. No quest, save or player state is touched.
        public static void PreviewCreditsOnly()
        {
            if (FindAnyObjectByType<EndingSequence>() != null)
            {
                Debug.LogWarning("[Credits] An ending or credits preview is already open.");
                return;
            }
            var go = new GameObject("Ending Credits Preview", typeof(RectTransform));
            var preview = go.AddComponent<EndingSequence>();
            preview.settings = EndingCreditsSettings.Current;
            preview.BuildCanvas();
            preview.StartCoroutine(preview.PreviewCreditsRoutine());
        }

        private IEnumerator PreviewCreditsRoutine()
        {
            yield return Credits();
            Destroy(gameObject);
        }
#endif

        // ---------- 5) 플레이 기록 ----------
        private IEnumerator PlayLog()
        {
            RectTransform screen = CharacterScene("Journey Record");
            Text title = NewText("Heading", screen, 40, TextAnchor.MiddleLeft, Gold);
            title.text = "PLAY LOG";
            Place(title.rectTransform, 240f, 305f, 740f, 70f);
            RectTransform column = Rect("Records", screen);
            Place(column, 240f, 0f, 740f, 500f);
            PlayStats.Data stats = PlayStats.Capture();
            string[] labels = { "Play time", "Monsters defeated", "Bosses defeated", "Times fallen",
                "Gold earned", "Quests completed", "Final level" };
            string level = player != null && player.TryGetComponent(out PlayerProgression progression)
                ? "LV. " + progression.Level : "—";
            string[] values = { PlayStats.FormatTime(stats.playSeconds), stats.kills.ToString(),
                stats.bossKills.ToString(), stats.deaths.ToString(), stats.goldEarned.ToString(),
                stats.questsCompleted.ToString(), level };
            var groups = new List<CanvasGroup>();
            float y = 0f;
            for (int i = 0; i < labels.Length; i++)
            {
                int index = column.childCount;
                y = AddStatRow(column, labels[i], values[i], y);
                CanvasGroup group = column.GetChild(index).gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                groups.Add(group);
            }
            foreach (CanvasGroup group in groups)
                yield return Animate(0.22f, t => group.alpha = t);
            if (settings.footerLines != null)
                foreach (string line in settings.footerLines)
                    y = AddEndingFooter(column, line, y);
            yield return Buttons(screen);
        }

        // ---------- 6) 계속하기 / 메인 메뉴 ----------
        private IEnumerator Buttons(RectTransform screen)
        {
            RectTransform bar = Rect("Buttons", screen);
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.sizeDelta = new Vector2(560f, 56f);
            bar.anchoredPosition = new Vector2(0f, 40f);
            CanvasGroup group = bar.gameObject.AddComponent<CanvasGroup>();
            Button keep = NewButton(bar, "Stay in the village", -140f, () => Continue(screen));
            NewButton(bar, "End the journey", 140f, GoToMainMenu);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(keep.gameObject);
            yield return Animate(0.4f, t => group.alpha = t);
        }

        private void Continue(RectTransform playLogScreen)
        {
            if (exiting || staying || playLogScreen == null) return;
            staying = true;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            // Hide the previous screen and its buttons before showing the character response.
            // Keep it alive until Finish so any in-flight button animation can end safely.
            playLogScreen.gameObject.SetActive(false);
            StartCoroutine(StayInVillage());
        }

        private bool staying;

        private IEnumerator StayInVillage()
        {
            // Hide all Journey Record content before creating the response. Compatible with the earlier Stay fix.
            Transform record = root.Find("Journey Record");
            if (record != null) record.gameObject.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            RectTransform screen = CharacterScene("Stay in the Village");
            Text response = NewText("Response", screen, 30, TextAnchor.MiddleLeft, Cream);
            response.text = Abyss.Localization.Translate(CharacterResponseText(true));
            response.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(response.rectTransform, 220f, 0f, 750f, 230f);
            AddShadow(response.gameObject, 2f);
            yield return WaitForKeyOrTime(4f);
            yield return Animate(0.6f, t => rootGroup.alpha = 1f - t);
            Finish();
        }

        private void GoToMainMenu()
        {
            if (exiting || staying) return;
            AbyssHUD hud = AbyssHUD.Active;
            PauseSettingsMenu menu = hud != null && hud.gameMenu != null ? hud.gameMenu.GetComponent<PauseSettingsMenu>() : null;
            // 저장하고 나갈지 묻는 창(일시정지 메뉴)은 HUD에 있으므로, 그동안 엔딩 화면을 숨긴다
            rootGroup.alpha = 0f;
            rootGroup.blocksRaycasts = false;
            bool opened = menu != null && menu.OpenSaveBeforeExit(
                () =>
                {
                    exiting = true;
                    SceneFader.LoadScene(PlayStats.MainMenuScene);
                },
                () =>
                {
                    menu.gameObject.SetActive(false);
                    rootGroup.alpha = 1f;
                    rootGroup.blocksRaycasts = true;
                });
            if (!opened)
            {
                rootGroup.alpha = 1f;
                rootGroup.blocksRaycasts = true;
                AbyssHUD.Notify("Unable to save right now. Please try again.");
            }
        }

        private void Finish()
        {
            Time.timeScale = previousTimeScale;
            PlayerInputLock.Unlock();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (current == this) current = null;
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
        }

        // 씬이 바뀌어 사라질 때(메인 메뉴로 나가기)는 SceneFader가 시간을 다시 흐르게 한다
        private void OnDisable()
        {
            if (current == this && !exiting && Time.timeScale == 0f) Time.timeScale = previousTimeScale;
        }

        // ---------- 입력 ----------
        private static bool AnyKeyPressed()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            return (keyboard != null && keyboard.anyKey.wasPressedThisFrame) ||
                   (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame));
        }

        private IEnumerator WaitForKey(Text hint)
        {
            float opened = Time.unscaledTime;
            while (true)
            {
                Blink(hint);
                if (Time.unscaledTime - opened > InputDelay && AnyKeyPressed()) yield break;
                yield return null;
            }
        }

        private static IEnumerator WaitForKeyOrTime(float seconds)
        {
            float opened = Time.unscaledTime;
            while (Time.unscaledTime - opened < seconds)
            {
                if (Time.unscaledTime - opened > InputDelay && AnyKeyPressed()) yield break;
                yield return null;
            }
        }

        private static IEnumerator Animate(float duration, System.Action<float> step)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                step(Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            step(1f);
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private static void Blink(Text hint)
        {
            if (hint == null) return;
            Color c = hint.color;
            c.a = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.5f));
            hint.color = c;
        }

        // ---------- 만들기 ----------
        private void BuildCanvas()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Width, Height);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            root = (RectTransform)transform;
            rootGroup = gameObject.AddComponent<CanvasGroup>();

            // 게임 화면을 살짝 덮어 둔다 (보상 띠 뒤)
            RectTransform dim = Rect("Dim", root);
            Stretch(dim);
            dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0.02f, 0.45f);
        }

        // 화면 전체를 덮는 단계 화면. 페이드 없이 바로 바뀐다 (사이에 게임 화면이 비치지 않게)
        private RectTransform FullScreen(string name)
        {
            RectTransform screen = Rect(name, root);
            Stretch(screen);
            return screen;
        }

        private static Text AnyKeyHint(RectTransform screen, string label)
        {
            Text hint = NewText("Hint", screen, 22, TextAnchor.MiddleCenter, Faded);
            hint.text = label;
            RectTransform rect = hint.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(800f, 30f);
            rect.anchoredPosition = new Vector2(0f, 60f);
            return hint;
        }

        // 가운데 정렬 한 줄을 column 안 y 위치(위에서부터, 음수로 내려감)에 놓고 다음 y를 돌려준다
        private static float AddLineText(RectTransform column, string value, int size, Color color, float y, FontStyle style, float gap)
        {
            float height = size * 1.4f;
            Text text = NewText("Line", column, size, TextAnchor.MiddleCenter, color);
            text.text = value ?? "";
            text.fontStyle = style;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(0f, y - height);
            rect.offsetMax = new Vector2(0f, y);
            AddShadow(text.gameObject, 2f);
            return y - height - gap;
        }

        // 왼쪽에 항목, 오른쪽에 값. 아래에 옅은 점선 느낌의 줄
        private static float AddStatRow(RectTransform column, string label, string value, float y)
        {
            const float height = 52f, gap = 8f;
            RectTransform row = Rect("Row", column);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.offsetMin = new Vector2(0f, y - height);
            row.offsetMax = new Vector2(0f, y);

            Text left = NewText("Label", row, 30, TextAnchor.MiddleLeft, Cream);
            left.text = label;
            Stretch(left.rectTransform);
            left.rectTransform.offsetMin = new Vector2(20f, 0f);
            AddShadow(left.gameObject, 2f);
            Text right = NewText("Value", row, 30, TextAnchor.MiddleRight, Gold);
            right.text = value;
            right.fontStyle = FontStyle.Bold;
            Stretch(right.rectTransform);
            right.rectTransform.offsetMax = new Vector2(-20f, 0f);
            AddShadow(right.gameObject, 2f);

            RectTransform line = Rect("Line", row);
            line.anchorMin = new Vector2(0f, 0f);
            line.anchorMax = new Vector2(1f, 0f);
            line.pivot = new Vector2(0.5f, 0f);
            line.sizeDelta = new Vector2(0f, 2f);
            Image lineImage = line.gameObject.AddComponent<Image>();
            lineImage.color = Color.white;
            HorizontalGradient(lineImage, new Color(Slate.r, Slate.g, Slate.b, 0f), new Color(Slate.r, Slate.g, Slate.b, 0.9f), true);
            return y - height - gap;
        }

        private static Button NewButton(RectTransform parent, string label, float x, UnityEngine.Events.UnityAction onClick)
        {
            RectTransform rect = Rect(label, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(240f, 52f);
            rect.anchoredPosition = new Vector2(x, 0f);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = Slate;
            Outline outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = Cream;
            outline.effectDistance = new Vector2(2f, -2f);
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Slate;
            colors.highlightedColor = new Color(0.45f, 0.48f, 0.78f, 1f);
            colors.selectedColor = new Color(0.45f, 0.48f, 0.78f, 1f);
            colors.pressedColor = Tan;
            colors.colorMultiplier = 1f;
            button.colors = colors;
            button.onClick.AddListener(onClick);
            Text text = NewText("Label", rect, 22, TextAnchor.MiddleCenter, Cream);
            text.text = label;
            text.fontStyle = FontStyle.Bold;
            Stretch(text.rectTransform);
            AddShadow(text.gameObject, 2f);
            return button;
        }

        private static void AddLine(RectTransform strip, bool top)
        {
            RectTransform line = Rect(top ? "Top Line" : "Bottom Line", strip);
            line.anchorMin = new Vector2(0f, top ? 1f : 0f);
            line.anchorMax = new Vector2(1f, top ? 1f : 0f);
            line.pivot = new Vector2(0.5f, top ? 1f : 0f);
            line.sizeDelta = new Vector2(0f, 3f);
            Image image = line.gameObject.AddComponent<Image>();
            image.color = Color.white;
            HorizontalGradient(image, new Color(Gold.r, Gold.g, Gold.b, 0f), Gold);
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
        }

        private static void TopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, -y);
        }

        // 글꼴은 기본 글꼴로 두고, UITextLocalizer가 게임 UI 글꼴(한글)로 바꾸고 번역한다
        private static Text NewText(string name, Transform parent, int size, TextAnchor anchor, Color color)
        {
            RectTransform rect = Rect(name, parent);
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = UIFontTheme.BuiltinFont;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void AddShadow(GameObject go, float distance)
        {
            Shadow shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(distance, -distance);
        }

        private static void AddOutline(GameObject go, Color color, float distance)
        {
            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(distance, -distance);
        }

        // ---------- 그라데이션 (정점 색) ----------
        private static void VerticalGradient(Graphic graphic, Color bottom, Color top) =>
            graphic.gameObject.AddComponent<Gradient>().Set(bottom, top, false, false);

        private static void HorizontalGradient(Graphic graphic, Color edge, Color middle, bool mirror = true) =>
            graphic.gameObject.AddComponent<Gradient>().Set(edge, middle, true, mirror);

        private sealed class Gradient : BaseMeshEffect
        {
            private Color a, b;
            private bool horizontal, mirror;

            public void Set(Color from, Color to, bool isHorizontal, bool isMirror)
            {
                a = from; b = to; horizontal = isHorizontal; mirror = isMirror;
                if (graphic != null) graphic.SetVerticesDirty();
            }

            public override void ModifyMesh(VertexHelper vh)
            {
                if (!IsActive()) return;
                Rect r = graphic.rectTransform.rect;
                UIVertex v = default;
                for (int i = 0; i < vh.currentVertCount; i++)
                {
                    vh.PopulateUIVertex(ref v, i);
                    float t = horizontal ? Mathf.InverseLerp(r.xMin, r.xMax, v.position.x) : Mathf.InverseLerp(r.yMin, r.yMax, v.position.y);
                    if (mirror) t = 1f - Mathf.Abs(t * 2f - 1f);
                    v.color = Color.Lerp(a, b, t);
                    vh.SetUIVertex(v, i);
                }
            }
        }
    }
}
