using UnityEngine;

// 발밑 그림자. 몸이 떠오르면(UnitHop) 그림자는 바닥에 남은 채 작고 옅어진다.
// 그림자의 그리는 순서·진하기는 Shadow Prefab에서 고치고, 유닛마다 크기는 Shadow Sprite로 고른다.
// 새 유닛에는 이 컴포넌트를 붙이고 Shadow Prefab만 넣으면 된다.
public class UnitShadow : MonoBehaviour
{
    [Tooltip("높이를 읽을 UnitHop. 컴포넌트를 붙이면 같은 오브젝트의 UnitHop이 자동으로 들어간다")]
    [SerializeField] private UnitHop hop;

    [Tooltip("발밑에 띄울 그림자 프리팹 (Assets/Prefabs/UnitShadow.prefab)")]
    [SerializeField] private SpriteRenderer shadowPrefab;

    [Tooltip("이 유닛의 그림자 그림 (Units/Shadows의 Shadows_0~7). 비워 두면 프리팹의 그림을 그대로 쓴다")]
    [SerializeField] private Sprite shadowSprite;

    [Tooltip("가장 높이 떴을 때 그림자의 크기와 진하기. 0.75 = 75%")]
    [SerializeField, Range(0.3f, 1f)] private float sizeAtTop = 0.75f;

    private SpriteRenderer shadow;
    private Vector3 startScale;
    private Color startColor;

    // Start가 아니라 Awake에서 만든다.
    // EnemyController가 Start에서 자식 그림을 모아 안개 속에서 숨기는데, 그때 그림자도 포함되어야 한다.
    private void Awake()
    {
        if (shadowPrefab == null)
        {
            Debug.LogWarning($"{name}: UnitShadow의 Shadow Prefab을 연결해 주세요.", this);
            enabled = false;
            return;
        }

        shadow = Instantiate(shadowPrefab, transform);
        shadow.transform.localPosition = Vector3.zero;

        if (shadowSprite != null)
            shadow.sprite = shadowSprite;

        startScale = shadow.transform.localScale;
        startColor = shadow.color;
    }

    private void OnEnable()
    {
        if (shadow != null)
            shadow.gameObject.SetActive(true);
    }

    // 컴포넌트를 끄면 그림자도 숨긴다
    private void OnDisable()
    {
        if (shadow != null)
            shadow.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (hop == null || shadow == null)
            return;

        // 높이 뜰수록 작고 옅어진다
        float ratio = Mathf.Lerp(1f, sizeAtTop, hop.HeightRatio);

        shadow.transform.localScale = new Vector3(startScale.x * ratio, startScale.y * ratio, startScale.z);

        Color color = startColor;
        color.a *= ratio;
        shadow.color = color;
    }

    // Inspector에서 컴포넌트를 붙이는 순간 한 번 실행된다
    private void Reset()
    {
        hop = GetComponent<UnitHop>();
    }
}
