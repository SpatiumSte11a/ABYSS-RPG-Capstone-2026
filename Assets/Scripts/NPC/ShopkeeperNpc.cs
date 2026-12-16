using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;

// 상점 주인 NPC. 인사 후 Browse goods를 고르면 상점 창을 연다.
// Talk Lines를 채우면 Browse goods와 Leave 사이에 Talk 버튼이 생겨, 누를 때마다 다음 대사를 보여 준다.
public sealed class ShopkeeperNpc : NpcBase
{
    [SerializeField] private ShopData shop;
    [SerializeField] private ShopWindow shopWindow;
    [TextArea(2, 4)]
    [SerializeField] private string greeting = "Welcome, traveler! Take a look at my goods.";
    [Tooltip("켜면 대화에 'Reforge equipment'가 생긴다. 장비의 랜덤 추가 능력치를 돈을 내고 다시 굴린다 (대장장이)")]
    [SerializeField] private bool offersReforge;
    [Tooltip("Talk 버튼으로 차례대로 보여 줄 대사 (영어로 쓰고, 번역은 Localization 표에 같은 줄을 넣는다). 비우면 Talk 버튼이 없다")]
    [TextArea(2, 4)]
    [SerializeField] private string[] talkLines = new string[0];

    // 씬을 오가도(던전 → 마을) 이어서 다음 대사를 말하도록 NPC 이름별로 기억한다 (이번 실행 동안만)
    private static readonly Dictionary<string, int> nextTalkLine = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetTalkLines() => nextTalkLine.Clear();

    protected override void Talk(PlayerController player)
    {
        var options = new List<DialogueBox.Option>();
        options.Add(new DialogueBox.Option("Browse goods", () => OpenShop(player)));
        if (offersReforge)
            options.Add(new DialogueBox.Option("Reforge equipment", () => OpenReforge(player)));
        if (talkLines != null && talkLines.Length > 0)
            options.Add(new DialogueBox.Option("Talk", () => ShowNextTalkLine(player)));
        options.Add(new DialogueBox.Option("Leave", dialogueBox.Close));

        dialogueBox.Show(npcName, portrait, greeting, player, options.ToArray());
    }

    // 대화창을 닫지 않고 다음 대사로 넘어간다. 마지막 대사 다음에는 처음으로 돌아간다
    private void ShowNextTalkLine(PlayerController player)
    {
        // Keep the blacksmith's campaign and demo dialogue cursors independent.
        // Other merchants retain the original name-based cursor.
        string key = offersReforge && (gameObject.scene.name == "Town" || gameObject.scene.name == "Showcase")
            ? gameObject.scene.name + "|" + npcName : npcName;
        nextTalkLine.TryGetValue(key, out int index);
        if (index < 0 || index >= talkLines.Length)
            index = 0;

        dialogueBox.Show(npcName, portrait, talkLines[index], player,
            new DialogueBox.Option("Next", () => ShowNextTalkLine(player)),
            new DialogueBox.Option("End conversation", dialogueBox.Close));
        nextTalkLine[key] = (index + 1) % talkLines.Length;
    }

    private void OpenReforge(PlayerController player)
    {
        dialogueBox.Close();
        ReforgeWindow.Open(player, shop);
    }

    private void OpenShop(PlayerController player)
    {
        dialogueBox.Close();

        // 씬에서 연결이 빠졌으면(예: 프리팹으로 새로 만든 상점 NPC) 씬의 상점 창을 찾아 쓴다
        if (shopWindow == null) shopWindow = FindAnyObjectByType<ShopWindow>(FindObjectsInactive.Include);

        if (shop == null || shopWindow == null)
        {
            Debug.LogError($"{name}: Shop and Shop Window must be assigned.", this);
            return;
        }

        shopWindow.Open(shop, player);
    }
}
