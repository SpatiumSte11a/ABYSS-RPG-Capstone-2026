using UnityEngine;
using UnityEngine.Rendering;

// Presentation only: endpoints come from the existing telegraph. No hit detection or turn changes.
public sealed class GolemBeamView : MonoBehaviour
{
    [SerializeField] private Material material;
    [SerializeField, Min(0.05f)] private float beamWidth = 0.65f;
    [SerializeField, Min(0.05f)] private float duration = 0.38f;
    [SerializeField] private Color edgeColor = new Color(0.84f, 0.54f, 0.22f, 1f);
    [SerializeField] private Color lightColor = new Color(1f, 0.87f, 0.55f, 1f);
    [SerializeField] private Color coreColor = new Color(1f, 0.99f, 0.9f, 1f);
    [SerializeField] private string sortingLayer = "Effects";
    [SerializeField] private int sortingOrder = 15;

    private LineRenderer halo, edge, light, core;
    private LineRenderer[] streaks;
    private Vector3 start, end, direction, normal;
    private float age;
    private bool charging;

    public void Play(Vector3 from, Vector3 to, bool charge)
    {
        start = from;
        end = to;
        direction = (end - start).normalized;
        normal = new Vector3(-direction.y, direction.x, 0f);
        charging = charge;
        age = 0f;
        halo = MakeLine("Soft edge", 0);
        edge = MakeLine("Gold rim", 1);
        light = MakeLine("Light", 2);
        core = MakeLine("White core", 3);
        streaks = new LineRenderer[charge ? 5 : 12];
        for (int i = 0; i < streaks.Length; i++) streaks[i] = MakeLine("Spark " + i, 4);
        Draw();
    }

    private LineRenderer MakeLine(string label, int order)
    {
        var child = new GameObject(label);
        child.transform.SetParent(transform, false);
        var line = child.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.useWorldSpace = true;
        line.positionCount = 5;
        line.numCapVertices = 0;
        line.numCornerVertices = 0;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sortingLayerName = sortingLayer;
        line.sortingOrder = sortingOrder + order;
        line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.12f), new Keyframe(0.025f, 1f),
            new Keyframe(0.975f, 1f), new Keyframe(1f, 0.12f));
        return line;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (!charging && age >= duration) { Destroy(gameObject); return; }
        Draw();
    }

    private static void SetLine(LineRenderer line, Vector3 from, Vector3 to, float width, Color tint, float alpha)
    {
        line.SetPosition(0, from);
        line.SetPosition(1, Vector3.Lerp(from, to, 0.025f));
        line.SetPosition(2, Vector3.Lerp(from, to, 0.5f));
        line.SetPosition(3, Vector3.Lerp(from, to, 0.975f));
        line.SetPosition(4, to);
        line.widthMultiplier = width;
        tint.a *= alpha;
        line.startColor = tint;
        line.endColor = tint;
    }

    private void Draw()
    {
        if (core == null) return;
        float phase = Mathf.Clamp01(age / duration);
        float pulse = 0.7f + 0.3f * Mathf.Sin(age * 9f);
        float fade = charging ? 1f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 1f, phase));
        float width = charging ? beamWidth * 0.045f * pulse : beamWidth * Mathf.Lerp(1f, 0.18f, phase * phase);
        SetLine(halo, start, end, width * 1.65f, edgeColor, fade * (charging ? 0.08f : 0.14f));
        SetLine(edge, start, end, width, edgeColor, fade * (charging ? 0.35f : 0.8f));
        SetLine(light, start, end, width * 0.7f, lightColor, fade * (charging ? 0.45f : 0.95f));
        SetLine(core, start, end, width * 0.28f, coreColor, fade);

        for (int i = 0; i < streaks.Length; i++)
        {
            float seed = (i + 0.5f) / streaks.Length;
            Vector3 from, to;
            float alpha;
            if (charging)
            {
                float t = Mathf.Repeat(age * 1.3f + seed, 1f);
                float angle = seed * Mathf.PI * 2f;
                Vector3 radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                from = start + radial * (0.65f * (1f - t));
                to = start + radial * (0.65f * Mathf.Max(0f, 0.78f - t));
                alpha = Mathf.Sin(t * Mathf.PI) * 0.8f;
            }
            else
            {
                float side = i % 2 == 0 ? 1f : -1f;
                from = Vector3.Lerp(start, end, seed) + direction * (phase * 0.65f)
                    + normal * (side * beamWidth * (0.3f + phase * 0.4f));
                to = from + direction * (0.1f + phase * 0.25f);
                alpha = fade * 0.7f;
            }
            SetLine(streaks[i], from, to, charging ? 0.025f : 0.035f, lightColor, alpha);
        }
    }
}
