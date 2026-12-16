using UnityEngine;

// 새 게임 튜토리얼이 어디까지 진행됐는지 기억한다 (이번 실행 동안만, 저장 파일에는 넣지 않는다).
//  - 스토리 트레일러(StoryTrailer)가 새 게임을 시작할 때 Begin()으로 처음 상태로 돌린다.
//  - 프롤로그 맵(PrologueTutorial)을 나가 마을로 가면 PrologueFinished가 켜진다.
//  - 마을(TownTutorialGuide)은 이 값을 보고 퀘스트 안내·상점 안내를 한 번씩만 보여 준다.
// 저장을 불러온 게임은 Begin()을 거치지 않으므로 마을 안내가 나오지 않는다.
public static class TutorialProgress
{
    // 새 게임 튜토리얼을 진행 중인지 (트레일러에서 시작한 경우만 true)
    public static bool IsActive { get; private set; }

    // 새 게임을 시작할 때 "튜토리얼을 보시겠습니까?"에서 아니요를 골랐는지.
    // 메인 메뉴(TutorialChoiceDialog)가 정하고, 스토리 트레일러가 읽어 프롤로그 맵을 건너뛰고 마을로 보낸다.
    public static bool SkipRequested { get; private set; }

    // 프롤로그 맵을 끝내고 마을로 떠났는지
    public static bool PrologueFinished { get; private set; }

    // 마을에서 퀘스트 주인이 다가와 첫 퀘스트를 건넸는지
    public static bool TownIntroDone { get; private set; }

    // 퀘스트 보상 후 골드·상점 안내를 다 보여 줬는지
    public static bool ShopLessonDone { get; private set; }

    public static void Begin()
    {
        IsActive = true;
        PrologueFinished = false;
        TownIntroDone = false;
        ShopLessonDone = false;
        TutorialJournal.Clear(); // 새 게임: 설정 > TUTORIAL 카드도 처음부터 다시 모은다
    }

    public static void RequestSkip(bool skip) => SkipRequested = skip;

    // 튜토리얼 없이 시작: 진행 중인 튜토리얼이 없는 상태로 둔다 (마을 안내는 PrologueFinished가 꺼져 있어서 나오지 않는다)
    public static void BeginWithoutTutorials()
    {
        Begin();
        IsActive = false;
    }

    public static void MarkPrologueFinished() => PrologueFinished = true;

    public static void MarkTownIntroDone() => TownIntroDone = true;

    public static void MarkShopLessonDone()
    {
        ShopLessonDone = true;
        IsActive = false;
    }

    // Domain Reload를 꺼도 Play마다 비어 있는 상태로 시작한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlay()
    {
        IsActive = false;
        SkipRequested = false;
        PrologueFinished = false;
        TownIntroDone = false;
        ShopLessonDone = false;
    }
}
