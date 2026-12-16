using UnityEngine;
using UnityEngine.UI;

// 머리 위로 떠올랐다가 사라지는 글자. Assets/Prefabs/FloatingText.prefab의 맨 위 오브젝트에 붙어 있다.
// 데미지 숫자(UnitDamageText)와 적 발견 표시(EnemyAlertIcon)가 이 프리팹을 복사해서 쓴다.
// 글자 모양(글꼴, 크기, 그림자)은 프리팹의 Label에서 고친다.
public class FloatingText : MonoBehaviour
{
    [Tooltip("내용과 색을 바꿀 글자. 프리팹의 자식 'Label'")]
    [SerializeField] private Text label;

    [Tooltip("사라질 때까지 위로 올라가는 거리 (월드 단위, 1픽셀 = 0.03125)")]
    [SerializeField] private float riseDistance = 0.4f;

    [Tooltip("나타나서 사라질 때까지 걸리는 시간(초)")]
    [SerializeField, Min(0.1f)] private float duration = 0.8f;

    private Vector3 startPosition;
    private Color startColor;
    private float elapsed;
    private bool persistent;

    private void Awake()
    {
        // Floating world text must render above the fog, canopy and world effects.
        Canvas canvas = GetComponent<Canvas>();
        if (canvas == null) canvas = GetComponentInChildren<Canvas>(true);
        if (canvas != null && canvas.renderMode == RenderMode.WorldSpace)
        {
            SortingLayer[] layers = SortingLayer.layers;
            canvas.overrideSorting = true;
            if (layers.Length > 0) canvas.sortingLayerID = layers[layers.Length - 1].id;
            canvas.sortingOrder = 32760;
        }
        startPosition = transform.position;
        startColor = label != null ? label.color : Color.white;
    }

    public void Show(string text, Color color)
    {
        if (label != null)
        {
            label.text = text;
            label.color = color;
        }

        startColor = color;
        startPosition = transform.position;
        elapsed = 0f;
    }

    public bool IsExpired => elapsed >= duration;

    // 떠오르거나 사라지지 않고 남는 표시 (EnemyAlertIcon이 위치를 옮긴다)
    public void ShowPersistent(string text, Color color)
    {
        Show(text, color);
        persistent = true;
    }

    // 글자의 실제 높이 (월드 단위). 여러 줄이나 <size>가 들어간 글자도 포함한다
    public float WorldHeight => label != null ? label.preferredHeight * label.transform.lossyScale.y : 0f;

    // 떠오르기 전 시작 위치 기준의 위·아래 끝. 라벨은 가운데 정렬이라 위치를 중심으로 위아래가 같다
    public float StartBottom => startPosition.y - WorldHeight * 0.5f;
    public float StartTop => startPosition.y + WorldHeight * 0.5f;

    // 시작 위치와 현재 위치를 함께 위로 옮긴다. 지난 시간(떠오름·투명해짐)은 그대로 둔다
    public void ShiftUp(float distance)
    {
        startPosition += Vector3.up * distance;
        transform.position += Vector3.up * distance;
    }

    private void Update()
    {
        if (persistent)
            return;

        elapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(elapsed / duration);

        // 처음에 빠르게 올라가다가 천천히 멈춘다
        float rise = 1f - (1f - progress) * (1f - progress);
        transform.position = startPosition + Vector3.up * (riseDistance * rise);

        // 절반이 지나면 점점 투명해진다
        if (label != null)
        {
            Color color = startColor;
            color.a *= Mathf.Clamp01((1f - progress) * 2f);
            label.color = color;
        }

        if (progress >= 1f)
            Destroy(gameObject);
    }
}
