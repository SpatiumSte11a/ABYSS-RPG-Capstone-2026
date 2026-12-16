using System;
using System.Collections;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

// Town tutorial: introduction, quest guidance, shopping and saving.
public sealed class TownTutorialGuide : MonoBehaviour
{
    [Header("Scene references")]
    [SerializeField] private EntitySpawner entitySpawner;
    [SerializeField] private QuestGiverNpc questGiver;
    [SerializeField] private ShopkeeperNpc shopkeeper;
    [Tooltip("무기를 팔고 장비를 재설정(Reforge)하는 대장장이. 비우면 대장장이 안내를 건너뛴다")]
    [SerializeField] private ShopkeeperNpc blacksmith;
    [SerializeField] private DialogueBox dialogueBox;
    [SerializeField] private ShopWindow shopWindow;
    [SerializeField] private TutorialHint hint;
    [SerializeField] private TutorialMarker marker;
    [Tooltip("눌러야 할 버튼을 깜빡이는 테두리로 가리키는 표시 (TutorialHint 프리팹 안에 있다)")]
    [SerializeField] private TutorialCallout callout;
    [Tooltip("퀘스트 장소로 가는 포탈 (Portal_ToSlimeForest)")]
    [SerializeField] private Transform questAreaPortal;
    [Tooltip("튜토리얼이 끝난 뒤 가리킬 던전 입구 (비워도 된다)")]
    [SerializeField] private Transform dungeonPortal;
    [SerializeField] private Tilemap floor;
    [SerializeField] private Tilemap walls;

    [Header("Quest giver walk")]
    [SerializeField, Min(0.5f)] private float walkCellsPerSecond = 4f;

    [Header("Lines")]
    [TextArea(2, 4)]
    [SerializeField]
    private string[] welcomeLines =
    {
        "Well now, a new face! You must be the one who came down the old road.",
        "People come here for different reasons: to protect their homes, study the Abyss or seek valuable discoveries. We all face the dangers it brings.",
        "But the Abyss eats the unprepared. Before you go down there, let me see what you can do."
    };
    [TextArea(2, 4)]
    [SerializeField]
    private string[] goldLines =
    {
        "That's {gold} gold in your purse now. Gold is what keeps adventurers alive here.",
        "You earn it from quests and from monsters you defeat. You spend it on better weapons, armor and potions.",
        "{shop} runs the shop just over there. Go and see what your coin can buy!"
    };

    [Header("Hints (title | body)")]
    [SerializeField] private string acceptTitle = "Accept the quest";
    [TextArea(2, 4)][SerializeField] private string acceptBody = "Stand next to {giver} and press E (or click them) to talk, then choose Accept.";
    [SerializeField] private string huntTitle = "Quest: {quest}";
    [TextArea(2, 4)][SerializeField] private string huntBody = "Go through the north gate to the Slime Forest and defeat 5 slimes.\nYour progress is shown at the top right. Press J for quest details.\nPress M to open the big map.";
    [SerializeField] private string reportTitle = "Report back";
    [TextArea(2, 4)][SerializeField] private string reportBody = "Quest complete! Return to {giver} and press E to claim your reward.";
    [SerializeField] private string goldTitle = "Spend your gold";
    [TextArea(2, 4)][SerializeField] private string goldBody = "You have {gold} G. Your gold is shown at the bottom of the Bag (I).\nWalk to {shop} and press E, then choose Browse goods.";
    [SerializeField] private string shopTitle = "How to buy";
    [TextArea(2, 4)][SerializeField] private string shopBody = "1. Pick a tab at the top (weapons, armor, potions...).\n2. Click an item to see its stats and PRICE.\n3. Press BUY. Items you buy go into your Bag.\n4. To sell, press SELL (70%) and pick items from your Bag.";
    [SerializeField] private string equipTitle = "Use what you bought";
    [TextArea(2, 4)][SerializeField] private string equipBody = "Close the shop with ESC. Open the Bag (I) and right-click the item:\nEQUIP for weapons and armor, USE for potions. Tip: drag potions onto the hotbar.\nOr drag gear onto its slot. R swaps in the weapon from the slot next to it.";
    [SerializeField] private string saveTitle = "Save your game";
    [TextArea(2, 4)][SerializeField] private string saveBody = "Press ESC and choose SAVE GAME, then pick a slot.\nYou can save anytime outside of combat.";
    [Tooltip("상점을 닫은 뒤 '산 물건 써 보기' 안내를 보여 주는 시간 (초). X로 닫으면 바로 다음 안내로 넘어간다")]
    [SerializeField, Min(1f)] private float equipHintSeconds = 8f;
    [Tooltip("상인 안내 중에 대장장이에게 먼저 말을 걸면 대장장이가 하는 말 ({shop}은 상인 이름)")]
    [TextArea(2, 4)][SerializeField] private string blacksmithWaitLine = "Go see {shop} first. Come back to my forge after that.";
    [SerializeField] private string artisanTitle = "Meet the Blacksmith";
    [TextArea(2, 4)][SerializeField] private string artisanBody = "{smith} sells weapons and armor too.\nPress E next to {smith}: Browse goods to buy gear,\nReforge equipment to reroll your gear's bonus stats for gold.";
    [SerializeField] private string doneTitle = "Tutorial complete!";
    [TextArea(2, 4)][SerializeField] private string doneBody = "You learned the basics!\nTo continue later, choose LOAD GAME in the main menu (or ESC > LOAD GAME).";
    [Tooltip("'튜토리얼 완료' 안내를 보여 주는 시간 (초). X로 닫으면 바로 다음 안내로 넘어간다")]
    [SerializeField, Min(1f)] private float doneHintSeconds = 6f;
    [SerializeField] private string storyTitle = "Continue the story";
    [TextArea(2, 4)][SerializeField] private string storyBody = "{giver} has a new quest for you. Press E next to {giver} to accept it.\nEach quest leads you one floor deeper into the Abyss.\nYou can reread every tutorial anytime in ESC > SETTINGS > TUTORIAL.";
    [Tooltip("다음 퀘스트를 받은 뒤 던전 입구를 화살표로 가리키는 시간 (초)")]
    [SerializeField, Min(0f)] private float dungeonArrowSeconds = 10f;

