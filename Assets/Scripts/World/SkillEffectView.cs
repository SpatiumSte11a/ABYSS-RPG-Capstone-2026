using System.Collections;
using UnityEngine;

// 기존 픽셀 애니메이션을 월드에서 재생한다. 피해나 턴은 처리하지 않는다.
public sealed class SkillEffectView : MonoBehaviour
{
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private Sprite[] frames;
    [SerializeField, Min(1)] private float framesPerSecond = 18;
    [SerializeField] private bool projectile;
    [SerializeField] private bool directedProjectile;
    [SerializeField, Min(.1f)] private float flightSpeed = 7f;
    [Tooltip("목표 중심보다 먼저 사라지는 거리(월드 단위). 1칸이 1유닛이면 0.2는 0.2칸.")]
    [SerializeField, Min(0)] private float stopDistance;

    [SerializeField] private SkillEffectView arrivalEffect;
    [SerializeField] private Color arrivalTint = new Color(.55f, .8f, 1f);
    [Tooltip("켜면 프레임 애니메이션을 from→to 방향으로 돌린다(무기 휘두르기). 원본 그림이 오른쪽을 향해야 한다")]
    [SerializeField] private bool alignToDirection;
    [Tooltip("프레임 수가 많아도 경과 시간으로 재생해 전체 연출 시간을 유지한다. 기존 이펙트는 꺼 둔다.")]
    [SerializeField] private bool useElapsedTime;
    [SerializeField] private bool embedBladeInGround;
    private Sprite embeddedFrame;
    private Sprite embeddedSource;

    private Sprite GroundedFrame(Sprite source, int index)
    {
        if (!embedBladeInGround || index < 4 || source == null) return source;
        if (embeddedSource == source) return embeddedFrame;
        if (embeddedFrame != null) Destroy(embeddedFrame);
        // Trim only the narrow blade below the ground contact, leaving the wide dust burst intact.
        embeddedFrame = Instantiate(source);
        embeddedSource = source;
        Vector2[] original = source.vertices;
        ushort[] triangles = source.triangles;
        var vertices = new System.Collections.Generic.List<Vector2>();
        var indices = new System.Collections.Generic.List<ushort>();
        for (int t = 0; t < triangles.Length; t += 3)
        {
            var triangle = new System.Collections.Generic.List<Vector2> {
                original[triangles[t]], original[triangles[t + 1]], original[triangles[t + 2]] };
            // Keep everything above ground and the dust to either side below ground.
            const float buriedBladeHeight = .35f;
            AppendPolygon(ClipPolygon(triangle, Vector2.up, buriedBladeHeight), vertices, indices);
            var lower = ClipPolygon(triangle, Vector2.down, -buriedBladeHeight);
            AppendPolygon(ClipPolygon(lower, Vector2.left, .22f), vertices, indices);
            AppendPolygon(ClipPolygon(lower, Vector2.right, .22f), vertices, indices);
        }
        embeddedFrame.OverrideGeometry(vertices.ToArray(), indices.ToArray());
        return embeddedFrame;
    }

    private void OnDestroy()
    {
        if (embeddedFrame != null) Destroy(embeddedFrame);
    }

    private static System.Collections.Generic.List<Vector2> ClipPolygon(
        System.Collections.Generic.List<Vector2> polygon, Vector2 normal, float distance)
    {
        var result = new System.Collections.Generic.List<Vector2>();
        if (polygon.Count == 0) return result;
        Vector2 previous = polygon[polygon.Count - 1];
        float previousDistance = Vector2.Dot(previous, normal) - distance;
        foreach (Vector2 current in polygon)
        {
            float currentDistance = Vector2.Dot(current, normal) - distance;
            if ((currentDistance >= 0) != (previousDistance >= 0))
                result.Add(Vector2.Lerp(previous, current, previousDistance / (previousDistance - currentDistance)));
            if (currentDistance >= 0) result.Add(current);
            previous = current;
            previousDistance = currentDistance;
        }
        return result;
    }

    private static void AppendPolygon(System.Collections.Generic.List<Vector2> polygon,
        System.Collections.Generic.List<Vector2> vertices, System.Collections.Generic.List<ushort> indices)
    {
        if (polygon.Count < 3) return;
        int start = vertices.Count;
        vertices.AddRange(polygon);
        for (int i = 1; i < polygon.Count - 1; i++)
        {
            indices.Add((ushort)start);
            indices.Add((ushort)(start + i));
            indices.Add((ushort)(start + i + 1));
        }
    }

    [SerializeField] private bool keepOverheadArc;
    public bool KeepsOverheadArc => keepOverheadArc;
    [SerializeField] private Sprite[] swingRight;
    [SerializeField] private Sprite[] swingLeft;
    [SerializeField] private Sprite[] swingUp;
    [SerializeField] private Sprite[] swingDown;
    private Sprite[] selectedSwingFrames;
    public bool HasDirectionalSwing => swingRight != null && swingRight.Length > 0 &&
        swingLeft != null && swingLeft.Length == swingRight.Length &&
        swingUp != null && swingUp.Length == swingRight.Length &&
        swingDown != null && swingDown.Length == swingRight.Length;
    public Sprite SwingFrame(int index) => (selectedSwingFrames ?? frames)[index];


