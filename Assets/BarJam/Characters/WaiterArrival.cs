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
        [SerializeField, Min(1f)] private float speedRampDuration = 180f;
        [SerializeField, Min(1f)] private float maximumSpeedMultiplier = 1.65f;

        private float fullStaffSince = float.PositiveInfinity;
        internal float SpeedMultiplier => Mathf.Lerp(1f, maximumSpeedMultiplier,
            Mathf.Clamp01((Time.time - fullStaffSince) / speedRampDuration));

        private IEnumerator Start()
        {
            if (reinforcement == null || doors == null || doors.Length == 0)
                yield break;

            int waiterCount = startingWaiters?.Length ?? 0;
            if (startingWaiters != null)
                foreach (var waiter in startingWaiters)
                    if (waiter != null) waiter.AssignArrival(this);

            var delay = new WaitForSeconds(arrivalInterval);
            while (waiterCount < maximumWaiters && (run == null || !run.IsGameOver))
            {
                yield return delay;
                if (run != null && run.IsGameOver)
                    yield break;

                Transform entrance = doors[waiterCount % doors.Length];
                var waiter = Instantiate(reinforcement, entrance.position, entrance.rotation, transform);
                waiter.AssignDoor(entrance.GetComponentInParent<WaiterDoor>());
                waiter.AssignArrival(this);
                waiter.name = $"Serveur {++waiterCount:00}";
                waiter.gameObject.SetActive(true);
            }
            if (waiterCount >= maximumWaiters)
                fullStaffSince = Time.time;
        }
    }
}
