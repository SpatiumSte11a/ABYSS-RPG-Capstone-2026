using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Applies narrative text only. Preserves the trailer, portraits, gifts, quest rewards and gameplay.
public static class AbyssNarrativeFinalV3
{
    private const string Menu = "AbyssRPG/Story/Narrative V3/";
    private const string Ending = "Assets/Scripts/UI/EndingSequence.cs";
    private const string TownCode = "Assets/Scripts/Tutorial/TownTutorialGuide.cs";
    private const string TownScene = "Assets/Scenes/Town.unity";
    private const string Quest = "Assets/GameData/Quests/DesertBossHunt.asset";
    private const string Ko = "Assets/Localization/Korean/ko_story.txt";
    private const string Ru = "Assets/Localization/Russian/ru_story.txt";
    private const string OldWelcome = "Everyone who comes to this town is chasing the same thing: gold, and a weapon worth dying for. The Abyss has both.";
    private const string OldReady = "You're back. The dragon has fallen? Then it really is over. The guards at the entrance say the terrible noises have stopped. Take the reward I promised.";
    private const string OldComplete = "The roads are opening again, and the village is getting back to work. Whether you stay or leave, you will have a place here.";
    private const string BlockStart = "# ABYSS NARRATIVE FINAL V3 BEGIN";
    private const string BlockEnd = "# ABYSS NARRATIVE FINAL V3 END";
    private sealed class Line
    {
        public readonly string en, ru, ko;
        public Line(string en, string ru, string ko) { this.en = en; this.ru = ru; this.ko = ko; }
    }
    private static readonly Line[] WarriorIntro = {
        new Line("Aldric, you can see for yourself what has happened to the garrison. Caravans have all but stopped arriving, and our supplies will not last forever.", "Альдрик, ты и сам видишь, в каком положении оказался гарнизон. Караваны почти перестали приходить, а наши запасы не бесконечны.", "알드릭, 요새가 어떤 처지인지 너도 잘 알겠지. 대상들의 왕래는 거의 끊겼고, 우리 물자도 무한하지 않다."),
        new Line("We have received word of an Abyss near the frontier town. Some explorers are said to return with bags full of gold and valuable ore.", "Из пограничного города поступили сведения о Бездне. Говорят, некоторые искатели возвращаются оттуда с целыми сумками золота и ценной руды.", "변경 마을 근처에 어비스가 있다는 소식이 들어왔다. 탐험가 중에는 골드와 귀한 광석을 가방 가득 담아 돌아온 자들도 있다고 한다."),
        new Line("I cannot send an entire squad there, but I know I can count on you.", "Я не могу отправить туда целый отряд, но на тебя могу положиться.", "부대 전체를 보낼 수는 없지만, 너라면 믿고 맡길 수 있다."),
        new Line("Find out what is happening in those dungeons. If you can recover anything valuable, it will be a great help to our people.", "Выясни, что происходит в этих подземельях. Если удастся добыть что-нибудь ценное, это очень поможет нашим людям.", "그 던전에서 무슨 일이 벌어지고 있는지 알아내라. 값진 물자를 확보할 수 있다면 우리 사람들에게 큰 도움이 될 거다."),
        new Line("Above all, come back alive. That is an order.", "И главное — вернись живым. Это приказ.", "그리고 무엇보다 살아서 돌아와라. 명령이다."),
        new Line("Take this equipment and these potions. Show me what you have learned before you leave.", "Возьми это снаряжение и зелья. Прежде чем отправиться, покажи, чему ты научился.", "이 장비와 물약을 가져가라. 떠나기 전에 배운 것을 보여 다오.")
    };

    private static readonly Line[] WarriorLetter = {
        new Line("Aldric, your latest shipment reached the garrison. We have replenished our food supplies, restored our equipment and organized patrols along the trade routes again.", "Альдрик, твоя последняя отправка добралась до гарнизона. Нам удалось пополнить запасы продовольствия, восстановить снаряжение и снова организовать охрану торговых путей.", "알드릭, 네가 마지막으로 보낸 물자가 요새에 도착했다. 식량을 보충하고 장비를 정비했으며 교역로 경비도 다시 시작할 수 있었다."),
        new Line("Word has reached us that you even managed to defeat a dragon. I admit, when I sent you on reconnaissance, I was expecting somewhat less impressive results.", "До нас дошли слухи, что ты успел одолеть даже дракона. Признаться, когда я отправлял тебя на разведку, я рассчитывал на несколько менее впечатляющие результаты.", "네가 드래곤까지 쓰러뜨렸다는 소문이 들려왔다. 솔직히 정찰을 보낼 때는 그보다 조금 덜 대단한 성과를 예상했는데 말이지."),
        new Line("Your comrades are waiting for your return. I have already set aside a cup for you. I think you will have plenty to tell us at our table.", "Твои товарищи ждут твоего возвращения. Я уже отложил для тебя кружку. Думаю, за нашим столом тебе будет что рассказать.", "전우들이 네가 돌아오기를 기다리고 있다. 네 잔도 미리 남겨 두었다. 우리 식탁에서 들려줄 이야기가 많겠군."),
        new Line("Good work, soldier. — Gorrak", "Хорошая работа, солдат. — Горрак", "수고했다, 병사. — 고락")
    };

    private static readonly Line WarriorNormal = new Line("Rumors do travel faster than caravans. I hope nobody has taken my cup yet.", "Всё-таки слухи разносятся быстрее караванов. Надеюсь, мою кружку ещё никто не занял.", "역시 소문은 대상보다 빠르군. 아직 아무도 내 잔을 가져가지 않았으면 좋겠어.");

