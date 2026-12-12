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
        [Tooltip("Chance (0..1) that the next event is a barrel event instead of the shot contest.")]
        [Range(0f, 1f)] public float barrelShare = 0.75f;
        [Tooltip("Pause between two events (seconds).")]
        public Vector2 pause = new Vector2(5f, 10f);
        public bool shotContestFirst = true;
        [Tooltip("Chance (0..1) that a barrel event is a water barrel (otherwise beer).")]
        [Range(0f, 1f)] public float waterBarrelShare = 0.2f;

        [Header("Room progression")]
        [SerializeField] private BarRunState run;
        [SerializeField] private BarrelEvent[] additionalBarrels;
        [SerializeField, Min(0f)] private float firstBarrelDelay = 30f;
        [SerializeField, Min(1f)] private float barrelUnlockInterval = 120f;
        [SerializeField, Min(1f)] private float contestInterval = 85f;

        private bool contestRunning;
        private bool CanContinue => run == null || !run.IsGameOver;

        IEnumerator Start()
        {
            yield return null; yield return null; yield return null;
            if (barrelEvent != null && additionalBarrels != null && additionalBarrels.Length > 0)
            {
                StartCoroutine(DeliverBarrels(barrelEvent, firstBarrelDelay));
                for (int i = 0; i < additionalBarrels.Length; i++)
                    if (additionalBarrels[i] != null) StartCoroutine(DeliverBarrels(additionalBarrels[i], barrelUnlockInterval * (i + 1)));

                if (shotContest == null) yield break;
                if (shotContestFirst) yield return RunContest();
                var contestDelay = new WaitForSeconds(contestInterval);
                while (CanContinue && !shotContest.HasStarted)
                {
                    yield return contestDelay;
                    if (CanContinue) yield return RunContest();
                }
                yield break;
            }

            if (shotContestFirst && shotContest != null) yield return shotContest.RunEvent();
            while (CanContinue)
            {
                yield return new WaitForSeconds(Random.Range(pause.x, pause.y));
                if (!CanContinue) yield break;
                if (barrelEvent != null && (shotContest == null || shotContest.HasStarted || Random.value < barrelShare))
                    yield return barrelEvent.Run(Random.value < waterBarrelShare ? BarrelEvent.Kind.Water : BarrelEvent.Kind.Beer);
                else if (shotContest != null && !shotContest.HasStarted)
                    yield return shotContest.RunEvent();
            }
        }

        private IEnumerator DeliverBarrels(BarrelEvent delivery, float unlockAfter)
        {
            yield return new WaitForSeconds(unlockAfter);
            while (CanContinue)
            {
                while (contestRunning && CanContinue) yield return null;
                if (!CanContinue) yield break;

                yield return delivery.Run(Random.value < waterBarrelShare ? BarrelEvent.Kind.Water : BarrelEvent.Kind.Beer);
                yield return new WaitForSeconds(Random.Range(pause.x, pause.y));
            }
        }

        private IEnumerator RunContest()
        {
            if (shotContest.HasStarted) yield break;
            contestRunning = true;
            yield return shotContest.RunEvent();
            contestRunning = false;
        }
    }
}
