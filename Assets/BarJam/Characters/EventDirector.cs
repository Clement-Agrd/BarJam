using System.Collections;
using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>
    /// Runs shot contests and barrel deliveries. Additional barrel events unlock over time and run independently.
    /// </summary>
    public class EventDirector : MonoBehaviour
    {
        public ShotContest shotContest;
        public BarrelEvent barrelEvent;
        [Tooltip("Pause between two deliveries (seconds).")]
        public Vector2 pause = new Vector2(5f, 10f);
        [Tooltip("Chance (0..1) that a barrel event is a water barrel (otherwise beer).")]
        [Range(0f, 1f)] public float waterBarrelShare = 0.2f;

        [Header("Room progression")]
        [SerializeField] private BarRunState run;
        [SerializeField] private BarrelEvent[] additionalBarrels;
        [SerializeField, Min(0f)] private float firstBarrelDelay = 30f;
        [SerializeField, Min(1f)] private float barrelUnlockInterval = 120f;
        [SerializeField] private Vector2 firstContestDelay = new Vector2(20f, 55f);
        [SerializeField] private Vector2 betweenContests = new Vector2(50f, 95f);

        private bool CanContinue => run == null || !run.IsGameOver;

        /// <summary>While true no new event starts (waiter mode runs its own).</summary>
        public bool paused;

        IEnumerator Start()
        {
            yield return null; yield return null; yield return null;
            if (shotContest != null) StartCoroutine(ScheduleContests());
            if (barrelEvent == null) yield break;

            if (additionalBarrels != null && additionalBarrels.Length > 0)
            {
                StartCoroutine(DeliverBarrels(barrelEvent, firstBarrelDelay));
                for (int i = 0; i < additionalBarrels.Length; i++)
                    if (additionalBarrels[i] != null) StartCoroutine(DeliverBarrels(additionalBarrels[i], barrelUnlockInterval * (i + 1)));
                yield break;
            }

            yield return DeliverBarrels(barrelEvent, Random.Range(pause.x, pause.y));
        }

        private IEnumerator DeliverBarrels(BarrelEvent delivery, float unlockAfter)
        {
            yield return new WaitForSeconds(unlockAfter);
            while (CanContinue)
            {
                while (shotContest != null && shotContest.IsRunning && CanContinue) yield return null;
                if (!CanContinue) yield break;

                while (paused && CanContinue) yield return null;
                yield return delivery.Run(Random.value < waterBarrelShare ? BarrelEvent.Kind.Water : BarrelEvent.Kind.Beer);
                yield return new WaitForSeconds(Random.Range(pause.x, pause.y));
            }
        }

        private IEnumerator ScheduleContests()
        {
            yield return new WaitForSeconds(RandomDelay(firstContestDelay));
            while (CanContinue && shotContest != null)
            {
                int previous = shotContest.StartedCount;
                while (paused && CanContinue) yield return null;
                yield return shotContest.RunEvent();
                float delay = shotContest.StartedCount > previous ? RandomDelay(betweenContests) : 1.5f;
                yield return new WaitForSeconds(delay);
            }
        }

        static float RandomDelay(Vector2 range) =>
            Random.Range(Mathf.Max(1f, Mathf.Min(range.x, range.y)), Mathf.Max(1f, Mathf.Max(range.x, range.y)));
    }
}
