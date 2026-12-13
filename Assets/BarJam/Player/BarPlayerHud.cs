using UnityEngine;
using UnityEngine.UI;

namespace BarJam
{
    public sealed class BarPlayerHud : MonoBehaviour
    {
        private const float ScorePopupDuration = 0.85f;
        private const float ScorePulseDuration = 0.38f;
        private static readonly Color ComboColor = new Color(1f, 0.78f, 0.34f);
        private static readonly Color GainColor = new Color(0.55f, 0.91f, 1f);

        [SerializeField] private BarRunState run;
        [SerializeField] private BarWeapons weapons;
        [SerializeField] private Text score;
        [SerializeField] private Text weapon;
        [SerializeField] private Text crosshair;
        [SerializeField] private Text drinking;
        [SerializeField] private GameObject drinkingPanel;
        [SerializeField] private GameObject controlsPanel;
        [SerializeField] private GameObject weaponHint;
        [SerializeField] private Text finalScore;
        [SerializeField] private GameObject gameOver;

        private int displayedScore = -1;
        private int displayedStreak = -1;
        private int displayedMultiplier = 1;
        private Text scoreGain;
        private Vector3 scoreRestScale;
        private float gainTime;
        private float pulseTime;
        private int popupPoints;
        private int popupMultiplier;

        private void Awake()
        {
            scoreRestScale = score.rectTransform.localScale;
            var popup = new GameObject("Gain de score", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            popup.layer = score.gameObject.layer;
            scoreGain = popup.GetComponent<Text>();
            RectTransform rect = scoreGain.rectTransform;
            rect.SetParent(score.transform.parent, false);
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(230f, 46f);
            scoreGain.font = score.font;
            scoreGain.fontSize = 25;
            scoreGain.fontStyle = FontStyle.Bold;
            scoreGain.alignment = TextAnchor.MiddleLeft;
            scoreGain.raycastTarget = false;
            scoreGain.enabled = false;
            ConfigureOutline(scoreGain, new Vector2(1.2f, -1.2f));
            ConfigureOutline(score, new Vector2(0.8f, -0.8f));
        }

        private void LateUpdate()
        {
            if (displayedScore != run.Score || displayedStreak != run.Streak)
            {
                if (displayedScore >= 0 && run.Score > displayedScore)
                    ShowScoreGain(run.Score - displayedScore, run.Multiplier > displayedMultiplier ? run.Multiplier : 0);

                displayedScore = run.Score;
                displayedStreak = run.Streak;
                displayedMultiplier = run.Multiplier;
                score.text = $"<size=27>{run.Score:N0}</size> <size=14>pts</size>\n" +
                    $"<size=15>Série {run.Streak}   <color=#9EE9FF>×{run.Multiplier}</color></size>";
                finalScore.text = $"Score final  {run.Score:N0}";
            }
            if (scoreGain.enabled)
                AnimateScore(Time.unscaledDeltaTime);

            weapon.text = weapons.WeaponName;

            // waiter mode: no control hints, the tray name sits in the middle of its plank
            bool serving = run.WaiterMode;
            if (controlsPanel != null) controlsPanel.SetActive(!serving);
            if (weaponHint != null) weaponHint.SetActive(!serving);
            weapon.rectTransform.anchoredPosition = new Vector2(0f, serving ? -38f : -20f);
            crosshair.text = weapons.IsAiming ? "┼" : "+";
            crosshair.color = weapons.SecondsSinceImpact > 0.18f ? Color.white : weapons.LastShotResult switch
            {
                BarWeapons.ShotResult.Alcohol => new Color(0.47f, 1f, 0.49f),
                BarWeapons.ShotResult.Error => new Color(1f, 0.36f, 0.30f),
                _ => new Color(1f, 0.80f, 0.38f)
            };

            bool someoneDrinks = run.IsSomeoneDrinking && !run.IsGameOver;
            drinking.enabled = someoneDrinks;
            if (drinkingPanel != null) drinkingPanel.SetActive(someoneDrinks);
            gameOver.SetActive(run.IsGameOver);
        }

        private static void ConfigureOutline(Text text, Vector2 distance)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.04f, 0.03f, 0.09f, 0.92f);
            outline.effectDistance = distance;
        }

        private void ShowScoreGain(int points, int multiplier)
        {
            popupPoints = (gainTime >= ScorePopupDuration * 0.5f ? popupPoints : 0) + points;
            if (multiplier > 0)
                popupMultiplier = multiplier;
            else if (gainTime < ScorePopupDuration * 0.5f)
                popupMultiplier = 0;

            scoreGain.text = popupMultiplier > 0
                ? $"+{popupPoints:N0}  <size=16>×{popupMultiplier} !</size>"
                : $"+{popupPoints:N0}";
            gainTime = ScorePopupDuration;
            pulseTime = ScorePulseDuration;
            scoreGain.enabled = true;
        }

        private void AnimateScore(float dt)
        {
            gainTime = Mathf.Max(0f, gainTime - dt);
            pulseTime = Mathf.Max(0f, pulseTime - dt);
            float progress = 1f - gainTime / ScorePopupDuration;
            float pulse = pulseTime / ScorePulseDuration;
            bool combo = popupMultiplier > 0;
            var accent = combo ? ComboColor : GainColor;
            score.color = Color.Lerp(Color.white, accent, pulse * 0.80f);
            score.rectTransform.localScale = scoreRestScale * (1f + (combo ? 0.22f : 0.12f) * pulse * pulse);
            scoreGain.rectTransform.anchoredPosition = new Vector2(14f + 22f * progress, -26f + 16f * progress);
            scoreGain.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (combo ? 9f : 4f) * (1f - progress));
            scoreGain.rectTransform.localScale = Vector3.one * (1f + 0.16f * pulse);
            accent.a = 1f - Mathf.InverseLerp(0.45f, 1f, progress);
            scoreGain.color = accent;
            scoreGain.enabled = gainTime > 0f;
        }
    }
}
