using Abyss;
using UnityEngine;
using UnityEngine.SceneManagement;

// 맵마다 배경 음악을 튼다. 씬마다 BackgroundMusic 프리팹을 하나 놓는다 (처음 것 하나만 남아 씬을 옮겨도 이어진다).
//  - 어떤 씬에 어떤 음악을 틀지는 MapCatalog(GameData/MapCatalog)의 Music 칸에서 정한다.
//  - 씬이 바뀌면 이전 음악은 줄이고 새 음악은 키우며 겹쳐서 넘어간다 (크로스페이드).
//  - 다음 씬이 같은 음악이면(던전 다시 시작 등) 처음으로 돌아가지 않고 그대로 이어진다.
//  - 크기는 설정의 MUSIC VOLUME(GameSettings.MusicVolume)을 따른다. 마스터 볼륨은 AudioListener가 맡는다.
public sealed class BackgroundMusic : MonoBehaviour
{
    [SerializeField] private MapCatalog mapCatalog;
    [Tooltip("음악 기본 크기 (설정의 MUSIC VOLUME이 여기에 곱해진다)")]
    [SerializeField, Range(0f, 1f)] private float baseVolume = 0.45f;
    [Tooltip("음악이 바뀔 때 겹쳐 넘어가는 시간(초)")]
    [SerializeField, Min(0.01f)] private float crossfadeSeconds = 1.8f;

    private static BackgroundMusic current;

    // 두 개를 번갈아 쓰며 겹쳐 넘어간다
    private readonly AudioSource[] decks = new AudioSource[2];
    private readonly float[] weights = new float[2];
    private int activeDeck;

    private void Awake()
    {
        if (current != null && current != this)
        {
            Destroy(gameObject);
            return;
        }

        current = this;
        DontDestroyOnLoad(gameObject);

        for (int i = 0; i < decks.Length; i++)
        {
            decks[i] = gameObject.AddComponent<AudioSource>();
            decks[i].loop = true;
            decks[i].playOnAwake = false;
            decks[i].spatialBlend = 0f;
            decks[i].priority = 0;
            decks[i].volume = 0f;
        }
    }

    private void OnEnable()
    {
        if (current == this) SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        if (current == this) SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (current == this) current = null;
    }

    private void Start()
    {
        if (current == this) PlayFor(SceneManager.GetActiveScene().name);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) PlayFor(scene.name);
    }

    // 음악 확인용 (SoundTest 씬): 씬과 상관없이 이 음악으로 넘어간다. null이면 음악을 끈다
    public static void Preview(AudioClip clip)
    {
        if (current != null) current.Switch(clip);
    }

    private void PlayFor(string sceneName)
    {
        Switch(mapCatalog != null ? mapCatalog.GetMusic(sceneName) : null);
    }

    private void Switch(AudioClip clip)
    {

        // 같은 음악이면 처음으로 돌리지 않고 그대로 이어서 튼다
        if (clip != null && decks[activeDeck].clip == clip)
            return;

        // 다른 쪽에서 새 음악을 0부터 키운다. 지금 음악은 Update에서 서서히 줄어든다
        activeDeck = 1 - activeDeck;
        AudioSource next = decks[activeDeck];
        next.Stop();
        next.clip = clip;
        weights[activeDeck] = 0f;
        next.volume = 0f;
        if (clip != null)
            next.Play();
    }

    // 일시정지(timeScale 0) 중에도 넘어가도록 실제 시간을 쓴다
    private void Update()
    {
        float step = Time.unscaledDeltaTime / crossfadeSeconds;
        float volume = baseVolume * Mathf.Clamp01(GameSettings.MusicVolume);

        for (int i = 0; i < decks.Length; i++)
        {
            bool wanted = i == activeDeck && decks[i].clip != null;
            weights[i] = Mathf.MoveTowards(weights[i], wanted ? 1f : 0f, step);
            // 겹칠 때 소리가 푹 꺼지지 않게 사인 곡선으로 섞는다
            decks[i].volume = volume * Mathf.Sin(weights[i] * Mathf.PI * 0.5f);

            if (!wanted && weights[i] <= 0f && decks[i].isPlaying)
                decks[i].Stop();
        }
    }
}
