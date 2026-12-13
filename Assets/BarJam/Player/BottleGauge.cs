using UnityEngine;
using UnityEngine.UI;

namespace BarJam
{
    /// <summary>
    /// Bottle-shaped gauge: the liquid level follows the run gauge, the bottle shakes while it fills,
    /// the liquid turns red while it drains and the cork pops out when the bottle is full.
    /// </summary>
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
        [SerializeField] private Color normalColor = new Color(0.98f, 0.68f, 0.12f, 0.95f);
        [SerializeField] private Color drainColor = new Color(0.9f, 0.1f, 0.08f, 0.95f);
        [SerializeField, Min(1f)] private float levelSpeed = 45f;

        [Header("Shake")]
        [SerializeField, Min(0f)] private float shakePixels = 5f;
        [SerializeField, Min(0f)] private float shakeDegrees = 4f;
        [SerializeField, Min(1f)] private float shakeFrequency = 38f;

        [Header("Cork")]
        [SerializeField, Min(0f)] private float popSpeed = 620f;
        [SerializeField, Min(0f)] private float popGravity = 1700f;
        [SerializeField, Min(0f)] private float popSpin = 520f;
        [SerializeField, Min(0.1f)] private float repopDelay = 2.4f;

        private float level;           // displayed level, 0..100
        private float lastTarget;
        private float redness;
        private float shake;
        private bool full;
        private float nextPop;
        private bool flying;
        private Vector2 corkPosition;
        private Vector2 corkVelocity;
        private float corkAngle;
        private float corkSpin;
        private Vector2 corkRest;
        private float seed;

        private void Awake()
        {
            seed = Random.value * 100f;
            if (cork != null) corkRest = cork.anchoredPosition;
            if (run != null) level = lastTarget = run.Gauge;
        }

        private void Update()
        {
            if (run == null) return;
            float dt = Time.deltaTime;
            float target = run.Gauge;

            float change = target - lastTarget;
            lastTarget = target;
            if (change > 0.05f) shake = 1f;
            redness = change < -0.0001f
                ? Mathf.MoveTowards(redness, 1f, 8f * dt)
                : Mathf.MoveTowards(redness, 0f, 1.6f * dt);

            level = Mathf.MoveTowards(level, target, levelSpeed * dt);
            float v = Mathf.Clamp01(level / 100f);
            liquid.fillAmount = Mathf.Lerp(emptyFill, fullFill, v);
            liquid.color = Color.Lerp(normalColor, drainColor, redness);

            bool isFull = target >= 99.5f && level >= 99f;
            if (isFull && !full) { Pop(); nextPop = Time.time + repopDelay; }
            else if (isFull && Time.time >= nextPop && !flying) { Pop(); nextPop = Time.time + repopDelay; }
            if (!isFull && level < 94f && !flying) ResetCork();
            full = isFull;

            // pressure: constant tremble when nearly full, strong shake right after a rise
            float pressure = Mathf.InverseLerp(0.88f, 1f, v);
            shake = Mathf.MoveTowards(shake, 0f, 2.2f * dt);
            float amount = Mathf.Max(shake * (0.35f + 0.65f * v), pressure * 0.7f);
            float t = Time.time * shakeFrequency + seed;
            float nx = Mathf.PerlinNoise(t, 1.3f) * 2f - 1f;
            float ny = Mathf.PerlinNoise(2.7f, t) * 2f - 1f;
            float nr = Mathf.PerlinNoise(t * 0.8f, 5.1f) * 2f - 1f;
            visual.anchoredPosition = new Vector2(nx, ny) * shakePixels * amount;
            visual.localRotation = Quaternion.Euler(0f, 0f, nr * shakeDegrees * amount);

            UpdateCork(dt, pressure);
        }

        private void Pop()
        {
            if (cork == null) return;
            flying = true;
            corkPosition = Vector2.zero;
            corkVelocity = new Vector2(Random.Range(-90f, 90f), popSpeed * Random.Range(0.85f, 1.1f));
            corkSpin = Random.Range(-1f, 1f) * popSpin;
            shake = 1f;
        }

        private void UpdateCork(float dt, float pressure)
        {
            if (cork == null) return;
            if (flying)
            {
                corkVelocity.y -= popGravity * dt;
                corkPosition += corkVelocity * dt;
                corkAngle += corkSpin * dt;
                if (corkPosition.y <= 0f && corkVelocity.y < 0f)
                {
                    flying = false;
                    corkPosition = Vector2.zero;
                    corkAngle = 0f;
                }
            }
            else if (pressure > 0f)
            {
                // the cork trembles on the neck before it pops
                float t = Time.time * 55f + seed;
                corkPosition = new Vector2(0f, (Mathf.PerlinNoise(t, 0.4f) * 2f - 1f) * 3f * pressure + 2f * pressure);
                corkAngle = (Mathf.PerlinNoise(0.9f, t) * 2f - 1f) * 7f * pressure;
            }
            cork.anchoredPosition = corkRest + corkPosition;
            cork.localRotation = Quaternion.Euler(0f, 0f, corkAngle);
        }

        private void ResetCork()
        {
            corkPosition = Vector2.zero;
            corkAngle = 0f;
        }
    }
}
