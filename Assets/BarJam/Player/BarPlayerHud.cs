using UnityEngine;
using UnityEngine.UI;

namespace BarJam
{
    public sealed class BarPlayerHud : MonoBehaviour
    {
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

        private void LateUpdate()
        {
            if (displayedScore != run.Score || displayedStreak != run.Streak)
            {
                displayedScore = run.Score;
                displayedStreak = run.Streak;
                score.text = $"{run.Score:N0} points\nStreak {run.Streak}   (x{run.Multiplier})";
                finalScore.text = $"You finish with {run.Score:N0} points";
            }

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
    }
}
