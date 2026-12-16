using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 마을 던전 포탈: 포탈 칸에 서면 바로 넘어가지 않고 층 선택 창을 띄운다.
//  - 목록은 Resources/DungeonFloorSelect 에셋(DungeonFloorSelectSettings). 맨 위가 지하 1층
//  - 층은 '바로 위층 보스 퀘스트를 완료'해야 열린다. 퀘스트 완료 = 보스 처치(목표) + 마을에 보고(보상 받음)
//  - 이 층의 보스 퀘스트를 완료했으면 CLEAR 표시. 클리어한 층도 다시 들어갈 수 있다
//  - Build Settings에 없는 씬은 '준비 중'으로 보이고 고를 수 없다
//  - 닫기(X, Esc, 바깥 클릭) 하면 포탈 칸에서 나갔다 다시 들어올 때까지 다시 뜨지 않는다
// 실제 씬 이동은 기존 ScenePortal이 한다. 평소에는 ScenePortal을 꺼 두고, 층을 고르면 목적지를 정한 뒤 켠다.
// DemoTownDungeonPortal이 Start에서 Attach로 붙인다. 씬 파일은 바꾸지 않는다.
[DisallowMultipleComponent]
public sealed class DungeonFloorSelect : MonoBehaviour
{
    private static DungeonFloorSelect openWindow;

    private ScenePortal portal;
    private EntitySpawner spawner;
    private DungeonFloorSelectSettings settings;
    private GameObject canvasObject;
    private bool dismissed;
    private bool travelling;
    private int playerLevel;
    private CanvasGroup fade;
    private RectTransform window;
    private float openTime;

    public static bool IsOpen => openWindow != null;

    public static DungeonFloorSelect Attach(ScenePortal portal, EntitySpawner spawner)
    {
        if (portal == null || spawner == null) return null;
        DungeonFloorSelectSettings settings = DungeonFloorSelectSettings.Current;
        if (settings == null || settings.floors == null || settings.floors.Length == 0)
        {
            Debug.LogWarning("DungeonFloorSelect: Resources/DungeonFloorSelect 에셋이 없거나 층이 비어 있어 기존 포탈(1층 바로 입장)을 그대로 쓴다.", portal);
            return null;
        }

        DungeonFloorSelect select = portal.GetComponent<DungeonFloorSelect>();
        if (select == null) select = portal.gameObject.AddComponent<DungeonFloorSelect>();
        select.portal = portal;
        select.spawner = spawner;
        select.settings = settings;
        portal.enabled = false;
        return select;
    }

    // AbyssHUD의 Esc 처리에서 부른다. 창이 열려 있었으면 닫고 true
    public static bool CloseOpenWindow()
    {
        if (openWindow == null) return false;
        openWindow.Close();
        return true;
    }

    private void Update()
    {
        if (travelling || portal == null || spawner == null || canvasObject != null) return;

        PlayerController player = spawner.CurrentPlayer;
        if (player == null || player.MovementGrid == null) return;

        bool onPortal = player.CurrentCell == player.MovementGrid.WorldToCell(transform.position);
        if (!onPortal)
        {
            dismissed = false;
            return;
        }

        if (dismissed || player.IsActing || player.HasQueuedMovement || PlayerInputLock.IsLocked) return;
        if (TurnManager.Instance != null && TurnManager.Instance.CurrentMode == GameMode.Combat) return;
        Open(player);
    }

    private void Open(PlayerController player)
    {
        if (openWindow != null && openWindow != this) openWindow.Close();
        openWindow = this;
        PlayerProgression progression = player.GetComponent<PlayerProgression>();
        playerLevel = progression != null ? progression.Level : 0;
        PlayerInputLock.Lock(player);
        GameSfx.PlayUi(SfxId.WindowOpen);
        Build();
    }

    private void Close()
    {
        if (canvasObject != null && !travelling) GameSfx.PlayUi(SfxId.WindowClose);
        if (canvasObject != null) Destroy(canvasObject);
        canvasObject = null;
        fade = null;
        window = null;
        if (openWindow == this) openWindow = null;
        dismissed = true;
        PlayerInputLock.Unlock();
    }

