using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Run once after installing the runtime replacements. Safe to repeat on the same assets.
public static class AbyssFinalNpcPolish
{
    private const string Hub = "Assets/Scenes/Showcase.unity";
    private const string Town = "Assets/Scenes/Town.unity";
    private const string Hud = "Assets/Prefabs/AbyssHUD.prefab";
    private const string QuestFolder = "Assets/GameData/Showcase/Quests";
    private const string RuStory = "Assets/Localization/Russian/ru_story.txt";
    private const string KoStory = "Assets/Localization/Korean/ko_story.txt";
    private const string RuUi = "Assets/Localization/Russian/ru_ui.txt";
    private const string KoUi = "Assets/Localization/Korean/ko_ui.txt";
    private const string JesterSource = "Assets/Scripts/NPC/DevJesterNpc.cs";
    private static readonly string[] OriginalQuests = { "SlimeCleanup", "GoblinBossHunt", "SkeletonBossHunt", "GolemBossHunt", "DesertBossHunt" };
    private static readonly Dictionary<string,string> ru = new Dictionary<string,string>();
    private static readonly Dictionary<string,string> ko = new Dictionary<string,string>();
    private sealed class Line
    {
        public readonly string en, kr, rus;
        public Line(string en, string kr, string rus) { this.en = en; this.kr = kr; this.rus = rus; }
    }
    private static Line L(string en,string kr,string rus) => new Line(en,kr,rus);
    private static string Register(Line l) { ru[l.en] = l.rus; ko[l.en] = l.kr; return l.en; }

