using System;
using UnityEngine;

// 보스를 잡은 뒤 열리는 출구(마을 포탈, 아래층 계단) 위에 "To Town", "Floor 3 Stairs" 같은 글자를 띄운다.
// 데미지 숫자와 같은 FloatingText 프리팹(Assets/Prefabs/FloatingText.prefab)을 사라지지 않게 써서 출구에 붙인다.
// 글자는 영어로 쓰고, 한국어 설정이면 UITextLocalizer가 번역한다. 출구가 없어지면 글자도 같이 없어진다.
[Serializable]
public sealed class ExitSign
{
    [Tooltip("Assets/Prefabs/FloatingText.prefab")]
    public FloatingText prefab;
    [Tooltip("글자 색")]
    public Color color = new Color(1f, 0.92f, 0.55f);
    [Tooltip("출구 칸 가운데에서 글자까지의 높이 (월드 단위, 1칸 = 1)")]
    public float height = 0.9f;

    public void Place(Transform exit, string text)
    {
        if (prefab == null || exit == null || string.IsNullOrEmpty(text)) return;
        FloatingText sign = UnityEngine.Object.Instantiate(prefab, exit.position + Vector3.up * height, Quaternion.identity, exit);
        sign.name = "ExitSign_" + text;
        sign.ShowPersistent(text, color);
    }
}