    private void Enter(DungeonFloorSelectSettings.Floor floor)
    {
        travelling = true;
        GameSfx.PlayUi(SfxId.UiConfirm);
        Close();
        // 목적지를 정하고 ScenePortal을 켜면, 플레이어가 포탈 칸에 있으므로 다음 프레임에 그 씬으로 넘어간다
        portal.Configure(spawner, floor.scene, string.Empty);
        portal.enabled = true;
    }

    private void OnDisable()
    {
        if (openWindow == this) Close();
    }

    // ----- 층 상태 -----

    private enum State { Open, Cleared, Locked, Missing }

    private static State StateOf(DungeonFloorSelectSettings.Floor floor)
    {
        if (string.IsNullOrEmpty(floor.scene) || !Application.CanStreamedLevelBeLoaded(floor.scene)) return State.Missing;
        if (floor.requiredQuest != null && QuestLog.GetStatus(floor.requiredQuest) != QuestStatus.Completed) return State.Locked;
        if (floor.clearQuest != null && QuestLog.GetStatus(floor.clearQuest) == QuestStatus.Completed) return State.Cleared;
        return State.Open;
    }

    // ----- 창 만들기 -----
    // 인벤토리·핫바와 같은 남보라 틀(스프라이트)을 쓰고, 배너는 층 색 그라데이션과 보스 그림자, 열릴 때 서서히 나타난다

    private static readonly Color Ink = new Color(0.035f, 0.03f, 0.08f, 1f);

