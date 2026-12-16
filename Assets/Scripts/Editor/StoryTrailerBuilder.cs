using System;
using System.IO;
using System.Linq;
using System.Text;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Rebuild the narrative pages without replacing the existing trailer scene or runtime controller.
public static class StoryTrailerBuilder
{
    private const string ArtDir = "Assets/Art/Story";
    private const string ScenePath = "Assets/Scenes/StoryTrailer.unity";
    private const string KoreanPath = "Assets/Localization/Korean/ko_story.txt";
    private const string RussianPath = "Assets/Localization/Russian/ru_story.txt";
    private const string ClassDir = "Assets/Data/PlayerClasses/";
    private const string GlowPath = "Assets/Art/MainMenu/Generated/MM_Glow.png";
    private const string BlockStart = "# ABYSS STORY TRAILER V2 BEGIN";
    private const string BlockEnd = "# ABYSS STORY TRAILER V2 END";
    private const int PixelWidth = 320;
    private const int PixelHeight = 180;

    private sealed class PageData
    {
        public readonly string image, en, ko, ru;
        public PageData(string image, string en, string ko, string ru)
        { this.image = "story_v2_" + image; this.en = en; this.ko = ko; this.ru = ru; }
    }

    private static readonly PageData[] Opening = {
        new PageData("opening_rift",
            "Several years ago, strange rifts appeared across the world. They drew in magical energy, growing slowly and without warning. No one understood their origin. People began to call them the Abysses.",
            "몇 년 전, 세계 곳곳에 기이한 균열이 나타났다. 균열은 마력을 빨아들이며 서서히 커져 갔다. 그 기원을 아는 이는 없었다. 사람들은 그것을 어비스라 부르기 시작했다.",
            "Несколько лет назад по всему миру появились загадочные разломы. Они поглощали магическую энергию и постепенно росли. Никто не понимал их происхождения. Люди назвали их Безднами."),
        new PageData("opening_fracture",
            "As the Abysses grew, they swallowed forests, mines, ruins and even stretches of desert. Monsters began to emerge, first slimes, then far more dangerous creatures. Trade routes vanished, and the world struggled to adapt.",
            "어비스가 커지면서 숲과 광산, 유적, 사막의 일부까지 삼켜 버렸다. 처음에는 슬라임이, 그 뒤에는 훨씬 위험한 괴물들이 모습을 드러냈다. 교역로가 사라지고 세계는 혼란에 빠졌다.",
            "Разрастаясь, Бездны поглощали леса, шахты, руины и даже части пустынь. Наружу стали выбираться монстры: сперва слаймы, затем куда более опасные существа. Торговые пути исчезали, а мир пытался приспособиться.")
    };
    private static readonly PageData[] Closing = {
        new PageData("closing_road",
            "Near a frontier town, one of the Abysses has become a destination for explorers. Its passages shift, and no expedition can map it for long. With a purpose of your own, you prepare to take the old road there. Your adventure begins.",
            "변경 마을 근처의 어비스에는 탐험가들이 모여들고 있다. 통로는 끊임없이 변해 오래 쓸 수 있는 지도조차 없다. 저마다의 목적을 품고, 이제 그곳으로 이어지는 옛길을 떠날 준비를 한다. 모험이 시작된다.",
            "У Бездны возле пограничного города собираются искатели приключений. Её проходы меняются, и ни одна карта не остаётся верной надолго. Со своей собственной целью ты готовишься отправиться туда по старой дороге. Твоё приключение начинается.")
    };
    private static readonly PageData[][] Stories = {
        new[] {
            new PageData("warrior_home",
                "Aldric has served in the Sandstone Garrison for years, protecting desert settlements and the caravans that connect them. Experience has taught him to stand his ground even when surrounded by enemies.",
                "알드릭은 오랫동안 사암 요새에서 복무하며 사막의 정착지와 그 사이를 오가는 대상들을 지켜 왔다. 수많은 전투를 거치며 적에게 포위되어도 물러서지 않는 법을 배웠다.",
                "Альдрик много лет служил в Песчаном гарнизоне, защищая поселения пустыни и торговые караваны. Боевой опыт научил его держать оборону, даже оказавшись в окружении."),
            new PageData("warrior_crisis",
                "After the Abysses appeared, caravans stopped arriving and supplies dwindled. The army could not risk entire companies in unstable dungeons while the remaining settlements still needed protection.",
                "어비스가 나타난 뒤 대상의 왕래가 끊기고 물자가 부족해졌다. 남은 정착지를 지켜야 하는 군대는 불안정한 던전에 부대 전체를 투입할 수 없었다.",
                "После появления Бездн караваны стали прибывать всё реже, а запасы сокращались. Армия не могла рисковать целыми отрядами в нестабильных подземельях, пока оставшиеся поселения нуждались в защите."),
            new PageData("warrior_purpose",
                "A call for volunteers reached the garrison. Aldric stepped forward, and Drillmaster Gorrak approved his mission: explore the Abyss near the frontier town, learn what lies within, and bring back resources to help his comrades.",
                "요새에 자원병을 모집한다는 명령이 내려왔다. 알드릭이 지원하자 교관 고락은 임무를 승인했다. 변경 마을 근처의 어비스를 조사하고, 그 안의 실체를 파악하며, 전우들을 도울 자원을 확보하는 것이었다.",
                "В гарнизон поступил указ о наборе добровольцев. Альдрик вызвался сам, и инструктор Горрак одобрил его поручение: исследовать Бездну у пограничного города, выяснить, что скрывается внутри, и добыть ресурсы для товарищей.")
        },
        new[] {
            new PageData("archer_home",
                "Gareth grew up in Hunter's Hollow, a woodland settlement sustained by hunting, farming and trade. Years of reading tracks and studying wildlife made him one of its most experienced trackers.",
                "가레스는 사냥과 농사, 교역으로 살아가는 숲속 정착지인 사냥꾼의 숲에서 자랐다. 오랫동안 발자국을 읽고 동물의 습성을 연구하며 뛰어난 추적자가 되었다.",
                "Гарет вырос в Охотничьей лощине — лесном поселении, живущем охотой, земледелием и торговлей. Годы изучения следов и повадок животных сделали его одним из лучших следопытов."),
            new PageData("archer_crisis",
                "When the Abysses appeared, familiar trails vanished and wild animals fled. Slimes spread from the forest into the fields, followed by unfamiliar dangers. Hunting grew perilous, and food supplies began to run low.",
                "어비스가 나타나자 익숙한 길이 사라지고 야생 동물들은 달아났다. 슬라임은 숲을 넘어 밭까지 퍼졌고 낯선 위험이 뒤따랐다. 사냥은 위험해지고 식량은 점차 부족해졌다.",
                "С появлением Бездн знакомые тропы исчезали, а дикие животные покидали лес. Слаймы добрались до полей, за ними пришли новые опасности. Охота становилась рискованной, а запасы пищи сокращались."),
            new PageData("archer_purpose",
                "News of explorers at the frontier reached Gareth. With Ranger Sylwen's guidance, he decided to learn how the new monsters behave, discover their weaknesses and gather supplies to protect his home.",
                "변경에 탐험가들이 모인다는 소식이 가레스에게 전해졌다. 레인저 실웬의 조언을 받아 그는 새로운 괴물들의 습성과 약점을 알아내고 고향을 지킬 물자를 구하기로 했다.",
                "До Гарета дошли вести об искателях приключений в пограничном городе. По совету следопыта Сильвен он решил изучить повадки и слабости новых чудовищ и добыть припасы, чтобы помочь родному поселению.")
        },
        new[] {
            new PageData("mage_home",
                "Elias studied magic from his youth at Frostspire Retreat, an old center of learning in the north. Its library preserved the discoveries of generations, and he devoted himself to understanding magical phenomena.",
                "엘리아스는 어린 시절부터 북부의 오래된 학술 중심지인 서리 첨탑에서 마법을 연구했다. 도서관에는 수많은 세대의 발견이 기록되어 있었고 그는 마법 현상을 이해하는 데 힘썼다.",
                "Элиас с юных лет изучал магию в обители Морозного Шпиля, старинном центре знаний на севере. Её библиотека хранила труды многих поколений, а он посвятил себя исследованию магических явлений."),
            new PageData("mage_crisis",
                "The Abysses changed the behavior of magic itself. Spells became unstable in affected regions, artifacts lost power, and familiar theories failed. With trade disrupted, the Retreat also struggled to fund its research.",
                "어비스는 마력의 성질까지 바꾸어 놓았다. 영향을 받은 지역에서는 주문이 불안정해지고 마법 유물이 힘을 잃었으며 기존 이론도 통하지 않았다. 교역의 단절로 연구비까지 부족해졌다.",
                "Бездны изменили поведение самой магии. В затронутых регионах заклинания стали нестабильными, артефакты теряли силу, а привычные теории не работали. Нарушение торговли затруднило и финансирование исследований."),
            new PageData("mage_purpose",
                "Archmage Hollis encouraged Elias to study an Abyss firsthand. He would collect samples, record the anomalies and seek a way to resist their spread, bringing knowledge and resources back to the Retreat.",
                "대마법사 홀리스는 엘리아스에게 어비스를 직접 조사하라고 권했다. 표본을 모으고 이상 현상을 기록하며 어비스의 확산을 막을 방법을 찾아 지식과 자원을 첨탑에 전하는 것이 그의 목표였다.",
                "Архимаг Холлис предложил Элиасу исследовать Бездну лично. Его цель — собрать образцы, описать аномалии, найти способ противостоять их распространению и помочь обители знаниями и ресурсами.")
        },
        new[] {
            new PageData("rogue_home",
                "Raven grew up near the Shadowvein Mine, home to an independent guild of treasure hunters. Under Guildmaster Vesk, he learned to navigate ruins, evade danger and recognize valuable minerals and artifacts.",
                "레이븐은 독립적인 보물 탐사 길드가 자리 잡은 그림자 광맥 근처에서 자랐다. 길드장 베스크에게 유적을 탐색하고 위험을 피하며 귀한 광물과 유물을 알아보는 법을 배웠다.",
                "Рейвен вырос возле рудника Теневой Жилы, где действовала независимая гильдия искателей сокровищ. Под руководством Веска он научился исследовать руины, обходить опасности и распознавать ценные минералы и артефакты."),
            new PageData("rogue_crisis",
                "The Abysses swallowed familiar mines and ruins. Routes vanished, expeditions failed to return, and the guild could no longer afford another venture. Yet Raven saw opportunity in places others had learned to fear.",
                "어비스는 익숙한 광산과 유적을 삼켰다. 길이 사라지고 원정대가 돌아오지 않자 길드는 새 원정을 감당할 수 없게 되었다. 그러나 레이븐은 모두가 두려워하는 곳에서 새로운 기회를 보았다.",
                "Бездны поглотили знакомые шахты и руины. Маршруты исчезали, экспедиции не возвращались, и гильдия больше не могла позволить себе новые походы. Но Рейвен увидел возможность там, где остальные видели опасность."),
            new PageData("rogue_purpose",
                "Raven chose to explore the Abyss near the frontier town on his own. Unknown ruins and rare minerals promised new discoveries, a chance to restore the guild, and the kind of adventure he had always loved.",
                "레이븐은 홀로 변경 마을 근처의 어비스를 탐사하기로 했다. 미지의 유적과 희귀 광물은 새로운 발견과 길드를 재건할 기회, 그리고 그가 늘 사랑하던 모험을 약속했다.",
                "Рейвен решил самостоятельно исследовать Бездну возле пограничного города. Неизвестные руины и редкие минералы сулили новые открытия, возможность восстановить гильдию и приключения, которые он всегда любил.")
        }
    };

