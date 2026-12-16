using UnityEngine;

// 머리 위 표식을 위아래로 살짝 흔든다
public sealed class SkillFlourishBob : MonoBehaviour
{
    private Vector3 rest;
    private void Awake() => rest = transform.localPosition;
    private void Update() => transform.localPosition = rest + Vector3.up * (Mathf.Sin(Time.time * 4f) * 0.05f);
}