    private static readonly Line WarriorStay = new Line("Keep my cup safe a little longer. There is still work for me here.", "Поберегите мою кружку ещё немного. У меня здесь пока есть дела.", "내 잔을 조금만 더 맡아 줘. 이곳에서 아직 할 일이 남았어.");

    private static readonly Line[] ArcherIntro = {
        new Line("Once, I could tell from tracks what animal had passed here, even days before. Now creatures leave marks in these woods that I have never seen before.", "Когда-то я могла определить по следам, какое животное прошло здесь даже несколько дней назад. Теперь в лесу появляются существа, следов которых я никогда раньше не видела.", "예전에는 며칠 전에 지나간 짐승도 발자국만 보고 알아낼 수 있었단다. 이제 숲에는 한 번도 본 적 없는 흔적을 남기는 생물들이 나타나고 있어."),
        new Line("We know how to hunt wild animals, Gareth. But these monsters are a different matter entirely.", "Мы умеем охотиться на зверей, Гарет. Но эти чудовища — совсем другое дело.", "우리는 짐승을 사냥하는 법을 알고 있지, 가레스. 하지만 이 괴물들은 전혀 다른 문제란다."),
        new Line("They say people willing to explore the Abyss are gathering in the frontier town. Perhaps there you will learn more about these creatures than we can here.", "Говорят, в пограничном городе собираются люди, готовые исследовать Бездну. Возможно, там ты узнаешь о новых существах больше, чем мы здесь.", "변경 마을에 어비스를 탐사하려는 사람들이 모인다고 한다. 그곳이라면 우리가 여기서 아는 것보다 새로운 생물에 대해 더 많이 배울 수 있겠지."),
        new Line("If you can help our settlement with supplies, that would be a great help as well.", "Если сможешь помочь нашему поселению припасами, это тоже будет большим подспорьем.", "우리 마을에 물자까지 보낼 수 있다면 큰 도움이 될 거야."),
        new Line("Stay alert. Even an unfamiliar creature leaves tracks. You only need to learn to notice them.", "Будь внимателен. Даже незнакомое существо оставляет следы. Нужно лишь научиться их замечать.", "주의 깊게 살펴라. 낯선 생물도 흔적은 남긴단다. 그 흔적을 알아보는 법을 배우면 돼."),
        new Line("Take this equipment and these potions. Show me what you have learned before you leave.", "Возьми это снаряжение и зелья. Прежде чем отправиться, покажи, чему ты научился.", "이 장비와 물약을 가져가라. 떠나기 전에 배운 것을 보여 다오.")
    };

    private static readonly Line[] ArcherLetter = {
        new Line("Gareth, your latest supplies reached Hunter's Hollow safely. We have enough food for the coming season, and the hunters can prepare for the next expedition.", "Гарет, твои последние припасы благополучно добрались до Охотничьей лощины. Теперь у нас достаточно продовольствия на будущий сезон, и охотники могут готовиться к новым вылазкам.", "가레스, 네가 마지막으로 보낸 물자가 사냥꾼의 숲에 무사히 도착했다. 다가올 계절을 날 식량을 마련했고, 사냥꾼들도 다시 숲으로 나갈 준비를 하고 있단다."),
        new Line("Your accounts of the monsters and their weaknesses have proved invaluable. Our hunters are already learning to recognize their tracks and avoid the most dangerous places.", "Твои рассказы о чудовищах и их слабостях оказались бесценными. Наши охотники уже учатся распознавать их следы и обходить самые опасные места.", "괴물과 그 약점에 관한 네 기록은 큰 도움이 되었단다. 사냥꾼들은 벌써 그 흔적을 알아보고 위험한 곳을 피하는 법을 배우고 있어."),
        new Line("We heard that you even defeated a dragon. I never imagined our little hunter would go quite that far.", "До нас дошли вести, что ты одолел даже дракона. Никогда не думала, что наш юный охотник зайдёт настолько далеко.", "네가 드래곤까지 쓰러뜨렸다는 소식도 들었다. 우리 어린 사냥꾼이 그렇게 멀리까지 갈 줄은 몰랐구나."),
        new Line("When you return, let us walk the old hunting trail again. There will always be a place for you by our fire. — Sylwen", "Когда вернёшься, снова пройдёмся по старой охотничьей тропе. У нашего костра всегда найдётся место для тебя. — Сильвен", "돌아오면 다시 옛 사냥길을 함께 걷자꾸나. 우리 모닥불 곁에는 언제나 네 자리가 있단다. — 실웬")
    };

    private static readonly Line ArcherNormal = new Line("They are learning to read the new tracks. Good. I wonder how the old forest trail looks now.", "Они учатся читать новые следы. Хорошо. Интересно, как теперь выглядит старая лесная тропа.", "새로운 흔적을 읽는 법을 배우고 있군. 잘됐어. 옛 숲길은 지금 어떤 모습일까.");

    private static readonly Line ArcherStay = new Line("The forest can wait a little. There are still creatures here I need to understand.", "Лес ещё немного подождёт. Здесь остались существа, которых мне предстоит изучить.", "숲은 조금 더 기다려 줄 거야. 이곳에는 아직 알아봐야 할 생물들이 있어.");

