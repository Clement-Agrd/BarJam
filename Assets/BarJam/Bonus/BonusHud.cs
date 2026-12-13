using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BarJam
{
    /// <summary>Shows the bonus announcement (big text in the middle) and the list of the active bonuses.</summary>
    public sealed class BonusHud : MonoBehaviour
    {
        [SerializeField] private Text announcement;
        [SerializeField] private Text effects;
        [SerializeField, Min(0.2f)] private float announceSeconds = 2.2f;

        private float announceStart = float.NegativeInfinity;

        public void Announce(string text, Color color)
        {
            announcement.text = text;
            announcement.color = color;
            announceStart = Time.unscaledTime;
            announcement.gameObject.SetActive(true);
        }

        public void SetEffects(IList<string> lines)
        {
            effects.text = lines.Count == 0 ? string.Empty : string.Join("\n", lines);
        }

        private void Update()
        {
            if (!announcement.gameObject.activeSelf) return;
            float t = (Time.unscaledTime - announceStart) / announceSeconds;
            if (t >= 1f) { announcement.gameObject.SetActive(false); return; }

            // quick pop, hold, then fade
            float pop = Mathf.Lerp(1.6f, 1f, Mathf.Clamp01(t / 0.12f));
            announcement.rectTransform.localScale = Vector3.one * pop;
            Color c = announcement.color; c.a = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
            announcement.color = c;
        }
    }
}
