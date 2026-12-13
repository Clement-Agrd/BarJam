using System;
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

        /// <summary>Waiter mode: the player serves the drinks. Customers drinking costs nothing, the gauge slowly drains instead.</summary>
        public bool WaiterMode { get; set; }
        [SerializeField, Min(0f)] private float waiterDrainPerSecond = 0.7f;
        [SerializeField, Min(0f)] private float bottleLostPenalty = 12f;
        public float ScoreBoostFactor => Time.unscaledTime < scoreBoostUntil ? scoreBoostFactor : 1f;
        public float ScoreBoostLeft => Mathf.Max(0f, scoreBoostUntil - Time.unscaledTime);
        public bool IsSomeoneDrinking => Time.time - lastDrinkTime < 0.12f;

        public event Action ScoredAtFullGauge;

        private void Awake()
        {
            Gauge = startingGauge;
        }

        public void ResolveShot(int alcohol, int water, int customers)
        {
            if (IsGameOver)
                return;

            bool wasFull = Gauge >= 100f;
            int previousScore = Score;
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
            if (wasFull && Gauge >= 100f && Score > previousScore)
                ScoredAtFullGauge?.Invoke();
        }

        /// <summary>Multiplies every score gain by "factor" for "seconds" (real time).</summary>
        public void StartScoreBoost(float seconds, float factor)
        {
            scoreBoostFactor = factor;
            scoreBoostUntil = Time.unscaledTime + seconds;
        }

        public void ResetStreak() => Streak = 0;

        /// <summary>Takes some of the gauge without touching the score (waiter mode: the tray was hit).</summary>
        public void Hurt(float amount) => Gauge = Mathf.Max(0f, Gauge - amount);

        public void SetGauge(float value) => Gauge = Mathf.Clamp(value, 0f, 100f);

        /// <summary>One of the player's bottles was broken (waiter mode).</summary>
        public void BottleLost()
        {
            if (IsGameOver) return;
            Streak = 0;
            Gauge = Mathf.Max(0f, Gauge - bottleLostPenalty);
        }

        private void Update()
        {
            if (WaiterMode && !IsGameOver)
                Gauge = Mathf.Max(0f, Gauge - waiterDrainPerSecond * Time.deltaTime);
        }

        public void ReportDrinking(float seconds)
        {
            if (WaiterMode || IsGameOver || seconds <= 0f)
                return;

            Streak = 0;
            lastDrinkTime = Time.time;
            Gauge = Mathf.Max(0f, Gauge - drinkingPenaltyPerSecond * seconds);
        }
    }
}
