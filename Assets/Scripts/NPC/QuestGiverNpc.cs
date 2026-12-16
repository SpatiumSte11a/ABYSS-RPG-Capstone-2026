using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

// The campaign keeps its original chain. Showcase uses separate quest assets.
public sealed class QuestGiverNpc : NpcBase
{
    [SerializeField] private QuestData quest;
    [Tooltip("게임을 켜고 처음 대화할 때 한 번 보여 줄 인사 (영어로 쓰고, 번역은 Localization 표에 같은 줄을 넣는다)")]
    [SerializeField, TextArea] private string talkGreeting;
    [Tooltip("인사 뒤 보여 줄 대사")]
    [SerializeField, TextArea] private string[] talkLines;
    [SerializeField] private QuestData[] showcaseQuests;

    private static readonly Dictionary<string, int> nextTalkLine = new();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetTalk()
    {
        nextTalkLine.Clear();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu") nextTalkLine.Clear();
    }
    private bool HasTalk => talkLines != null && talkLines.Length > 0;
    private bool IsShowcase => gameObject.scene.name == "Showcase" && showcaseQuests != null && showcaseQuests.Length > 0;
    private string TalkKey => gameObject.scene.name + ":" + npcName;

    public QuestData Quest
    {
        get
        {
            if (IsShowcase)
            {
                // The existing quest marker also reads this property: ready first,
                // then unaccepted, then active. No campaign data is changed.
                foreach (QuestStatus status in new[] { QuestStatus.ReadyToTurnIn, QuestStatus.NotStarted, QuestStatus.Active })
                    foreach (QuestData entry in showcaseQuests)
                        if (entry != null && QuestLog.GetStatus(entry) == status) return entry;
                return null;
            }
            QuestData current = quest;
            var visited = new HashSet<QuestData>();
            while (current != null && current.nextQuest != null &&
                   QuestLog.GetStatus(current) == QuestStatus.Completed)
            {
                if (!visited.Add(current)) break;
                current = current.nextQuest;
            }
            return current;
        }
    }

    protected override void Talk(PlayerController player)
    {
        if (IsShowcase && player.TryGetComponent(out PlayerQuests demoQuests))
        {
            ShowShowcaseMenu(player, demoQuests);
            return;
        }
        QuestData current = Quest;
        if (current == null || !player.TryGetComponent(out PlayerQuests quests))
        {
            if (HasTalk) ShowTalkLine(player);
            else dialogueBox.Show(npcName, portrait, "...", player, Leave());
            return;
        }
        switch (QuestLog.GetStatus(current))
        {
            case QuestStatus.NotStarted:
                if (!QuestLog.CanAccept(current, out string reason))
                {
                    dialogueBox.Show(npcName, portrait, reason, player, Leave());
                    return;
                }
                ShowQuestDialogue(current.offerText + "\n\n" + current.inProgressText, player,
                    new DialogueBox.Option("Accept", () => Accept(player, quests, current)),
                    new DialogueBox.Option("Not now", dialogueBox.Close));
                break;
            case QuestStatus.Active:
                ShowQuestDialogue(current.inProgressText, player, WithTalk(player, Leave()));
                break;
            case QuestStatus.ReadyToTurnIn:
                ShowQuestDialogue(current.showEndingOnReward ? current.readyText + "\n\n" + current.completedText : current.readyText, player,
                    new DialogueBox.Option("Claim reward", () => GiveReward(player, quests, current)));
                break;
            default:
                ShowQuestDialogue(current.completedText, player, WithTalk(player, Leave()));
                break;
        }
    }

    private void ShowShowcaseMenu(PlayerController player, PlayerQuests quests)
    {
        QuestData ready = null;
        bool unaccepted = false, active = false;
        foreach (QuestData entry in showcaseQuests)
        {
            if (entry == null) continue;
            switch (QuestLog.GetStatus(entry))
            {
                case QuestStatus.NotStarted: unaccepted = true; break;
                case QuestStatus.Active: active = true; break;
                case QuestStatus.ReadyToTurnIn: if (ready == null) ready = entry; break;
            }
        }
        if (unaccepted)
        {
            dialogueBox.Show(npcName, portrait,
                "I have five quests for you. Complete them in any order. Accept them before you enter a dungeon.", player,
                new DialogueBox.Option("Accept quests", () => AcceptShowcase(player, quests)),
                new DialogueBox.Option("Talk", () => ShowTalkLine(player)), Leave());
        }
        else if (ready != null)
        {
            QuestData selected = ready;
            dialogueBox.Show(npcName, portrait,
                selected.displayName + "\n" + "Well done! Here is your reward.", player,
                new DialogueBox.Option("Claim reward", () => ClaimShowcase(player, quests, selected)),
                new DialogueBox.Option("Talk", () => ShowTalkLine(player)), Leave());
        }
        else
        {
            dialogueBox.Show(npcName, portrait, active ? "Press J outside combat to check your quests and progress." :
                "All five quests are complete. Thank you for your help!", player, WithTalk(player, Leave()));
        }
    }

