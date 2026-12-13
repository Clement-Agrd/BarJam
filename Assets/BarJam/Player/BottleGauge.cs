using UnityEngine;
using UnityEngine.UI;

namespace BarJam
{
    public sealed class BottleGauge : MonoBehaviour
    {
        [SerializeField] private BarRunState run;
        [SerializeField] private RectTransform visual;
        [SerializeField] private Image liquid;
        [SerializeField] private RectTransform cork;

        [Header("Liquid")]
        [Tooltip("Fill amount of the liquid sprite when the gauge is empty / full.")]
        [SerializeField, Range(0f, 1f)] private float emptyFill = 0.078f;
        [SerializeField, Range(0f, 1f)] private float fullFill = 0.80f;
        [SerializeField] private Color normalColor = new Color(0.13f, 0.54f, 0.98f, 0.95f);
        [SerializeField] private Color drainColor = new Color(0.9f, 0.1f, 0.08f, 0.95f);
        [SerializeField, Min(1f)] private float levelSpeed = 45f;

        [Header("Shake")]
        [SerializeField, Min(0f)] private float shakePixels = 5f;
        [SerializeField, Min(0f)] private float shakeDegrees = 4f;
        [SerializeField, Min(1f)] private float shakeFrequency = 38f;

        [Header("Cork")]
        [SerializeField, Min(0.1f)] private float popDuration = 0.65f;
        [SerializeField, Min(0f)] private float popHeight = 25f;

        private BottleLiquidSurface surface;
        private BottleSplash splash;
        private Vector2 visualRest;
        private Quaternion visualRestRotation;
        private Vector2 corkRest;
        private Quaternion corkRestRotation;
        private float level;
        private float lastTarget;
        private float redness;
        private float shake;
        private float slosh;
        private float corkElapsed;
        private float corkDrift;
        private float corkTurn;
        private bool flying;
        private float seed;

        private void Awake()
        {
            seed = Random.value * 100f;
            visualRest = visual.anchoredPosition;
            visualRestRotation = visual.localRotation;
            corkRest = cork.anchoredPosition;
            corkRestRotation = cork.localRotation;

            liquid.type = Image.Type.Simple;
            liquid.useSpriteMesh = false;
            surface = liquid.gameObject.AddComponent<BottleLiquidSurface>();

            var spray = new GameObject("Éclaboussures", typeof(RectTransform), typeof(CanvasRenderer), typeof(BottleSplash));
            spray.layer = visual.gameObject.layer;
            var sprayRect = (RectTransform)spray.transform;
            sprayRect.SetParent(visual, false);
            sprayRect.anchorMin = cork.anchorMin;
            sprayRect.anchorMax = cork.anchorMax;
            sprayRect.anchoredPosition = corkRest + Vector2.down * 5f;
            splash = spray.GetComponent<BottleSplash>();
            splash.raycastTarget = false;
            splash.color = normalColor;
        }

        private void OnEnable()
        {
            if (run != null)
                run.ScoredAtFullGauge += Pop;
        }

        private void OnDisable()
        {
            if (run != null)
                run.ScoredAtFullGauge -= Pop;
        }

        private void Start()
        {
            if (run != null)
                level = lastTarget = run.Gauge;
            surface.SetLevel(Mathf.Lerp(emptyFill, fullFill, level / 100f), 0f, 0f, 0f);
        }

        private void LateUpdate()
        {
            if (run == null || Time.timeScale <= 0f)
                return;

            float dt = Time.unscaledDeltaTime;
            float target = run.Gauge;
            float change = target - lastTarget;
            lastTarget = target;
            if (change > 0.05f)
                shake = 1f;
            redness = change < -0.0001f
                ? Mathf.MoveTowards(redness, 1f, 8f * dt)
                : Mathf.MoveTowards(redness, 0f, 1.6f * dt);

            float previousLevel = level;
            level = Mathf.MoveTowards(level, target, levelSpeed * dt);
            float fraction = Mathf.Clamp01(level / 100f);
            float pressure = Mathf.InverseLerp(0.88f, 1f, fraction);
            shake = Mathf.MoveTowards(shake, 0f, 2.2f * dt);
            float amount = Mathf.Max(shake * (0.35f + 0.65f * fraction), pressure * 0.7f);
            float time = Time.unscaledTime;
            float noiseTime = time * shakeFrequency + seed;
            float nx = Mathf.PerlinNoise(noiseTime, 1.3f) * 2f - 1f;
            float ny = Mathf.PerlinNoise(2.7f, noiseTime) * 2f - 1f;
            float nr = Mathf.PerlinNoise(noiseTime * 0.8f, 5.1f) * 2f - 1f;
            float bottleAngle = nr * shakeDegrees * amount;
            visual.anchoredPosition = visualRest + new Vector2(nx, ny) * shakePixels * amount;
            visual.localRotation = visualRestRotation * Quaternion.Euler(0f, 0f, bottleAngle);

            float rise = Mathf.Clamp01((level - previousLevel) / Mathf.Max(levelSpeed * dt, 0.001f));
            slosh = Mathf.MoveTowards(slosh, Mathf.Max(rise, amount * 0.65f), (rise > slosh ? 8f : 2f) * dt);
            float tilt = -Mathf.Tan(bottleAngle * Mathf.Deg2Rad) * liquid.rectTransform.rect.width;
            surface.SetLevel(Mathf.Lerp(emptyFill, fullFill, fraction), time, slosh, tilt);
            liquid.color = Color.Lerp(normalColor, drainColor, redness);

            UpdateCork(dt, pressure, time);
            splash.Advance(dt);
        }

        private void Pop()
        {
            shake = 1f;
            slosh = 1f;
            splash.Emit();
            if (flying)
                return;

            flying = true;
            corkElapsed = 0f;
            // The gauge sits near the screen edge. Send the cork sideways so the hop stays visible.
            corkDrift = Random.Range(36f, 49f);
            corkTurn = Random.Range(48f, 72f);
        }

        private void UpdateCork(float dt, float pressure, float time)
        {
            if (flying)
            {
                corkElapsed += dt;
                float progress = corkElapsed / popDuration;
                if (progress < 1f)
                {
                    float swing = Mathf.Sin(progress * Mathf.PI);
                    float height = 4f * popHeight * progress * (1f - progress);
                    var offset = new Vector2(-corkDrift * swing, height);
                    cork.anchoredPosition = corkRest + offset;
                    cork.localRotation = corkRestRotation * Quaternion.Euler(0f, 0f, corkTurn * swing);
                    return;
                }

                flying = false;
            }

            float t = time * 55f + seed;
            float bob = (Mathf.PerlinNoise(t, 0.4f) * 2f - 1f) * 2.5f * pressure;
            float angle = (Mathf.PerlinNoise(0.9f, t) * 2f - 1f) * 5f * pressure;
            cork.anchoredPosition = corkRest + Vector2.up * bob;
            cork.localRotation = corkRestRotation * Quaternion.Euler(0f, 0f, angle);
        }
    }
}
