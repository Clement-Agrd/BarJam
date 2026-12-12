using System.Collections;
using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>
    /// Chooses which event happens next, one at a time: the barrel events (water or beer) are frequent,
    /// the shot contest is rarer. The first event is the shot contest (the waiter spawns carrying the board).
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

        IEnumerator Start()
        {
            yield return null; yield return null; yield return null;
            if (shotContestFirst && shotContest != null) yield return shotContest.RunEvent();
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(pause.x, pause.y));
                if (barrelEvent != null && (shotContest == null || Random.value < barrelShare))
                    yield return barrelEvent.Run(Random.value < waterBarrelShare ? BarrelEvent.Kind.Water : BarrelEvent.Kind.Beer);
                else if (shotContest != null)
                    yield return shotContest.RunEvent();
            }
        }
    }
}
