using Abyss;
using Abyss.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

// Full replacement for Assets/Scripts/NPC/DevJesterNpc.cs.
// Developer dialogue is available in every scene containing this component.
// The legacy greeting field is retained for serialized prefab compatibility.
public sealed class DevJesterNpc : NpcBase
{
    [Header("Developer Dialogue")]
    [TextArea(2, 6)]
    [SerializeField]
    private string greeting =
        "Welcome to ABYSS! I helped build this place. Please ignore the bugs.";

    private const int MainCount = 100;
    private const int TotalCount = MainCount + 5;
    private static int nextDialogue;
    private static int nextCampaignDialogue;

    // SceneLoaded runs after Awake and before Start. The existing Showcase welcome
    // checks !ShowcaseSession.HubInitialized in Awake; the hub sets it in Start.
    // Reset only on a new hub session, not on ordinary dungeon returns.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void InitDialogueSession()
    {
        nextDialogue = 0;
        nextCampaignDialogue = 0;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu")
            nextCampaignDialogue = 0;
        if (scene.name == "Showcase" && !ShowcaseSession.HubInitialized)
            nextDialogue = 0;
    }

    protected override void Talk(PlayerController player)
    {
        if (player == null || dialogueBox == null || dialogueBox.IsOpen ||
            PlayerInputLock.IsLocked || Time.frameCount == DialogueBox.LastClosedFrame)
            return;

        ShowNextDialogue(player);
    }

    // Continue inside the existing window without releasing the player's input lock.
    private void ShowNextDialogue(PlayerController player)
    {
        if (player == null || dialogueBox == null)
            return;

        var language = Localization.Language;
        var lines = language == GameLanguage.Korean ? Korean :
                    language == GameLanguage.Russian ? Russian : English;
        bool showcase = gameObject.scene.name == "Showcase";
        int index = showcase ? nextDialogue : nextCampaignDialogue;
        if (index < 0 || index >= TotalCount) index = 0;
        string line = showcase ? lines[index] : GetCampaignLine(index, language, lines[index]);
        string nextButton = language == GameLanguage.Korean ? "다음" :
                            language == GameLanguage.Russian ? "Далее" : "Next";
        string closeButton = language == GameLanguage.Korean ? "대화 종료" :
                             language == GameLanguage.Russian ? "Завершить разговор" : "End conversation";
        dialogueBox.Show(npcName, portrait, line, player,
            new DialogueBox.Option(nextButton, () => ShowNextDialogue(player)),
            new DialogueBox.Option(closeButton, dialogueBox.Close));
        if (dialogueBox.IsOpen)
        {
            // After the four welcome pages and the final reaction, restart all 100 pages.
            int next = index == TotalCount - 1 ? 0 : index + 1;
            if (showcase) nextDialogue = next;
            else nextCampaignDialogue = next;
        }
    }