    private PlayerController player;
    private string shownHint;
    private UnityEngine.Object calloutTarget;
    private string calloutText;

    private IEnumerator Start()
    {
        if (!TutorialProgress.PrologueFinished || TutorialProgress.ShopLessonDone)
        {
            enabled = false;
            yield break;
        }

        if (entitySpawner == null || questGiver == null || questGiver.Quest == null || dialogueBox == null || hint == null || marker == null)
        {
            Debug.LogError($"{name}: scene references are missing.", this);
            yield break;
        }

        if (callout == null) hint.TryGetComponent(out callout);

        PlayerPersistence persistence = null;
        while (persistence == null || !persistence.IsRestored)
        {
            player = entitySpawner.CurrentPlayer;
            if (player != null) player.TryGetComponent(out persistence);
            yield return null;
        }

        if (!TutorialProgress.TownIntroDone && QuestLog.GetStatus(questGiver.Quest) == QuestStatus.NotStarted)
            yield return IntroRoutine();
        else
            yield return new WaitForSeconds(3f);
        TutorialProgress.MarkTownIntroDone();

        yield return QuestRoutine();
        yield return ShopLessonRoutine();
    }

    // The quest giver approaches the player and returns to the home cell.
    private IEnumerator IntroRoutine()
    {
        PlayerInputLock.Lock(player);
        yield return new WaitForSeconds(1.2f);

        List<Vector3Int> path = PathToPlayer();
        marker.Point(questGiver.transform);
        yield return Walk(path, 0, path.Count);
        Face(player.transform.position);

        yield return Talk(welcomeLines);
        questGiver.TalkTo(player);
        while (dialogueBox.IsOpen) yield return null;
        marker.Hide();

        path.Reverse();
        Vector3 home = floor.layoutGrid.GetCellCenterWorld(questGiver.HomeCell);
        StartCoroutine(WalkBack(path, home));
    }

    private List<Vector3Int> PathToPlayer()
    {
        List<Vector3Int> path = GridPathfinder.FindPath(questGiver.HomeCell, player.CurrentCell, floor, walls);
        if (path.Count > 0) path.RemoveAt(path.Count - 1);
        return path;
    }

    private IEnumerator WalkBack(List<Vector3Int> path, Vector3 home)
    {
        yield return Walk(path, 1, path.Count);
        yield return StepTo(home);
        Face(player != null ? player.transform.position : home + Vector3.down);
    }

    private IEnumerator Walk(List<Vector3Int> path, int from, int to)
    {
        for (int i = from; i < to; i++)
            yield return StepTo(floor.layoutGrid.GetCellCenterWorld(path[i]));
    }