    private static readonly Line[] MageIntro = {
        new Line("For centuries we have studied the laws of magic, Elias. And yet something has appeared that none of our predecessors could foresee.", "Столетиями мы изучали законы магии, Элиас. И всё же появилось нечто, чего не смог предвидеть ни один из наших предшественников.", "수 세기 동안 우리는 마법의 법칙을 연구해 왔다, 엘리아스. 그런데 선대의 그 누구도 예측하지 못한 것이 나타났지."),
        new Line("The Abyss absorbs magical energy, distorts space and connects territories thousands of miles apart. Not a single book in our library explains it.", "Бездна поглощает магическую энергию, искажает пространство и соединяет территории, которые разделяют тысячи миль. Ни в одной книге нашей библиотеки нет объяснения этому.", "어비스는 마력을 흡수하고 공간을 왜곡하며 수천 마일 떨어진 지역을 연결한다. 우리 도서관의 그 어떤 책도 이를 설명하지 못한다."),
        new Line("They say an entrance to one of these Abysses has been discovered near the frontier town. Explorers have already begun investigating its depths.", "Говорят, возле пограничного города обнаружили вход в одну из таких Бездн. Искатели приключений уже начали исследовать её глубины.", "변경 마을 근처에서 그런 어비스로 들어가는 입구가 발견되었다고 한다. 탐험가들은 이미 그 깊은 곳을 조사하기 시작했지."),
        new Line("Go there. Study everything you see, collect samples and record your observations. Even the smallest discovery may be worth more than a hundred old books.", "Отправляйся туда. Изучай всё, что увидишь, собирай образцы и записывай свои наблюдения. Даже самое незначительное открытие может оказаться важнее сотни старых книг.", "그곳으로 가거라. 보이는 모든 것을 연구하고 표본을 모으며 관찰 내용을 기록해라. 아주 작은 발견도 오래된 책 백 권보다 중요할 수 있다."),
        new Line("Remember: curiosity is a researcher's virtue, but recklessness has never made anyone a great mage.", "И помни: любознательность — достоинство исследователя, но безрассудство ещё никого не сделало великим магом.", "기억하거라. 호기심은 연구자의 미덕이지만, 무모함으로 위대한 마법사가 된 사람은 없다."),
        new Line("Take this equipment and these potions. Show me what you have learned before you leave.", "Возьми это снаряжение и зелья. Прежде чем отправиться, покажи, чему ты научился.", "이 장비와 물약을 가져가라. 떠나기 전에 배운 것을 보여 다오.")
    };

    private static readonly Line[] MageLetter = {
        new Line("Elias, we have received your latest notes and samples. I must admit that some of your observations have provoked rather lively debates among our researchers.", "Элиас, мы получили твои последние записи и образцы. Признаться, некоторые из твоих наблюдений вызвали среди наших исследователей весьма оживлённые споры.", "엘리아스, 네가 마지막으로 보낸 기록과 표본을 받았다. 몇몇 관찰 결과는 연구자들 사이에서 꽤 열띤 논쟁을 일으켰단다."),
        new Line("Thanks to the gold you sent, we have restored some of our laboratories, purchased the materials we need and resumed our research.", "Благодаря присланному тобой золоту нам удалось восстановить часть лабораторий, приобрести необходимые материалы и возобновить исследования.", "네가 보낸 골드 덕분에 연구실 일부를 복구하고 필요한 재료를 구해 연구를 재개할 수 있었다."),
        new Line("Your notes have already found a place in our library. Several young students have even asked for permission to continue working on your theories.", "Твои записи уже заняли своё место в нашей библиотеке. Несколько молодых учеников даже попросили разрешения продолжить работу над твоими теориями.", "네 기록은 이미 우리 도서관에 자리를 잡았다. 몇몇 젊은 학생들은 네 이론을 이어 연구해도 되겠냐고 묻더구나."),
        new Line("We have also heard news of the defeated dragon. I hope the many scorch marks on the pages of your journal really do have a scientific explanation.", "До нас дошли и вести о поверженном драконе. Надеюсь, многочисленные подпалины на страницах твоего дневника действительно имеют научное объяснение.", "드래곤을 쓰러뜨렸다는 소식도 들었다. 네 일지 곳곳의 그을린 자국에는 정말 과학적인 설명이 있기를 바란다."),
        new Line("I left a new research journal on your desk. Return when you are ready. I am afraid we now have far more questions than answers.", "Я оставил на твоём столе новый дневник исследователя. Возвращайся, когда будешь готов. Боюсь, вопросов у нас теперь гораздо больше, чем ответов.", "네 책상에 새 연구 일지를 두었다. 준비되면 돌아오너라. 이제 답보다 질문이 훨씬 많아진 듯하구나."),
        new Line("Your research has only just begun. — Hollis", "Твои исследования только начинаются. — Холлис", "네 연구는 이제 막 시작되었다. — 홀리스")
    };

    private static readonly Line MageNormal = new Line("More questions than answers... Then the journey was not in vain.", "Больше вопросов, чем ответов... Значит, путешествие было не напрасным.", "답보다 질문이 많다니... 그렇다면 헛된 여정은 아니었군.");

    private static readonly Line MageStay = new Line("As long as the Abyss exists, I have more to investigate. I will send another research journal when I fill it.", "Пока Бездна существует, мне есть что исследовать. Пришлю следующий дневник исследователя, когда заполню его.", "어비스가 존재하는 한 연구할 것이 남아 있어. 다음 연구 일지를 다 채우면 보내야겠어.");