    // 틀 스프라이트를 9-slice로 붙인다. 스프라이트가 비어 있으면 단색
    private Image Frame(GameObject go, Sprite sprite, Color fallback)
    {
        Image image = go.AddComponent<Image>();
        if (sprite != null)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = settings.framePixelMultiplier;
            image.color = Color.white;
        }
        else image.color = fallback;
        return image;
    }

    private void Build()
    {
        DungeonFloorSelectSettings s = settings;
        canvasObject = new GameObject("Dungeon Floor Select", typeof(RectTransform));
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.matchWidthOrHeight = 0f;
        canvasObject.AddComponent<GraphicRaycaster>();
        RectTransform root = (RectTransform)canvasObject.transform;
        fade = canvasObject.AddComponent<CanvasGroup>();
        fade.alpha = 0f;
        openTime = Time.unscaledTime;

        // 바깥: 위아래로 더 어두워지는 막 + 바깥 클릭으로 닫기
        RectTransform backdrop = Rect("Backdrop", root);
        Stretch(backdrop, 0f);
        Image backdropImage = backdrop.gameObject.AddComponent<Image>();
        backdropImage.color = Color.white;
        Gradient(backdropImage, new Color(0.01f, 0f, 0.03f, 0.88f), new Color(0.03f, 0.02f, 0.08f, 0.62f), false, true);
        backdrop.gameObject.AddComponent<Button>().onClick.AddListener(Close);

        const float header = 74f, pad = 16f, scrollWidth = 8f, bottom = 16f;
        int visible = Mathf.Max(1, s.visibleBanners);
        float viewHeight = visible * s.bannerHeight + (visible - 1) * s.bannerSpacing;
        float windowHeight = header + viewHeight + bottom;

        // 창: 인벤토리 창과 같은 틀 + 위쪽에 은은한 빛
        window = Rect("Window", root);
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
        window.sizeDelta = new Vector2(s.windowWidth, windowHeight);
        Frame(window.gameObject, s.windowFrame, s.windowColor);
        AddShadow(window.gameObject, new Vector2(6f, -6f), 0.7f);
        RectTransform body = Rect("Body", window);
        Stretch(body, 0f);
        RectTransform glow = Rect("Glow", body);
        glow.anchorMin = new Vector2(0f, 1f);
        glow.anchorMax = Vector2.one;
        glow.pivot = new Vector2(0.5f, 1f);
        glow.offsetMin = new Vector2(8f, -header);
        glow.offsetMax = new Vector2(-8f, -6f);
        Image glowImage = glow.gameObject.AddComponent<Image>();
        glowImage.color = Color.white;
        glowImage.raycastTarget = false;
        Gradient(glowImage, new Color(s.frameColor.r, s.frameColor.g, s.frameColor.b, 0.28f), new Color(s.frameColor.r, s.frameColor.g, s.frameColor.b, 0f), false);

        // 제목 + 부제 + 가운데 보석 달린 구분선
        Text title = NewText("Title", body, 28, TextAnchor.MiddleCenter, s.labelColor);
        title.text = "Dungeon Select";
        title.fontStyle = FontStyle.Bold;
        TopBand(title.rectTransform, 8f, 34f, 50f, 50f);
        AddOutline(title.gameObject, Ink);
        AddShadow(title.gameObject, new Vector2(2f, -3f), 0.9f);
        Text subtitle = NewText("Subtitle", body, 13, TextAnchor.MiddleCenter, new Color(0.72f, 0.72f, 0.88f, 1f));
        subtitle.text = "Choose the floor to descend to";
        TopBand(subtitle.rectTransform, 42f, 18f, 30f, 30f);
        AddShadow(subtitle.gameObject, new Vector2(1f, -1f), 0.9f);
        Divider(body, header - 8f, s);

        RectTransform close = Rect("Close", body);
        close.anchorMin = close.anchorMax = close.pivot = new Vector2(1f, 1f);
        close.sizeDelta = new Vector2(30f, 30f);
        close.anchoredPosition = new Vector2(-8f, -8f);
        Image closeImage = Frame(close.gameObject, s.bannerFrame, s.frameColor);
        Button closeButton = close.gameObject.AddComponent<Button>();
        SpriteSwap(closeButton, closeImage, s);
        closeButton.onClick.AddListener(Close);
        Text closeText = NewText("X", close, 16, TextAnchor.MiddleCenter, new Color(0.86f, 0.84f, 1f, 1f));
        closeText.text = "X";
        Stretch(closeText.rectTransform, 0f);

        // 스크롤 목록
        RectTransform view = Rect("Viewport", body);
        view.anchorMin = new Vector2(0f, 1f);
        view.anchorMax = new Vector2(1f, 1f);
        view.pivot = new Vector2(0.5f, 1f);
        view.offsetMin = new Vector2(pad, -header - viewHeight);
        view.offsetMax = new Vector2(-pad - scrollWidth - 6f, -header);
        view.gameObject.AddComponent<RectMask2D>().padding = new Vector4(-4f, 0f, -4f, 0f);
        Image viewHit = view.gameObject.AddComponent<Image>(); // 빈 곳에서도 휠이 먹도록
        viewHit.color = new Color(0f, 0f, 0f, 0f);

        RectTransform content = Rect("Content", view);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero;
        VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = s.bannerSpacing;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        foreach (DungeonFloorSelectSettings.Floor floor in s.floors)
            if (floor != null) Banner(content, floor);

        RectTransform bar = Rect("Scrollbar", body);
        bar.anchorMin = bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(1f, 1f);
        bar.sizeDelta = new Vector2(scrollWidth, viewHeight);
        bar.anchoredPosition = new Vector2(-pad, -header);
        bar.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0.02f, 0.6f);
        RectTransform handle = Rect("Handle", bar);
        Stretch(handle, 1f);
        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = Color.white;
        Gradient(handleImage, s.frameHoverColor, Scale(s.frameColor, 0.7f), true);
        Scrollbar scrollbar = bar.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handleImage;

        ScrollRect scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = view;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = s.bannerHeight * 0.5f;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        scroll.verticalNormalizedPosition = 1f; // 맨 위(지하 1층)부터
        window.localScale = Vector3.one * 0.94f;
    }

    private void Banner(RectTransform parent, DungeonFloorSelectSettings.Floor floor)
    {
        DungeonFloorSelectSettings s = settings;
        State state = StateOf(floor);
        bool canEnter = state == State.Open || state == State.Cleared;
        bool closed = state == State.Locked || state == State.Missing;
        const float side = 96f;
        float h = s.bannerHeight;

        // 바깥 금테 (마우스를 올리면 밝아지고 살짝 커진다)
        RectTransform banner = Rect("Floor " + floor.label, parent);
        banner.gameObject.AddComponent<LayoutElement>().preferredHeight = h;
        Image frame = Frame(banner.gameObject, s.bannerFrame, s.frameColor);
        Button button = banner.gameObject.AddComponent<Button>();
        SpriteSwap(button, frame, s);
        button.interactable = canEnter;
        if (!canEnter) frame.color = new Color(0.6f, 0.6f, 0.7f, 1f);
        if (canEnter)
        {
            button.onClick.AddListener(() => Enter(floor));
            banner.gameObject.AddComponent<BannerHover>();
        }

        // 틀 안쪽 (버튼 그림의 아래 두꺼운 띠는 남긴다)
        RectTransform edge = Rect("Edge", banner);
        edge.anchorMin = Vector2.zero;
        edge.anchorMax = Vector2.one;
        edge.offsetMin = new Vector2(6f, 12f);
        edge.offsetMax = new Vector2(-6f, -6f);
        edge.gameObject.AddComponent<Image>().color = Ink;

        // 왼쪽 큰 칸: 층 색 그라데이션(왼쪽 어둡게) + 빛줄기 + 보스 그림(그림자 포함, 잘려 보이게) + 글자
        RectTransform main = Rect("Main", edge);
        main.anchorMin = Vector2.zero;
        main.anchorMax = Vector2.one;
        main.offsetMin = new Vector2(1f, 1f);
        main.offsetMax = new Vector2(-side - 4f, -1f);
        Image mainImage = main.gameObject.AddComponent<Image>();
        mainImage.color = Color.white;
        // 층 색을 창의 남보라 쪽으로 조금 당겨 한 벌처럼 보이게 한다
        Color tone = Color.Lerp(floor.color, new Color(0.2f, 0.18f, 0.4f, 1f), 0.35f);
        Color lit = Color.Lerp(tone, Color.white, 0.1f);
        Gradient(mainImage, Scale(tone, 0.3f), lit, true);
        main.gameObject.AddComponent<RectMask2D>();

        RectTransform shaft = Rect("Light", main);
        shaft.anchorMin = new Vector2(0.45f, 0f);
        shaft.anchorMax = Vector2.one;
        shaft.offsetMin = shaft.offsetMax = Vector2.zero;
        Image shaftImage = shaft.gameObject.AddComponent<Image>();
        shaftImage.color = Color.white;
        Gradient(shaftImage, new Color(0.85f, 0.82f, 1f, 0.16f), new Color(0.85f, 0.82f, 1f, 0f), false);

        float artSize = h * floor.artSizeMultiplier;
        if (floor.art != null)
        {
            // 그림의 얼굴(artFace) 높이가 배너 안쪽 62% 높이에 오게 맞춘다
            float mainHeight = h - 20f;
            Vector2 at = new Vector2(10f + floor.artOffsetX, mainHeight * 0.62f - artSize * (1f - Mathf.Clamp01(floor.artFace)));
            Image shadow = Art("Boss Shadow", main, floor.art, artSize, at + new Vector2(-8f, -4f));
            shadow.color = new Color(0f, 0f, 0f, 0.55f);
            Image art = Art("Boss", main, floor.art, artSize, at);
            art.color = closed ? new Color(0.13f, 0.12f, 0.22f, 1f) : Color.white;
        }

        // 글자가 잘 읽히게 왼쪽을 어둡게, 아래를 조금 어둡게
        RectTransform veil = Rect("Veil", main);
        veil.anchorMin = Vector2.zero;
        veil.anchorMax = new Vector2(0.7f, 1f);
        veil.offsetMin = veil.offsetMax = Vector2.zero;
        Image veilImage = veil.gameObject.AddComponent<Image>();
        veilImage.color = Color.white;
        Gradient(veilImage, new Color(0f, 0f, 0f, 0.6f), new Color(0f, 0f, 0f, 0f), true);
        RectTransform floorShade = Rect("Bottom Shade", main);
        floorShade.anchorMin = Vector2.zero;
        floorShade.anchorMax = new Vector2(1f, 0.4f);
        floorShade.offsetMin = floorShade.offsetMax = Vector2.zero;
        Image floorShadeImage = floorShade.gameObject.AddComponent<Image>();
        floorShadeImage.color = Color.white;
        Gradient(floorShadeImage, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0.45f), false);

        Text label = NewText("Label", main, 17, TextAnchor.UpperLeft, s.labelColor);
        label.text = floor.label;
        label.fontStyle = FontStyle.Bold;
        TopBand(label.rectTransform, 14f, 22f, 16f, 8f);
        AddOutline(label.gameObject, Ink);

        Text name = NewText("Name", main, 32, TextAnchor.UpperLeft, closed ? new Color(0.62f, 0.62f, 0.72f, 1f) : Color.white);
        name.text = floor.title;
        name.fontStyle = FontStyle.Bold;
        TopBand(name.rectTransform, 38f, 40f, 16f, 8f);
        AddOutline(name.gameObject, Ink);
        AddShadow(name.gameObject, new Vector2(3f, -3f), 0.9f);

        RectTransform underline = Rect("Underline", main);
        underline.anchorMin = underline.anchorMax = underline.pivot = new Vector2(0f, 1f);
        underline.sizeDelta = new Vector2(190f, 2f);
        underline.anchoredPosition = new Vector2(16f, -82f);
        Image underlineImage = underline.gameObject.AddComponent<Image>();
        underlineImage.color = Color.white;
        Gradient(underlineImage, s.labelColor, new Color(s.labelColor.r, s.labelColor.g, s.labelColor.b, 0f), true);

        if (closed)
        {
            RectTransform dim = Rect("Locked", main);
            Stretch(dim, 0f);
            dim.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.01f, 0.06f, 0.55f);
            Text why = NewText("Why", dim, 13, TextAnchor.LowerLeft, new Color(0.86f, 0.84f, 1f, 1f));
            why.text = state == State.Locked ? "Clear the previous floor's quest and boss" : "Coming soon";
            why.horizontalOverflow = HorizontalWrapMode.Wrap;
            why.rectTransform.anchorMin = Vector2.zero;
            why.rectTransform.anchorMax = new Vector2(1f, 0f);
            why.rectTransform.pivot = Vector2.zero;
            why.rectTransform.offsetMin = new Vector2(16f, 10f);
            why.rectTransform.offsetMax = new Vector2(-8f, 30f);
            AddShadow(why.gameObject, new Vector2(1f, -1f), 1f);
        }

        // 추천 레벨: 보스 그림 왼쪽 위. 내 레벨이 모자라면 빨갛게
        if (floor.recommendedLevel > 0)
        {
            bool underLevel = playerLevel > 0 && playerLevel < floor.recommendedLevel;
            Color levelColor = closed ? new Color(0.62f, 0.62f, 0.72f, 1f)
                : underLevel ? new Color(0.95f, 0.36f, 0.4f, 1f) : s.labelColor;
            Text level = NewText("Recommended Level", main, 18, TextAnchor.UpperLeft, levelColor);
            level.text = "LV. " + floor.recommendedLevel;
            level.fontStyle = FontStyle.Bold;
            level.horizontalOverflow = HorizontalWrapMode.Overflow;
            RectTransform levelRect = level.rectTransform;
            // 추천 레벨은 보스 그림의 왼쪽 끝 위에 표시한다
            float artLeft = floor.art != null ? 10f + artSize - 14f - floor.artOffsetX : 130f;
            levelRect.anchorMin = levelRect.anchorMax = Vector2.one;
            levelRect.pivot = new Vector2(0f, 1f);
            levelRect.sizeDelta = new Vector2(120f, 24f);
            levelRect.anchoredPosition = new Vector2(-artLeft, -12f);
            AddOutline(level.gameObject, Ink);
            AddShadow(level.gameObject, new Vector2(2f, -2f), 0.9f);
        }

        // 오른쪽 칸: 금색 안쪽 줄이 있는 어두운 판 + 상태 (입장 / CLEAR 도장 / 잠김)
        RectTransform box = Rect("Status", edge);
        box.anchorMin = new Vector2(1f, 0f);
        box.anchorMax = Vector2.one;
        box.pivot = new Vector2(1f, 0.5f);
        box.offsetMin = new Vector2(-side - 1f, 1f);
        box.offsetMax = new Vector2(-1f, -1f);
        box.gameObject.AddComponent<Image>().color = Ink;
        RectTransform boxLine = Rect("Line", box); // 안쪽 보라 줄
        Stretch(boxLine, 4f);
        boxLine.gameObject.AddComponent<Image>().color = s.frameColor;
        RectTransform plate = Rect("Plate", boxLine);
        Stretch(plate, 1f);
        Image plateImage = plate.gameObject.AddComponent<Image>();
        plateImage.color = Color.white;
        Gradient(plateImage, new Color(0.13f, 0.12f, 0.25f, 1f), new Color(0.06f, 0.055f, 0.13f, 1f), false);
        box = plate;

        Color stateColor = state == State.Cleared ? s.clearColor : canEnter ? s.enterColor : s.lockedColor;
        if (state == State.Cleared)
        {
            // 도장: 비스듬한 테두리 상자 안에 CLEAR
            RectTransform stamp = Rect("Stamp", box);
            stamp.anchorMin = stamp.anchorMax = stamp.pivot = new Vector2(0.5f, 0.5f);
            stamp.sizeDelta = new Vector2(side - 26f, 32f);
            stamp.localEulerAngles = new Vector3(0f, 0f, 14f);
            Image stampImage = stamp.gameObject.AddComponent<Image>();
            stampImage.color = new Color(0.22f, 0.1f, 0.3f, 1f);
            AddOutline(stamp.gameObject, stateColor);
            Text clear = NewText("State", stamp, 17, TextAnchor.MiddleCenter, stateColor);
            clear.text = "CLEAR";
            clear.fontStyle = FontStyle.Bold;
            Stretch(clear.rectTransform, 0f);
            AddOutline(clear.gameObject, Ink);
        }
        else
        {
            Text stateText = NewText("State", box, 17, TextAnchor.MiddleCenter, stateColor);
            stateText.text = state switch
            {
                State.Open => "ENTER",
                State.Locked => "LOCKED",
                _ => "SOON",
            };
            stateText.fontStyle = FontStyle.Bold;
            Stretch(stateText.rectTransform, 4f);
            AddOutline(stateText.gameObject, Ink);
            if (state == State.Open) stateText.gameObject.AddComponent<Pulse>();
        }
    }

    private static Image Art(string name, RectTransform parent, Sprite sprite, float size, Vector2 position)
    {
        RectTransform rect = Rect(name, parent);
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.sizeDelta = new Vector2(size, size);
        rect.anchoredPosition = position;
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    // 기본 / 마우스 올림 / 누름 / 못 누름 그림을 바꿔 끼우는 버튼 (인벤토리 버튼과 같은 방식)
    private static void SpriteSwap(Button button, Image image, DungeonFloorSelectSettings s)
    {
        button.targetGraphic = image;
        if (s.bannerFrame == null) return;
        button.transition = Selectable.Transition.SpriteSwap;
        SpriteState sprites = button.spriteState;
        sprites.highlightedSprite = s.bannerHoverFrame;
        sprites.selectedSprite = s.bannerFrame;
        sprites.pressedSprite = s.bannerPressedFrame != null ? s.bannerPressedFrame : s.bannerHoverFrame;
        sprites.disabledSprite = s.bannerFrame;
        button.spriteState = sprites;
    }

    // 양끝이 흐려지는 보라 줄 + 가운데 마름모
    private static void Divider(RectTransform body, float top, DungeonFloorSelectSettings s)
    {
        Color solid = s.frameColor;
        Color clear = new Color(solid.r, solid.g, solid.b, 0f);
        for (int side = 0; side < 2; side++)
        {
            RectTransform line = Rect("Divider", body);
            line.anchorMin = line.anchorMax = new Vector2(0.5f, 1f);
            line.pivot = new Vector2(side == 0 ? 1f : 0f, 0.5f);
            line.sizeDelta = new Vector2(150f, 2f);
            line.anchoredPosition = new Vector2(side == 0 ? -8f : 8f, -top);
            Image image = line.gameObject.AddComponent<Image>();
            image.color = Color.white;
            image.raycastTarget = false;
            if (side == 0) Gradient(image, clear, solid, true);
            else Gradient(image, solid, clear, true);
        }
        RectTransform gem = Rect("Divider Gem", body);
        gem.anchorMin = gem.anchorMax = new Vector2(0.5f, 1f);
        gem.pivot = new Vector2(0.5f, 0.5f);
        gem.sizeDelta = new Vector2(8f, 8f);
        gem.anchoredPosition = new Vector2(0f, -top);
        gem.localEulerAngles = new Vector3(0f, 0f, 45f);
        gem.gameObject.AddComponent<Image>().color = s.frameHoverColor;
    }

    private static Color Scale(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

    // 그림의 네 꼭짓점 색을 바꿔 그라데이션을 만든다. horizontal이면 왼쪽 a → 오른쪽 b, 아니면 위 a → 아래 b
    // mirror면 양끝이 a, 가운데가 b (막의 위·아래를 어둡게 할 때)
    private static void Gradient(Graphic graphic, Color a, Color b, bool horizontal, bool mirror = false)
    {
        UIGradient gradient = graphic.gameObject.AddComponent<UIGradient>();
        gradient.from = a;
        gradient.to = b;
        gradient.horizontal = horizontal;
        gradient.mirror = mirror;
    }

    private void LateUpdate()
    {
        if (fade == null || window == null) return;
        float t = Mathf.Clamp01((Time.unscaledTime - openTime) / 0.18f);
        float eased = 1f - (1f - t) * (1f - t);
        fade.alpha = eased;
        window.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, eased);
    }

    // ----- 작은 도구 -----

    private static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    // 위에서 top만큼 내려온 곳에 높이 height, 좌우 여백 left/right
    private static void TopBand(RectTransform rect, float top, float height, float left, float right)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.offsetMin = new Vector2(left, -top - height);
        rect.offsetMax = new Vector2(-right, -top);
    }

    // 글꼴은 기본 글꼴로 두고, UITextLocalizer가 게임 UI 글꼴(한글)로 바꾸고 번역한다 (StatusIconRow와 같은 방식)
    private static Text NewText(string name, Transform parent, int size, TextAnchor anchor, Color color)
    {
        RectTransform rect = Rect(name, parent);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = UIFontTheme.BuiltinFont;
        text.fontSize = size;
        text.alignment = anchor;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    private static void AddShadow(GameObject go) => AddShadow(go, new Vector2(2f, -2f), 0.85f);

    private static void AddShadow(GameObject go, Vector2 distance, float alpha)
    {
        UnityEngine.UI.Shadow shadow = go.AddComponent<UnityEngine.UI.Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, alpha);
        shadow.effectDistance = distance;
    }

    private static void AddOutline(GameObject go, Color color)
    {
        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(1f, -1f);
    }

    // 정점 색 그라데이션 (스프라이트 없는 Image에 쓴다)
    private sealed class UIGradient : BaseMeshEffect
    {
        public Color from = Color.white, to = Color.white;
        public bool horizontal;
        public bool mirror;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            UIVertex v = default;
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                float p = horizontal ? v.position.x : v.position.y;
                min = Mathf.Min(min, p); max = Mathf.Max(max, p);
            }
            float range = Mathf.Max(0.0001f, max - min);
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                float t = ((horizontal ? v.position.x : v.position.y) - min) / range;
                if (!horizontal) t = 1f - t; // 위가 from
                if (mirror) t = 1f - Mathf.Abs(t * 2f - 1f);
                v.color = (Color32)((Color)v.color * Color.Lerp(from, to, t));
                vh.SetUIVertex(v, i);
            }
        }
    }

    // 들어갈 수 있는 배너: 마우스를 올리면 살짝 커지고 소리
    private sealed class BannerHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private bool over;

        public void OnPointerEnter(PointerEventData eventData)
        {
            over = true;
            GameSfx.PlayUi(SfxId.UiMove);
        }

        public void OnPointerExit(PointerEventData eventData) => over = false;

        private void Update()
        {
            float target = over ? 1.025f : 1f;
            float scale = Mathf.MoveTowards(transform.localScale.x, target, Time.unscaledDeltaTime * 0.5f);
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }

    // ENTER 글자가 천천히 밝아졌다 어두워진다
    private sealed class Pulse : MonoBehaviour
    {
        private Text text;
        private Color baseColor;

        private void Start()
        {
            text = GetComponent<Text>();
            if (text != null) baseColor = text.color;
        }

        private void Update()
        {
            if (text == null) return;
            float k = 0.7f + 0.3f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f));
            text.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * k);
        }
    }
}
