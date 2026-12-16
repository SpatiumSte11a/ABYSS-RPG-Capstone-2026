using System;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;

// 게임에 있는 모든 튜토리얼 안내 카드 목록 (Data/Tutorial/TutorialCatalog 에셋 하나).
// 새 게임에서 "튜토리얼을 보지 않기"를 고르면 StoryTrailer가 RecordAll로 이 카드들을 TutorialJournal에 한꺼번에 넣는다.
// 그러면 ESC > SETTINGS > TUTORIAL에서 모든 안내를 읽을 수 있고, 한 번만 나오는 던전 안내도 이미 본 것으로 처리된다.
// 내용은 각 씬의 튜토리얼 컴포넌트 문구에서 만든다: 메뉴 AbyssRPG > Tutorial > Rebuild Tutorial Catalog.
// (씬의 안내 문구를 고친 뒤에는 이 메뉴를 다시 실행한다)
[CreateAssetMenu(fileName = "TutorialCatalog", menuName = "AbyssRPG/Tutorial Catalog")]
public sealed class TutorialCatalog : ScriptableObject
{
    [Serializable]
    public class ClassCards
    {
        public SkillClass classId;
        public List<TutorialJournal.Card> cards = new List<TutorialJournal.Card>();
    }

    [Tooltip("직업별 프롤로그 맵(PrologueTutorial)의 단계 안내")]
    [SerializeField] private List<ClassCards> prologueCards = new List<ClassCards>();
    [Tooltip("모든 직업에 공통인 안내: 마을(TownTutorialGuide), 던전 1층 함정·박스")]
    [SerializeField] private List<TutorialJournal.Card> commonCards = new List<TutorialJournal.Card>();

    public int CardCount(SkillClass classId)
    {
        ClassCards prologue = prologueCards.Find(c => c.classId == classId);
        return (prologue != null ? prologue.cards.Count : 0) + commonCards.Count;
    }

    // 고른 직업의 프롤로그 안내, 그다음 공통 안내 순서로 기록한다 (실제로 보게 되는 순서와 같다)
    public void RecordAll(SkillClass classId)
    {
        ClassCards prologue = prologueCards.Find(c => c.classId == classId);
        if (prologue != null)
            foreach (TutorialJournal.Card card in prologue.cards)
                TutorialJournal.Record(card.step, card.title, card.body);
        foreach (TutorialJournal.Card card in commonCards)
            TutorialJournal.Record(card.step, card.title, card.body);
    }

#if UNITY_EDITOR
    // 에디터 메뉴(TutorialCatalogBuilder)만 쓴다
    public void Replace(List<ClassCards> prologue, List<TutorialJournal.Card> common)
    {
        prologueCards = prologue;
        commonCards = common;
    }
#endif
}