    private static readonly Line[] RogueIntro = {
        new Line("You know, Raven, the greatest dangers to our expeditions used to be collapsed tunnels, old traps and rivals who reached the treasure before us.", "Знаешь, Рейвен, раньше самой большой опасностью для наших экспедиций были обвалившиеся тоннели, старые ловушки и конкуренты, добравшиеся до сокровищ раньше нас.", "레이븐, 예전 우리 탐험대의 가장 큰 위험은 무너진 갱도와 오래된 함정, 그리고 보물에 먼저 도착한 경쟁자들이었지."),
        new Line("Now an entire mine can vanish along with everything inside. Who knows where it will turn up the next day?", "А теперь целая шахта может исчезнуть вместе со всем, что находится внутри. И кто знает, где она окажется на следующий день.", "이제는 광산 전체가 그 안의 모든 것과 함께 사라질 수 있어. 다음 날 어디에 나타날지 누가 알겠냐고."),
        new Line("The guild cannot afford another expedition for now. But I know perfectly well that will not stop you.", "Гильдия пока не может позволить себе новую экспедицию. Но я прекрасно понимаю, что тебя это не остановит.", "길드는 당분간 새 탐험대를 꾸릴 형편이 못 된다. 하지만 그게 너를 막지 못한다는 건 잘 알고 있지."),
        new Line("They say explorers return from the Abyss near the frontier town with minerals that no one has ever seen before.", "Говорят, искатели возвращаются из Бездны возле пограничного города с минералами, которых прежде никто не видел.", "변경 마을 근처의 어비스에서 돌아온 탐험가들이 누구도 본 적 없는 광물을 가져온다고 하더군."),
        new Line("If you have decided to go, keep your eyes open. A true treasure hunter notices what everyone else walks past.", "Если уж решил отправиться туда, держи глаза открытыми. Настоящий искатель сокровищ умеет замечать то, мимо чего остальные проходят.", "정 가기로 했다면 눈을 크게 뜨고 다녀라. 진정한 보물 탐사가는 남들이 지나치는 것도 알아보는 법이니까."),
        new Line("And try to come back. A living guild member is worth more than any treasure vault.", "И постарайся вернуться. Живой член гильдии ценнее любой сокровищницы.", "그리고 살아서 돌아오도록 해. 살아 있는 길드원은 어떤 보물 창고보다도 귀하니까."),
        new Line("Take this equipment and these potions. Show me what you have learned before you leave.", "Возьми это снаряжение и зелья. Прежде чем отправиться, покажи, чему ты научился.", "이 장비와 물약을 가져가라. 떠나기 전에 배운 것을 보여 다오.")
    };

    private static readonly Line[] RogueLetter = {
        new Line("Raven, thanks to your latest shipments we have finally paid off the guild's debts. Our old comrades are gathering in the hall again, and some are already asking for equipment for new expeditions.", "Рейвен, благодаря твоим последним отправкам мы наконец рассчитались с долгами гильдии. Старые товарищи снова начали собираться в нашем зале, а некоторые уже требуют снаряжения для новых экспедиций.", "레이븐, 네가 마지막으로 보낸 물자 덕분에 드디어 길드의 빚을 모두 갚았다. 옛 동료들이 다시 회관에 모이고, 벌써 새로운 탐험을 위한 장비를 요구하는 녀석들도 있어."),
        new Line("The minerals you sent have attracted considerable interest from local merchants. It seems the Abyss really does hold more riches than we could have imagined.", "Присланные тобой минералы вызвали немалый интерес среди местных торговцев. Похоже, Бездна действительно скрывает больше богатств, чем мы могли себе представить.", "네가 보낸 광물에 현지 상인들이 큰 관심을 보이더군. 어비스에는 우리가 상상했던 것보다 훨씬 많은 보물이 숨겨져 있는 모양이야."),
        new Line("By the way, we have heard rumors about the dragon. I always said a good treasure hunter should know how to avoid trouble. I see you chose to interpret my words in your own way.", "Кстати, до нас дошли слухи о драконе. Я всегда говорил, что хороший искатель сокровищ должен уметь избегать неприятностей. Вижу, ты решил понимать мои слова по-своему.", "그런데 드래곤에 대한 소문도 들렸다. 훌륭한 보물 탐사가는 위험을 피할 줄 알아야 한다고 늘 말했었지. 너는 내 말을 네 나름대로 해석한 모양이군."),
        new Line("Yesterday I opened a new expedition journal. By morning, it already held twelve names.", "Вчера я открыл новый журнал экспедиций. К утру в нём уже было двенадцать имён.", "어제 새 탐험 일지를 펼쳤다. 아침이 되니 벌써 열두 명의 이름이 적혀 있더군."),
        new Line("I saved the first line for you. Return when you are ready. I think there is still plenty of interest for us to discover. — Vesk", "Первую строку я оставил для тебя. Возвращайся, когда будешь готов. Думаю, нам ещё предстоит найти немало интересного. — Веск", "첫 줄은 네 몫으로 남겨 뒀다. 준비되면 돌아와. 앞으로도 우리가 발견할 흥미로운 것들이 많을 테니까. — 베스크")
    };

    private static readonly Line RogueNormal = new Line("Twelve names? I hope they at least left me the right to choose the route.", "Двенадцать имён? Надеюсь, они хотя бы оставили мне право выбирать маршрут.", "열두 명이라고? 적어도 경로를 정할 권한은 내게 남겨 뒀겠지.");

    private static readonly Line RogueStay = new Line("Keep the first line for me, Vesk. I have not finished searching for treasures yet.", "Оставь первую строку за мной, Веск. Я ещё не закончил искать сокровища.", "첫 줄은 내 몫으로 남겨 둬, 베스크. 아직 보물 찾기는 끝나지 않았어.");

    private static readonly Line TownWelcome = new Line("People come here for different reasons: to protect their homes, study the Abyss or seek valuable discoveries. We all face the dangers it brings.", "Люди приходят сюда по разным причинам: защитить свой дом, изучить Бездну или найти ценные ресурсы. Но всем нам приходится противостоять опасностям, которые она несёт.", "사람들은 저마다 다른 이유로 이곳에 오네. 고향을 지키거나 어비스를 연구하거나 값진 것을 찾기 위해서지. 하지만 모두 어비스가 가져온 위험에 맞서야 한다네.");

