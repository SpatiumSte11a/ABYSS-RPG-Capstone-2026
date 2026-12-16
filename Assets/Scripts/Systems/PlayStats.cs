using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// 이번 플레이의 기록 (엔딩의 플레이 기록 화면이 읽는다).
//  - 플레이 시간: 메인 메뉴가 아닌 씬에서 게임 시간이 흐르는 동안 (일시정지·창으로 멈춘 시간은 빼고)
//  - 처치한 몬스터 / 보스: EnemyController가 죽을 때
//  - 쓰러진 횟수: 게임 오버 화면이 뜰 때 (RETRY해도 줄지 않는다)
//  - 번 골드: PlayerGold.Add로 들어온 골드 합계 (쓴 골드는 빼지 않는다)
//  - 완료한 퀘스트: 보상까지 받은 퀘스트 수
// 씬을 옮겨도 그대로 유지된다. 저장 파일에 남고, 저장 파일을 불러올 때만 그 값으로 바뀐다.
// 메인 메뉴로 나가면 0으로 돌아간다 (새 게임은 0부터, 이어하기는 저장 파일 값으로).
public static class PlayStats
{
    [Serializable]
    public sealed class Data
    {
        public float playSeconds;
        public int kills;
        public int bossKills;
        public int deaths;
        public int goldEarned;
        public int questsCompleted;

        public Data Clone() => (Data)MemberwiseClone();
    }

    public const string MainMenuScene = "MainMenu";

    private static Data current = new();

    public static Data Current => current;

    public static void AddKill(bool boss)
    {
        if (boss) current.bossKills++;
        else current.kills++;
    }

    public static void AddDeath() => current.deaths++;

    public static void AddGold(int amount)
    {
        if (amount > 0) current.goldEarned += amount;
    }

    public static void AddQuestCompleted() => current.questsCompleted++;

    public static Data Capture() => current.Clone();

    public static void Restore(Data data) => current = data != null ? data.Clone() : new Data();

    public static void Reset() => current = new Data();

    // "1:05:09" / "12:03"
    public static string FormatTime(float seconds)
    {
        int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
        int h = total / 3600, m = total / 60 % 60, s = total % 60;
        return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m}:{s:00}";
    }

    // Play를 누를 때마다 0부터 (Domain Reload를 꺼도 안전하게)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlay()
    {
        current = new Data();
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateClock()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        var go = new GameObject("Play Stats Clock");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        go.AddComponent<Clock>();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == MainMenuScene) Reset();
    }

    private sealed class Clock : MonoBehaviour
    {
        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            if (SceneManager.GetActiveScene().name == MainMenuScene) return;
            current.playSeconds += Time.unscaledDeltaTime;
        }
    }
}
