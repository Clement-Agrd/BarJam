using UnityEngine;
using UnityEngine.UI;

namespace BarJam
{
    public sealed class BarPlayerHud : MonoBehaviour
    {
        [SerializeField] private BarRunState run;
        [SerializeField] private BarWeapons weapons;
        [SerializeField] private RectTransform gaugeFill;
        [SerializeField] private Text score;
        [SerializeField] private Text weapon;
        [SerializeField] private Text crosshair;
        [SerializeField] private Text drinking;
        [SerializeField] private Text finalScore;
        [SerializeField] private GameObject gameOver;

        private int displayedScore = -1;
        private int displayedStreak = -1;

        private void LateUpdate()
        {
            gaugeFill.anchorMax = new Vector2(run.Gauge / 100f, 1f);
            if (displayedScore != run.Score || displayedStreak != run.Streak)
            {
                displayedScore = run.Score;
                displayedStreak = run.Streak;
                score.text = $"{run.Score:N0} pts    ×{run.Multiplier}    Série {run.Streak}";
                finalScore.text = $"Score final  {run.Score:N0}";
            }

            weapon.text = weapons.WeaponName;
            crosshair.text = weapons.IsAiming ? "┼" : "+";
            crosshair.color = weapons.SecondsSinceImpact > 0.18f ? Color.white : weapons.LastShotResult switch
            {
                BarWeapons.ShotResult.Alcohol => new Color(0.47f, 1f, 0.49f),
                BarWeapons.ShotResult.Error => new Color(1f, 0.36f, 0.30f),
                _ => new Color(1f, 0.80f, 0.38f)
            };

            drinking.enabled = run.IsSomeoneDrinking && !run.IsGameOver;
            gameOver.SetActive(run.IsGameOver);
        }
    }
}