    private static readonly Line DragonReady = new Line("You're back. The dragon has fallen? Then our village is safe from that threat. The guards at the entrance say the terrible noises have stopped. Take the reward I promised.", "Ты вернулся. Дракон повержен? Значит, эта угроза нашему городу миновала. Стражники у входа говорят, что страшные звуки стихли. Возьми обещанную награду.", "돌아왔군. 드래곤을 쓰러뜨렸나? 그렇다면 우리 마을을 위협하던 위험 하나는 사라졌겠군. 입구의 경비병들도 끔찍한 소리가 멎었다고 하네. 약속한 보상을 받게.");

    private static readonly Line DragonComplete = new Line("The roads are opening again, and the village is getting back to work. The Abyss remains, but our village can breathe a little easier. Whether you stay or leave, you will have a place here.", "Дороги вновь открываются, и жители возвращаются к привычной жизни. Бездна никуда не исчезла, но наш город может вздохнуть свободнее. Останешься ты или отправишься дальше, здесь тебе всегда будут рады.", "길이 다시 열리고 주민들도 일상으로 돌아가고 있네. 어비스는 여전히 남아 있지만, 우리 마을은 한숨 돌릴 수 있게 되었지. 남든 떠나든 이곳에는 언제나 자네 자리가 있다네.");
    private sealed class Hero
    {
        public readonly string id;
        public readonly Line[] intro, letter;
        public readonly Line normal, stay;
        public string ScenePath => "Assets/Scenes/Prologues/Prologue_" + id + ".unity";
        public Hero(string id, Line[] intro, Line[] letter, Line normal, Line stay)
        { this.id = id; this.intro = intro; this.letter = letter; this.normal = normal; this.stay = stay; }
    }
    private static readonly Hero[] Heroes = {
        new Hero("Warrior", WarriorIntro, WarriorLetter, WarriorNormal, WarriorStay),
        new Hero("Archer", ArcherIntro, ArcherLetter, ArcherNormal, ArcherStay),
        new Hero("Mage", MageIntro, MageLetter, MageNormal, MageStay),
        new Hero("Rogue", RogueIntro, RogueLetter, RogueNormal, RogueStay)
    };

