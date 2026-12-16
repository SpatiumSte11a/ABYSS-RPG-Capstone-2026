using UnityEngine;

// 이 유닛(몬스터)이 어떤 소리를 내는지 알려 준다. 몬스터 프리팹 루트에 붙이고 CreatureSounds를 연결한다.
// 없으면 GameSfx가 기본 소리(칼 휘두르기·살 타격·털썩 쓰러짐)를 쓴다.
public sealed class UnitSounds : MonoBehaviour
{
    [SerializeField] private CreatureSounds sounds;

    public CreatureSounds Sounds => sounds;
}
