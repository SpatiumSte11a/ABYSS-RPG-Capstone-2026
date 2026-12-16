using UnityEngine;

// 이번 실행에서 새 게임으로 고른 클래스. 저장 기능이 아니다.
// 메인 메뉴가 BEGIN ADVENTURE를 누를 때만 정하고, 새로 생성되는 플레이어(PlayerClassSetup)가 읽는다.
// 같은 실행 안에서는 재시작·포털로 새 플레이어가 생겨도 유지되고, Play를 다시 누르면 비워진다.
public static class PlayerClassSession
{
    public static PlayerClassDefinition Selected { get; private set; }

    public static void Select(PlayerClassDefinition definition)
    {
        Selected = definition;
    }

    // Domain Reload를 꺼도 Play마다 처음 상태(선택 없음)로 시작한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlay()
    {
        Selected = null;
    }
}
