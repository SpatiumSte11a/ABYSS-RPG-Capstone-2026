using System;
using System.Collections;
using UnityEngine;

// 곡선은 연출이다. 도착 칸이나 피해를 여기서 다시 추첨하지 않는다.
public sealed class FireballMissileView : MonoBehaviour
{
    [SerializeField, Min(.1f)] private float speed = 6;
    [SerializeField] private Vector2 launchAngleRange = new Vector2(-20, 20);

    public void Launch(Vector3 from, Vector3 to, Action landed)
    {
        StartCoroutine(Fly(from, to, landed));
    }

    // 운석은 마법진 위치가 화면 안쪽으로 조정되어도 느린 낙하 시간을 유지한다.
    public float Duration(Vector3 from, Vector3 to, float seconds = 0) =>
        Mathf.Max(.25f, seconds > 0 ? seconds : Vector3.Distance(from, to) / speed);

    public void LaunchWithDuration(Vector3 from, Vector3 to, float seconds, Action landed) =>
        StartCoroutine(FlyTimed(from, to, landed, seconds));

    private IEnumerator Fly(Vector3 from, Vector3 to, Action landed) => FlyTimed(from, to, landed, 0);

    private IEnumerator FlyTimed(Vector3 from, Vector3 to, Action landed, float seconds)
    {
        float duration = Duration(from, to, seconds);
        Vector3 direction = to - from;
        Vector3 normal = new Vector3(-direction.y, direction.x, 0).normalized;
        float angle = UnityEngine.Random.Range(launchAngleRange.x, launchAngleRange.y);
        angle = Mathf.Clamp(angle, -80, 80) * Mathf.Deg2Rad;
        Vector3 bend = normal * (direction.magnitude * Mathf.Tan(angle) / Mathf.PI);
        float elapsed = 0;
        transform.position = from;
        while (elapsed < duration)
        {
            float t = elapsed / duration;
            Vector3 next = Vector3.Lerp(from, to, t) + bend * Mathf.Sin(t * Mathf.PI);
            Vector3 tangent = to - from + bend * (Mathf.PI * Mathf.Cos(t * Mathf.PI));
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg);
            transform.position = next;
            elapsed += Time.deltaTime;
            yield return null;
        }
        transform.position = to;
        landed?.Invoke();
        Destroy(gameObject);
    }
}
