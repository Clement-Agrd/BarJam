using System.Collections.Generic;
using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>
    /// A table where waiters put drinks and vikings (the seats) drink them.
    /// The table top is the renderer of this object (or the one assigned in "top").
    /// </summary>
    public class CustomerTable : MonoBehaviour
    {
        public Renderer top;
        [Tooltip("Customers standing around the table (they drink what is within reach).")]
        public List<VikingDrinker> seats = new List<VikingDrinker>();
        [Tooltip("Oldest drinks disappear beyond this count.")]
        public int maxDrinks = 10;
        [Tooltip("Margin kept from the table edge.")]
        public float edgeMargin = 0.25f;

        /// <summary>An event is using this table: waiters do not serve it.</summary>
        public bool eventLock;

        public readonly List<GameObject> drinks = new List<GameObject>();
        [SerializeField] private GameObject[] startingDrinks;

        void Awake()
        {
            if (startingDrinks == null) return;
            foreach (var drink in startingDrinks)
                if (drink != null) AddDrink(drink);
        }

        /// <summary>Everything on the table disappears (shrinks away).</summary>
        public void ClearDrinks()
        {
            foreach (var d in drinks.ToArray()) if (d != null) StartCoroutine(Vanish(d));
            drinks.Clear(); _reserved.Clear(); _reservedAt.Clear();
        }

        static System.Collections.IEnumerator Vanish(GameObject go)
        {
            Vector3 full = go.transform.localScale;
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                if (go == null) yield break;
                go.transform.localScale = full * (1f - Mathf.SmoothStep(0f, 1f, t / 0.3f));
                yield return null;
            }
            if (go != null) Destroy(go);
        }

        // spots a waiter is walking to: nobody else puts a drink there
        readonly List<Vector3> _reserved = new List<Vector3>();
        readonly List<float> _reservedAt = new List<float>();
        const float ReserveTime = 12f;

        Bounds TopBounds => (top != null ? top : GetComponentInChildren<Renderer>()).bounds;
        public Vector3 Center => TopBounds.center;
        public float TopY => TopBounds.max.y;
        public float Radius => Mathf.Min(TopBounds.size.x, TopBounds.size.z) * 0.5f;
        public bool HasCustomers => seats.Exists(customer => customer != null && customer.isActiveAndEnabled);

        public void AddDrink(GameObject d)
        {
            drinks.RemoveAll(x => x == null);
            for (int i = _reserved.Count - 1; i >= 0; i--)
            {
                Vector3 a = _reserved[i] - d.transform.position; a.y = 0f;
                if (a.magnitude < 0.2f) { _reserved.RemoveAt(i); _reservedAt.RemoveAt(i); }     // the drink is on the spot: no more reservation
            }
            drinks.Add(d);
            while (drinks.Count > maxDrinks)
            {
                if (drinks[0] != null) Destroy(drinks[0]);
                drinks.RemoveAt(0);
            }
        }

        internal bool TryTakeDrink(GameObject drink) => drinks.Remove(drink);

        internal void ReleaseSpot(Vector3 spot)
        {
            int index = _reserved.IndexOf(spot);
            if (index < 0) return;
            _reserved.RemoveAt(index);
            _reservedAt.RemoveAt(index);
        }

        /// <summary>A free point of the table top, within reach of one of the vikings.</summary>
        public Vector3 PickSpot(float spacing)
        {
            drinks.RemoveAll(x => x == null);
            for (int i = _reserved.Count - 1; i >= 0; i--)
                if (Time.time - _reservedAt[i] > ReserveTime) { _reserved.RemoveAt(i); _reservedAt.RemoveAt(i); }
            var c = Center;
            float rad = Mathf.Max(0.05f, Radius - edgeMargin);
            Vector3 best = new Vector3(c.x, TopY, c.z);
            float bestScore = -100f;

            for (int i = 0; i < 200; i++)
            {
                Vector2 d = Random.insideUnitCircle * rad;
                var p = new Vector3(c.x + d.x, TopY, c.z + d.y);

                // within reach of a viking (so someone can drink it)
                float reach = float.MaxValue;
                foreach (var s in seats)
                {
                    if (s == null) continue;
                    Vector3 a = p - s.transform.position; a.y = 0f;
                    reach = Mathf.Min(reach, a.magnitude - s.reach * 0.8f);
                }
                float penalty = seats.Count > 0 && reach > 0f ? 5f : 0f;      // nobody in reach (they are away): only used if nothing else

                float nearest = float.MaxValue;
                foreach (var dr in drinks)
                {
                    Vector3 a = p - dr.transform.position; a.y = 0f;
                    nearest = Mathf.Min(nearest, a.magnitude);
                }
                foreach (var rs in _reserved)
                {
                    Vector3 a = p - rs; a.y = 0f;
                    nearest = Mathf.Min(nearest, a.magnitude);
                }
                float score = nearest - penalty;
                if (score > bestScore) { bestScore = score; best = p; }
                if (nearest >= spacing && penalty == 0f) break;
            }
            _reserved.Add(best); _reservedAt.Add(Time.time);        // nobody else picks this spot while the waiter comes
            return best;
        }

        /// <summary>Where a waiter stands to put something at 'spot': on the +Z side of the table.</summary>
        public Vector3 StandPoint(Vector3 spot, float standDistance)
        {
            var c = Center;
            float x = Mathf.Clamp(spot.x, c.x - Radius * 0.7f, c.x + Radius * 0.7f);
            return new Vector3(x, 0f, c.z + Radius + standDistance);
        }
    }
}
