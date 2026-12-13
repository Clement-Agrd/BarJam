using System.Collections;
using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>From time to time a bonus waiter comes into the room. There is never more than one.</summary>
    public sealed class BonusDirector : MonoBehaviour
    {
        [SerializeField] private BonusWaiter waiterPrefab;
        [SerializeField] private BonusManager manager;
        [Tooltip("A normal waiter of the scene: the bonus waiter copies his obstacles.")]
        [SerializeField] private WaiterServing template;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private Transform[] tourPoints;
        [SerializeField, Min(0.1f)] private float walkSpeed = 1.5f;
        [Tooltip("World area (x, z) where he strolls.")]
        [SerializeField] private Rect zone = new Rect(-16f, -14f, 13f, 11.5f);
        [SerializeField] private BarRunState run;

        [Header("Timing (seconds)")]
        [SerializeField, Min(0f)] private float firstDelay = 12f;
        [Tooltip("Fixed interval between spawns. Zero uses the pause after each visit.")]
        [SerializeField, Min(0f)] private float spawnInterval;
        [SerializeField] private Vector2 pause = new Vector2(25f, 45f);
        [SerializeField, Min(5f)] private float stayTime = 35f;

        public bool WaiterPresent => FindAnyObjectByType<BonusWaiter>() != null;

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(firstDelay);
            if (spawnInterval > 0f)
            {
                var interval = new WaitForSeconds(spawnInterval);
                while (run == null || !run.IsGameOver)
                {
                    Spawn();
                    yield return interval;
                }
                yield break;
            }

            while (true)
            {
                while (WaiterPresent) yield return null;
                if (run != null && run.IsGameOver) yield break;
                Spawn();
                // wait until he is gone (left or shot), then the pause starts
                while (WaiterPresent) yield return null;
                yield return new WaitForSeconds(Random.Range(pause.x, pause.y));
            }
        }

        /// <summary>Brings the bonus waiter in, unless one is already there.</summary>
        public BonusWaiter Spawn()
        {
            if (WaiterPresent || waiterPrefab == null || template == null || spawnPoint == null ||
                (run != null && run.IsGameOver))
                return null;
            var w = Instantiate(waiterPrefab, spawnPoint.position, spawnPoint.rotation);
            w.transform.localScale = template.transform.localScale;
            var serving = w.GetComponent<WaiterServing>();
            serving.holdServing = true;
            serving.drinkPrefabs = template.drinkPrefabs;
            serving.extraObstacles = template.extraObstacles;
            serving.obstacleMargin = template.obstacleMargin;
            serving.walkSpeed = walkSpeed;
            if (tourPoints != null && tourPoints.Length > 0) serving.noShove = true;
            serving.AssignDoor(spawnPoint.GetComponentInParent<WaiterDoor>());
            w.manager = manager;
            w.zone = zone;
            w.lifetime = stayTime;
            w.tourPoints = tourPoints;
            return w;
        }
    }
}
