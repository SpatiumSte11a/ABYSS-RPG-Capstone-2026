using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // Background motion for the main menu: rising embers, drifting fog, a pulsing abyss glow,
    // flickering torches and a floating logo. Purely cosmetic; uses unscaled time.
    public sealed class MainMenuAmbience : MonoBehaviour
    {
        [Header("Embers")]
        public RectTransform emberLayer;
        [Min(0)] public int emberCount = 48;
        public Color[] emberColors =
        {
            new Color(0.92f, 0.81f, 0.7f),
            new Color(0.62f, 0.55f, 1f),
            new Color(0.82f, 0.45f, 0.95f)
        };
        [Min(1)] public float pixelSize = 3f;

        [Header("Fog")]
        public RawImage[] fogLayers;
        public float[] fogSpeeds = { 0.012f, -0.02f };

        [Header("Glow")]
        public Graphic abyssGlow;
        [Range(0, 1)] public float glowAlpha = 0.5f;
        [Range(0, 1)] public float glowPulse = 0.12f;

        [Header("Torches")]
        public Graphic[] torchGlows;

        [Header("Logo")]
        public RectTransform logo;
        public float logoBobHeight = 6f;

        private struct Ember
        {
            public RectTransform rect;
            public Image image;
            public Vector2 position;
            public float speed, sway, phase, life, maxLife;
        }

        private Ember[] embers;
        private Vector2 logoBase;
        private float[] torchBaseAlpha;

        private void Start()
        {
            if (logo != null) logoBase = logo.anchoredPosition;
            if (torchGlows != null)
            {
                torchBaseAlpha = new float[torchGlows.Length];
                for (int i = 0; i < torchGlows.Length; i++)
                    torchBaseAlpha[i] = torchGlows[i] != null ? torchGlows[i].color.a : 0f;
            }
            CreateEmbers();
        }

        private void CreateEmbers()
        {
            if (emberLayer == null) return;
            embers = new Ember[emberCount];
            for (int i = 0; i < emberCount; i++)
            {
                var obj = new GameObject("Ember", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                obj.transform.SetParent(emberLayer, false);
                var image = obj.GetComponent<Image>();
                image.raycastTarget = false;
                var rect = (RectTransform)obj.transform;
                float size = pixelSize * (Random.value < 0.25f ? 2f : 1f);
                rect.sizeDelta = new Vector2(size, size);
                embers[i] = new Ember { rect = rect, image = image };
                Respawn(ref embers[i], Random.value);
            }
        }

        private void Respawn(ref Ember ember, float progress)
        {
            Rect area = emberLayer.rect;
            ember.maxLife = Random.Range(5f, 11f);
            ember.life = ember.maxLife * progress;
            ember.speed = Random.Range(18f, 55f);
            ember.sway = Random.Range(6f, 22f);
            ember.phase = Random.Range(0f, Mathf.PI * 2f);
            // progress > 0 scatters the first wave across the screen instead of starting at the bottom.
            ember.position = new Vector2(Random.Range(area.xMin, area.xMax),
                Mathf.Lerp(area.yMin - 10f, area.yMax, progress * 0.8f));
            ember.image.color = emberColors.Length > 0 ? emberColors[Random.Range(0, emberColors.Length)] : Color.white;
        }

        private void Update()
        {
            float time = Time.unscaledTime;
            float delta = Time.unscaledDeltaTime;
            UpdateEmbers(time, delta);

            if (fogLayers != null)
            {
                for (int i = 0; i < fogLayers.Length; i++)
                {
                    if (fogLayers[i] == null) continue;
                    float speed = i < fogSpeeds.Length ? fogSpeeds[i] : 0.01f;
                    var uv = fogLayers[i].uvRect;
                    uv.x = Mathf.Repeat(uv.x + speed * delta, 1f);
                    fogLayers[i].uvRect = uv;
                }
            }

            if (abyssGlow != null)
            {
                var color = abyssGlow.color;
                color.a = glowAlpha + Mathf.Sin(time * 0.9f) * glowPulse;
                abyssGlow.color = color;
            }

            if (torchGlows != null && torchBaseAlpha != null)
            {
                for (int i = 0; i < torchGlows.Length; i++)
                {
                    if (torchGlows[i] == null) continue;
                    float flicker = Mathf.PerlinNoise(time * 4f, i * 7.3f);
                    var color = torchGlows[i].color;
                    color.a = torchBaseAlpha[i] * Mathf.Lerp(0.55f, 1.15f, flicker);
                    torchGlows[i].color = color;
                }
            }

            if (logo != null)
                logo.anchoredPosition = logoBase + Vector2.up * Mathf.Round(Mathf.Sin(time * 1.1f) * logoBobHeight);
        }

        private void UpdateEmbers(float time, float delta)
        {
            if (embers == null) return;
            Rect area = emberLayer.rect;
            for (int i = 0; i < embers.Length; i++)
            {
                ref Ember ember = ref embers[i];
                ember.life += delta;
                ember.position.y += ember.speed * delta;
                if (ember.life >= ember.maxLife || ember.position.y > area.yMax)
                {
                    Respawn(ref ember, 0f);
                    continue;
                }

                float t = ember.life / ember.maxLife;
                float x = ember.position.x + Mathf.Sin(time * 0.8f + ember.phase) * ember.sway;
                // Snap to the pixel grid so embers match the pixel-art scale.
                ember.rect.anchoredPosition = new Vector2(
                    Mathf.Round(x / pixelSize) * pixelSize,
                    Mathf.Round(ember.position.y / pixelSize) * pixelSize);
                var color = ember.image.color;
                color.a = Mathf.Sin(t * Mathf.PI) * 0.85f;
                ember.image.color = color;
            }
        }
    }
}