    private sealed class Hero
    {
        public string id, asset, mentor;
        public SkillClass skill;
        public PrologueBiome biome;
        public PageData[] pages;
        public Hero(string id, string asset, string mentor, SkillClass skill, PrologueBiome biome, PageData[] pages)
        { this.id = id; this.asset = asset; this.mentor = mentor; this.skill = skill; this.biome = biome; this.pages = pages; }
        public Sprite Portrait()
        {
            var def = AssetDatabase.LoadAssetAtPath<PlayerClassDefinition>(ClassDir + asset + ".asset");
            if (def == null || def.previewFrames == null || def.previewFrames.Length == 0 || def.previewFrames[0] == null)
                throw new InvalidOperationException("Missing character preview: " + asset);
            return def.previewFrames[0];
        }
        public Sprite Mentor()
        {
            var sprite = ABYSS_PrologueSpriteResolver.FirstSprite(mentor);
            if (sprite == null) throw new InvalidOperationException("Missing mentor sprite: " + mentor);
            return sprite;
        }
    }
    private static Hero[] Heroes() => new[] {
        new Hero("warrior", "WarriorClass", "Assets/Art/AbyssDungeon/Units/Orcs/OrcVeteran.png", SkillClass.Warrior, PrologueBiome.Desert(), Stories[0]),
        new Hero("archer", "ArcherClass", "Assets/Art/AbyssDungeon/Units/Elves/Elf_Bow.png", SkillClass.Archer, PrologueBiome.Forest(), Stories[1]),
        new Hero("mage", "MageClass", "Assets/Art/AbyssDungeon/Units/Humans/Bishop.png", SkillClass.Mage, PrologueBiome.Ice(), Stories[2]),
        new Hero("rogue", "RogueClass", "Assets/Art/AbyssDungeon/Units/Elves/Elf_Cleric.png", SkillClass.Rogue, PrologueBiome.Mine(), Stories[3])
    };
    private static PageData[] AllPages() => Opening.Concat(Stories.SelectMany(s => s)).Concat(Closing).ToArray();

