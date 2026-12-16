using System;
using System.Collections.Generic;
using UnityEngine;

// 지금까지 화면 위 안내창(TutorialHint)에 나온 튜토리얼을 순서대로 기억한다.
// ESC > SETTINGS > TUTORIAL 카드 창(TutorialCardViewer)이 이 목록을 보여 준다.
//  - TutorialHint.Show가 안내를 띄울 때마다 Record로 적는다.
//  - 같은 제목이 다시 오면 새 카드를 만들지 않고 설명만 최신 내용으로 바꾼다 (골드 숫자 등).
//  - 게임을 껐다 켜도 남도록 PlayerPrefs에 저장한다. 새 게임을 시작하면(TutorialProgress.Begin) 비운다.
// 글은 영어 그대로 저장한다. 한국어 설정이면 화면에 그릴 때 UITextLocalizer가 번역한다.
public static class TutorialJournal
{
    [Serializable]
    public class Card
    {
        public string step;
        public string title;
        public string body;
    }

    [Serializable]
    private class SaveData
    {
        public List<Card> cards = new();
    }

    private const string PrefsKey = "AbyssRPG.TutorialJournal";

    private static SaveData data;

    public static IReadOnlyList<Card> Cards => Data.cards;

    private static SaveData Data
    {
        get
        {
            if (data == null) Load();
            return data;
        }
    }

    // 이 제목의 안내를 이미 본 적이 있는지 (한 번만 나오는 튜토리얼이 확인한다)
    public static bool Contains(string title)
    {
        return !string.IsNullOrEmpty(title) && Data.cards.Exists(c => c.title == title);
    }

    public static void Record(string step, string title, string body)
    {
        if (string.IsNullOrEmpty(title)) return;

        Card card = Data.cards.Find(c => c.title == title);
        if (card == null)
        {
            card = new Card { title = title };
            Data.cards.Add(card);
        }
        else if (card.step == step && card.body == body)
        {
            return;
        }

        card.step = step;
        card.body = body;
        Save();
    }

    public static void Clear()
    {
        Data.cards.Clear();
        Save();
    }

    private static void Load()
    {
        data = null;
        string json = PlayerPrefs.GetString(PrefsKey, string.Empty);
        if (!string.IsNullOrEmpty(json))
        {
            try { data = JsonUtility.FromJson<SaveData>(json); }
            catch (ArgumentException) { Debug.LogWarning("Tutorial journal data was unreadable and has been reset."); }
        }
        data ??= new SaveData();
        data.cards ??= new List<Card>();
    }

    private static void Save()
    {
        PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(Data));
        PlayerPrefs.Save();
    }

    // Domain Reload를 꺼도 Play마다 PlayerPrefs에서 다시 읽는다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlay() => data = null;
}
