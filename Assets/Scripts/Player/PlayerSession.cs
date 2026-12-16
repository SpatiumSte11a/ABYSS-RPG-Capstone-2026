using System.Collections.Generic;
using UnityEngine;

// 씬을 옮겨도 이어지는 플레이어 데이터. 플레이어와 UI는 씬마다 새로 생기고(DontDestroyOnLoad 아님),
// 새 플레이어의 PlayerPersistence가 Start에서 Entry를 적용한다.
//  - Entry: 지금 씬에 들어올 때의 플레이어 상태. 게임 오버 RETRY도 이 상태로 다시 시작한다 (죽은 뒤 값은 넣지 않는다).
//  - 포탈 이동과 불러오기는 BeginTransfer/BeginLoad로 Entry를 바꾼 뒤 씬을 연다.
//  - 새 게임(StartNewGame)은 Entry, 골드, 퀘스트, 포탈 도착 지점을 비운다. 디스크 저장 슬롯은 지우지 않는다.
public static class PlayerSession
{
    public static PlayerSnapshot Entry { get; private set; }

    // 포탈·불러오기로 씬을 바꾸는 중이면 true. 새 플레이어가 데이터를 적용하면 false로 돌아간다
    public static bool IsTransferring { get; private set; }

    // 포탈: 대상 씬을 확인한 뒤에만 부른다
    public static void BeginTransfer(PlayerSnapshot snapshot)
    {
        Entry = snapshot;
        IsTransferring = snapshot != null;
    }

    // 불러오기: 파일 검사와 씬 확인이 모두 끝난 뒤에만 부른다. 이전 포탈 도착 지점 대신 저장된 시작 지점을 쓴다
    public static void BeginLoad(PlayerSnapshot loaded)
    {
        BeginTransfer(loaded);
        ScenePortal.SetPendingSpawnId(loaded != null ? loaded.EntrySpawnId : null);
    }

    // 클래스 선택에서 BEGIN ADVENTURE로 씬 전환이 실제로 시작될 때만 부른다 (BACK은 아무것도 지우지 않는다)
    public static void StartNewGame()
    {
        Entry = null;
        IsTransferring = false;
        PlayerGold.Restore(PlayerGold.StartingGold);
        QuestLog.Restore(new List<QuestState>());
        ScenePortal.ClearPendingSpawnId();
    }

    // PlayerPersistence가 새 플레이어에 데이터를 다 넣은 뒤 부른다
    public static void CompleteArrival(PlayerSnapshot entry)
    {
        Entry = entry;
        IsTransferring = false;
    }

    // Domain Reload를 꺼도 Play마다 비어 있는 상태로 시작한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlay()
    {
        Entry = null;
        IsTransferring = false;
    }
}