    [MenuItem("AbyssRPG/New Game Flow/Apply Story Trailer V2")]
    private static void ApplyFromMenu()
    {
        if (!Ready()) return;
        if (!EditorUtility.DisplayDialog("Story Trailer V2", "Generate 15 new PNGs, update StoryTrailer.unity and append EN/KR/RU narrative translations. The old PNGs and runtime controller are preserved.", "Apply", "Cancel")) return;
        try { Debug.Log(RenderAll()); Debug.Log(BuildScene()); Audit(); }
        catch (Exception e) { Debug.LogException(e); }
    }
    [MenuItem("AbyssRPG/New Game Flow/Render Story Art")]
    private static void RenderFromMenu()
    {
        if (!Ready()) return;
        try { Debug.Log(RenderAll()); } catch (Exception e) { Debug.LogException(e); }
    }
    [MenuItem("AbyssRPG/New Game Flow/Build Story Trailer Scene")]
    private static void BuildFromMenu()
    {
        if (!Ready()) return;
        try { Debug.Log(BuildScene()); Audit(); } catch (Exception e) { Debug.LogException(e); }
    }
    [MenuItem("AbyssRPG/New Game Flow/Audit Story Trailer V2")]
    private static void AuditFromMenu()
    {
        if (!Ready()) return;
        try { Audit(); } catch (Exception e) { Debug.LogException(e); }
    }
    private static bool Ready() => !EditorApplication.isPlayingOrWillChangePlaymode && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();