    private static Line[] Catalog()
    {
        var rows = Heroes.SelectMany(h => h.intro.Concat(h.letter).Concat(new[] { h.normal, h.stay }))
            .Concat(new[] { TownWelcome, DragonReady, DragonComplete }).ToArray();
        foreach (var group in rows.GroupBy(x => x.en, StringComparer.Ordinal))
            Need(group.All(x => x.ru == group.First().ru && x.ko == group.First().ko), "Conflicting translations: " + group.Key);
        var unique = rows.GroupBy(x => x.en, StringComparer.Ordinal).Select(g => g.First()).ToArray();
        Need(unique.Length == 52, "Unexpected narrative key count: " + unique.Length);
        foreach (var row in unique)
            foreach (string s in new[] { row.en, row.ko, row.ru })
                Need(!string.IsNullOrWhiteSpace(s) && s.IndexOfAny(new[] { '\t', '\r', '\n' }) < 0, "Invalid narrative entry");
        return unique;
    }
    private static void Need(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
    private static bool Ready()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
        { Debug.LogError("[Narrative V3] Exit Play Mode and finish compilation first."); return false; }
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty || string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))
            { Debug.LogError("[Narrative V3] Save open scenes first (Ctrl+S). No files changed."); return false; }
        return true;
    }
    private static string Normalize(string s) => s.Replace("\r\n", "\n");
    private static string Quote(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
    private static string BuildLetters()
    {
        var b = new StringBuilder();
        b.AppendLine("        private string[] EndingLetterPages()")
         .AppendLine("        {")
         .AppendLine("            // ABYSS NARRATIVE FINAL V3: one paragraph per letter page")
         .AppendLine("            switch (EndingCharacter != null ? EndingCharacter.classId : SkillClass.Warrior)")
         .AppendLine("            {");
        foreach (Hero h in Heroes)
        {
            b.AppendLine("                case SkillClass." + h.id + ": return new[] {");
            b.AppendLine(string.Join(",\n", h.letter.Select(l => "                    " + Quote(l.en))));
            b.AppendLine("                };");
        }
        b.AppendLine("                default: return System.Array.Empty<string>();")
         .AppendLine("            }").Append("        }");
        return Normalize(b.ToString());
    }
    private static string BuildResponses()
    {
        var b = new StringBuilder();
        b.AppendLine("        private string CharacterResponseText(bool staying)")
         .AppendLine("        {")
         .AppendLine("            switch (EndingCharacter != null ? EndingCharacter.classId : SkillClass.Warrior)")
         .AppendLine("            {");
        foreach (Hero h in Heroes.Where(h => h.id != "Warrior"))
            b.AppendLine("                case SkillClass." + h.id + ": return staying ? " + Quote(h.stay.en) + " : " + Quote(h.normal.en) + ";");
        b.AppendLine("                default: return staying ? " + Quote(WarriorStay.en) + " : " + Quote(WarriorNormal.en) + ";")
         .AppendLine("            }").Append("        }");
        return Normalize(b.ToString());
    }

    // These are complete replacement methods, not patches to unrelated ending logic.
    private const string LetterScreen = @"        private IEnumerator WinScreen()
        {
            RectTransform screen = FullScreen(""Letter"");
            Image shade = screen.gameObject.AddComponent<Image>();
            shade.color = new Color(Navy.r, Navy.g, Navy.b, 0.94f);
            CanvasGroup group = screen.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            RectTransform paper = Rect(""Letter Panel"", screen);
            Place(paper, 0f, 0f, 1160f, 716f);
            Image paperImage = paper.gameObject.AddComponent<Image>();
            paperImage.color = Navy;
            Outline paperBorder = paper.gameObject.AddComponent<Outline>();
            paperBorder.effectColor = Slate;
            paperBorder.effectDistance = new Vector2(2f, -2f);
            Text title = NewText(""Title"", paper, 42, TextAnchor.MiddleLeft, Gold);
            title.text = Abyss.Localization.Translate(""A letter from home"");
            Place(title.rectTransform, 0f, 288f, 1040f, 70f);
            AddShadow(title.gameObject, 3f);
            string sender;
            switch (EndingCharacter != null ? EndingCharacter.classId : SkillClass.Warrior)
            {
                case SkillClass.Archer: sender = ""Ranger Sylwen""; break;
                case SkillClass.Mage: sender = ""Archmage Hollis""; break;
                case SkillClass.Rogue: sender = ""Guildmaster Vesk""; break;
                default: sender = ""Drillmaster Gorrak""; break;
            }
            Text speaker = NewText(""Sender"", paper, 25, TextAnchor.MiddleLeft, Gold);
            speaker.text = Abyss.Localization.Translate(sender);
            Place(speaker.rectTransform, 0f, 227f, 1040f, 45f);
            Text body = NewText(""Letter Paragraph"", paper, 30, TextAnchor.UpperLeft, Cream);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Truncate;
            body.lineSpacing = 1.3f;
            body.gameObject.AddComponent<LocalizationIgnore>();
            Place(body.rectTransform, 0f, -15f, 1040f, 390f);
            AddShadow(body.gameObject, 2f);
            Text page = NewText(""Page Number"", paper, 23, TextAnchor.MiddleCenter, Faded);
            Place(page.rectTransform, 0f, -280f, 300f, 40f);
            Text hint = AnyKeyHint(screen, ""E  -  Next paragraph"");
            hint.text = """";
            yield return Animate(0.6f, t => group.alpha = t);
            string[] paragraphs = EndingLetterPages();
            for (int i = 0; i < paragraphs.Length; i++)
            {
                // Show each localized paragraph separately; never accumulate the entire letter.
                string paragraph = Abyss.Localization.Translate(paragraphs[i]);
                page.text = (i + 1) + "" / "" + paragraphs.Length;
                body.text = """";
                hint.text = Abyss.Localization.Translate(""E  -  Finish paragraph"");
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
                    ? ""E  -  Next paragraph"" : ""E  -  Continue"");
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
        }";

    private const string StayScreen = @"        private IEnumerator StayInVillage()
        {
            // Hide all Journey Record content before creating the response. Compatible with the earlier Stay fix.
            Transform record = root.Find(""Journey Record"");
            if (record != null) record.gameObject.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            RectTransform screen = CharacterScene(""Stay in the Village"");
            Text response = NewText(""Response"", screen, 30, TextAnchor.MiddleLeft, Cream);
            response.text = Abyss.Localization.Translate(CharacterResponseText(true));
            response.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(response.rectTransform, 220f, 0f, 750f, 230f);
            AddShadow(response.gameObject, 2f);
            yield return WaitForKeyOrTime(4f);
            yield return Animate(0.6f, t => rootGroup.alpha = 1f - t);
            Finish();
        }";
    private static string ReplaceMethod(string source, string signature, string replacement)
    {
        string anchor = "        " + signature;
        int start = source.IndexOf(anchor, StringComparison.Ordinal);
        Need(start >= 0 && source.IndexOf(anchor, start + anchor.Length, StringComparison.Ordinal) < 0, "Unexpected method: " + signature);
        Match close = Regex.Match(source.Substring(start), @"(?m)^        }[ \t]*$");
        Need(close.Success, "Method end not found: " + signature);
        return source.Substring(0, start) + Normalize(replacement) + source.Substring(start + close.Index + close.Length);
    }
    private static string PatchEnding(string original)
    {
        string s = Normalize(original);
        // Guard the source against unrelated versions of the UI.
        foreach (string anchor in new[] { "private RectTransform CharacterScene(string name)", "private IEnumerator PlayLog()", "private static bool LetterAdvancePressed()", "private RectTransform FullScreen(string name)", "private IEnumerator Buttons(RectTransform screen)" })
            Need(s.Contains(anchor), "EndingSequence structure changed: " + anchor);
        s = ReplaceMethod(s, "private string[] EndingLetterPages()", BuildLetters());
        s = ReplaceMethod(s, "private string CharacterResponseText(bool staying)", BuildResponses());
        s = ReplaceMethod(s, "private IEnumerator WinScreen()", LetterScreen);
        s = ReplaceMethod(s, "private IEnumerator StayInVillage()", StayScreen);
        return s;
    }
    private static string PatchTown(string source)
    {
        string s = Normalize(source);
        if (s.Contains(Quote(OldWelcome)))
            return s.Replace(Quote(OldWelcome), Quote(TownWelcome.en));
        Need(s.Contains(Quote(TownWelcome.en)), "Town welcome default text differs from reviewed source");
        return s;
    }
    private static string PatchTable(string source, bool korean)
    {
        string s = Normalize(source);
        int start = s.IndexOf(BlockStart, StringComparison.Ordinal);
        int end = s.IndexOf(BlockEnd, StringComparison.Ordinal);
        Need((start < 0 && end < 0) || (start >= 0 && end > start && s.LastIndexOf(BlockStart, StringComparison.Ordinal) == start && s.LastIndexOf(BlockEnd, StringComparison.Ordinal) == end), "Malformed narrative block");
        if (start >= 0) s = s.Remove(start, end + BlockEnd.Length - start);
        Line[] catalog = Catalog();
        var keys = new HashSet<string>(catalog.Select(x => x.en), StringComparer.Ordinal);
        // Keep the legacy keys; remove only exact duplicates for the new active keys.
        var keep = s.Split('\n').Where(l => { int tab = l.IndexOf('\t'); return tab < 0 || !keys.Contains(l.Substring(0, tab)); });
        var b = new StringBuilder(string.Join("\n", keep).TrimEnd('\n')).Append("\n\n").Append(BlockStart).Append('\n');
        foreach (Line row in catalog) b.Append(row.en).Append('\t').Append(korean ? row.ko : row.ru).Append('\n');
        return b.Append(BlockEnd).Append('\n').ToString();
    }
    private static void WriteTextPreservingEncoding(string path, string value)
    {
        byte[] bytes = File.ReadAllBytes(path);
        bool bom = bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf;
        string old = File.ReadAllText(path);
        if (Normalize(old) == value) return;
        File.WriteAllText(path, old.Contains("\r\n") ? value.Replace("\n", "\r\n") : value, new UTF8Encoding(bom));
        Need(Normalize(File.ReadAllText(path)) == value, "Write verification failed: " + path);
    }
    private static string[] Paths() => Heroes.Select(h => h.ScenePath).Concat(new[] { TownScene, Quest, Ending, TownCode, Ko, Ru }).ToArray();
    private static string Backup()
    {
        string dir = Path.Combine("Library", "AbyssNarrativeV3Backups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        foreach (string path in Paths())
        {
            string dest = Path.Combine(dir, path);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            File.Copy(path, dest, false);
        }
        return dir;
    }
    private static void InScene(string path, Action<Scene> action)
    {
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = SceneManager.GetSceneByPath(path);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            Need(scene.IsValid() && scene.isLoaded && !scene.isDirty, "Scene must be saved: " + path);
            action(scene);
        }
        finally
        {
            if (opened && scene.IsValid() && scene.isLoaded && !scene.isDirty) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }
    }
    private static T SingleComponent<T>(Scene scene) where T : Component
    {
        T[] found = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<T>(true)).ToArray();
        Need(found.Length == 1, "Expected exactly one " + typeof(T).Name + " in " + scene.path + ", found " + found.Length);
        return found[0];
    }
    private static void SaveIfChanged(Scene scene, SerializedObject so)
    {
        if (!so.ApplyModifiedPropertiesWithoutUndo()) return;
        EditorSceneManager.MarkSceneDirty(scene);
        Need(EditorSceneManager.SaveScene(scene), "Could not save " + scene.path);
    }
    private enum Mode { Preflight, Apply, Audit }
    private static void Mentor(Hero hero, Mode mode)
    {
        InScene(hero.ScenePath, scene =>
        {
            var so = new SerializedObject(SingleComponent<TutorialMentorNpc>(scene));
            var array = so.FindProperty("introLines");
            Need(array != null && array.isArray && array.arraySize > 0, "Missing mentor introLines: " + hero.id);
            if (mode == Mode.Preflight) return;
            if (mode == Mode.Apply)
            {
                array.arraySize = hero.intro.Length;
                for (int i = 0; i < hero.intro.Length; i++) array.GetArrayElementAtIndex(i).stringValue = hero.intro[i].en;
                SaveIfChanged(scene, so);
            }
            else
            {
                Need(array.arraySize == hero.intro.Length, "Mentor page count mismatch: " + hero.id);
                for (int i = 0; i < hero.intro.Length; i++) Need(array.GetArrayElementAtIndex(i).stringValue == hero.intro[i].en, "Mentor text mismatch: " + hero.id + " page " + i);
            }
        });
    }
    private static void Town(Mode mode)
    {
        InScene(TownScene, scene =>
        {
            var so = new SerializedObject(SingleComponent<TownTutorialGuide>(scene));
            var array = so.FindProperty("welcomeLines");
            Need(array != null && array.isArray, "Town welcome lines missing");
            var matches = Enumerable.Range(0, array.arraySize).Where(i => { string v = array.GetArrayElementAtIndex(i).stringValue; return v == OldWelcome || v == TownWelcome.en; }).ToArray();
            Need(matches.Length == 1, "Town welcome scene differs from reviewed version");
            var line = array.GetArrayElementAtIndex(matches[0]);
            if (mode == Mode.Apply) { line.stringValue = TownWelcome.en; SaveIfChanged(scene, so); }
            if (mode == Mode.Audit) Need(line.stringValue == TownWelcome.en, "Old town welcome line");
        });
    }
    private static void Dragon(Mode mode)
    {
        var asset = AssetDatabase.LoadAssetAtPath<QuestData>(Quest);
        Need(asset != null, "Final quest asset missing");
        var so = new SerializedObject(asset);
        var ready = so.FindProperty("readyText");
        var complete = so.FindProperty("completedText");
        Need(ready != null && complete != null, "Final quest text properties missing");
        Need(ready.stringValue == OldReady || ready.stringValue == DragonReady.en, "Unexpected final quest ready text");
        Need(complete.stringValue == OldComplete || complete.stringValue == DragonComplete.en, "Unexpected final quest complete text");
        if (mode == Mode.Apply)
        {
            ready.stringValue = DragonReady.en; complete.stringValue = DragonComplete.en;
            if (so.ApplyModifiedPropertiesWithoutUndo()) { EditorUtility.SetDirty(asset); AssetDatabase.SaveAssetIfDirty(asset); }
        }
        if (mode == Mode.Audit) Need(ready.stringValue == DragonReady.en && complete.stringValue == DragonComplete.en, "Final quest text mismatch");
    }
    private static void CheckTables(string ko, string ru)
    {
        var settings = Resources.Load<Abyss.LocalizationSettings>(Abyss.LocalizationSettings.ResourcePath);
        Need(settings != null, "LocalizationSettings not found");
        foreach (bool korean in new[] { true, false })
        {
            string path = korean ? Ko : Ru;
            string patched = korean ? ko : ru;
            TextAsset[] tables = korean ? settings.koreanTables : settings.russianTables;
            Need(tables != null && tables.Count(t => t != null && AssetDatabase.GetAssetPath(t) == path) == 1, "Story table is not registered exactly once: " + path);
            // Mirror the first-key-wins behavior and detect conflicts in other registered files.
            var expected = Catalog().ToDictionary(x => x.en, x => korean ? x.ko : x.ru, StringComparer.Ordinal);
            var found = new HashSet<string>(StringComparer.Ordinal);
            foreach (TextAsset table in tables)
            {
                if (table == null) continue;
                string assetPath = AssetDatabase.GetAssetPath(table);
                string content = assetPath == path ? patched : table.text;
                foreach (string raw in Normalize(content).Split('\n'))
                {
                    int tab = raw.IndexOf('\t'); if (tab <= 0 || raw.StartsWith("#")) continue;
                    string key = raw.Substring(0, tab);
                    if (!expected.TryGetValue(key, out string value)) continue;
                    Need(raw.Substring(tab + 1).TrimEnd('\r') == value, "Conflicting translation in " + assetPath + ": " + key);
                    found.Add(key);
                }
            }
            Need(found.Count == expected.Count, "Missing translations: " + path);
            foreach (var x in expected) Need(Normalize(patched).Split('\n').Count(l => l == x.Key + "\t" + x.Value) == 1, "Duplicate or missing key in " + path + ": " + x.Key);
        }
    }
    private static void CheckAssets(Mode mode)
    {
        foreach (Hero h in Heroes) Mentor(h, mode);
        Town(mode); Dragon(mode);
    }
    [MenuItem(Menu + "1 - Apply narrative and localization")]
    private static void Apply()
    {
        if (!Ready()) return;
        string backup = null;
        try
        {
            foreach (string path in Paths()) Need(File.Exists(path), "Missing file: " + path);
            string ending = PatchEnding(File.ReadAllText(Ending));
            string town = PatchTown(File.ReadAllText(TownCode));
            string ko = PatchTable(File.ReadAllText(Ko), true);
            string ru = PatchTable(File.ReadAllText(Ru), false);
            CheckTables(ko, ru);
            CheckAssets(Mode.Preflight);
            if (!EditorUtility.DisplayDialog("ABYSS Narrative V3", "Update four mentor dialogues, four letters and responses, town welcome and final quest texts, and KO/RU localization. The Gareth ending is a reconstructed draft. The trailer and gameplay are not changed.", "Apply", "Cancel")) return;
            backup = Backup();
            CheckAssets(Mode.Apply);
            WriteTextPreservingEncoding(Ko, ko);
            WriteTextPreservingEncoding(Ru, ru);
            WriteTextPreservingEncoding(TownCode, town);
            WriteTextPreservingEncoding(Ending, ending);
            CheckAssets(Mode.Audit);
            CheckTables(File.ReadAllText(Ko), File.ReadAllText(Ru));
            Need(Normalize(File.ReadAllText(Ending)) == ending && Normalize(File.ReadAllText(TownCode)) == town, "Source write mismatch");
            Debug.Log("=== ABYSS NARRATIVE V3 APPLIED ===\n4 mentors, 4 letters, 8 responses, 52 EN/KO/RU keys.\nTown welcome and final quest dialogue updated.\nGareth ending is a reconstructed draft.\nBackup: " + backup + "\nAfter compilation run 2 - Audit narrative and localization.");
        }
        catch (Exception e)
        {
            Debug.LogError("[Narrative V3] FAILED: " + e.Message + (backup == null ? "\nNo project files written by this tool." : "\nUpdate may be partial. Original files are in " + backup));
            Debug.LogException(e);
        }
        finally { if (backup != null) AssetDatabase.Refresh(); }
    }
    [MenuItem(Menu + "2 - Audit narrative and localization")]
    private static void Audit()
    {
        if (!Ready()) return;
        try
        {
            CheckAssets(Mode.Audit);
            string s = Normalize(File.ReadAllText(Ending));
            Need(s == PatchEnding(s), "Ending methods are not at V3");
            string town = Normalize(File.ReadAllText(TownCode));
            Need(town == PatchTown(town), "Town default not at V3");
            CheckTables(File.ReadAllText(Ko), File.ReadAllText(Ru));
            Debug.Log("=== ABYSS NARRATIVE V3 AUDIT PASS ===\nMentors: 4 / 25 dialogue pages\nLetters: 4 / 19 pages\nResponses: 8\nExact EN/KO/RU narrative keys: 52\nTown welcome and final quest: PASS\nLetter pagination, sender mapping and Stay screen: source PASS\nGareth ending: reconstructed draft\nStatic audit only. Check all endings and dialogue layouts in Play Mode.");
        }
        catch (Exception e) { Debug.LogError("[Narrative V3] AUDIT FAILED: " + e.Message); Debug.LogException(e); }
    }
}