    [MenuItem("AbyssRPG/Tools/Final NPC Polish/Apply agreed changes")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[NPC polish] Exit Play Mode first."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!Preflight()) return;
        string patchedJester;
        try { patchedJester = PrepareJesterSource(); }
        catch (Exception e) { Debug.LogError("[NPC polish] " + e.Message); return; }
        var setup = EditorSceneManager.GetSceneManagerSetup();
        ru.Clear(); ko.Clear();
        try
        {
            // Prepare only new demo assets. Campaign assets are read-only here.
            QuestData[] quests = BuildShowcaseQuests();
            ApplyScene(Hub, true, quests);
            ApplyScene(Town, false, null);
            AddMapControl();
            RegisterCommon();
            WriteTable(RuStory, ru); WriteTable(KoStory, ko);
            WriteTable(RuUi, new Dictionary<string,string> { {"Open map","Открыть карту"}, {"Reforge equipment","Перековать"}, {"End conversation","Уйти"}, {"Open quest journal","Журнал заданий"}, {"Slime Forest","Лес слаймов"}, {"Village","Деревня"}, {"Village Chief","Староста"}, {"Goblin Shaman","Гоблин-шаман"}, {"Quest","Задание"}, {"Quest Journal","Журнал заданий"}, {"Claim reward","Получить награду"}, {"Accept quests","Получить задания"}, {"Leave","Уйти"} });
            WriteTable(KoUi, new Dictionary<string,string> { {"Open map","지도 열기"} });
            AssetDatabase.SaveAssets();
            // Only the three verified #001 strings are changed; the other 104 entries remain byte-for-byte intact.
            if (File.ReadAllText(JesterSource) != patchedJester)
                File.WriteAllText(JesterSource, patchedJester, new UTF8Encoding(true));
            AssetDatabase.Refresh();
            Debug.Log("=== ABYSS FINAL NPC POLISH APPLIED ===\nShowcase: five independent quests; Town chain unchanged.\nNPC lines: EN/KR/RU.\nESC controls: M row added; no key handling changed.\nPlay Mode verification is still required.");
        }
        catch (Exception e) { Debug.LogError("[NPC polish] Apply stopped: " + e + "\nEarlier completed asset edits may remain. Fix the reported problem and rerun."); }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
    }
    private static bool Preflight()
    {
        foreach (string p in new[] { Hub, Town, Hud, RuStory, KoStory, RuUi, KoUi, JesterSource })
            if (!File.Exists(p)) { Debug.LogError("[NPC polish] Missing " + p); return false; }
        foreach (string id in OriginalQuests)
            if (AssetDatabase.LoadAssetAtPath<QuestData>("Assets/GameData/Quests/" + id + ".asset") == null)
            { Debug.LogError("[NPC polish] Missing source quest " + id); return false; }
        var hud = AssetDatabase.LoadAssetAtPath<GameObject>(Hud);
        if (hud == null || !hud.GetComponentsInChildren<RectTransform>(true).Any(t => t.name == "ABYSS Controls V2" && t.Find("Action 11") && t.Find("Key 11")))
        { Debug.LogError("[NPC polish] Existing controls layout not found. No changes applied."); return false; }
        if (typeof(QuestGiverNpc).GetField("showcaseQuests", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) == null)
        { Debug.LogError("[NPC polish] Install the runtime QuestGiverNpc replacement first."); return false; }
        return true;
    }
    private static string PrepareJesterSource()
    {
        string text = File.ReadAllText(JesterSource);
        text = ReplaceVerified(text, "Not sure how to control your character? Press ESC and open the controls menu.",
            "Need help with the controls? Press ESC and check the list on the left. Press M to view the map.");
        text = ReplaceVerified(text, "조작법을 모르겠어? ESC를 누르고 조작법 메뉴를 열어 봐.",
            "조작법이 궁금해? ESC를 누르고 왼쪽 단축키 목록을 봐. M을 누르면 지도가 열려.");
        text = ReplaceVerified(text, "Не знаешь, как управлять персонажем? Нажми ESC и открой раздел управления.",
            "Не разобрался с управлением? Нажми ESC и посмотри список клавиш слева. M открывает карту.");
        return text;
    }
    private static string ReplaceVerified(string text, string oldValue, string newValue)
    {
        int index = text.IndexOf(oldValue, StringComparison.Ordinal);
        if (index < 0)
        {
            if (text.Contains(newValue)) return text;
            throw new InvalidOperationException("DevJesterNpc.cs differs from the verified source. Expected #001 line missing: " + oldValue);
        }
        if (text.IndexOf(oldValue, index + oldValue.Length, StringComparison.Ordinal) >= 0)
            throw new InvalidOperationException("DevJesterNpc.cs contains duplicate #001 source text.");
        return text.Substring(0,index) + newValue + text.Substring(index+oldValue.Length);
    }
    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\','/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
    private static QuestData[] BuildShowcaseQuests()
    {
        EnsureFolder(QuestFolder);
        var output = new QuestData[OriginalQuests.Length];
        for (int i = 0; i < output.Length; i++)
        {
            var src = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/GameData/Quests/" + OriginalQuests[i] + ".asset");
            string path = QuestFolder + "/Demo_" + OriginalQuests[i] + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<QuestData>(path);
            if (asset == null) { asset = ScriptableObject.CreateInstance<QuestData>(); AssetDatabase.CreateAsset(asset, path); }
            EditorUtility.CopySerialized(src, asset);
            asset.name = "Demo_" + OriginalQuests[i];
            asset.questId = "showcase_" + src.questId;
            asset.prerequisite = null; asset.nextQuest = null; asset.showEndingOnReward = false; asset.returnToNpc = true;
            if (i == 0)
            {
                asset.displayName = Register(L("Slime Lord Hunt","슬라임 로드 토벌","Охота на Лорда слаймов"));
                asset.description = Register(L("Defeat the Slime Lord in the Slime Forest, then report to the village chief.","슬라임 숲의 슬라임 로드를 쓰러뜨리고 촌장에게 보고하세요.","Победи Лорда слаймов в Лесу слаймов и вернись к старосте."));
                asset.objectives = new[] { new QuestObjective { type = QuestObjectiveType.KillEnemy, targetId = "showcase_slime_lord", requiredAmount = 1, description = Register(L("Defeat the Slime Lord","슬라임 로드 처치","Победи Лорда слаймов")) } };
            }
            // Keep the existing names, objectives and rewards for the other four bosses.
            asset.offerText = "Complete this quest and return to me.";
            asset.inProgressText = asset.description;
            asset.readyText = "Well done! Here is your reward.";
            asset.completedText = "All done!";
            EditorUtility.SetDirty(asset);
            output[i] = asset;
        }
        return output;
    }
    private static T[] SceneComponents<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<T>(true)).ToArray();
    private static void ApplyScene(string path, bool showcase, QuestData[] quests)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        var chief = SceneComponents<QuestGiverNpc>(scene).FirstOrDefault(n => n.NpcName.Contains("Hyeongwoo"));
        var smith = SceneComponents<ShopkeeperNpc>(scene).FirstOrDefault(n => n.gameObject.name == "Dev_Blacksmith");
        if (chief == null || smith == null) throw new InvalidOperationException("NPC references not found in " + path);
        var so = new SerializedObject(chief);
        so.FindProperty("talkGreeting").stringValue = Register(showcase ? ShowcaseGreeting : TownGreeting);
        SetStrings(so.FindProperty("talkLines"), (showcase ? ShowcaseLines : TownLines).Select(Register).ToArray());
        if (showcase)
        {
            var p = so.FindProperty("showcaseQuests"); p.arraySize = quests.Length;
            for (int i=0;i<quests.Length;i++) p.GetArrayElementAtIndex(i).objectReferenceValue = quests[i];
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(chief); EditorUtility.SetDirty(chief);
        // Preserve pre-existing nonduplicate blacksmith lines, append only the agreed set.
        var smithSo = new SerializedObject(smith);
        var arr = smithSo.FindProperty("talkLines");
        var original = new List<string>();
        for(int i=0;i<arr.arraySize;i++) original.Add(arr.GetArrayElementAtIndex(i).stringValue);
        var approved = SmithLines.Select(Register).ToArray();
        // Demo developer jokes belong to Showcase, not the story campaign.
        if (showcase)
        {
            foreach (string s in approved) if (!original.Contains(s)) original.Add(s);
            SetStrings(arr, original.Where(s => !string.IsNullOrWhiteSpace(s)).ToArray());
            smithSo.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(smith); EditorUtility.SetDirty(smith);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save " + path);
    }
    private static void SetStrings(SerializedProperty p, string[] values)
    {
        if (p == null) throw new InvalidOperationException("Talk lines field missing.");
        p.arraySize = values.Length;
        for (int i=0;i<values.Length;i++) p.GetArrayElementAtIndex(i).stringValue = values[i];
    }
    private static void AddMapControl()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(Hud);
        try
        {
            var group = root.GetComponentsInChildren<RectTransform>(true).Single(t => t.name == "ABYSS Controls V2" && t.Find("Action 11") && t.Find("Key 11"));
            if (group.Find("Action Map M") != null)
            { Debug.Log("[NPC polish] M row already present."); return; }
            var sampleAction = (RectTransform)group.Find("Action 11");
            var sampleKey = (RectTransform)group.Find("Key 11");
            var action = UnityEngine.Object.Instantiate(sampleAction, group, false);
            var key = UnityEngine.Object.Instantiate(sampleKey, group, false);
            action.name = "Action Map M"; key.name = "Key Map M";
            action.GetComponent<Text>().text = "Open map";
            key.GetComponent<Text>().text = "M";
            // Existing rows have normalized anchors. Create one additional row by
            // uniformly compressing vertical spacing; preserve all font references.
            const float reserve = .0305f;
            float split = sampleAction.anchorMin.y - .001f;
            foreach (RectTransform row in group.Cast<Transform>().OfType<RectTransform>())
            {
                if (row == action || row == key) continue;
                Vector2 min = row.anchorMin, max = row.anchorMax;
                float offset = (min.y + max.y) * .5f > split ? reserve : 0f;
                min.y = min.y * (1f - reserve) + offset;
                max.y = max.y * (1f - reserve) + offset;
                row.anchorMin = min; row.anchorMax = max;
            }
            PlaceNewRow(action, sampleAction, reserve);
            PlaceNewRow(key, sampleKey, reserve);
            action.SetSiblingIndex(sampleKey.GetSiblingIndex()+1);
            key.SetSiblingIndex(action.GetSiblingIndex()+1);
            if (PrefabUtility.SaveAsPrefabAsset(root, Hud) == null) throw new IOException("Cannot save " + Hud);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
    private static void PlaceNewRow(RectTransform row, RectTransform sample, float step)
    {
        row.anchorMin = sample.anchorMin - new Vector2(0, step);
        row.anchorMax = sample.anchorMax - new Vector2(0, step);
        row.anchoredPosition = sample.anchoredPosition; row.sizeDelta = sample.sizeDelta;
    }
    private static void WriteTable(string path, Dictionary<string,string> values)
    {
        var lines = File.ReadAllLines(path).ToList();
        foreach (var pair in values)
        {
            bool found = false;
            for (int i=0;i<lines.Count;i++)
            {
                int tab = lines[i].IndexOf('\t');
                if (tab < 0 || lines[i].Substring(0,tab) != pair.Key) continue;
                lines[i] = pair.Key + "\t" + pair.Value; found = true;
            }
            if (!found) lines.Add(pair.Key + "\t" + pair.Value);
        }
        File.WriteAllLines(path, lines, new UTF8Encoding(false));
        AssetDatabase.ImportAsset(path);
    }
    private static void RegisterCommon()
    {
        foreach (var l in new[] {
            L("I have five quests for you. Complete them in any order. Accept them before you enter a dungeon.","퀘스트가 다섯 개 있어요. 순서는 자유입니다. 던전에 가기 전에 먼저 받으세요.","У меня пять заданий. Выполняй их в любом порядке. Возьми их до похода в подземелье."),
            L("Press J outside combat to check your quests and progress.","전투 중이 아닐 때 J를 눌러 퀘스트와 진행도를 확인하세요.","Нажми J вне боя, чтобы посмотреть задания и их прогресс."),
            L("All five quests are complete. Thank you for your help!","다섯 퀘스트를 모두 완료했군요. 도와주셔서 감사합니다!","Все пять заданий выполнены. Спасибо за помощь!"),
            L("Well done! Here is your reward.","잘하셨어요! 보상을 받아 가세요.","Отличная работа! Забирай награду."),
            L("Accept quests","퀘스트 받기","Получить задания"),
            L("Complete this quest and return to me.","퀘스트를 완료하고 돌아오세요.","Выполни задание и возвращайся ко мне."),
            L("All done!","완료!","Всё выполнено!"),
            L("Unable to accept this quest.","퀘스트를 받을 수 없어요.","Не удалось принять задание."),
            L("Open map","지도 열기","Открыть карту"),
            L("Slime Forest","슬라임 숲","Лес слаймов"),
            L("Village","마을","Деревня"),
            L("Village Chief","촌장","Староста"),
            L("Goblin Shaman","고블린 주술사","Гоблин-шаман"),
            L("Quest","퀘스트","Задание"),
            L("Quest Journal","퀘스트 창","Журнал заданий"),
            L("Claim reward","보상 받기","Получить награду"),
            L("Talk","대화","Поговорить"),
            L("Next","다음","Далее"),
            L("Leave","나가기","Уйти")
        }) Register(l);
        ru["End conversation"] = "Уйти"; ru["Reforge equipment"] = "Перековать";
        ru["Defeat 5 slimes in the Slime Forest beyond the north gate."] = "Победи 5 слаймов в Лесу слаймов за северными воротами.";
        ru["Defeat slimes"] = "Победи слаймов";
        ru["Goblin Boss Hunt"] = "Охота на гоблина-шамана";
        ru["Defeat the goblin boss in the first dungeon floor and report to Village Chief DEV Hyeongwoo."] = "Победи гоблина-шамана на первом этаже и вернись к старосте Хёну.";
        ru["Defeat the goblin boss"] = "Победи гоблина-шамана";
        ru["Defeat the necromancer leading the skeletons on the second dungeon floor and report to Village Chief DEV Hyeongwoo."] = "Победи некроманта на втором этаже и вернись к старосте Хёну.";
        ru["Defeat the skeleton boss"] = "Победи некроманта";
        ru["Defeat the stone golem guarding the Golem Ruins on the third dungeon floor and report to Village Chief DEV Hyeongwoo."] = "Победи каменного голема на третьем этаже и вернись к старосте Хёну.";
        ru["Defeat the golem boss"] = "Победи каменного голема";
        ru["Defeat the great dragon ruling the Lizard & Dragon Desert on the fourth dungeon floor and report to Village Chief DEV Hyeongwoo."] = "Победи великого дракона на четвёртом этаже и вернись к старосте Хёну.";
        ru["Defeat the dragon boss"] = "Победи великого дракона";
        ru["After your report, I searched the old expedition records. The lower floor was once a burial ground. Someone there is raising the dead."] = "После твоего доклада я изучил записи старых экспедиций. Когда-то нижний этаж служил местом погребения. Теперь кто-то поднимает там мертвецов.";
        ru["I found that door in the old records. It leads into icy ruins guarded by stone sentinels. They began moving after the necromancer broke through."] = "Я нашёл упоминание об этой двери в старых записях. Она ведёт в ледяные руины, которые охраняют каменные стражи. После того как некромант пробился внутрь, они пришли в движение.";
        ru["Oh, a letter arrived for you while you were below. It came a long way over rough roads, so I kept it safe. Here, take it."] = "Пока ты был в подземелье, тебе пришло письмо. Оно проделало долгий путь по неспокойным дорогам, и я сохранил его для тебя. Вот, держи.";
        ru["You're back. The dragon has fallen? Then our village is safe from that threat. The guards at the entrance say the terrible noises have stopped. Take the reward I promised."] = "Ты вернулся. Дракон повержен? Значит, деревне больше ничего не угрожает с его стороны. Стражники говорят, что страшные звуки стихли. Возьми обещанную награду.";
        ru["The roads are opening again, and the village is getting back to work. The Abyss remains, but our village can breathe a little easier. Whether you stay or leave, you will have a place here."] = "Дороги снова открываются, и жители возвращаются к работе. Бездна остаётся, но деревня может вздохнуть свободнее. Останешься ты или уйдёшь, здесь тебе всегда будут рады.";
    }

    private static readonly Line ShowcaseGreeting = L("Welcome to our village. I'm Hyeongwoo, and I serve as the village chief. Thank you for playing our capstone design project.","저희 마을에 어서 오세요. 저는 촌장 형우입니다. 저희 캡스톤 프로젝트를 즐겨 주셔서 감사합니다.","Добро пожаловать в деревню! Я Хёну, староста. Спасибо, что пробуешь наш выпускной проект.");
    private static readonly Line TownGreeting = L("Welcome. I'm Hyeongwoo, the chief of this village. Stop by before heading down to a new floor or when the monsters give you trouble. Even the stories I've heard may help.","어서 오게. 나는 이 마을의 촌장 형우일세. 새 층에 가기 전이나 몬스터에게 고전할 때 들르게. 내 이야기가 도움이 될 걸세.","Добро пожаловать. Я Хёну, староста деревни. Заходи перед спуском на новый этаж или если монстры доставят хлопоты.");
    private static readonly Line[] ShowcaseLines = {
        L("I built the dungeons. They're generated differently every time, so memorizing the way won't help.","던전은 제가 만들었어요. 매번 다르게 생성되니 길을 외워도 소용없어요.","Подземелья сделал я. Каждый раз они создаются заново, так что запоминать дорогу бесполезно."),
        L("Monsters have different sight ranges and may see you first. Use walls and corners to hide.","몬스터마다 시야 범위가 달라 먼저 발견할 수도 있어요. 벽과 모퉁이를 이용해 숨으세요.","Даже если ты не видишь монстра, он может заметить тебя первым. Используй стены и углы, чтобы скрываться."),
        L("Even when there are many monsters, the ones that only walk all move at once. We used to wait for them to walk one by one.","몬스터가 많아도 걷는 녀석들은 동시에 움직여요. 예전에는 한 마리씩 기다려야 했거든요.","Даже если монстров много, те, кто просто идёт, двигаются одновременно. Раньше приходилось ждать каждого по очереди."),
        L("Some goblins charge at you. Take a direct hit and you'll be stunned for a turn.","돌진하는 고블린도 있어요. 정통으로 맞으면 한 턴 동안 기절해요.","Некоторые гоблины бросаются на тебя с разбега. Прямое попадание оглушит тебя на один ход."),
        L("The skeletons on Floor 2 are led by a necromancer. Some carry bows, so don't let your guard down just because you're keeping your distance.","2층 스켈레톤은 네크로맨서가 이끌어요. 활을 쏘는 녀석도 있으니 멀리 있어도 방심하지 마세요.","Скелетами на втором этаже командует некромант. Среди них есть лучники, поэтому не расслабляйся даже на расстоянии."),
        L("The Golem Ruins on Floor 3 are the floor I put the most work into. Hide behind pillars to avoid attacks from afar.","3층 골렘 유적은 특히 공들인 층이에요. 기둥 뒤에 숨으면 원거리 공격을 피할 수 있어요.","Руины големов на третьем этаже я делал с особым старанием. Прячься за колоннами от дальних атак."),
        L("When a golem with spikes on its back shows a warning, get out of that spot right away. Spikes rain down on the 3×3 area around it.","가시 골렘이 공격을 예고하면 바로 벗어나세요. 주변 3×3 범위에 가시가 쏟아져요.","Когда шипастый голем готовит атаку, уйди из отмеченной области. Шипы накроют зону 3×3."),
        L("Some golems raise stone blades from the ground. The blades spread in three lines, so don't stand in front of them.","돌칼날을 솟게 하는 골렘도 있어요. 세 갈래로 퍼지니 정면에 서지 마세요.","Некоторые големы поднимают из земли каменные клинки. Они расходятся по трём линиям. Не стой перед ними."),
        L("The Floor 3 boss golem pursues you relentlessly. Its charge is three tiles wide, so move well to the side.","3층 보스 골렘은 끈질기게 따라와요. 돌진 폭이 세 칸이니 옆으로 크게 피하세요.","Босс-голем упорно преследует тебя. Ширина его рывка — три клетки. Отходи подальше в сторону."),
        L("If the boss golem crashes into a wall during its charge, it loses one turn. Use that chance to strike.","보스 골렘이 돌진하다 벽에 부딪히면 한 턴을 쉬어요. 그때 공격하세요.","Если босс-голем во время рывка врежется в стену, он пропустит один ход. Воспользуйся этим, чтобы атаковать."),
        L("When the boss golem drops below half health, the statues in the room awaken. Be ready for it.","보스 골렘의 체력이 절반 아래로 떨어지면 석상이 깨어나요. 대비하세요.","Когда здоровье босса-голема опустится ниже половины, статуи в комнате оживут. Будь готов."),
        L("Floor 4's desert is the land of the lizards. Beyond it, a giant dragon is waiting.","4층 사막은 리자드들의 땅이에요. 그 너머에는 거대한 드래곤이 기다리고 있어요.","Пустыня четвёртого этажа — земля ящеров. За ней тебя ждёт огромный дракон."),
        L("I lost to my own monsters quite a lot while testing. Don't be too discouraged.","저도 테스트하면서 제 몬스터들에게 많이 졌어요. 처음부터 잘 안돼도 너무 낙담하지 마세요.","Я и сам частенько проигрывал собственным монстрам. Не расстраивайся, если не получается с первого раза."),
        L("Red tiles warn you of an upcoming attack. Move away from the marked area.","빨간 칸은 곧 공격이 들어온다는 경고예요. 표시된 곳에서 벗어나세요.","Красные клетки предупреждают о предстоящей атаке. Уйди из отмеченной области."),
        L("Press J outside combat to check your quests and progress.","전투 중이 아닐 때 J를 눌러 퀘스트와 진행도를 확인하세요.","Нажми J вне боя, чтобы посмотреть задания и их прогресс."),
        L("Goblins try to surround the player. I designed them that way on purpose.","고블린은 플레이어를 포위하려고 해요. 일부러 그렇게 만들었어요.","Гоблины стараются окружить игрока. Я специально так сделал."),
        L("Early on, our generator sometimes created rooms with no way out.","초기에는 던전 생성기가 나갈 수 없는 방을 만들기도 했어요.","В ранних версиях генератор иногда создавал комнаты, из которых невозможно было выйти."),
        L("Before engaging, find a route to retreat. Some enemies wait for the right moment to attack.","전투 전에 퇴로를 확보하세요. 공격할 때를 노리는 적도 있거든요.","Перед боем найди путь для отступления. Некоторые противники ждут удобного момента для атаки.")
    };
    private static readonly Line[] TownLines = {
        L("The dungeon changes shape every time you enter. Trying to memorize the way is no use, so give it up.","던전은 들어갈 때마다 모양이 바뀐다네. 길을 외우려 해도 소용없으니 포기하게.","Подземелье меняется при каждом входе. Запоминать путь бесполезно."),
        L("Red tiles warn of an upcoming attack. Get out of the marked area.","빨간 칸은 곧 공격이 들어온다는 경고라네. 표시된 곳에서 벗어나게.","Красные клетки предупреждают о предстоящей атаке. Уйди из отмеченной области."),
        L("Be careful when you see \"!!\" over a monster's head. It means it is preparing a big attack.","머리 위에 \"!!\"가 뜬 몬스터를 보거든 조심하게. 큰 공격을 준비하고 있다는 신호라네.","Будь осторожен, если над монстром появились «!!». Он готовит сильную атаку."),
        L("Watch out for spike traps and poison gas. I hear monsters get caught in them too, so used well, they can be on your side.","가시 함정과 독가스를 조심하게. 몬스터도 당하니 잘 이용해 보게.","Остерегайся шипастых ловушек и ядовитого газа. Монстры тоже попадаются в них — используй это."),
        L("Monsters have different sight ranges. They may spot you before you see them, so hide behind walls and corners.","몬스터마다 시야가 다르다네. 자네를 먼저 볼 수도 있으니 벽과 모퉁이를 이용하게.","У монстров разная дальность зрения. Они могут заметить тебя первыми, поэтому используй стены и углы."),
        L("They say you shouldn't underestimate the slimes in the Slime Forest just because they're small. A giant slime is said to live deep in that forest.","슬라임 숲의 슬라임들은 작다고 얕보면 안 된다더군. 숲 깊은 곳에는 커다란 슬라임이 산다고 하네.","Не недооценивай маленьких слаймов. Говорят, в глубине Леса слаймов живёт огромный слайм."),
        L("Some goblins charge at you. A direct hit stuns you for one turn.","돌진하는 고블린도 있다네. 정통으로 맞으면 한 턴 동안 기절하지.","Некоторые гоблины бросаются на тебя с разбега. Прямое попадание оглушит тебя на один ход."),
        L("The skeletons on the second floor are led by a necromancer. Some of them shoot arrows, so don't feel safe just because you keep your distance.","2층 스켈레톤들은 네크로맨서가 이끈다네. 활을 쏘는 녀석도 있으니 거리를 벌린다고 안심하지 말게.","Скелетами второго этажа командует некромант. Среди них есть лучники, так что не расслабляйся на расстоянии."),
        L("They say the floor of the Golem Ruins on the third floor is frozen. Hide behind a pillar and you can avoid attacks from afar.","3층 골렘 유적은 바닥이 얼어 있다더군. 기둥 뒤에 숨으면 원거리 공격을 피할 수 있다네.","Говорят, пол Руин големов покрыт льдом. Спрячься за колонной, чтобы избежать дальних атак."),
        L("If you meet a spiked golem, leave the marked area. Its spikes cover a 3 by 3 area.","가시 골렘이 예고하면 벗어나게. 주변 3×3에 가시가 쏟아진다네.","Если шипастый голем готовит атаку, уйди из отмеченной области. Шипы накроют зону 3×3."),
        L("I hear some golems raise stone blades from the ground. The blades spread out in three lines, so don't stand in front of them.","돌칼날을 솟게 하는 골렘도 있다더군. 세 갈래로 뻗으니 정면에 서지 말게.","Говорят, некоторые големы поднимают каменные клинки из земли. Они расходятся по трём линиям. Не стой перед ними."),
        L("I've also heard of a golem that shoots beams of light from its eyes. Best not to stand in a straight line with it.","눈에서 빛줄기를 쏘는 골렘도 있다네. 일직선으로 서지 않는 게 좋겠지.","Слышал я о големе, пускающем лучи света из глаз. Лучше не стой с ним на одной линии."),
        L("The stone golem follows you relentlessly. Its charge is three tiles wide, so move well to the side.","석상 골렘은 끈질기게 따라온다네. 돌진 폭이 세 칸이니 옆으로 크게 피하게.","Каменный голем упорно преследует тебя. Его рывок шириной три клетки — отходи подальше в сторону."),
        L("If that golem crashes into a wall during its charge, it loses one turn. That's your chance to strike.","그 골렘이 돌진하다 벽에 부딪히면 한 턴을 쉰다네. 그때가 반격할 기회일세.","Если голем во время рывка врежется в стену, он пропустит один ход. Воспользуйся этим, чтобы атаковать."),
        L("They say that when the stone golem falls below half its health, the statues in the boss room awaken.","석상 골렘의 체력이 절반 아래로 떨어지면 석상들이 깨어난다고 하더군.","Когда здоровье каменного голема падает ниже половины, статуи в комнате оживают."),
        L("The desert on the fourth floor is the land of the lizards. They say they roam in packs, armed with spears, swords and tridents.","4층 사막은 리자드들의 땅이라네. 창, 칼, 삼지창을 든 녀석들이 무리 지어 다닌다더군.","Пустыня четвёртого этажа — земля ящеров. Они бродят стаями с копьями, мечами и трезубцами."),
        L("There's a rumor that a giant dragon lives beyond the desert. If you could defeat it, the village could finally breathe easy.","사막 너머 거대한 드래곤이 산다는 소문이 있네. 쓰러뜨리면 마을도 한숨 돌릴 수 있겠지.","Говорят, за пустыней живёт огромный дракон. Если одолеешь его, деревня вздохнёт спокойно."),
        L("The stories from returning adventurers always differ a little. Natural enough, since the dungeon changes every time.","다녀온 모험가들의 이야기는 조금씩 다르더군. 던전이 매번 바뀌니 당연하겠지.","Рассказы вернувшихся искателей приключений различаются. Неудивительно — подземелье каждый раз меняется."),
        L("Press J when you're out of combat to check your quests.","전투 중이 아닐 때 J를 눌러 퀘스트를 확인하게.","Нажми J вне боя, чтобы посмотреть свои задания.")
    };
    private static readonly Line[] SmithLines = {
        L("I opened a chest in the dungeon and it was empty. I closed it again. The next person deserves to get their hopes up too.","던전에서 상자를 열었더니 빈 상자더라. 닫아 뒀어. 다음 사람도 설레야지.","Открыл сундук в подземелье, а он оказался пустым. Закрыл обратно. Пусть следующий искатель приключений тоже сначала обрадуется."),
        L("I asked Taehoon to knock just one gold off the price. He kicked me out of the shop.","태훈한테 1골드만 깎아 달라고 했다가 상점에서 쫓겨났어.","Попросил Тхэхуна сделать скидку всего на одну золотую монету, а он выгнал меня из магазина."),
        L("If the elder asks whether you have a minute, say no. One minute for him means one boss.","촌장님이 잠깐 시간 있냐고 물으면 없다고 해. 그분 잠깐은 보스 한 마리야.","Если староста спросит, есть ли у тебя минутка, скажи, что нет. Одна его минутка — это целый босс."),
        L("Be careful with reforging. We're making an RPG, not a casino. We don't need trouble with Korean law.","재련할 때 조심해. 우리는 카지노가 아니라 RPG를 만드는 거야. 한국 법까지 건드리면 곤란하잖아.","С перековкой осторожнее. Мы всё-таки делаем RPG, а не казино. Не хватало ещё проблем с корейскими законами."),
        L("I built the reforging system and then spent all my gold on it.","재련 시스템을 만든 뒤 내 골드를 전부 거기에 썼어.","Я создал систему перековки, а потом сам потратил на неё всё своё золото."),
        L("Perfect quality has a 5% chance. Don't ask how much gold I spent to get it.","완벽 품질이 나올 확률은 5%야. 거기에 골드를 얼마나 썼는지는 묻지 마.","Шанс получить идеальную экипировку — 5%. Не спрашивай, сколько золота я потратил."),
        L("Cursed Perfection also has a 5% chance. Maximum bonuses and maximum penalties: perfectly balanced suffering.","저주받은 완벽함도 5%야. 최대 보너스와 최대 페널티, 완벽하게 균형 잡힌 고통이지.","Проклятое совершенство тоже выпадает с шансом 5%. Максимальные бонусы с максимальным штрафом — идеальный баланс страданий."),
        L("Fully Cursed quality has a 2% chance. Sometimes getting nothing is better.","완전한 저주 확률은 2%야. 가끔은 아무것도 없는 게 낫지.","Полностью проклятая экипировка выпадает с шансом 2%. Иногда лучше вообще ничего не получить."),
        L("Bonus stats depend on the item type. Block chance and block reduction are only found on shields.","추가 능력치는 장비 종류에 따라 달라. 막기 확률과 막기 피해 감소는 방패에만 붙어.","Дополнительные характеристики зависят от типа предмета. Шанс и эффективность блока встречаются только на щитах."),
        L("Equipment material affects its bonus stats.","장비 재질에 따라 추가 능력치도 달라져.","Материал экипировки влияет на её дополнительные характеристики."),
        L("An expensive item is not necessarily better. Always compare its stats.","비싼 장비가 무조건 좋은 건 아니야. 능력치를 비교해 봐.","Дорогой предмет не обязательно лучше дешёвого. Всегда сравнивай характеристики."),
        L("Reforging changes bonus stats, not the item's base properties.","재련은 추가 능력치를 바꾸는 거야. 기본 능력치는 그대로지.","Перековка изменяет дополнительные характеристики предмета, а не его базовые свойства."),
        L("A good shield sometimes saves more health than a whole stock of potions.","좋은 방패 하나가 물약 한 가방보다 체력을 더 아껴 줄 때도 있어.","Хороший щит иногда спасает больше здоровья, чем целый запас зелий."),
        L("You can switch weapons during an adventure. You don't need to use one sword all the way to the dragon.","모험 중에도 무기를 바꿀 수 있어. 드래곤까지 검 하나만 들고 갈 필요는 없어.","Оружие можно менять прямо во время приключения. Необязательно пользоваться одним мечом до самого дракона."),
        L("Sometimes the hardest part is realizing you already have enough damage.","가끔은 공격력이 이미 충분하다는 걸 깨닫는 게 가장 어렵더라.","Иногда самое сложное — понять, что урона у тебя уже достаточно."),
        L("Monsters sometimes drop ore. The chance is usually higher in more dangerous dungeons.","몬스터가 가끔 광석을 떨어뜨려. 위험한 던전일수록 보통 확률이 높아.","С монстров иногда выпадает руда. Чем опаснее подземелье, тем выше обычно шанс её добыть."),
        L("Raven has a 25% higher chance of finding ore. He knows how to make money.","레이븐은 광석 획득 확률이 25% 더 높아. 돈 버는 법을 아는 녀석이지.","Рейвен добывает руду на 25% чаще остальных. Вот уж кто знает, как заработать."),
        L("Bring me your ore. Just don't expect me to work for free.","광석은 나한테 가져와. 공짜로 일할 거라고 기대하진 말고.","Приноси мне руду. Только не рассчитывай, что я буду работать бесплатно.")
    };
}
