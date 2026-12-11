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

        public readonly List<GameObject> drinks = new List<GameObject>();

        Bounds TopBounds => (top != null ? top : GetComponentInChildren<Renderer>()).bounds;
        public Vector3 Center => TopBounds.center;
        public float TopY => TopBounds.max.y;
        public float Radius => Mathf.Min(TopBounds.size.x, TopBounds.size.z) * 0.5f;

        public void AddDrink(GameObject d)
        {
            drinks.RemoveAll(x => x == null);
            drinks.Add(d);
            while (drinks.Count > maxDrinks)
            {
                if (drinks[0] != null) Destroy(drinks[0]);
                drinks.RemoveAt(0);
            }
        }

        public void RemoveDrink(GameObject d) { drinks.Remove(d); }

        /// <summary>A free point of the table top, within reach of one of the vikings.</summary>
        public Vector3 PickSpot(float spacing)
        {
            drinks.RemoveAll(x => x == null);
            var c = Center;
            float rad = Mathf.Max(0.05f, Radius - edgeMargin);
            Vector3 best = new Vector3(c.x, TopY, c.z);
            float bestScore = -1f;

            for (int i = 0; i < 60; i++)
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
                if (seats.Count > 0 && reach > 0f) continue;

                float nearest = float.MaxValue;
                foreach (var dr in drinks)
                {
                    Vector3 a = p - dr.transform.position; a.y = 0f;
                    nearest = Mathf.Min(nearest, a.magnitude);
                }
                if (nearest > bestScore) { bestScore = nearest; best = p; }
                if (nearest >= spacing) break;
            }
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
