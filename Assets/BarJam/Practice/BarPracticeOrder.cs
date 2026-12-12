using UnityEngine;

namespace BarJam
{
    public sealed class BarPracticeOrder : MonoBehaviour
    {
        [SerializeField] private BarTarget bottle;
        [SerializeField] private BarRunState drinkPenaltyReceiver;
        [SerializeField] private GameObject drinkingIndicator;
        [SerializeField, Min(0f)] private float timeBeforeDrinking = 7f;
        [SerializeField, Min(0.01f)] private float drinkingDuration = 2f;
        [SerializeField, Min(0f)] private float timeBeforeRefill = 1.8f;

        private float bottleAge;
        private float emptyTime;

        private void Update()
        {
            if (drinkPenaltyReceiver != null && drinkPenaltyReceiver.IsGameOver)
                return;

            float deltaTime = Time.deltaTime;
            if (!bottle.gameObject.activeSelf)
            {
                if (drinkingIndicator != null)
                    drinkingIndicator.SetActive(false);

                emptyTime += deltaTime;
                if (emptyTime >= timeBeforeRefill)
                {
                    bottleAge = 0f;
                    emptyTime = 0f;
                    bottle.gameObject.SetActive(true);
                }

                return;
            }

            if (drinkPenaltyReceiver == null)
                return;

            float previousDrinkTime = Mathf.Clamp(bottleAge - timeBeforeDrinking, 0f, drinkingDuration);
            bottleAge += deltaTime;
            float drinkTime = Mathf.Clamp(bottleAge - timeBeforeDrinking, 0f, drinkingDuration);
            if (bottle.Kind == BarTarget.TargetKind.Alcohol)
                drinkPenaltyReceiver.ReportDrinking(drinkTime - previousDrinkTime);
            if (drinkingIndicator != null)
                drinkingIndicator.SetActive(drinkTime > 0f && drinkTime < drinkingDuration);

            if (drinkTime >= drinkingDuration)
                bottle.gameObject.SetActive(false);
        }
    }
}
