using System.Collections.Generic;
using UnityEngine;

namespace BarJam
{
    /// <summary>
    /// Makes the emissive parts of a model cycle through the rainbow (the invincibility star look).
    /// Only the materials that already have an emission are changed; the intensity is kept.
    /// </summary>
    public sealed class EmissiveCycle : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float cyclesPerSecond = 1.6f;
        [SerializeField] private Light colorLight;

        private struct Slot { public Renderer renderer; public int index; public float intensity; }
        private readonly List<Slot> slots = new List<Slot>();
        private MaterialPropertyBlock block;
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !m.HasProperty(EmissionColor) || !m.IsKeywordEnabled("_EMISSION")) continue;
                    Color e = m.GetColor(EmissionColor);
                    float strength = Mathf.Max(e.r, e.g, e.b);
                    if (strength > 0.05f) slots.Add(new Slot { renderer = r, index = i, intensity = strength });
                }
            }
        }

        private void Update()
        {
            float hue = Mathf.Repeat(Time.unscaledTime * cyclesPerSecond, 1f);
            Color rainbow = Color.HSVToRGB(hue, 1f, 1f);
            foreach (var s in slots)
            {
                if (s.renderer == null) continue;
                s.renderer.GetPropertyBlock(block, s.index);
                block.SetColor(EmissionColor, rainbow * s.intensity);
                s.renderer.SetPropertyBlock(block, s.index);
            }
            if (colorLight != null) colorLight.color = rainbow;
        }

        public void SetLight(Light light) => colorLight = light;
    }
}
