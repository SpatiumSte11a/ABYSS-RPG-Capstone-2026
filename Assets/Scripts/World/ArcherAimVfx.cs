using UnityEngine;
using UnityEngine.UI;

// Visual-only targeting: never changes damage, turn timing, input or camera settings.
[DefaultExecutionOrder(10001)]
public sealed class ArcherAimVfx : MonoBehaviour
{
    private static ArcherAimVfx zoomOwner;
    private Camera zoomCamera;
    private bool zoomCaptured, zoomOrthographic;
    private float originalZoom;
    private Component owner, target;
    private UnitStats ownerStats, targetStats;
    private Camera cam;
    private RectTransform mark;
    private UnityEngine.UI.Image shade;
    private CanvasGroup group;
    private float age, remaining = -1f, fadeLength;
    private bool dark, impacted;
    private readonly RectTransform[] sparks = new RectTransform[48];
    private RectTransform dust;
    private Vector3 dustOrigin;
    private Vector2 dustDirection;
    private float dustAge;
    private Vector3 shotDirection;
    private Vector2 impactDirection;
    private static readonly Color ScopeRed = new Color(.95f, .12f, .10f, 1f);
    private static readonly Color Gold = new Color(1f, .82f, .32f, 1f);

    public static ArcherAimVfx Begin(Component owner, Component target, bool dark, float lifetime = -1f)
    {
        if (!Application.isPlaying || owner == null || target == null) return null;
        var go = new GameObject("Archer Targeting", typeof(RectTransform));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, owner.gameObject.scene);
        var view = go.AddComponent<ArcherAimVfx>();
        view.Setup(owner, target, dark, lifetime);
        return view;
    }

    private void Setup(Component owner, Component target, bool dark, float lifetime)
    {
        var view = this;
        var go = gameObject;
        view.owner = owner; view.target = target; view.dark = dark;
        owner.TryGetComponent(out view.ownerStats); target.TryGetComponent(out view.targetStats);
        view.cam = Camera.main;
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 11;
        view.group = go.AddComponent<CanvasGroup>();
        view.group.blocksRaycasts = false; view.group.interactable = false;
        if (dark)
        {
            view.shade = view.Box("Snipe Darkness", go.transform, Vector2.zero, Vector2.zero, new Color(0, 0, 0, .38f));
            var rect = view.shade.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        view.mark = new GameObject("Target Reticle", typeof(RectTransform)).GetComponent<RectTransform>();
        view.mark.SetParent(go.transform, false);
        if (dark)
        {
            // Reference: inner circle, open-center cardinal axes and range graduations.
            const int segments = 64;
            const float radius = 25f;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                var line = view.Box("Scope Ring", view.mark,
                    new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius,
                    new Vector2(radius * Mathf.PI * 2f / segments + .6f, 1.5f), ScopeRed);
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg + 90f);
            }
            for (int axis = 0; axis < 4; axis++)
            {
                bool horizontal = axis % 2 == 0;
                float angle = axis * Mathf.PI * .5f;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                view.Box("Scope Axis", view.mark, direction * 34f,
                    horizontal ? new Vector2(48, 1.5f) : new Vector2(1.5f, 48), ScopeRed);
                for (int tick = 0; tick < 7; tick++)
                {
                    float length = tick % 3 == 0 ? 10f : 6f;
                    view.Box("Scope Graduation", view.mark, direction * (13f + tick * 4.5f),
                        horizontal ? new Vector2(1f, length) : new Vector2(length, 1f), ScopeRed);
                }
            }
            view.Box("Scope Center", view.mark, Vector2.zero, new Vector2(3, 3), ScopeRed);
        }
        else
        {
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * .5f;
                view.Box("Precision Tick", view.mark, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 12f,
                    i % 2 == 0 ? new Vector2(8, 2) : new Vector2(2, 8), ScopeRed);
            }
        }
        if (lifetime > 0) view.Finish(lifetime);
    }

    private UnityEngine.UI.Image Box(string name, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
        var image = go.AddComponent<UnityEngine.UI.Image>(); image.raycastTarget = false; image.color = color;
        image.rectTransform.anchoredPosition = position; image.rectTransform.sizeDelta = size;
        return image;
    }

    // Dust stays at the firing point while the character visually kicks backward.
    public void Release(Vector3 direction)
    {
        if (dust != null || owner == null) return;
        shotDirection = direction.normalized;
        dustOrigin = owner.transform.position;
        dustDirection = new Vector2(-direction.x, -direction.y).normalized;
        dust = new GameObject("Snipe Launch Dust", typeof(RectTransform)).GetComponent<RectTransform>();
        dust.SetParent(transform, false);
        for (int i = 0; i < 20; i++)
            Box("Dust", dust, Vector2.zero, new Vector2(6 + i % 4 * 2, 4 + i % 3 * 2), new Color(.48f, .43f, .35f, .6f));
    }

    public void Impact()
    {
        if (impacted) return;
        impacted = true;
        // Continue through the enemy in the arrow's travel direction, with a narrow fan.
        Vector3 direction = shotDirection.sqrMagnitude > .001f ? shotDirection : target.transform.position - owner.transform.position;
        Vector3 center = target != null ? target.transform.position : owner.transform.position + direction;
        impactDirection = cam != null ? (Vector2)(cam.WorldToScreenPoint(center + direction) - cam.WorldToScreenPoint(center)) : (Vector2)direction;
        impactDirection = impactDirection.sqrMagnitude > .001f ? impactDirection.normalized : Vector2.right;
        for (int i = 0; i < sparks.Length; i++)
        {
            sparks[i] = Box("Impact Particle", mark, Vector2.zero, new Vector2(i % 3 == 0 ? 7 : 4, 4),
                i % 2 == 0 ? Color.white : Gold).rectTransform;
            sparks[i].localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(impactDirection.y, impactDirection.x) * Mathf.Rad2Deg + (i * 137.5f % 56f - 28f));
        }
        Finish(.55f);
    }

    public void Finish(float duration = .16f)
    {
        if (impacted && remaining > 0f) return;
        remaining = fadeLength = Mathf.Max(.01f, duration);
    }
    public void Cancel()
    {
        RestoreZoom();
        if (group != null) group.alpha = 0f;
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
    }

    private void OnDisable() { RestoreZoom(); if (group != null) group.alpha = 0f; }
    private void OnDestroy() => RestoreZoom();

    private void UpdateZoom()
    {
        if (!dark || cam == null) return;
        if (!zoomCaptured)
        {
            if (zoomOwner != null && zoomOwner != this) zoomOwner.Cancel();
            zoomCamera = cam; zoomOrthographic = cam.orthographic;
            originalZoom = zoomOrthographic ? cam.orthographicSize : cam.fieldOfView;
            zoomCaptured = true; zoomOwner = this;
        }
        float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / .25f));
        if (remaining >= 0f) blend *= Mathf.Clamp01(remaining / fadeLength);
        float value = originalZoom * (1f - .18f * blend);
        if (zoomOrthographic) zoomCamera.orthographicSize = value;
        else zoomCamera.fieldOfView = value;
    }

    private void RestoreZoom()
    {
        if (!zoomCaptured || zoomOwner != this) return;
        if (zoomCamera != null)
        {
            if (zoomOrthographic) zoomCamera.orthographicSize = originalZoom;
            else zoomCamera.fieldOfView = originalZoom;
        }
        zoomOwner = null;
    }

    private void LateUpdate()
    {
        Step(Time.unscaledDeltaTime);
    }

    private void Step(float dt)
    {
        age += dt;
        if (owner == null || !owner.gameObject.activeInHierarchy || (ownerStats != null && ownerStats.IsDead))
        { Cancel(); return; }
        if (!impacted && (target == null || !target.gameObject.activeInHierarchy || (targetStats != null && targetStats.IsDead)))
        { Cancel(); return; }
        if (cam == null) { Cancel(); return; }
        UpdateZoom();
        if (target != null)
        {
            Vector3 point = cam.WorldToScreenPoint(target.transform.position + Vector3.up * .3f);
            mark.position = point;
            mark.gameObject.SetActive(point.z > 0f);
        }
        if (dust != null)
        {
            dustAge += dt;
            dust.position = cam.WorldToScreenPoint(dustOrigin);
            float t = Mathf.Clamp01(dustAge / .5f);
            for (int i = 0; i < dust.childCount; i++)
            {
                var chip = (RectTransform)dust.GetChild(i);
                float angle = i * 137.5f * Mathf.Deg2Rad;
                chip.anchoredPosition = (new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * .4f) * (12 + i % 5 * 5) + dustDirection * 24f) * t;
                chip.localScale = Vector3.one * (1f + t * .5f);
                chip.GetComponent<UnityEngine.UI.Image>().color = new Color(.48f, .43f, .35f, .6f * (1f - t));
            }
            if (t >= 1f) dust.gameObject.SetActive(false);
        }
        float settle = Mathf.SmoothStep(1.3f, 1f, Mathf.Clamp01(age / .18f));
        mark.localScale = Vector3.one * settle;
        if (shade != null) shade.color = new Color(0, 0, 0, .38f * Mathf.Clamp01(age / .15f));
        if (remaining < 0) return;
        remaining -= dt;
        float progress = 1f - Mathf.Clamp01(remaining / fadeLength);
        group.alpha = Mathf.Min(Mathf.Clamp01(age / .08f), 1f - progress);
        if (impacted)
            for (int i = 0; i < sparks.Length; i++)
            {
                float angle = (i * 137.5f % 56f - 28f) * Mathf.Deg2Rad;
                Vector2 perpendicular = new Vector2(-impactDirection.y, impactDirection.x);
                Vector2 direction = impactDirection * Mathf.Cos(angle) + perpendicular * Mathf.Sin(angle);
                sparks[i].anchoredPosition = direction * (8f + progress * (90f + i % 7 * 10f));
            }
        if (remaining <= 0) Cancel();
    }
}
