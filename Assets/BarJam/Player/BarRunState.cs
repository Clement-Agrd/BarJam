using UnityEngine;

namespace BarJam
{
    [DisallowMultipleComponent]
    public sealed class BarRunState : MonoBehaviour
    {
        [SerializeField, Range(1f, 100f)] private float startingGauge = 70f;
        [SerializeField, Min(0f)] private float alcoholGain = 12f;
        [SerializeField, Min(0f)] private float waterPenalty = 15f;
        [SerializeField, Min(0f)] private float customerPenalty = 25f;
        [SerializeField, Min(0f)] private float drinkingPenaltyPerSecond = 10f;
        [SerializeField, Min(1)] private int pointsPerBottle = 100;
        [SerializeField, Min(1)] private int bottlesPerMultiplier = 3;
        [SerializeField, Min(1)] private int maxMultiplier = 5;

        private float lastDrinkTime = float.NegativeInfinity;
        private float scoreBoostUntil;
        private float scoreBoostFactor = 1f;

        public float Gauge { get; private set; }
        public int Score { get; private set; }
        public int Streak { get; private set; }
        public int Multiplier => Mathf.Min(1 + Streak / bottlesPerMultiplier, maxMultiplier);
        public bool IsGameOver => Gauge <= 0f;
        public float ScoreBoostFactor => Time.unscaledTime < scoreBoostUntil ? scoreBoostFactor : 1f;
        public float ScoreBoostLeft => Mathf.Max(0f, scoreBoostUntil - Time.unscaledTime);
        public bool IsSomeoneDrinking => Time.time - lastDrinkTime < 0.12f;

        private void Awake()
        {
            Gauge = startingGauge;
        }

        public void ResolveShot(int alcohol, int water, int customers)
        {
            if (IsGameOver)
                return;

            bool cleanShot = alcohol > 0 && water == 0 && customers == 0;
            if (cleanShot)
            {
                for (int i = 0; i < alcohol; i++)
                {
                    Streak++;
                    Score += Mathf.RoundToInt(pointsPerBottle * Multiplier * ScoreBoostFactor);
                }
            }
            else
            {
                Streak = 0;
                Score += Mathf.RoundToInt(pointsPerBottle * alcohol * ScoreBoostFactor);
            }

            Gauge = Mathf.Clamp(Gauge + alcoholGain * alcohol - waterPenalty * water - customerPenalty * customers, 0f, 100f);
        }

        /// <summary>Multiplies every score gain by "factor" for "seconds" (real time).</summary>
        public void StartScoreBoost(float seconds, float factor)
        {
            scoreBoostFactor = factor;
            scoreBoostUntil = Time.unscaledTime + seconds;
        }

        public void ReportDrinking(float seconds)
        {
            if (IsGameOver || seconds <= 0f)
                return;

            Streak = 0;
            lastDrinkTime = Time.time;
            Gauge = Mathf.Max(0f, Gauge - drinkingPenaltyPerSecond * seconds);
        }
    }
}