    private void AcceptShowcase(PlayerController player, PlayerQuests quests)
    {
        foreach (QuestData entry in showcaseQuests)
        {
            if (entry == null || QuestLog.GetStatus(entry) != QuestStatus.NotStarted) continue;
            if (!quests.Accept(entry))
            {
                dialogueBox.Show(npcName, portrait, "Unable to accept this quest.", player, Leave());
                return;
            }
        }
        ShowShowcaseMenu(player, quests);
    }

    private void ClaimShowcase(PlayerController player, PlayerQuests quests, QuestData selected)
    {
        if (!quests.TryClaim(QuestLog.Find(selected), true, out string reason))
        {
            dialogueBox.Show(npcName, portrait, reason, player, Leave());
            return;
        }
        // One click claims one quest. The next reward requires a separate click.
        ShowQuestDialogue(selected.displayName + "\n" + "Reward: " + selected.RewardText(", "), player,
            new DialogueBox.Option("Next", () => ShowShowcaseMenu(player, quests)), Leave());
    }

    private void Accept(PlayerController player, PlayerQuests quests, QuestData offered)
    {
        if (!QuestLog.CanAccept(offered, out string reason) || !quests.Accept(offered))
        {
            dialogueBox.Show(npcName, portrait, reason ?? "Unable to accept this quest.", player, Leave());
            return;
        }
        ShowQuestDialogue(offered.description + System.Environment.NewLine + ProgressText(offered).TrimStart(), player, Leave());
    }
    private void GiveReward(PlayerController player, PlayerQuests quests, QuestData completed)
    {
        if (!quests.TryClaim(QuestLog.Find(completed), true, out string reason))
        {
            dialogueBox.Show(npcName, portrait, reason, player, Leave());
            return;
        }
        string text = "Reward: " + completed.RewardText(", ") + "\n\n" + completed.completedText;
        if (completed.showEndingOnReward)
        {
            string letterNotice = "Oh, a letter arrived for you while you were below. It came a long way over rough roads, so I kept it safe. Here, take it.";
            dialogueBox.Close();
            EndingSequence.Show(player, completed, rewardFinished: () =>
                dialogueBox.Show(npcName, portrait, letterNotice, player,
                    new DialogueBox.Option("Read the letter", () =>
                    {
                        dialogueBox.Close();
                        if (EndingSequence.Show(player, completed, skipReward: true)) return;
                        if (QuestEndingScreen.Show(player, completed)) return;
                        Debug.LogError("Quest ending screen is missing from QuestShopUI.", this);
                    })));
            return;
        }
        ShowQuestDialogue(text, player, Leave());
    }
    private void ShowQuestDialogue(string text, PlayerController player, params DialogueBox.Option[] options)
    {
        string[] pages = text.Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries);
        void ShowPage(int index)
        {
            if (index + 1 < pages.Length)
                dialogueBox.Show(npcName, portrait, pages[index], player,
                    new DialogueBox.Option("Next", () => ShowPage(index + 1)), Leave());
            else
                dialogueBox.Show(npcName, portrait, pages.Length > 0 ? pages[index] : "", player, options);
        }
        ShowPage(0);
    }
    private static string ProgressText(QuestData current)
    {
        QuestProgress progress = QuestLog.Find(current);
        if (progress == null) return "";
        string text = "\n\n" + current.displayName;
        for (int i = 0; i < current.objectives.Length; i++)
            text += $"\n{current.objectives[i].Text}  {progress.AmountOf(i)}/{current.objectives[i].requiredAmount}";
        return text;
    }
    private DialogueBox.Option Leave() => new DialogueBox.Option("Leave", dialogueBox.Close);
    private DialogueBox.Option[] WithTalk(PlayerController player, DialogueBox.Option leave) =>
        HasTalk ? new[] { new DialogueBox.Option("Talk", () => ShowTalkLine(player)), leave } : new[] { leave };
    private void ShowTalkLine(PlayerController player)
    {
        int count = (talkLines?.Length ?? 0) + (string.IsNullOrEmpty(talkGreeting) ? 0 : 1);
        if (count == 0) { dialogueBox.Close(); return; }
        nextTalkLine.TryGetValue(TalkKey, out int index);
        if (index < 0 || index >= count) index = 0;
        bool greeting = !string.IsNullOrEmpty(talkGreeting);
        string line = greeting && index == 0 ? talkGreeting : talkLines[index - (greeting ? 1 : 0)];
        nextTalkLine[TalkKey] = (index + 1) % count;
        dialogueBox.Show(npcName, portrait, line, player,
            new DialogueBox.Option("Next", () => ShowTalkLine(player)), Leave());
    }
}