    // Left-facing overhead swings mirror horizontally instead of turning upside down.
    public void OrientSwing(Vector3 facing)
    {
        if (HasDirectionalSwing)
        {
            // These are independently painted camera projections; never rotate or mirror them.
            selectedSwingFrames = Mathf.Abs(facing.y) > Mathf.Abs(facing.x)
                ? (facing.y > 0 ? swingUp : swingDown) : (facing.x < 0 ? swingLeft : swingRight);
            transform.rotation = Quaternion.identity;
            visual.flipX = false;
            visual.flipY = false;
            return;
        }
        if (!alignToDirection || facing.sqrMagnitude < .0001f) return;
        if (keepOverheadArc)
        {
            bool left = facing.x < 0;
            float angle = Mathf.Atan2(facing.y, Mathf.Abs(facing.x)) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0, 0, left ? -angle : angle);
            visual.flipX = left;
            visual.flipY = false;
        }
        else transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg);
    }

    public void Play(Vector3 from, Vector3 to, Color tint)
    {
        visual.color = tint;
        StartCoroutine(Animate(from, to));
    }

    // 연출이 끝나는 데 걸리는 시간. 무기 스킬은 이 시간만큼 직접 기다리므로 효과가 먼저 파괴되어도 멈추지 않는다.
    public float Duration(Vector3 from, Vector3 to)
    {
        if (directedProjectile)
            return Mathf.Max(0, Vector3.Distance(from, to) - stopDistance) / flightSpeed;
        return frames.Length / framesPerSecond;
    }

    // 날아간 시간(초)에 보여줄 프레임 번호. 끝 프레임 다음에는 처음으로 돌아간다
    public int FlightFrame(float elapsed) =>
        frames.Length == 0 ? 0 : Mathf.FloorToInt(Mathf.Max(0, elapsed) * framesPerSecond) % frames.Length;

    // 기본공격은 발사체가 도착한 뒤 기존 피해 판정을 이어서 실행한다.
    public IEnumerator PlayAndWait(Vector3 from, Vector3 to, Color tint)
    {
        visual.color = tint;
        yield return Animate(from, to);
    }

    private IEnumerator Animate(Vector3 from, Vector3 to)
    {
        if (directedProjectile)
        {
            if (frames.Length == 0) { Destroy(gameObject); yield break; }
            visual.sprite = frames[0];
            Vector3 direction = to - from;
            Vector3 end = to - direction.normalized * Mathf.Min(stopDistance, direction.magnitude);
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            transform.position = from;
            // 날아가는 동안 프레임을 framesPerSecond로 반복한다. 프레임이 한 장이면 예전과 같다. 도착 시간은 거리/속도 그대로
            float flying = 0;
            while (transform.position != end)
            {
                transform.position = Vector3.MoveTowards(transform.position, end, flightSpeed * Time.deltaTime);
                if (transform.position == end) break;
                yield return null;
                flying += Time.deltaTime;
                if (frames.Length > 1 && visual != null) visual.sprite = frames[FlightFrame(flying)];
            }
            if (arrivalEffect != null)
                Instantiate(arrivalEffect, to, Quaternion.identity).Play(to, to, arrivalTint);
            Destroy(gameObject);
            yield break;
        }
        Vector3 facing = to - from;
        OrientSwing(facing);
        Sprite[] swingFrames = selectedSwingFrames ?? frames;
        if (useElapsedTime && swingFrames.Length > 0)
        {
            float elapsed = 0;
            float duration = Duration(from, to);
            while (elapsed < duration)
            {
                if (visual == null) break;
                int frame = Mathf.Min(swingFrames.Length - 1, Mathf.FloorToInt(elapsed * framesPerSecond));
                visual.sprite = GroundedFrame(swingFrames[frame], frame);
                float travel = Mathf.Clamp01(frame / Mathf.Max(1f, swingFrames.Length * .4f));
                transform.position = projectile ? Vector3.Lerp(from, to, travel) : to;
                yield return null;
                elapsed += Time.deltaTime;
            }
            Destroy(gameObject);
            yield break;
        }
        for (int i = 0; i < swingFrames.Length; i++)
        {
            if (visual == null) break;
            visual.sprite = GroundedFrame(swingFrames[i], i);
            float travel = Mathf.Clamp01(i / Mathf.Max(1f, swingFrames.Length * .4f));
            transform.position = projectile ? Vector3.Lerp(from, to, travel) : to;
            yield return new WaitForSeconds(1f / framesPerSecond);
        }
              Destroy(gameObject);
    }
}
