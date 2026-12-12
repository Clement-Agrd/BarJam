using UnityEngine;

namespace BarJam.Characters
{
    public sealed class CustomerArrival : MonoBehaviour
    {
        [SerializeField] private BarRunState run;
        [SerializeField] private CustomerTable[] tables;
        [SerializeField, Min(0)] private int startingTables = 3;
        [SerializeField, Min(1f)] private float fullRoomAfter = 240f;

        private int occupiedTables;
        private int initialCount;
        private float startTime;

        private void Awake()
        {
            if (tables == null || tables.Length == 0)
            {
                enabled = false;
                return;
            }

            initialCount = Mathf.Clamp(startingTables, 0, tables.Length);
            occupiedTables = initialCount;
            for (int i = 0; i < tables.Length; i++)
                SetOccupied(tables[i], i < initialCount);
        }

        private void Start()
        {
            startTime = Time.time;
        }

        private void Update()
        {
            if (run != null && run.IsGameOver)
            {
                enabled = false;
                return;
            }

            float progress = Mathf.Clamp01((Time.time - startTime) / fullRoomAfter);
            int targetCount = initialCount + Mathf.FloorToInt(progress * (tables.Length - initialCount));
            while (occupiedTables < targetCount)
                SetOccupied(tables[occupiedTables++], true);

            if (occupiedTables == tables.Length)
                enabled = false;
        }

        private static void SetOccupied(CustomerTable table, bool occupied)
        {
            if (table == null)
                return;

            foreach (VikingDrinker customer in table.seats)
                if (customer != null) customer.gameObject.SetActive(occupied);
        }
    }
}
