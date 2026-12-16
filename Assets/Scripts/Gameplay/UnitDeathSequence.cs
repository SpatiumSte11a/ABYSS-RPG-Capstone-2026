using UnityEngine;

// 쓰러지는 연출 한 벌: 시트에서 자른 프레임 목록과 재생 속도. 마지막 프레임이 바닥에 남는 시체 그림이다.
// 프레임은 "오른쪽을 보던 유닛이 왼쪽(등 뒤)으로 쓰러지는" 방향으로 그려 둔다. 반대쪽은 flipX로 뒤집는다.
[CreateAssetMenu(
    fileName = "NewUnitDeathSequence",
    menuName = "AbyssRPG/Unit Death Sequence"
)]
public class UnitDeathSequence : ScriptableObject
{
    [Tooltip("순서대로 재생할 프레임 (Units/Death의 시트). 마지막 프레임이 시체로 남는다")]
    [SerializeField] private Sprite[] frames;

    [Tooltip("초당 프레임 수")]
    [SerializeField, Min(1f)] private float framesPerSecond = 10f;

    public int FrameCount => frames != null ? frames.Length : 0;
    public float Duration => FrameCount / framesPerSecond;

    // 시작한 뒤 지난 시간에 맞는 프레임. 끝난 뒤에는 마지막 프레임을 준다
    public Sprite FrameAt(float time)
    {
        int index = Mathf.Min((int)(time * framesPerSecond), FrameCount - 1);
        return frames[index];
    }
}
