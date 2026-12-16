using System.Collections;
using System.Collections.Generic;
using Abyss;
using Abyss.UI;
using UnityEngine;

// Showcase-only welcome. Reuses the existing developer NPC and input lock.
[DisallowMultipleComponent]
[DefaultExecutionOrder(10001)]
public sealed class ShowcaseWelcomeGuide : MonoBehaviour
{
    [SerializeField] private ShowcaseLayout layout;
    [SerializeField] private DevJesterNpc jester;
    [SerializeField] private DialogueBox dialogue;
    [SerializeField, Min(0f)] private float arrivalDelay = 0.45f;
    [SerializeField, Min(1f)] private float walkCellsPerSecond = 1f;
    [Tooltip("Hop height for a developer NPC with the sprite on its root (same as Town quest giver).")]
    [SerializeField, Min(0f)] private float rootHopHeight = 0.15f;
    private static readonly Vector3Int[] Directions = { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right };
    private static readonly string[] English =
    {
        "Welcome to ABYSS RPG! I'm one of the developers. Try our game's mechanics in this demo!",
        "Everything in the shops costs 1 Gold. Try different gear and skills. Press F9 to rebuild a procedural dungeon.",
        "The village chief is in the upper left. Accept his quests before entering a dungeon. The merchant is in the upper right.",
        "The blacksmith is on the left. The dungeon portal is at the bottom of the camp. Choose a location there.",
        "Need help with the controls? Press ESC and look at the list on the left.",
        "Press M to view the dungeon map. Press J outside combat to check your quests.",
        "The demo does not save to disk. Your build stays with you between dungeons. If you fall in battle, you return here.",
        "Leaving the demo ends your run.",
        "If you find a bug, please tell us. If it looks impressive, we might call it a feature. Just kidding! Enjoy the dungeon!"
    };
    private static readonly string[] Korean =
    {
        "ABYSS RPG에 오신 것을 환영합니다! 저는 개발팀의 일원입니다. 데모에서 다양한 시스템을 체험해 보세요!",
        "상점의 모든 상품은 1골드입니다. 장비와 스킬을 자유롭게 써 보세요. F9로 랜덤 던전을 다시 생성할 수 있어요.",
        "왼쪽 위에 촌장이 있어요. 던전에 가기 전에 퀘스트를 받으세요. 오른쪽 위에는 상인이 있습니다.",
        "대장장이는 왼쪽에, 던전 포탈은 마을 아래쪽에 있어요. 포탈에서 원하는 지역을 선택하세요.",
        "조작법이 궁금하다면 ESC를 누르세요. 메뉴 왼쪽에 단축키 목록이 있어요.",
        "M을 누르면 던전 지도를 볼 수 있어요. 전투 중이 아닐 때 J로 퀘스트를 확인하세요.",
        "데모 진행 상황은 파일에 저장되지 않아요. 던전을 이동해도 장비와 스킬은 유지되고, 쓰러지면 이곳으로 돌아옵니다.",
        "데모를 종료하면 진행 상황은 사라집니다.",
        "버그를 발견하면 꼭 알려 주세요. 멋있어 보이는 버그라면 기능이라고 우겨 볼 수도... 농담입니다! 즐거운 탐험 되세요!"
    };
    private static readonly string[] Russian =
    {
        "Добро пожаловать в ABYSS RPG! Я один из разработчиков. Здесь ты можешь опробовать механики нашей игры!",
        "В магазинах всё стоит 1 золото. Пробуй разные вещи и навыки. F9 создаёт новую случайную карту подземелья.",
        "Староста находится вверху слева. Возьми у него задания до похода в подземелье. Торговец — вверху справа.",
        "Кузнец находится слева, а портал в подземелья — внизу лагеря. У портала выбери нужную локацию.",
        "Не разобрался с управлением? Нажми ESC. Список клавиш находится слева.",
        "Нажми M, чтобы посмотреть карту подземелья. Клавиша J вне боя открывает журнал заданий.",
        "Демо не сохраняет прогресс на диск. Экипировка и навыки остаются при переходах, а после смерти ты вернёшься сюда.",
        "При выходе из демо прогресс пропадёт.",
        "Если найдёшь баг, обязательно сообщи нам. А если он выглядит круто, назовём его фичей... Шучу! Удачи в подземелье!"
    };
    private bool firstVisit, running, showing, finished, capturedHome, ownsLock;
    private PlayerController player;
    private Vector3 homePosition;
    private SpriteRenderer sprite;
    private bool originalFlip;
    private UnitHop hop;
    public void Configure(ShowcaseLayout newLayout, DevJesterNpc newJester, DialogueBox newDialogue)
    { layout = newLayout; jester = newJester; dialogue = newDialogue; }
    private void Awake() { firstVisit = gameObject.scene.name == "Showcase" && !ShowcaseSession.HubInitialized; }
    private IEnumerator Start()
    {
        if (!firstVisit) yield break;
        if (layout == null || jester == null || dialogue == null || layout.spawner == null || layout.grid == null || layout.floor == null || layout.walls == null)
        { Debug.LogWarning("[Showcase welcome] Missing references; welcome skipped.", this); yield break; }
        float deadline = Time.realtimeSinceStartup + 15f;
        while (!layout.Ready || layout.spawner.CurrentPlayer == null || PlayerInputLock.IsLocked || dialogue.IsOpen || layout.spawner.CurrentPlayer.IsActing)
        {
            if (Time.realtimeSinceStartup >= deadline) { Debug.LogWarning("[Showcase welcome] HUB not ready; welcome skipped.", this); yield break; }
            yield return null;
        }
        player = layout.spawner.CurrentPlayer;
        if (!jester.isActiveAndEnabled || player == null) yield break;
        homePosition = jester.transform.position;
        capturedHome = true;
        sprite = jester.GetComponentInChildren<SpriteRenderer>();
        originalFlip = sprite != null && sprite.flipX;
        hop = jester.GetComponent<UnitHop>();
        running = true;
        PlayerInputLock.Lock(player);
        ownsLock = true;
        try
        {
            if (arrivalDelay > 0f) yield return new WaitForSecondsRealtime(arrivalDelay);
            if (player == null || jester == null) yield break;
            Vector3Int home = jester.HomeCell;
            List<Vector3Int> path = FindApproach(home, player.CurrentCell);
            if (path == null)
            {
                Debug.LogWarning("[Showcase welcome] No route to the player. Speaking from home.", this);
                path = new List<Vector3Int>();
            }
            foreach (var cell in path) yield return StepTo(layout.grid.GetCellCenterWorld(cell));
            Face(player.transform.position);
            finished = false;
            showing = true;
            ShowPage(0);
            while (!finished && dialogue != null && dialogue.IsOpen) yield return null;
            showing = false;
            if (player != null && !PlayerInputLock.IsLocked) { PlayerInputLock.Lock(player); ownsLock = true; }
            for (int i = path.Count - 2; i >= 0; i--) yield return StepTo(layout.grid.GetCellCenterWorld(path[i]));
            yield return StepTo(homePosition);
            Debug.Log("[Showcase welcome] Introduction completed; developer NPC returned home.", this);
        }
        finally { Cleanup(); }
    }
    private List<Vector3Int> FindApproach(Vector3Int start, Vector3Int target)
    {
        var queue = new Queue<Vector3Int>();
        var visited = new HashSet<Vector3Int> { start };
        var previous = new Dictionary<Vector3Int, Vector3Int>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var cell = queue.Dequeue(); var diff = cell - target;
            if (cell != target && Mathf.Abs(diff.x) + Mathf.Abs(diff.y) == 1 && diff.z == 0)
            {
                var path = new List<Vector3Int>();
                while (cell != start) { path.Add(cell); cell = previous[cell]; }
                path.Reverse(); return path;
            }
            foreach (var direction in Directions)
            {
                var next = cell + direction;
                if (next == target || visited.Contains(next) || !DungeonCellRules.IsWalkable(next, layout.floor, layout.walls)) continue;
                visited.Add(next); previous[next] = cell; queue.Enqueue(next);
            }
        }
        return null;
    }
    private IEnumerator StepTo(Vector3 target)
    {
        if (jester == null) yield break;
        Transform npc = jester.transform; Vector3 start = npc.position; target.z = start.z;
        if ((target - start).sqrMagnitude < 0.000001f) yield break;
        Face(target);
        float duration = 1f / Mathf.Max(1f, walkCellsPerSecond);
        bool useHop = hop != null && hop.isActiveAndEnabled;
        try
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                if (npc == null) yield break;
                float progress = Mathf.Clamp01(t / duration); Vector3 ground = Vector3.Lerp(start, target, progress);
                if (useHop && hop != null) { npc.position = ground; hop.SetStepProgress(progress); }
                else { float height = Mathf.Sin(progress * Mathf.PI) * rootHopHeight; npc.position = ground + Vector3.up * height; }
                yield return null;
            }
        }
        finally { if (npc != null) npc.position = target; if (useHop && hop != null) hop.Land(); }
    }
    private void Face(Vector3 target)
    {
        if (sprite == null || jester == null) return;
        float dx = target.x - jester.transform.position.x;
        if (Mathf.Abs(dx) > 0.01f) sprite.flipX = dx < 0f;
    }
    private void ShowPage(int index)
    {
        if (dialogue == null || player == null || jester == null) { finished = true; return; }
        var language = Localization.Language;
        var lines = language == GameLanguage.Korean ? Korean : language == GameLanguage.Russian ? Russian : English;
        bool last = index == lines.Length - 1;
        string button = language == GameLanguage.Korean ? (last ? "확인" : "다음") : language == GameLanguage.Russian ? (last ? "Понятно" : "Далее") : (last ? "Okay" : "Next");
        dialogue.Show(jester.NpcName, jester.Portrait, lines[index], player, new DialogueBox.Option(button, () =>
        {
            if (!running || finished) return;
            if (!last) { ShowPage(index + 1); return; }
            finished = true; dialogue.Close();
            if (player != null) PlayerInputLock.Lock(player);
        }));
    }
    private void Cleanup()
    {
        if (!running) return;
        running = false;
        if (showing && dialogue != null && dialogue.IsOpen) dialogue.Close();
        showing = false;
        if (jester != null && capturedHome) jester.transform.position = homePosition;
        if (hop != null) hop.Land();
        if (sprite != null) sprite.flipX = originalFlip;
        if (ownsLock) PlayerInputLock.Unlock();
        ownsLock = false;
    }
    private void OnDisable() { if (!running) return; StopAllCoroutines(); Cleanup(); }
}