    private IEnumerator StepTo(Vector3 target)
    {
        Transform npc = questGiver.transform;
        Face(target);
        Vector3 start = npc.position;
        float duration = 1f / walkCellsPerSecond;

        // Use the same hop component as the player and monsters. Only Visual moves
        // vertically; the NPC root, cell path and tutorial markers keep their ground position.
        UnitHop hop = questGiver.GetComponent<UnitHop>();
        bool animateHop = hop != null && hop.isActiveAndEnabled &&
                          (target - start).sqrMagnitude > 0.000001f;
        try
        {
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float progress = t / duration;
                npc.position = Vector3.Lerp(start, target, progress);
                if (animateHop && hop != null) hop.SetStepProgress(progress);
                yield return null;
            }
            npc.position = target;
        }
        finally
        {
            // Reset the visual at landing, including if the iterator is disposed early.
            if (animateHop && hop != null) hop.Land();
        }
    }

    private void Face(Vector3 target)
    {
        SpriteRenderer sprite = questGiver.GetComponentInChildren<SpriteRenderer>();
        float dx = target.x - questGiver.transform.position.x;
        if (sprite != null && Mathf.Abs(dx) > 0.01f)
            sprite.flipX = dx < 0f;
    }

    private IEnumerator Talk(string[] lines)
    {
        bool finished = false;
        ShowLine(lines, 0, () => finished = true);
        while (!finished) yield return null;
    }

    private void ShowLine(string[] lines, int index, Action onFinished)
    {
        if (index >= lines.Length)
        {
            dialogueBox.Close();
            onFinished();
            return;
        }

        string label = index == lines.Length - 1 ? "Okay" : "Next";
        dialogueBox.Show(questGiver.NpcName, questGiver.Portrait, Fill(lines[index]), player,
            new DialogueBox.Option(label, () => ShowLine(lines, index + 1, onFinished)));
    }

    private IEnumerator QuestRoutine()
    {
        QuestData quest = questGiver.Quest;
        while (QuestLog.GetStatus(quest) != QuestStatus.Completed)
        {
            switch (QuestLog.GetStatus(quest))
            {
                case QuestStatus.NotStarted:
                    ShowHint(acceptTitle, acceptBody);
                    marker.Point(questGiver.transform);
                    break;
                case QuestStatus.Active:
                    ShowHint(huntTitle, huntBody);
                    if (questAreaPortal != null) marker.Point(questAreaPortal.position);
                    break;
                case QuestStatus.ReadyToTurnIn:
                    ShowHint(reportTitle, reportBody);
                    marker.Point(questGiver.transform);
                    break;
            }
            yield return new WaitForSeconds(0.25f);
        }
        marker.Hide();
    }

    private IEnumerator ShopLessonRoutine()
    {
        while (dialogueBox.IsOpen) yield return null;
        hint.Hide();
        yield return new WaitForSeconds(0.4f);
        yield return Talk(goldLines);

        // 상점 안내: 사거나 팔면 완료. 사지 않아도 상점을 열어 둘러보고 닫으면 다음 안내로 넘어간다.
        // X는 안내창만 닫는다 (단계는 그대로라서 화살표는 계속 상인을 가리킨다).
        // 이 동안 대장장이에게 말을 걸면 "상인에게 먼저 가 보라"는 대사만 한다.
        if (blacksmith != null) blacksmith.SetRedirectLine(Fill(blacksmithWaitLine));
        bool bought = false;
        bool sold = false;
        bool visitedShop = false;
        int goldBefore = PlayerGold.Amount;
        while (!bought && !sold)
        {
            if (ShopWindow.AnyOpen)
            {
                visitedShop = true;
                ShowHint(shopTitle, shopBody, true);
                marker.Hide();
                bought = PlayerGold.Amount < goldBefore;
                sold = PlayerGold.Amount > goldBefore;
            }
            else if (visitedShop)
            {
                break; // 둘러보고 나왔다
            }
            else
            {
                ShowHint(goldTitle, goldBody);
                if (shopkeeper != null) marker.Point(shopkeeper.transform);
                goldBefore = PlayerGold.Amount;
            }
            yield return null;
        }
        if (blacksmith != null) blacksmith.SetRedirectLine(null);
        marker.Hide();

        if (bought || sold)
        {
            hint.MarkDone();
            GameSfx.PlayUi(SfxId.QuestComplete);
        }
        // 산 물건이 있을 때만 '산 물건 써 보기'를 보여 준다
        if (bought)
        {
            ShowHint(equipTitle, equipBody, true);
            while (ShopWindow.AnyOpen) yield return null;
            ShowHint(equipTitle, equipBody);
            yield return WaitWhileShown(equipHintSeconds);
        }

        TutorialProgress.MarkShopLessonDone();
        yield return ArtisanRoutine();
        yield return SaveLessonRoutine();

        ShowHint(doneTitle, doneBody);
        yield return WaitWhileShown(doneHintSeconds);
        yield return StoryRoutine();
    }

    private IEnumerator StoryRoutine()
    {
        ShowHint(storyTitle, storyBody);
        marker.Point(questGiver.transform);
        while (hint.IsShown && QuestLog.GetStatus(questGiver.Quest) == QuestStatus.NotStarted)
            yield return null;

        if (QuestLog.GetStatus(questGiver.Quest) != QuestStatus.NotStarted)
        {
            hint.MarkDone();
            GameSfx.PlayUi(SfxId.QuestComplete);
            while (dialogueBox.IsOpen) yield return null;
            if (dungeonPortal != null) marker.Point(dungeonPortal.position);
            else marker.Hide();
            yield return new WaitForSeconds(Mathf.Max(hint.TimeUntilReplaceable, dungeonArrowSeconds));
        }
        hint.Hide();
        marker.Hide();
    }

    private IEnumerator WaitWhileShown(float seconds)
    {
        float endAt = Time.time + seconds;
        while (hint.IsShown && Time.time < endAt) yield return null;
    }

    // 대장장이 안내: 대장장이에게 말을 걸거나 재설정 창을 열면 완료, X로 닫으면 건너뛴다
    private IEnumerator ArtisanRoutine()
    {
        if (blacksmith == null || !blacksmith.isActiveAndEnabled) yield break;

        bool talked = false;
        bool closed = false;
        Action<NpcBase> onTalked = npc => { if (npc == blacksmith) talked = true; };
        Action onClosed = () => closed = true;
        NpcBase.Talked += onTalked;
        hint.ClosedByPlayer += onClosed;

        ShowHint(artisanTitle, artisanBody);
        marker.Point(blacksmith.transform);
        while (!talked && !closed && !ReforgeWindow.IsOpen)
            yield return null;

        NpcBase.Talked -= onTalked;
        hint.ClosedByPlayer -= onClosed;
        marker.Hide();
        if (closed) yield break;

        hint.MarkDone();
        GameSfx.PlayUi(SfxId.QuestComplete);
        // 대장장이 대화·상점·재설정 창을 다 닫은 뒤에 저장 안내로 넘어간다
        while (dialogueBox.IsOpen || ShopWindow.AnyOpen || ReforgeWindow.IsOpen)
            yield return null;
        yield return new WaitForSeconds(Mathf.Max(1f, hint.TimeUntilReplaceable));
    }

    private IEnumerator SaveLessonRoutine()
    {
        marker.Hide();
        bool saved = false;
        bool closed = false;
        Action onSaved = () => saved = true;
        Action onClosed = () => closed = true;
        PlayerPersistence.Saved += onSaved;
        hint.ClosedByPlayer += onClosed;
        ShowHint(saveTitle, saveBody);

        // 저장도 안 해도 되는 단계: X로 닫으면 저장하지 않고 다음 안내로 넘어간다
        while (!saved && !closed)
        {
            AbyssHUD hud = AbyssHUD.Active;
            Button saveButton = FindMenuButton(hud, "SAVE GAME");
            bool menuOpen = hud != null && hud.gameMenu != null && hud.gameMenu.activeSelf;
            if (!menuOpen) PointAtUI(hud != null ? hud.menuButton : null, "Press ESC");
            else if (saveButton != null && saveButton.gameObject.activeInHierarchy) PointAtUI(saveButton, "SAVE GAME", true);
            else HideCallout();
            yield return null;
        }

        PlayerPersistence.Saved -= onSaved;
        hint.ClosedByPlayer -= onClosed;
        HideCallout();
        if (closed) yield break;
        hint.MarkDone();
        GameSfx.PlayUi(SfxId.QuestComplete);
        yield return new WaitForSeconds(Mathf.Max(1f, hint.TimeUntilReplaceable));
    }

    private static Button FindMenuButton(AbyssHUD hud, string buttonName)
    {
        if (hud == null || hud.gameMenu == null) return null;
        foreach (Button button in hud.gameMenu.GetComponentsInChildren<Button>(true))
            if (button.name == buttonName) return button;
        return null;
    }

    private void PointAtUI(Component target, string text, bool beside = false)
    {
        if (callout == null) return;
        if (target == null) { HideCallout(); return; }
        if (callout.IsShown && calloutTarget == target && calloutText == text) return;
        calloutTarget = target;
        calloutText = text;
        callout.PointAtUI((RectTransform)target.transform, text, TutorialCallout.MouseButton.None, beside);
    }

    private void HideCallout()
    {
        calloutTarget = null;
        calloutText = null;
        if (callout != null) callout.Hide();
    }

    private void ShowHint(string title, string body, bool side = false)
    {
        string text = Fill(title) + "\n" + Fill(body) + side;
        if (text == shownHint) return;
        shownHint = text;
        hint.Show("TOWN GUIDE", Fill(title), Fill(body), side);
    }

    private string Fill(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        string questName = questGiver.Quest != null ? questGiver.Quest.displayName : "Quest";
        string shopName = shopkeeper != null ? shopkeeper.NpcName : "the merchant";
        string smithName = blacksmith != null ? blacksmith.NpcName : "the Blacksmith";
        return text.Replace("{quest}", questName)
            .Replace("{giver}", questGiver.NpcName)
            .Replace("{shop}", shopName)
            .Replace("{smith}", smithName)
            .Replace("{gold}", PlayerGold.Amount.ToString());
    }
}
