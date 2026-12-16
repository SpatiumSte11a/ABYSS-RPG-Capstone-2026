using System;
using Abyss.UI;
using UnityEngine;

// 프롤로그 맵의 스승 NPC. 처음 말을 걸면 대사를 차례로 보여 준 뒤 시작 장비(무기·물약)를 가방에 넣어 준다.
// 대화 방법(옆 칸에서 E 키 또는 클릭)은 NpcBase와 같다. 두 번째부터는 짧은 대사만 한다.
public sealed class TutorialMentorNpc : NpcBase
{
    [Serializable]
    public struct Gift
    {
        public ItemData item;
        [Min(1)] public int count;
    }

    [Tooltip("처음 말을 걸 때 차례로 보여 줄 대사. 마지막 대사에서 선물을 준다")]
    [TextArea(2, 4)]
    [SerializeField] private string[] introLines = Array.Empty<string>();

    [Tooltip("선물을 준 뒤 다시 말을 걸면 보여 줄 대사")]
    [TextArea(2, 4)]
    [SerializeField] private string afterLine = "Go on. The road to town won't walk itself.";

    [Tooltip("비워 두면 PlayerClassSession에서 고른 클래스의 시작 무기를 준다")]
    [SerializeField] private Gift[] gifts = Array.Empty<Gift>();
    [SerializeField] private bool giveClassStartingWeapon = true;

    public bool HasGivenGifts { get; private set; }

    // 선물을 다 준 순간 한 번 알린다
    public event Action GiftsGiven;

    protected override void Talk(PlayerController player)
    {
        if (HasGivenGifts || introLines.Length == 0)
        {
            dialogueBox.Show(npcName, portrait, Fill(afterLine, player), player, new DialogueBox.Option("Leave", dialogueBox.Close));
            if (!HasGivenGifts) GiveGifts(player);
            return;
        }

        ShowLine(player, 0);
    }

    private void ShowLine(PlayerController player, int index)
    {
        bool last = index >= introLines.Length - 1;
        string line = Fill(introLines[index], player);
        if (!last)
        {
            dialogueBox.Show(npcName, portrait, line, player,
                new DialogueBox.Option("Next", () => ShowLine(player, index + 1)));
            return;
        }

        dialogueBox.Show(npcName, portrait, line, player,
            new DialogueBox.Option("Take the gear", () =>
            {
                dialogueBox.Close();
                GiveGifts(player);
            }));
    }

    private void GiveGifts(PlayerController player)
    {
        if (!player.TryGetComponent(out PlayerInventory inventory))
        {
            Debug.LogError($"{name}: the player has no PlayerInventory.", this);
            return;
        }

        if (giveClassStartingWeapon)
            Give(inventory, StartingWeapon(player), 1);

        foreach (Gift gift in gifts)
            Give(inventory, gift.item, gift.count);

        HasGivenGifts = true;
        GameSfx.PlayUi(SfxId.ItemPickup);
        GiftsGiven?.Invoke();
    }

    // 대사의 {class} {weapon} 자리를 실제 직업·무기 이름으로 바꾼다 (한국어 번역표도 바뀐 문장 기준으로 찾는다)
    private static string Fill(string text, PlayerController player)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        PlayerClassDefinition definition = ClassOf(player);
        ItemData weapon = StartingWeapon(player);
        return text.Replace("{class}", definition != null ? definition.displayName : "Adventurer")
            .Replace("{weapon}", weapon != null ? weapon.DisplayName : "weapon");
    }

    // 고른 클래스. 메뉴를 거치지 않고 씬을 바로 실행하면 플레이어가 기억한 클래스를 쓴다
    private static PlayerClassDefinition ClassOf(PlayerController player)
    {
        PlayerClassDefinition definition = PlayerClassSession.Selected;
        if (definition == null && player.TryGetComponent(out PlayerClassSetup setup))
            definition = setup.Definition;
        return definition;
    }

    private static ItemData StartingWeapon(PlayerController player)
    {
        PlayerClassDefinition definition = ClassOf(player);
        return definition != null ? definition.startingWeapon : null;
    }

    private void Give(PlayerInventory inventory, ItemData item, int count)
    {
        if (item == null) return;
        int left = inventory.Add(item, count);
        AbyssHUD.Notify(left > 0 ? "Your bag is full!" : $"Received {item.DisplayName}" + (count > 1 ? $" x{count}" : ""));
    }
}