    // Keep the same 100-page sequence outside the demo, but avoid demo-only advice.
    private static string GetCampaignLine(int index, GameLanguage language, string original)
    {
        switch (index + 1)
        {
            case 6:
                return language == GameLanguage.Korean ? "골드를 쓰기 전에 장비를 비교해 봐. 가장 비싼 아이템이 네 빌드에 가장 좋은 건 아니니까." :
                       language == GameLanguage.Russian ? "Сравнивай экипировку перед покупкой. Самая дорогая вещь не всегда лучше всего подходит твоему билду." :
                       "Compare equipment before spending your gold. The most expensive item isn't always the best for your build.";
            case 11:
                return language == GameLanguage.Korean ? "새로운 던전에는 예상치 못한 일이 생길 수 있어. 전투에 뛰어들기 전에 주변을 살펴봐." :
                       language == GameLanguage.Russian ? "Каждое новое подземелье может преподнести сюрпризы. Осмотрись, прежде чем бросаться в бой." :
                       "Every new dungeon can bring surprises. Take a look around before rushing into a fight.";
            case 16:
                return language == GameLanguage.Korean ? "스킬과 장비를 다양하게 조합해 봐. 자신만의 플레이 스타일을 찾는 것도 모험의 일부니까." :
                       language == GameLanguage.Russian ? "Не бойся экспериментировать с навыками и экипировкой. Поиск своего стиля игры — часть приключения." :
                       "Don't be afraid to experiment with skills and gear. Finding your own playstyle is part of the adventure.";
            case 21:
                return language == GameLanguage.Korean ? "던전에 들어가기 전에 인벤토리를 확인해 봐. 보스전 도중에 물약을 깜빡했다는 걸 깨달으면 곤란하잖아." :
                       language == GameLanguage.Russian ? "Проверь инвентарь перед походом в подземелье. Вспоминать о забытых зельях во время боя с боссом не очень весело." :
                       "Check your inventory before heading into a dungeon. Finding out you forgot your potions during a boss fight isn't fun.";
            case 56:
                return language == GameLanguage.Korean ? "모험을 서두를 필요는 없어. 장비를 준비하고 스킬을 고른 다음 네 속도에 맞춰 탐험해 봐." :
                       language == GameLanguage.Russian ? "Не нужно торопиться. Подготовь экипировку, выбери навыки и исследуй подземелья в своём темпе." :
                       "There's no need to rush your adventure. Prepare your equipment, choose your skills, and explore at your own pace.";
            case 71:
                return language == GameLanguage.Korean ? "모험을 하러 왔다면 환영해! 우리 게임을 평가하러 왔다면 두 배로 환영해!" :
                       language == GameLanguage.Russian ? "Если ты пришёл за приключениями — добро пожаловать! Если оценивать нашу игру — добро пожаловать вдвойне!" :
                       "If you're here for an adventure, welcome! If you're here to review our game, double welcome!";
            case 101:
                return language == GameLanguage.Korean ? "ABYSS RPG에 오신 것을 환영합니다! 저는 개발팀의 일원입니다. 저희가 만든 세계를 즐겁게 탐험해 주세요!" :
                       language == GameLanguage.Russian ? "Добро пожаловать в ABYSS RPG! Я один из разработчиков. Надеюсь, тебе понравится исследовать созданный нами мир!" :
                       "Welcome to ABYSS RPG! I'm one of the developers. I hope you enjoy exploring the world we made!";
            case 102:
                return language == GameLanguage.Korean ? "다양한 장비와 스킬을 사용해 보고 전투를 준비한 뒤 던전을 탐험하세요. 도움이 필요하면 조작법 메뉴를 확인하세요." :
                       language == GameLanguage.Russian ? "Пробуй разные вещи и навыки, готовься к бою и исследуй подземелья. Если нужна помощь, загляни в раздел управления." :
                       "Try different gear and skills, prepare for battle, and explore the dungeons. Check the controls menu if you need help.";
            case 103:
                return language == GameLanguage.Korean ? "원정을 떠나기 전에 준비하는 걸 잊지 마세요. 좋은 계획이 강력한 무기보다 더 중요할 때도 있답니다." :
                       language == GameLanguage.Russian ? "Не забывай готовиться к каждому походу. Хороший план иногда важнее мощного оружия." :
                       "Remember to prepare for each expedition. A good plan can be worth more than a powerful weapon.";
            default:
                return original;
        }
    }

