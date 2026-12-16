using UnityEngine;

// 플레이어가 레벨 업하면 LevelUpEffect를 튼다.
// 플레이어는 씬마다 EntitySpawner가 프리팹으로 새로 만들기 때문에 씬에 미리 연결할 수 없다.
// 그래서 게임 시작 때 이 감시 오브젝트를 하나 만들고(씬을 옮겨도 유지),
// 아직 연결된 플레이어가 없을 때만 0.5초마다 찾는다. 찾은 뒤에는 검색하지 않는다 (GameSfx와 같은 방식).
public sealed class LevelUpEffectWatcher : MonoBehaviour
{
    private const float SearchInterval = 0.5f;

    private PlayerProgression bound;
    private float nextSearch;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        var watcher = new GameObject("LevelUpEffect Watcher");
        DontDestroyOnLoad(watcher);
        watcher.AddComponent<LevelUpEffectWatcher>();
    }

    private void Update()
    {
        if (bound != null || Time.unscaledTime < nextSearch)
            return;

        nextSearch = Time.unscaledTime + SearchInterval;

        PlayerController player = FindAnyObjectByType<PlayerController>();
        if (player == null || !player.TryGetComponent(out PlayerProgression progression))
            return;

        bound = progression;
        bound.LevelChanged += OnLevelChanged;
    }

    private void OnLevelChanged(int level)
    {
        if (bound != null)
            LevelUpEffect.Play(bound.transform);
    }

    private void OnDestroy()
    {
        if (bound != null)
            bound.LevelChanged -= OnLevelChanged;
    }
}