    public static string RenderAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first");
        SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty || string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))
                throw new InvalidOperationException("Save all open scenes before rendering story art");
        foreach (Hero h in Heroes()) { h.Portrait(); h.Mentor(); }
        Directory.CreateDirectory(ArtDir);
        try
        {
            RenderRift(); RenderFracture();
            foreach (Hero h in Heroes()) { RenderHome(h); RenderCrisis(h); RenderPurpose(h); }
            RenderRoad();
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
        AssetDatabase.Refresh();
        foreach (PageData p in AllPages()) ConfigureImport(PngPath(p));
        return "ABYSS STORY TRAILER V2: rendered 15 PNGs (320x180)";
    }

    private static string PngPath(PageData p) => ArtDir + "/" + p.image + ".png";
    private static void ConfigureImport(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new InvalidOperationException("Missing generated PNG: " + path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.spritePixelsPerUnit = 100;
        importer.SaveAndReimport();
    }

    private static Sprite Enemy(string name)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/" + name + ".prefab");
        var renderer = prefab != null ? prefab.GetComponentInChildren<SpriteRenderer>(true) : null;
        if (renderer == null || renderer.sprite == null) throw new InvalidOperationException("Missing enemy art: " + name);
        return renderer.sprite;
    }
    private static Sprite Chest(PrologueBiome b) => AbyssTileSheet.GetSprite(b.sheet, b.chest);
    private static Sprite Ore(int row, int col)
    {
        var item = AssetDatabase.LoadAssetAtPath<ItemData>($"Assets/GameData/Items/AssetCatalog/Ores/Ores_R{row}C{col}.asset");
        if (item == null || item.icon == null) throw new InvalidOperationException("Missing ore art");
        return item.icon;
    }
    private static Sprite Food(string name)
    {
        var item = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/GameData/Items/Food/" + name + ".asset");
        if (item == null || item.icon == null) throw new InvalidOperationException("Missing food art: " + name);
        return item.icon;
    }
    private static void BackRow(Diorama d, PrologueBiome b)
    {
        for (int x = 0; x < 10; x++)
            if (b.fillWithTall) d.Tall(x, 4, b.tall[x % b.tall.Length]);
            else d.Wall(x, 5, b.fence[x % b.fence.Length]);
        d.Wall(0, 2, b.small[0]); d.Wall(9, 2, b.small[1 % b.small.Length]);
    }
    private static void HomeBuildings(Diorama d, PrologueBiome b)
    {
        int x = 1;
        foreach (var building in b.homeBuildings)
        {
            if (x + building.width > 9) break;
            d.Building(x, 3, building); x += building.width + 1;
        }
    }
    private static void Rift(Diorama d, int x, int y)
    {
        d.Hole(x, y, 2, 2);
        d.Glow(new Vector2(x + 1, y + 1), new Color(.68f, .25f, 1f, .65f), 3.5f);
        d.Light(new Vector2(x + 1, y + 1), new Color(.6f, .35f, 1f), 3.8f, 1.4f);
    }
    private static void RenderRift()
    {
        var b = PrologueBiome.Forest(); var d = new Diorama(b, new Color(.7f, .72f, .95f), .75f);
        BackRow(d, b); Rift(d, 4, 2);
        d.Tall(1, 2, b.tall[0]); d.Tall(8, 2, b.tall[2]);
        d.Decor(3, 1, b.decor[1]); d.Decor(6, 1, b.decor[2]);
        d.Unit(Enemy("Slimes/SlimeSmall"), new Vector2(4.1f, .8f), 6);
        d.Unit(Enemy("Slimes/SlimeMedium"), new Vector2(6.3f, 1.4f), 6);
        d.Render(Opening[0]);
    }
    private static void RenderFracture()
    {
        var b = PrologueBiome.Mine(); var d = new Diorama(b, Color.white, .7f);
        var regions = new[] { PrologueBiome.Forest(), PrologueBiome.Mine(), PrologueBiome.Ice(), PrologueBiome.Desert() };
        for (int y = 0; y < 6; y++) for (int x = 0; x < 10; x++)
            {
                var q = regions[(y >= 3 ? 0 : 2) + (x >= 5 ? 1 : 0)];
                d.ForeignFloor(x, y, q, q.floor[(x + y * 3) % q.floor.Length]);
            }
        Rift(d, 4, 2);
        d.ForeignWall(1, 4, regions[0], regions[0].small[0]);
        d.ForeignWall(8, 4, regions[1], regions[1].fence[0]);
        d.ForeignWall(1, 1, regions[2], regions[2].props[0]);
        d.ForeignWall(8, 1, regions[3], regions[3].props[1]);
        d.Unit(Enemy("Goblins/Gob1"), new Vector2(2.3f, 3.1f), 7);
        d.Unit(Enemy("Skeletons/SkeletonSword"), new Vector2(7.5f, 3.1f), 7);
        d.Unit(Enemy("Slimes/SlimeSmall"), new Vector2(3.1f, .5f), 7);
        d.Unit(Enemy("Slimes/SlimeMedium"), new Vector2(6.5f, .7f), 7);
        d.Render(Opening[1]);
    }
    private static void RenderHome(Hero h)
    {
        var b = h.biome; var d = new Diorama(b, b.light, 1f); BackRow(d, b); HomeBuildings(d, b);
        if (h.id == "rogue") for (int x = 1; x < 9; x++) if (b.roadOverlay.HasValue) d.Decor(x, 1, b.roadOverlay.Value);
        d.Decor(1, 0, b.decor[0]); d.Decor(8, 0, b.decor[1 % b.decor.Length]);
        d.Unit(h.Portrait(), new Vector2(3.3f, 1.2f), 7);
        d.Unit(h.Mentor(), new Vector2(6.6f, 1.2f), 7, true);
        if (h.id == "rogue") d.Item(Ore(2, 2), new Vector2(7.8f, 1.0f), 1.2f, 9);
        d.Render(h.pages[0]);
    }
    private static void RenderCrisis(Hero h)
    {
        var b = h.biome; var d = new Diorama(b, b.light * .8f, .7f); BackRow(d, b);
        switch (h.id)
        {
            case "warrior":
                d.Building(1, 3, b.homeBuildings[0]); d.Building(7, 3, b.homeBuildings[1]);
                for (int x = 1; x < 9; x++) d.Floor(x, 1, b.road[x % b.road.Length]);
                d.Hole(5, 1, 2, 2); d.Unit(Chest(b), new Vector2(2.1f, 2.0f), 4);
                d.Unit(h.Mentor(), new Vector2(7.3f, 2.2f), 7, true); break;
            case "archer":
                d.Tall(1, 2, b.tall[1]); d.Tall(8, 2, b.tall[0]);
                for (int x = 5; x < 9; x++) d.Decor(x, 1, b.decor[x % b.decor.Length]);
                d.Unit(Enemy("Slimes/SlimeMedium"), new Vector2(6.7f, 1.4f), 7);
                d.Unit(Enemy("Slimes/SlimeSmall"), new Vector2(8.1f, 2.3f), 7); break;
            case "mage":
                d.Building(6, 3, b.nookBuilding); d.Wall(6, 2, b.props[0]);
                d.Item(Ore(4, 3), new Vector2(6.5f, 1.7f), 1.4f, 9);
                d.Item(Ore(3, 1), new Vector2(8.0f, 1.7f), 1.3f, 9);
                d.Glow(new Vector2(7, 2), new Color(.65f, .3f, 1f, .55f), 3.2f);
                d.Light(new Vector2(7, 2), new Color(.65f, .3f, 1f), 3f, 1.2f); break;
            default:
                for (int x = 1; x < 9; x++) if (b.roadOverlay.HasValue) d.Decor(x, 2, b.roadOverlay.Value);
                Rift(d, 5, 2); d.Wall(8, 3, b.fence[0]); d.Wall(7, 3, b.small[2]);
                d.Unit(Chest(b), new Vector2(7.5f, .4f), 4); break;
        }
        d.Unit(h.Portrait(), new Vector2(2.7f, .8f), 7);
        d.Render(h.pages[1]);
    }
    private static void RenderPurpose(Hero h)
    {
        var b = h.biome; var d = new Diorama(b, b.light, 1f); BackRow(d, b);
        d.Building(6, 3, b.nookBuilding);
        d.Unit(h.Portrait(), new Vector2(3.1f, 1.1f), 7);
        d.Unit(h.Mentor(), new Vector2(6.4f, 1.1f), 7, true);
        switch (h.id)
        {
            case "warrior":
                d.Unit(Chest(b), new Vector2(8.4f, .7f), 4);
                d.Item(Food("Chicken"), new Vector2(4.6f, 2.5f), 1.1f, 8);
                d.Item(Ore(1, 1), new Vector2(5.5f, 2.5f), 1.1f, 8); break;
            case "archer":
                d.Unit(Enemy("Slimes/SlimeSmall"), new Vector2(8.1f, 2.0f), 6);
                d.Item(Food("Apple"), new Vector2(4.8f, 2.5f), 1.1f, 8);
                d.Decor(2, 2, b.decor[1]); break;
            case "mage":
                d.Item(Ore(4, 2), new Vector2(4.5f, 2.5f), 1.2f, 8);
                d.Item(Ore(5, 3), new Vector2(5.6f, 2.5f), 1.2f, 8);
                d.Glow(new Vector2(5, 2.5f), new Color(.45f, .6f, 1f, .4f), 2.7f); break;
            default:
                d.Unit(Chest(b), new Vector2(8.1f, .8f), 4);
                d.Item(Ore(4, 1), new Vector2(4.5f, 2.5f), 1.2f, 8);
                d.Item(Ore(6, 3), new Vector2(5.6f, 2.5f), 1.2f, 8);
                d.Glow(new Vector2(5, 2.5f), new Color(1f, .8f, .3f, .4f), 2.7f); break;
        }
        d.Render(h.pages[2]);
    }
    private static void RenderRoad()
    {
        var b = PrologueBiome.Forest(); var d = new Diorama(b, new Color(1f, .82f, .62f), 1f); BackRow(d, b);
        for (int x = 0; x < 10; x++) d.Floor(x, 1, b.road[x % b.road.Length]);
        for (int x = 0; x < 4; x++) d.Tall(x, 3, b.tall[x % b.tall.Length]);
        d.Building(5, 3, b.homeBuildings[0]); d.Building(6, 3, b.homeBuildings[2]);
        d.Building(7, 3, b.homeBuildings[1]); d.Building(8, 3, b.homeBuildings[3]);
        d.Wall(9, 3, b.props[0]); d.Decor(2, 0, b.decor[0]); d.Decor(8, 0, b.decor[3]);
        d.Glow(new Vector2(6.5f, 3.5f), new Color(1f, .75f, .4f, .35f), 3.5f);
        d.Render(Closing[0]);
    }

    private sealed class Diorama
    {
        private readonly PrologueBiome biome;
        private readonly Tilemap floor, walls, objects, canopy;
        public Diorama(PrologueBiome biome, Color color, float intensity)
        {
            this.biome = biome;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var grid = new GameObject("Grid", typeof(Grid));
            floor = Layer(grid, "Floor", "Ground", 0); walls = Layer(grid, "Walls", "World", 0);
            objects = Layer(grid, "Objects", "World", 1); canopy = Layer(grid, "Canopy", "Foreground", 0);
            var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global; light.color = color; light.intensity = intensity;
            var rng = new System.Random(7);
            for (int y = 0; y < 6; y++) for (int x = 0; x < 10; x++) Floor(x, y, biome.floor[rng.Next(biome.floor.Length)]);
        }
        private static Tilemap Layer(GameObject parent, string name, string sorting, int order)
        {
            var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer)); go.transform.SetParent(parent.transform, false);
            var r = go.GetComponent<TilemapRenderer>(); r.sortingLayerName = sorting; r.sortingOrder = order; return go.GetComponent<Tilemap>();
        }
        private static void Set(Tilemap layer, int x, int y, PrologueBiome b, Vector2Int p)
        {
            Tile tile = AbyssTileSheet.Get(b.sheet, p);
            if (tile == null) throw new InvalidOperationException($"Missing story tile {b.sheet} at {p}");
            layer.SetTile(new Vector3Int(x, y, 0), tile);
        }
        public void Floor(int x, int y, Vector2Int p) => Set(floor, x, y, biome, p);
        public void Wall(int x, int y, Vector2Int p) => Set(walls, x, y, biome, p);
        public void Decor(int x, int y, Vector2Int p) => Set(objects, x, y, biome, p);
        public void ForeignFloor(int x, int y, PrologueBiome b, Vector2Int p) => Set(floor, x, y, b, p);
        public void ForeignWall(int x, int y, PrologueBiome b, Vector2Int p) => Set(walls, x, y, b, p);
        public void Hole(int x0, int y0, int w, int h)
        {
            for (int x = x0; x < x0 + w; x++) for (int y = y0; y < y0 + h; y++)
                { var p = new Vector3Int(x, y, 0); floor.SetTile(p, null); walls.SetTile(p, null); objects.SetTile(p, null); canopy.SetTile(p, null); }
        }
        public void Tall(int x, int y, PrologueBiome.Tall t) { Wall(x, y, t.bottom); Set(canopy, x, y + 1, biome, t.top); }
        public void Building(int x, int y, PrologueBiome.Building b)
        {
            for (int i = 0; i < b.width; i++) { Wall(x + i, y, new Vector2Int(b.x + 32 * i, b.topY + 32)); Set(canopy, x + i, y + 1, biome, new Vector2Int(b.x + 32 * i, b.topY)); }
        }
        private static SpriteRenderer SpriteObject(Sprite sprite, int order, string layer)
        {
            if (sprite == null) throw new InvalidOperationException("Missing story sprite");
            var r = new GameObject(sprite.name).AddComponent<SpriteRenderer>(); r.sprite = sprite; r.sortingLayerName = layer; r.sortingOrder = order; return r;
        }
        public void Unit(Sprite sprite, Vector2 foot, int order, bool flip = false)
        {
            var r = SpriteObject(sprite, order, "World"); r.flipX = flip; Bounds b = sprite.bounds;
            r.transform.position = new Vector3(foot.x - b.center.x, foot.y - b.min.y, 0);
        }
        public void Item(Sprite sprite, Vector2 center, float scale, int order)
        {
            var r = SpriteObject(sprite, order, "Foreground"); r.transform.localScale = Vector3.one * scale;
            r.transform.position = (Vector3)center - sprite.bounds.center * scale;
        }
        public void Glow(Vector2 center, Color color, float size)
        {
            var sprite = AssetDatabase.LoadAllAssetsAtPath(GlowPath).OfType<Sprite>().FirstOrDefault();
            if (sprite == null) return;
            var r = SpriteObject(sprite, 2, "World"); r.color = color; r.transform.localScale = Vector3.one * (size / sprite.bounds.size.x); r.transform.position = center;
        }
        public void Light(Vector2 center, Color color, float radius, float intensity)
        {
            var l = new GameObject("Point Light 2D").AddComponent<Light2D>(); l.lightType = Light2D.LightType.Point; l.color = color; l.intensity = intensity;
            l.pointLightOuterRadius = radius; l.pointLightInnerRadius = radius * .2f; l.transform.position = center;
        }
        public void Render(PageData p)
        {
            var camera = new GameObject("Story Camera").AddComponent<Camera>(); camera.orthographic = true;
            camera.aspect = (float)PixelWidth / PixelHeight; camera.orthographicSize = PixelHeight / 32f / 2f; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.04f, .03f, .07f); camera.transform.position = new Vector3(PixelWidth / 32f / 2f, PixelHeight / 32f / 2f, -10);
            var target = new RenderTexture(PixelWidth, PixelHeight, 24) { filterMode = FilterMode.Point };
            var image = new Texture2D(PixelWidth, PixelHeight, TextureFormat.RGBA32, false);
            var old = RenderTexture.active;
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, PixelWidth, PixelHeight), 0, 0); image.Apply();
                File.WriteAllBytes(PngPath(p), image.EncodeToPNG());
            }
            finally { RenderTexture.active = old; camera.targetTexture = null; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(image); }
        }
    }

    private static string TranslationContent(string path, bool korean)
    {
        string original = File.ReadAllText(path);
        int start = original.IndexOf(BlockStart, StringComparison.Ordinal), end = original.IndexOf(BlockEnd, StringComparison.Ordinal);
        if ((start < 0) != (end < 0) || (start >= 0 && end < start)) throw new InvalidOperationException("Invalid V2 translation block in " + path);
        if (start >= 0) original = original.Remove(start, end + BlockEnd.Length - start);
        var sb = new StringBuilder(original.TrimEnd('\r', '\n')).Append("\n\n").AppendLine(BlockStart);
        foreach (PageData p in AllPages()) sb.Append(p.en).Append('\t').AppendLine(korean ? p.ko : p.ru);
        return sb.AppendLine(BlockEnd).ToString();
    }
    private static Sprite LoadPageSprite(PageData p)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PngPath(p));
        if (sprite == null) throw new InvalidOperationException("Run Render Story Art first: " + PngPath(p));
        return sprite;
    }
    private static void SetPages(SerializedProperty array, PageData[] pages)
    {
        array.arraySize = pages.Length;
        for (int i = 0; i < pages.Length; i++)
        {
            var p = array.GetArrayElementAtIndex(i); p.FindPropertyRelative("image").objectReferenceValue = LoadPageSprite(pages[i]);
            p.FindPropertyRelative("text").stringValue = pages[i].en;
        }
    }
    private static Scene OpenTrailer(out bool opened)
    {
        var scene = SceneManager.GetSceneByPath(ScenePath); opened = !scene.IsValid() || !scene.isLoaded;
        return opened ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive) : scene;
    }
    private static StoryTrailer Controller(Scene scene)
    {
        var found = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<StoryTrailer>(true)).ToArray();
        if (found.Length != 1) throw new InvalidOperationException("Expected exactly one existing StoryTrailer controller");
        return found[0];
    }
    private static SerializedProperty FindHero(SerializedProperty stories, Hero h)
    {
        for (int i = 0; i < stories.arraySize; i++)
        {
            var p = stories.GetArrayElementAtIndex(i);
            if (p.FindPropertyRelative("classId").intValue == (int)h.skill) return p;
        }
        throw new InvalidOperationException("Missing character story: " + h.id);
    }
    public static string BuildScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first");
        foreach (var p in AllPages()) LoadPageSprite(p);
        string ko = TranslationContent(KoreanPath, true), ru = TranslationContent(RussianPath, false);
        Scene scene = OpenTrailer(out bool opened);
        try
        {
            if (scene.isDirty) throw new InvalidOperationException("Save StoryTrailer before updating");
            var controller = Controller(scene); var so = new SerializedObject(controller);
            var stories = so.FindProperty("classStories");
            if (stories.arraySize != 4) throw new InvalidOperationException("Expected 4 existing character stories");
            foreach (var h in Heroes()) FindHero(stories, h);
            SetPages(so.FindProperty("openingPages"), Opening);
            foreach (var h in Heroes()) SetPages(FindHero(stories, h).FindPropertyRelative("pages"), h.pages);
            SetPages(so.FindProperty("closingPages"), Closing);
            so.ApplyModifiedPropertiesWithoutUndo();
            // The original runtime sets the fade alpha to 1 at Start; expose the UI in Edit Mode.
            var fade = so.FindProperty("fadeOverlay").objectReferenceValue as CanvasGroup;
            if (fade != null) { fade.alpha = 0; EditorUtility.SetDirty(fade); }
            // Keep the existing font size and stable typewriter layout.
            var story = so.FindProperty("storyText").objectReferenceValue as Text;
            if (story != null) { story.resizeTextForBestFit = false; story.verticalOverflow = VerticalWrapMode.Overflow; EditorUtility.SetDirty(story); }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + ScenePath);
            File.WriteAllText(KoreanPath, ko, new UTF8Encoding(false)); File.WriteAllText(RussianPath, ru, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(KoreanPath); AssetDatabase.ImportAsset(RussianPath);
            return "ABYSS STORY TRAILER V2: updated scene and 15 exact translation keys in each language";
        }
        finally { if (opened && scene.IsValid() && scene.isLoaded && !scene.isDirty) EditorSceneManager.CloseScene(scene, true); }
    }
    private static void CheckPages(SerializedProperty array, PageData[] expected)
    {
        if (array.arraySize != expected.Length) throw new InvalidOperationException("Page count mismatch");
        for (int i = 0; i < expected.Length; i++)
        {
            var p = array.GetArrayElementAtIndex(i);
            if (p.FindPropertyRelative("text").stringValue != expected[i].en || p.FindPropertyRelative("image").objectReferenceValue != LoadPageSprite(expected[i]))
                throw new InvalidOperationException("Page mismatch: " + expected[i].image);
        }
    }
    public static void Audit()
    {
        var all = AllPages();
        if (all.Length != 15 || all.Select(p => p.en).Distinct().Count() != 15 || all.Select(p => p.image).Distinct().Count() != 15) throw new InvalidOperationException("Invalid narrative catalog");
        var ko = File.ReadAllLines(KoreanPath); var ru = File.ReadAllLines(RussianPath);
        foreach (var p in all)
        {
            if (p.en.Contains("{class}") || ko.Count(s => s == p.en + "\t" + p.ko) != 1 || ru.Count(s => s == p.en + "\t" + p.ru) != 1) throw new InvalidOperationException("Localization mismatch: " + p.image);
            var s = LoadPageSprite(p); if (s.texture.width != PixelWidth || s.texture.height != PixelHeight) throw new InvalidOperationException("PNG size mismatch: " + p.image);
        }
        Scene scene = OpenTrailer(out bool opened);
        try
        {
            var so = new SerializedObject(Controller(scene)); CheckPages(so.FindProperty("openingPages"), Opening); CheckPages(so.FindProperty("closingPages"), Closing);
            var stories = so.FindProperty("classStories"); if (stories.arraySize != 4) throw new InvalidOperationException("Character count mismatch");
            foreach (var h in Heroes()) { var s = FindHero(stories, h); CheckPages(s.FindPropertyRelative("pages"), h.pages); if (string.IsNullOrEmpty(s.FindPropertyRelative("prologueScene").stringValue)) throw new InvalidOperationException("Missing prologue: " + h.id); }
            Debug.Log("=== ABYSS STORY TRAILER V2 PASS ===\nUnique pages: 15\nPages per hero: 6\nEN/KR/RU: 15 exact keys each\nPNG sprites: 15 (320x180)\nExisting prologue and runtime references preserved\nStatic editor audit only. Verify images, readability and transitions in Play Mode.");
        }
        finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
    }
}