    // Entries 101–104 mirror the original welcome snapshot from 2026-12-11.
    // The original welcome component is not modified by this replacement.
    private static readonly string[] English =
    {
        "Need help with the controls? Press ESC and check the list on the left. Press M to view the map.", // 001
        "Are you a professor? I hope you enjoyed our game. Extra credit is always welcome!", // 002
        "You're a student too? How were your exams? Actually, let's not talk about that today.", // 003
        "If you find a bug, consider it a secret game mechanic.", // 004
        "Oh, you're back! Forget something?", // 005
        "Everything here costs one gold. Don't expect us to be this generous in the full game! Feel free to try different gear.", // 006
        "Know who drew all these NPCs? Me. Know how long it took? Better not ask.", // 007
        "Today my job is greeting players. Normally I'm sitting in front of Unity.", // 008
        "My favorite boss is the Slime King. Have you seen how adorable he is? He also hits really hard.", // 009
        "You really enjoy talking to me, don't you?", // 010
        "Press F9 in a procedural dungeon. Let's see what map the generator has in store for you. Other special commands are in the controls menu.", // 011
        "If the dragon defeated you, that's not a bug. If you defeated it too easily... it might be a bug.", // 012
        "Four developers, one game, and countless Console errors.", // 013
        "I hope you give our game a higher grade than I get on my exam.", // 014
        "You know, there are dungeons, monsters, and even bosses over there.", // 015
        "Experiment all you want. This is a demo, so your progress isn't saved to disk anyway.", // 016
        "When we started development, everything seemed so simple. How wrong we were.", // 017
        "Goblins are much nastier in groups. Don't let them surround you.", // 018
        "See the other NPCs? At least they know what their jobs are. I just stand here talking to you.", // 019
        "No, I don't have a secret quest. Seriously.", // 020
        "Never put items back into the chest. You won't be able to take them out again. I warned you!", // 021
        "I wanted to be the main character, but the team thought I'd make a better jester.", // 022
        "The Necromancer can drain your life force. Drawing out the fight may be a bad idea.", // 023
        "A developer's scariest enemy isn't a dragon. It's a deadline.", // 024
        "You've talked to me 25 times already. I'm starting to worry.", // 025
        "See those red tiles on the ground? A monster is preparing an attack. I wouldn't test how much damage it does.", // 026
        "Know how many times we said the game was almost finished?", // 027
        "Dragons breathe fire. Shocking, right? Just don't stand where it's about to breathe.", // 028
        "My superpower is fixing one bug and finding three more.", // 029
        "Are you playing the game or counting my dialogue lines?", // 030
        "Don't forget your skills. Beating everything with basic attacks isn't the best strategy. Read the descriptions: sometimes secondary effects matter more than damage.", // 031
        "Did you come to see our game or just hide from exams? Either way, welcome.", // 032
        "Golems aren't the fastest enemies, but they make very convincing arguments. Usually made of stone.", // 033
        "Today is special. We finally get to show you what we've been working on for so long. I hope you have as much fun playing as we had making it. Though we would have enjoyed a little more sleep.", // 034
        "You know, I have a whole 60 regular lines. Someone had to write them all.", // 035
        "Health and mana run out faster than you'd think. Stock up on potions. Food and other consumables aren't just decoration either.", // 036
        "Professor, please check out our procedural generation! And the combat system! And our team's grade!", // 037
        "Watch out for the lizard's tail. Don't relax just because you dodged its first attack.", // 038
        "We do not consider equipment reforging gambling. Please don't arrest us.", // 039
        "I think you're paying more attention to me than to the rest of the game.", // 040
        "Not every attack can be blocked or dodged. Don't count on a high dodge chance against every boss skill. Sometimes it's better to step away.", // 041
        "I could have been the final boss, but then you'd have to fight deadlines.", // 042
        "If the dragon is preparing Inferno, it's time to remember everything you've learned.", // 043
        "If anyone asks how much sleep we got before the showcase, please change the subject.", // 044
        "If you're a tester, you can mark the dialogue system as working now.", // 045
        "One step can change the outcome of an entire battle. Don't rush.", // 046
        "Try different skill trees. The same character can have completely different playstyles.", // 047
        "Archers love distance. Don't let them fight on their terms.", // 048
        "A special thank you to everyone who helped us beta-test the game. Without you, we'd have a lot more bugs!", // 049
        "I'm starting to suspect that you're the real final boss.", // 050
        "Just because you can't see an enemy doesn't mean it isn't there.", // 051
        "Try reforging your gear. An ordinary item might become your favorite. When we added reforging, we didn't expect to spend so much gold on it ourselves.", // 052
        "Some monsters can retreat, defend, and reposition. They're not just walking bags of health.", // 053
        "Know what exams and dungeons have in common? It's better to prepare for both.", // 054
        "No, there's no achievement for talking to me either.", // 055
        "You don't have to play the whole game from the beginning here. Pick whatever you're most interested in trying.", // 056
        "When the Slime King prepares to jump, it's best to clear the landing zone.", // 057
        "Thanks for playing ABYSS RPG. We really put a lot of work into it.", // 058
        "The Goblin Shaman likes cross-shaped attacks. Watch the tiles around you.", // 059
        "Still here? Now I'm curious which of us will give up first.", // 060
        "Skeletons have already died once. Don't expect them to fear dying again.", // 061
        "If you meet the developers outside the game, tell them I'm doing an excellent job.", // 062
        "While you fight monsters, I fight NullReferenceException.", // 063
        "When the big golem prepares an attack, I recommend standing somewhere else.", // 064
        "I'm almost out of lines. I really thought they'd be enough.", // 065
        "Four developers made this game. Each had their own definition of almost finished.", // 066
        "I don't have a health bar. That's the one perk of being an NPC.", // 067
        "I wonder if NPCs get course credit for participating in capstone design.", // 068
        "A strong weapon is good. A well-chosen gear setup is even better.", // 069
        "Please tell me you've beaten at least one boss.", // 070
        "If you've come from another booth, welcome! If you're here to grade our project, double welcome!", // 071
        "Beat every boss? Congratulations! Now try it with another class.", // 072
        "Sometimes I think the monsters' AI is smarter than we are before exams.", // 073
        "Slimes look harmless. Their king strongly disagrees.", // 074
        "Well, that's it. You've read every single one of my lines. Congratulations! Now please let me get some rest.", // 075
        "...", // 076
        "Forget something?", // 077
        "No, this is not a secret ending.", // 078
        "And no, I'm not giving you a legendary item.", // 079
        "I really thought you'd believe me when I said I was out of dialogue.", // 080
        "Don't you have exams or something?", // 081
        "Maybe go talk to the other NPCs? They worked hard too.", // 082
        "I'm starting to understand why monsters attack the player.", // 083
        "Amazing. We made an entire RPG, and you chose the Denis conversation simulator.", // 084
        "Four months of development. Dungeons, bosses, skills, gear. All so you could press one button.", // 085
        "Fine. I'm not saying anything else.", // 086
        "...", // 087
        "......", // 088
        "All right, you asked for it.", // 089
        "01010011 01010100 01001111 01010000", // 090
        "ERROR: JESTER_PATIENCE = 0", // 091
        "WARNING: Player interaction limit exceeded.", // 092
        "NullReferenceException: Patience not found.", // 093
        "Restarting Denis.exe...", // 094
        "Oh! I think I'm working again. Wait... It's still YOU?!", // 095
        "What if you're actually the NPC, and I'm the player?", // 096
        "Professor, if you're reading this, please consider the size of our dialogue system when grading us.", // 097
        "I don't even know who spent more time on this: me writing these lines or you reading them.", // 098
        "Last line. For real this time.", // 099
        "That's it. I'm DEFINITELY out of dialogue now. It'll be the same thing from here on. You've been warned.", // 100
        "Welcome to ABYSS RPG! I'm one of the developers. This demo is your shortcut to trying the game's mechanics. No long journey required!", // 101
        "Everything in the shops costs 1 Gold. Try different gear and skills, then choose a dungeon at the portal. Press F9 to generate a new procedural map.", // 102
        "This demo does not save your progress to disk. You keep your build between dungeons and return here if you fall in battle. Leaving the demo ends your run.", // 103
        "If you find a bug, please tell us. If it looks impressive, we might call it a feature. Just kidding! Enjoy the dungeon!", // 104
        "No, seriously?! You're STILL pressing that button? Please stop talking to me!", // 105
    };
    private static readonly string[] Korean =
    {
        "조작법이 궁금해? ESC를 누르고 왼쪽 단축키 목록을 봐. M을 누르면 지도가 열려.", // 001
        "혹시 교수님이신가요? 게임이 마음에 드셨으면 좋겠습니다. 추가 점수도 언제든 환영입니다!", // 002
        "너도 학생이야? 시험은 어땠어? 아, 오늘은 그 얘기 하지 말자.", // 003
        "버그를 발견하면 숨겨진 게임 시스템이라고 생각해 줘.", // 004
        "오, 또 왔네! 뭐 잊어버렸어?", // 005
        "여기서는 모든 게 1골드야. 본편에서도 이렇게 싸게 살 수 있을 거라 기대하지 마! 다양한 장비를 마음껏 써 봐.", // 006
        "여기 있는 NPC들을 누가 그렸는지 알아? 나야. 얼마나 오래 걸렸냐고? 묻지 마.", // 007
        "오늘 내 일은 플레이어를 맞이하는 거야. 평소에는 유니티 앞에 앉아 있지.", // 008
        "내가 제일 좋아하는 보스는 슬라임 왕이야. 얼마나 귀여운지 봤어? 심지어 때리는 것도 엄청 아파.", // 009
        "너 나랑 대화하는 게 정말 좋은가 보네?", // 010
        "랜덤 던전에서 F9를 눌러 봐. 이번에는 어떤 맵이 나올까? 다른 특수 명령도 조작법 메뉴에서 확인할 수 있어.", // 011
        "드래곤한테 졌다면 버그가 아니야. 드래곤을 너무 쉽게 이겼다면… 버그일지도 모르지.", // 012
        "개발자 네 명, 게임 하나, 그리고 셀 수 없이 많은 콘솔 오류.", // 013
        "네가 우리 게임에 주는 점수가 내 시험 점수보다 높았으면 좋겠다.", // 014
        "저쪽에 던전도 있고, 몬스터도 있고, 심지어 보스도 있는데 말이야.", // 015
        "마음껏 실험해 봐. 데모라서 진행 상황은 파일에 저장되지 않거든.", // 016
        "개발을 시작할 때는 모든 게 참 간단해 보였지. 우리가 얼마나 순진했는지 몰라.", // 017
        "고블린은 여러 마리가 모이면 훨씬 까다로워져. 포위당하지 않도록 조심해.", // 018
        "다른 NPC들 보이지? 쟤들은 적어도 자기 할 일이 뭔지 알아. 난 여기 서서 너랑 대화하고 있고.", // 019
        "아니, 나한테 비밀 퀘스트는 없어. 진짜로.", // 020
        "상자에 아이템을 다시 넣지 마! 넣으면 다시 꺼낼 수 없어. 분명히 경고했다!", // 021
        "주인공이 되고 싶었는데 팀원들이 나한테는 광대가 더 잘 어울린대.", // 022
        "네크로맨서는 생명력을 흡수할 수 있어. 전투를 너무 오래 끌지 않는 게 좋을 거야.", // 023
        "개발자에게 가장 무서운 적은 드래곤이 아니라 마감이야.", // 024
        "벌써 나한테 25번이나 말을 걸었어. 슬슬 걱정되는데?", // 025
        "바닥에 빨간 타일이 보여? 몬스터가 공격을 준비 중이라는 뜻이야. 얼마나 아픈지 직접 확인하지는 마.", // 026
        "우리가 게임이 거의 완성됐다고 몇 번이나 말했는지 알아?", // 027
        "드래곤은 불을 뿜어. 놀랍지? 중요한 건 불을 뿜으려는 곳에 서 있지 않는 거야.", // 028
        "내 초능력은 버그 하나를 고치고 새로운 버그 세 개를 발견하는 거야.", // 029
        "너 게임을 하는 거야, 아니면 내 대사가 몇 개나 있는지 확인하는 거야?", // 030
        "스킬을 잊지 마. 평타만으로 모든 적을 이기는 건 좋은 전략이 아니야. 설명도 읽어 봐. 추가 효과가 피해량보다 중요할 때도 있거든.", // 031
        "우리 게임 보러 왔어, 아니면 시험을 피해서 왔어? 어느 쪽이든 환영이야.", // 032
        "골렘은 빠르지는 않지만 아주 설득력 있는 주장을 펼치지. 대부분 돌로 된 주장이야.", // 033
        "오늘은 특별한 날이야. 오랫동안 만든 게임을 드디어 여러분께 보여 드릴 수 있으니까. 만드는 동안 즐거웠던 만큼 플레이도 즐거우면 좋겠어. 잠은 좀 더 자고 싶었지만.", // 034
        "사실 나한테 일반 대사만 무려 60개나 있어. 누군가는 그걸 다 써야 했겠지.", // 035
        "체력과 마나는 생각보다 빨리 떨어져. 물약을 챙겨 둬. 음식과 다른 소모품도 장식용은 아니야.", // 036
        "교수님, 절차적 생성도 봐 주세요! 전투 시스템도요! 그리고 저희 팀 점수도요!", // 037
        "리자드의 꼬리를 조심해. 첫 공격을 피했다고 안심하면 안 돼.", // 038
        "저희는 장비 재련을 도박이라고 생각하지 않습니다. 제발 체포하지 말아 주세요.", // 039
        "아무래도 넌 게임 전체보다 나한테 더 관심이 있는 것 같은데.", // 040
        "모든 공격을 막거나 회피할 수 있는 건 아니야. 보스의 모든 스킬을 높은 회피율로 피할 수 있다고 생각하지 마. 그냥 물러나는 게 나을 때도 있어.", // 041
        "내가 최종 보스가 될 수도 있었는데, 그랬다면 너희는 마감과 싸워야 했을 거야.", // 042
        "드래곤이 Inferno를 준비한다면 지금까지 배운 모든 걸 떠올릴 때야.", // 043
        "오늘 누가 전시회 전에 얼마나 잤냐고 물어보면 제발 화제를 바꿔 줘.", // 044
        "혹시 테스터라면 이제 대화 시스템 정상 작동이라고 적어도 돼.", // 045
        "한 칸의 이동으로 전투 결과가 달라질 수 있어. 서두르지 마.", // 046
        "다양한 스킬 트리를 시도해 봐. 같은 캐릭터라도 전혀 다른 방식으로 플레이할 수 있거든.", // 047
        "궁수는 거리를 벌리는 걸 좋아해. 상대가 원하는 거리에서 싸우게 두지 마.", // 048
        "베타 테스트를 도와주신 모든 플레이어분께 특별히 감사드립니다. 여러분 덕분에 버그를 훨씬 많이 줄일 수 있었어요!", // 049
        "진짜 최종 보스가 너라는 생각이 들기 시작했어.", // 050
        "적이 안 보인다고 해서 거기에 없는 건 아니야.", // 051
        "장비 재련을 해 봐. 평범한 아이템이 최애 장비가 될 수도 있어. 재련을 만들 때 우리가 거기에 이렇게 많은 골드를 쓸 줄은 몰랐어.", // 052
        "어떤 몬스터는 후퇴하고, 방어하고, 위치를 바꾸기도 해. 그냥 걸어 다니는 체력 덩어리가 아니라고.", // 053
        "시험과 던전의 공통점이 뭔지 알아? 둘 다 미리 준비하는 게 좋다는 거야.", // 054
        "아니, 나랑 대화한다고 업적을 주는 것도 아니야.", // 055
        "여기서는 게임을 처음부터 끝까지 진행할 필요 없어. 가장 궁금한 콘텐츠부터 체험해 봐.", // 056
        "슬라임 왕이 점프를 준비하면 착지할 자리를 비켜 주는 게 좋아.", // 057
        "ABYSS RPG를 플레이해 줘서 고마워. 정말 열심히 만든 게임이야.", // 058
        "고블린 주술사는 십자 모양 범위 공격을 좋아해. 주변 타일을 잘 살펴봐.", // 059
        "아직도 여기 있어? 이제는 누가 먼저 포기할지 나도 궁금해졌어.", // 060
        "스켈레톤은 이미 한 번 죽었어. 두 번째 죽음을 무서워할 거라고 기대하지 마.", // 061
        "게임 밖에서 개발자들을 만나면 내가 일을 아주 잘하고 있다고 전해 줘.", // 062
        "네가 몬스터와 싸우는 동안 나는 NullReferenceException과 싸우고 있어.", // 063
        "커다란 골렘이 공격을 준비한다면 다른 곳에 서 있는 걸 추천할게.", // 064
        "이제 대사가 거의 다 떨어졌어. 이 정도면 충분할 줄 알았는데.", // 065
        "이 게임은 네 명이 만들었어. 각자 거의 완성됐다는 말의 기준이 달랐지.", // 066
        "나한테는 체력 바가 없어. NPC로 일하는 유일한 장점이지.", // 067
        "NPC도 캡스톤디자인 학점을 받을 수 있으려나?", // 068
        "강한 무기도 좋지만 잘 맞는 장비 조합은 더 좋아.", // 069
        "제발 보스 한 마리라도 잡았다고 말해 줘.", // 070
        "다른 부스에서 오셨다면 환영합니다! 저희 프로젝트를 평가하러 오셨다면 두 배로 환영합니다!", // 071
        "모든 보스를 이겼어? 축하해! 이번에는 다른 직업으로 도전해 봐.", // 072
        "가끔은 몬스터 AI가 시험 전의 우리보다 똑똑한 것 같아.", // 073
        "슬라임은 무해해 보이지. 슬라임 왕은 전혀 그렇게 생각하지 않는 모양이야.", // 074
        "자, 이제 끝이야. 내 대사를 전부 읽었네. 축하해! 이제 제발 나도 좀 쉬게 해 줘.", // 075
        "...", // 076
        "뭐 잊어버렸어?", // 077
        "아니, 비밀 엔딩 아니야.", // 078
        "그리고 전설 아이템도 안 줄 거야.", // 079
        "아니, 대사가 다 끝났다고 했을 때 진짜 믿을 줄 알았는데.", // 080
        "혹시 너 시험 없어?", // 081
        "다른 NPC한테도 말 좀 걸어 봐. 걔들도 열심히 했어.", // 082
        "몬스터들이 왜 플레이어를 공격하는지 이제 조금 알 것 같아.", // 083
        "대단하다. 우리가 RPG를 하나 통째로 만들었는데 넌 데니스와 대화하기 시뮬레이터를 골랐네.", // 084
        "4개월의 개발. 던전, 보스, 스킬, 장비. 전부 네가 버튼 하나를 누르게 하려고 만든 거였구나.", // 085
        "좋아. 이제 아무 말도 안 할 거야.", // 086
        "...", // 087
        "......", // 088
        "좋아, 네가 자초한 거야.", // 089
        "01010011 01010100 01001111 01010000", // 090
        "ERROR: JESTER_PATIENCE = 0", // 091
        "WARNING: Player interaction limit exceeded.", // 092
        "NullReferenceException: Patience not found.", // 093
        "Restarting Denis.exe...", // 094
        "오! 다시 작동하나 봐. 잠깐… 아직도 너야?!", // 095
        "있잖아, 사실 네가 NPC고 내가 플레이어인 거 아닐까?", // 096
        "교수님께서 지금 이 대사를 읽고 계신다면, 저희 대화 시스템의 분량도 평가에 반영해 주시면 감사하겠습니다.", // 097
        "이 대사를 다 쓴 나랑 이걸 다 읽은 너 중에 누가 더 많은 시간을 썼는지 모르겠다.", // 098
        "마지막 대사야. 이번에는 진짜로.", // 099
        "자, 이제 내 대사는 진짜로 다 끝났어. 다음부터는 같은 말만 반복할 거야. 분명히 경고했다.", // 100
        "ABYSS RPG에 오신 것을 환영합니다! 저는 개발팀의 일원입니다. 이 데모에서는 긴 여정 없이 게임의 다양한 시스템을 빠르게 체험할 수 있어요!", // 101
        "상점의 모든 상품은 1골드입니다. 다양한 장비와 스킬을 사용해 보고, 포탈에서 던전을 선택하세요. F9를 누르면 랜덤 던전이 새로 생성됩니다.", // 102
        "이 데모의 진행 상황은 파일에 저장되지 않습니다. 던전을 이동해도 장비와 스킬은 유지되며, 전투에서 쓰러지면 이곳으로 돌아옵니다. 데모를 종료하면 진행 상황은 사라집니다.", // 103
        "버그를 발견하면 꼭 알려 주세요. 멋있어 보이는 버그라면 기능이라고 우겨 볼 수도... 농담입니다! 즐거운 탐험 되세요!", // 104
        "아니, 진짜로?! 아직도 그 버튼을 누르고 있는 거야? 제발 이제 그만 말 걸어 줘!", // 105
    };
    private static readonly string[] Russian =
    {
        "Не разобрался с управлением? Нажми ESC и посмотри список клавиш слева. M открывает карту.", // 001
        "Вы профессор? Надеюсь, вам понравилась игра. Дополнительные баллы тоже приветствуются!", // 002
        "Ты тоже студент? Как экзамены? Хотя давай сегодня не будем об этом.", // 003
        "Если найдёшь баг, считай его секретной игровой механикой.", // 004
        "О, ты снова здесь! Что-то забыл?", // 005
        "Здесь всё стоит одну монету. В настоящей игре такой щедрости не жди! Можешь спокойно попробовать разные варианты экипировки.", // 006
        "Знаешь, кто нарисовал всех этих NPC? Я. Знаешь, сколько времени это заняло? Лучше не спрашивай.", // 007
        "Сегодня моя работа — встречать игроков. Обычно я сижу перед Unity.", // 008
        "Мой любимый босс — король слаймов. Ты видел, какой он миленький? А ещё он очень больно бьёт.", // 009
        "Тебе действительно нравится со мной разговаривать, да?", // 010
        "Нажми F9 в процедурном подземелье. Посмотрим, какую карту тебе приготовит генератор. Другие специальные команды можно найти в разделе управления.", // 011
        "Если дракон тебя победил, это не баг. Если ты победил дракона слишком легко… возможно, это баг.", // 012
        "Четыре разработчика, одна игра и бесчисленное количество ошибок в Console.", // 013
        "Надеюсь, ты поставишь нашей игре оценку выше, чем мне поставят за экзамен.", // 014
        "Вообще-то там есть подземелья, монстры и даже боссы.", // 015
        "Не бойся экспериментировать. Это демонстрационная версия, твой прогресс всё равно не сохраняется на диск.", // 016
        "Когда мы начинали разработку, всё казалось таким простым. Как же мы ошибались.", // 017
        "Гоблины гораздо неприятнее, когда их несколько. Не позволяй им окружить тебя.", // 018
        "Видишь остальных NPC? Они хотя бы знают, чем занимаются. А я просто стою здесь и разговариваю с тобой.", // 019
        "Нет, у меня нет секретного квеста. Серьёзно.", // 020
        "Никогда не клади вещи обратно в сундук. Забрать их обратно уже не получится. Я предупредил!", // 021
        "Хотел стать главным героем, но команда решила, что мне больше подходит роль шута.", // 022
        "Некромант умеет высасывать жизненную силу. Затягивать бой с ним может быть плохой идеей.", // 023
        "Самый страшный враг разработчика — не дракон, а дедлайн.", // 024
        "Ты уже поговорил со мной 25 раз. Я начинаю переживать.", // 025
        "Видишь красные клетки на земле? Монстр готовит атаку. Лучше не проверяй, сколько урона она наносит.", // 026
        "Знаешь, сколько раз мы говорили, что игра почти готова?", // 027
        "Дракон дышит огнём. Удивительно, правда? Главное — не стой там, куда он собирается дышать.", // 028
        "Моя суперспособность — исправить один баг и обнаружить три новых.", // 029
        "Ты проходишь игру или проверяешь количество моих диалогов?", // 030
        "Не забывай про способности. Побеждать всех обычными атаками — не самая лучшая стратегия. Читай описания: иногда дополнительные эффекты важнее самого урона.", // 031
        "Ты пришёл посмотреть нашу игру или просто спрятаться от экзаменов? В любом случае добро пожаловать.", // 032
        "Големы не самые быстрые противники, зато у них очень убедительные аргументы. Обычно каменные.", // 033
        "Сегодня особенный день. Мы наконец-то можем показать вам то, над чем так долго работали. Надеюсь, вы получите от игры столько же удовольствия, сколько мы получили от её разработки. Хотя спали бы мы с удовольствием побольше.", // 034
        "Знаешь, у меня целых 60 обычных реплик. Кто-то ведь должен был их написать.", // 035
        "Здоровье и мана заканчиваются быстрее, чем кажется. Запасись зельями. Еда и другие расходуемые предметы тоже существуют не только для красоты.", // 036
        "Профессор, обратите внимание на процедурную генерацию! И на боевую систему! И на оценку нашей команды!", // 037
        "Берегись хвоста ящера. Даже если ты избежал его первой атаки, расслабляться ещё рано.", // 038
        "Мы не считаем перековку экипировки азартной игрой. Пожалуйста, не арестовывайте нас.", // 039
        "Мне кажется, ты уделяешь мне больше внимания, чем всей остальной игре.", // 040
        "Не все атаки можно заблокировать или уклониться от них. Не рассчитывай на высокий шанс уклонения против каждой способности босса. Иногда лучше просто отойти.", // 041
        "Я мог бы стать финальным боссом, но тогда вам пришлось бы сражаться с дедлайнами.", // 042
        "Если дракон готовит Inferno, самое время вспомнить всё, чему ты научился до этого.", // 043
        "Если сегодня кто-нибудь спросит, сколько мы спали перед выставкой, пожалуйста, смени тему.", // 044
        "Если ты тестировщик, можешь уже записать, что диалоговая система работает.", // 045
        "Один шаг может изменить весь исход сражения. Не торопись.", // 046
        "Попробуй разные ветки навыков. У одного персонажа может быть несколько совершенно разных стилей игры.", // 047
        "Лучники любят расстояние. Не позволяй им вести бой на удобных для них условиях.", // 048
        "Отдельное спасибо всем игрокам, которые помогали нам во время бета-тестирования. Без вас в игре было бы гораздо больше багов!", // 049
        "Я начинаю подозревать, что настоящий финальный босс — это ты.", // 050
        "Не видишь противника? Это не значит, что его там нет.", // 051
        "Попробуй перековку экипировки. Возможно, обычный предмет станет твоим любимым. Когда мы добавляли перековку, мы не думали, что сами будем тратить на неё столько золота.", // 052
        "Некоторые монстры умеют отступать, защищаться и менять позицию. Они не просто ходячие мешки здоровья.", // 053
        "Знаешь, что общего между экзаменами и подземельями? В обоих случаях лучше заранее подготовиться.", // 054
        "Нет, достижения за разговоры со мной тоже нет.", // 055
        "Здесь не нужно проходить всю игру с самого начала. Выбирай то, что тебе интереснее всего проверить.", // 056
        "Когда король слаймов готовится прыгнуть, лучше освободить место для приземления.", // 057
        "Спасибо, что играешь в ABYSS RPG. Мы действительно много над ней работали.", // 058
        "Гоблин-шаман любит атаковать по крестообразной области. Следи за клетками вокруг себя.", // 059
        "Ты всё ещё здесь? Теперь мне даже интересно, кто из нас сдастся первым.", // 060
        "Скелеты уже однажды умерли. Не рассчитывай, что они испугаются смерти во второй раз.", // 061
        "Если встретишь разработчиков за пределами игры, скажи им, что я отлично справляюсь со своей работой.", // 062
        "Пока ты сражаешься с монстрами, я сражаюсь с NullReferenceException.", // 063
        "Когда большой голем готовит удар, я рекомендую находиться где-нибудь в другом месте.", // 064
        "У меня почти закончились реплики. А я ведь думал, что их будет достаточно.", // 065
        "У этой игры четыре разработчика. У каждого было своё представление о том, что значит «почти готово».", // 066
        "У меня нет полоски здоровья. Это единственное преимущество работы NPC.", // 067
        "Интересно, а NPC тоже получают зачёт за участие в 캡스톤디자인?", // 068
        "Сильное оружие — это хорошо. Но правильно подобранная экипировка ещё лучше.", // 069
        "Пожалуйста, скажи, что ты хотя бы одного босса уже победил.", // 070
        "Если вы пришли сюда с другого стенда, добро пожаловать! Если вы пришли сюда оценивать наш проект — добро пожаловать вдвойне!", // 071
        "Победил всех боссов? Поздравляю! Теперь попробуй сделать это другим классом.", // 072
        "Иногда мне кажется, что искусственный интеллект монстров умнее нас перед экзаменами.", // 073
        "Слаймы выглядят безобидно. Их король придерживается совершенно другого мнения.", // 074
        "Ну вот и всё. Ты прочитал абсолютно все мои диалоги. Поздравляю! А теперь, пожалуйста, дай мне немного отдохнуть.", // 075
        "...", // 076
        "Ты что-то забыл?", // 077
        "Нет, это не секретная концовка.", // 078
        "И нет, я не собираюсь давать тебе легендарный предмет.", // 079
        "Не, ну я действительно думал, что ты поверишь, когда я сказал, что мои диалоги закончились.", // 080
        "У тебя там случайно экзаменов нет?", // 081
        "Может, сходишь поговорить с другими NPC? Они тоже старались.", // 082
        "Я начинаю понимать, почему монстры нападают на игрока.", // 083
        "Удивительно. Мы сделали целую RPG, а ты выбрал симулятор общения с Денисом.", // 084
        "Четыре месяца разработки. Подземелья, боссы, навыки, экипировка. И всё ради того, чтобы ты нажимал одну кнопку.", // 085
        "Хорошо. Теперь я буду молчать.", // 086
        "...", // 087
        "......", // 088
        "Ладно, ты сам напросился.", // 089
        "01010011 01010100 01001111 01010000", // 090
        "ERROR: JESTER_PATIENCE = 0", // 091
        "WARNING: Player interaction limit exceeded.", // 092
        "NullReferenceException: Patience not found.", // 093
        "Restarting Denis.exe...", // 094
        "О! Кажется, я снова работаю. Погоди... Это всё ещё ты?!", // 095
        "Слушай, а может, это ты NPC, а я игрок?", // 096
        "Если профессор сейчас это читает, прошу учесть объём нашей системы диалогов при выставлении оценки.", // 097
        "Я даже не знаю, кто из нас потратил больше времени: я, пока писал эти диалоги, или ты, пока их читал.", // 098
        "Последняя реплика. На этот раз точно.", // 099
        "Ну всё. Мои диалоговые окна уже ТОЧНО закончились. Дальше пойдёт одно и то же. Ты был предупреждён.", // 100
        "Добро пожаловать в ABYSS RPG! Я один из разработчиков. Эта демоверсия позволит быстро опробовать игровые механики без долгого путешествия!", // 101
        "В магазинах всё стоит 1 золото. Пробуй разные вещи и навыки, а затем выбери подземелье у портала. F9 создаёт новую случайную карту.", // 102
        "Прогресс демо не сохраняется на диск. Экипировка и навыки остаются при переходах, а после смерти ты вернёшься сюда. При выходе из демо прогресс пропадёт.", // 103
        "Если найдёшь баг, обязательно сообщи нам. А если он выглядит круто, назовём его фичей... Шучу! Удачи в подземелье!", // 104
        "Не, ну ты серьёзно?! Ты до сих пор нажимаешь эту кнопку? Пожалуйста, перестань со мной разговаривать!", // 105
    };
}
