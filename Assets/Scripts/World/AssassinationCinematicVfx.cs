using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 암살 궁극기 전용 연출. 카메라 확대, 화면 어둠, 파편, 흔들림만 다룬다.
// 피해, 타수, 마나, 쿨다운, 턴, 전역 timeScale, 유닛/카메라 위치는 건드리지 않는다.
[DefaultExecutionOrder(10000)]
public sealed class AssassinationCinematicVfx : MonoBehaviour
{
    private const float ZoomIn = .15f, DarkAlpha = .30f, MissGrace = .35f, ReleaseTime = .45f, DarkFadeTime = .12f;
    private const float ShakeDistance = .10f, ShakeDuration = .16f, HitHoldExtra = .08f;
    private const float DebrisMinLife = .32f, DebrisMaxLife = .45f, DebrisGravity = -9f;

    private struct Chip
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public Vector3 velocity;
        public float spin, life;
    }

    private static AssassinationCinematicVfx active;
    private static Camera testCamera; // 에디터 검사에서만 리플렉션으로 지정한다.

    private Component owner, target;
    private UnitStats ownerStats;
    private Sprite[] debrisSprites;
    private Camera cam;
    private bool hadCamera, orthographic, restored, killed, impacted, released;
    private float baseline, untilImpact, elapsed, current, releaseFrom, releaseElapsed, holdUntil, debrisElapsed;
    private GameObject overlay;
    private Image shade;
    private Chip[] chips = Array.Empty<Chip>();

    // 하나만 유지한다. 이전 연출의 확대를 먼저 되돌린 뒤 새 기준값을 읽는다.
    public static AssassinationCinematicVfx Begin(Component owner, Component target, float untilImpact, Sprite[] debrisSprites)
    {
        if (active != null) active.Shutdown();
        if (owner == null) return null;
        var go = new GameObject("AssassinationCinematicVfx");
        Scene scene = owner.gameObject.scene;
        if (scene.IsValid() && scene.isLoaded && go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
        go.layer = target != null ? target.gameObject.layer : owner.gameObject.layer;
        var vfx = go.AddComponent<AssassinationCinematicVfx>();
        vfx.Setup(owner, target, untilImpact, debrisSprites);
        active = vfx;
        return vfx;
    }

    // 실제로 피해가 0보다 큰 암살 명중에서만 호출한다. 다른 시전자나 대상의 늦은 명중은 무시한다.
    public static bool Impact(Component owner, Component target)
    {
        var vfx = active;
        if (vfx == null || vfx.restored || vfx.impacted || owner == null || vfx.owner != owner) return false;
        if (target != null && vfx.target != null && target != vfx.target) return false;
        vfx.Hit(target != null ? target : vfx.target);
        return true;
    }

    // 시전 취소 시 즉시 원래 확대/어둠으로 되돌린다. owner가 null이면 현재 연출을 취소한다.
    public static void Cancel(Component owner)
    {
        if (active != null && (owner == null || active.owner == owner)) active.Shutdown();
    }

    // 명중 직후 분신 프레임을 잠깐 붙잡는 시각 전용 정지.
    public static bool HoldsActor(Component owner) =>
        active != null && owner != null && active.owner == owner && active.impacted && active.elapsed < active.holdUntil;

    private void Setup(Component owner, Component target, float untilImpact, Sprite[] debrisSprites)
    {
        this.owner = owner;
        this.target = target;
        this.untilImpact = Mathf.Max(0f, untilImpact);
        this.debrisSprites = debrisSprites;
        owner.TryGetComponent(out ownerStats);
        cam = testCamera != null ? testCamera : FindCamera();
        // 카메라가 없으면 확대 없이 진행하고, 있던 카메라가 사라지면 취소한다.
        hadCamera = cam != null;
        if (hadCamera)
        {
            orthographic = cam.orthographic;
            baseline = orthographic ? cam.orthographicSize : cam.fieldOfView;
        }

        // 입력을 막지 않는 화면 어둠. HUD(20)보다 아래에 그린다.
        overlay = new GameObject("AssassinationDarkness", typeof(RectTransform));
        overlay.transform.SetParent(transform, false);
        var canvas = overlay.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var shadeObject = new GameObject("Shade", typeof(RectTransform));
        shadeObject.transform.SetParent(overlay.transform, false);
        var rect = (RectTransform)shadeObject.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        shade = shadeObject.AddComponent<Image>();
        shade.raycastTarget = false;
        shade.color = new Color(0f, 0f, 0f, 0f);
    }

    private static Camera FindCamera()
    {
        Camera main = Camera.main;
        if (main != null) return main;
        var follow = FindObjectOfType<CameraFollow>();
        if (follow != null && follow.TryGetComponent(out Camera followed)) return followed;
        return FindObjectOfType<Camera>();
    }

    // CameraFollow가 위치를 정한 뒤 확대만 덮어쓴다. 연출 시간은 unscaled.
    private void LateUpdate() => Step(Time.unscaledDeltaTime);

    private void Step(float dt)
    {
        if (restored || OwnerLost() || (hadCamera && cam == null)) { Shutdown(); return; }
        elapsed += dt;
        if (!released)
        {
            current = Mathf.SmoothStep(0f, 1f, untilImpact > 0f ? elapsed / untilImpact : 1f);
            // 빗나감/대상 소멸: 파편, 흔들림, 정지 없이 되돌린다.
            if (target == null || elapsed >= untilImpact + MissGrace) Release();
        }
        else releaseElapsed += dt;

        float zoom = released ? releaseFrom * (1f - Mathf.SmoothStep(0f, 1f, releaseElapsed / ReleaseTime)) : current;
        float dark = released ? releaseFrom * Mathf.Clamp01(1f - releaseElapsed / DarkFadeTime) : current;
        ApplyZoom(zoom);
        if (shade != null) shade.color = new Color(0f, 0f, 0f, DarkAlpha * dark);
        if (released && releaseElapsed >= DarkFadeTime && overlay != null) { Kill(overlay); overlay = null; shade = null; }

        bool chipsAlive = UpdateChips(dt);
        if (released && releaseElapsed >= ReleaseTime && !chipsAlive) Shutdown();
    }

    // 시전자가 파괴/비활성/사망하면 즉시 정리한다(사망 상태로 켜져 있어도 포함).
    private bool OwnerLost() =>
        owner == null || !owner.gameObject.activeInHierarchy || (owner is Behaviour behaviour && !behaviour.enabled)
        || (ownerStats != null && ownerStats.IsDead);

    private void Release()
    {
        if (released) return;
        released = true;
        releaseFrom = current;
        releaseElapsed = 0f;
    }

    private void Hit(Component hitTarget)
    {
        impacted = true;
        Release();
        holdUntil = elapsed + HitHoldExtra;
        SpawnChips(hitTarget);
        if (cam != null)
        {
            var follow = cam.GetComponentInParent<CameraFollow>();
            if (follow == null && testCamera == null) follow = FindObjectOfType<CameraFollow>();
            if (follow != null) follow.Shake(ShakeDistance, ShakeDuration);
        }
        ExtendHold(hitTarget);
        ExtendHold(owner);
    }

    private static void ExtendHold(Component unit)
    {
        if (unit != null && unit.TryGetComponent(out UnitImpactFeedback feedback)) feedback.ExtendHitHold(HitHoldExtra);
    }

    private void ApplyZoom(float amount)
    {
        if (cam == null) return;
        float value = baseline * (1f - ZoomIn * amount);
        if (orthographic) cam.orthographicSize = value;
        else cam.fieldOfView = value;
    }

    // 지역 System.Random만 사용한다. UnityEngine.Random은 전투 확률 상태를 바꾸므로 금지.
    private void SpawnChips(Component hitTarget)
    {
        int usable = 0;
        if (debrisSprites != null) foreach (var sprite in debrisSprites) if (sprite != null) usable++;
        if (usable == 0 || hitTarget == null) return;
        var sprites = new Sprite[usable];
        usable = 0;
        foreach (var sprite in debrisSprites) if (sprite != null) sprites[usable++] = sprite;

        var rng = new System.Random(7919);
        Vector3 neck = RogueAssassinationVfx.NeckPoint(hitTarget);
        var body = RogueAssassinationVfx.Body(hitTarget);
        chips = new Chip[18 + rng.Next(7)];
        debrisElapsed = 0f;
        for (int i = 0; i < chips.Length; i++)
        {
            var chip = new GameObject("AssassinationDebris");
            chip.layer = gameObject.layer;
            chip.transform.SetParent(transform, false);
            chip.transform.position = neck;
            chip.transform.rotation = Quaternion.Euler(0f, 0f, (float)rng.NextDouble() * 360f);
            chip.transform.localScale = Vector3.one * (1f + (float)rng.NextDouble() * .5f);
            var renderer = chip.AddComponent<SpriteRenderer>();
            renderer.sprite = sprites[rng.Next(sprites.Length)];
            if (body != null) { renderer.sortingLayerID = body.sortingLayerID; renderer.sortingOrder = body.sortingOrder + 2; }
            // 수평 베기에 맞춰 옆으로 넓게, 살짝 위로 튄 뒤 떨어진다.
            float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
            float speed = 2.2f + (float)rng.NextDouble() * 2.8f;
            chips[i] = new Chip
            {
                transform = chip.transform,
                renderer = renderer,
                velocity = new Vector3(Mathf.Cos(angle) * speed * 1.25f, Mathf.Sin(angle) * speed * .8f + 1.2f, 0f),
                spin = (rng.Next(2) == 0 ? -1f : 1f) * (360f + (float)rng.NextDouble() * 540f),
                life = Mathf.Lerp(DebrisMinLife, DebrisMaxLife, (float)rng.NextDouble())
            };
        }
    }

    private bool UpdateChips(float dt)
    {
        if (chips.Length == 0) return false;
        debrisElapsed += dt;
        bool alive = false;
        for (int i = 0; i < chips.Length; i++)
        {
            ref Chip chip = ref chips[i];
            if (chip.transform == null) continue;
            float t = debrisElapsed / chip.life;
            if (t >= 1f) { Kill(chip.transform.gameObject); chip.transform = null; continue; }
            alive = true;
            chip.velocity.y += DebrisGravity * dt;
            chip.transform.position += chip.velocity * dt;
            chip.transform.Rotate(0f, 0f, chip.spin * dt);
            chip.renderer.color = new Color(1f, 1f, 1f, Mathf.Pow(1f - t, 1.5f));
        }
        return alive;
    }

    // 원래 확대값으로 즉시 되돌리고 이 연출이 만든 오브젝트(어둠, 파편)만 없앤다. 한 번만 파괴한다.
    private void Shutdown()
    {
        Restore();
        if (killed) return;
        killed = true;
        Kill(gameObject);
    }

    private void Restore()
    {
        if (restored) return;
        restored = true;
        if (cam != null)
        {
            if (orthographic) cam.orthographicSize = baseline;
            else cam.fieldOfView = baseline;
        }
        if (active == this) active = null;
    }

    // 비활성화되면 확대를 되돌리고 어둠/파편째 지연 파괴한다. 비활성화 도중 DestroyImmediate는 금지라
    // 플레이 중에만 Destroy를 예약하고, Shutdown이 이미 파괴 중이면 다시 부르지 않는다.
    private void OnDisable()
    {
        Restore();
        if (Application.isPlaying) Shutdown();
    }

    private void OnDestroy() => Restore();

    private static void Kill(UnityEngine.Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }
}
