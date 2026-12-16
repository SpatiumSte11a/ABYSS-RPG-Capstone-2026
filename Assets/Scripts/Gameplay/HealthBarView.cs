using UnityEngine;

// 체력바 프리팹(Assets/Prefabs/UnitHealthBar.prefab)의 맨 위 오브젝트에 붙는다. 체력바의 생김새만 맡는다.
// 프리팹에 보이는 Fill의 가로 길이가 체력 100%이고, 체력이 줄면 Fill의 가로 길이만 줄인다.
// 어떤 유닛의 체력을 보여줄지는 유닛에 붙은 UnitHealthBar가 정한다.
public class HealthBarView : MonoBehaviour
{
    [Tooltip("체력만큼 줄어드는 그림. Draw Mode는 Sliced, 스프라이트 기준점은 왼쪽 가운데")]
    [SerializeField] private SpriteRenderer fill;

    [Tooltip("체력바 위의 화상·동결 표시 (자식 'Status'). 비워 두면 표시하지 않는다")]
    [SerializeField] private UnitStatusView status;

    public UnitStatusView Status => status;

    private float fullWidth;

    private void Awake()
    {
        if (fill != null)
            fullWidth = fill.size.x;
    }

    public void SetHealth(int current, int max)
    {
        if (fill == null || fill.sprite == null)
            return;

        float ratio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;

        // 픽셀 단위로 맞춰서 픽셀아트가 번지지 않게 한다. 체력이 조금이라도 남아 있으면 최소 1픽셀은 보인다
        float pixel = 1f / fill.sprite.pixelsPerUnit;
        float width = Mathf.Round(fullWidth * ratio / pixel) * pixel;

        if (current > 0)
            width = Mathf.Max(width, pixel);

        fill.size = new Vector2(width, fill.size.y);
    }
}
