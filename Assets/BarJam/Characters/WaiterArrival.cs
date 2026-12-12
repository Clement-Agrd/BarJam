using System.Collections;
using UnityEngine;

namespace BarJam.Characters
{
    public sealed class WaiterArrival : MonoBehaviour
    {
        [SerializeField] private BarRunState run;
        [SerializeField] private WaiterServing reinforcement;
        [SerializeField] private WaiterServing[] startingWaiters;
        [SerializeField] private Transform[] doors;
        [SerializeField, Min(0.1f)] private float arrivalInterval = 20f;
        [SerializeField, Min(1)] private int maximumWaiters = 7;

        private IEnumerator Start()
        {
            if (reinforcement == null || doors == null || doors.Length == 0)
                yield break;

            int waiterCount = startingWaiters?.Length ?? 0;
            var delay = new WaitForSeconds(arrivalInterval);
            while (waiterCount < maximumWaiters && (run == null || !run.IsGameOver))
            {
                yield return delay;
                if (run != null && run.IsGameOver)
                    yield break;

                Transform entrance = doors[waiterCount % doors.Length];
                var waiter = Instantiate(reinforcement, entrance.position, entrance.rotation, transform);
                waiter.AssignDoor(entrance.GetComponentInParent<WaiterDoor>());
                waiter.name = $"Serveur {++waiterCount:00}";
                waiter.gameObject.SetActive(true);
            }
        }
    }
}
