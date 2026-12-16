using UnityEngine.InputSystem;

// Ctrl 수동 공격: Ctrl을 누르고 있는 동안에는 적이 없는 칸에도 공격할 수 있다.
//  - 일반 공격(오른쪽 클릭): 사거리 안의 바닥 칸이면 헛치기로 공격하고 턴을 쓴다
//  - 단일 대상 무기 스킬: 사거리·사선 안의 바닥 칸이면 고를 수 있다 (MP·재사용 대기는 평소처럼 쓴다)
// 연쇄형(Chain) 스킬과 적에게 다가가는 이동 스킬은 대상 적이 있어야 하므로 그대로 둔다.
// 바닥 지정형 스킬·마법은 원래 빈 칸에도 쓸 수 있다.
public static class ManualAttack
{
    public static bool IsHeld =>
        Keyboard.current != null &&
        (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed);
}
