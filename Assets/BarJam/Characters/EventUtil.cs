using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BarJam.Characters
{
    public static class EventUtil
    {
        /// <summary>
        /// Picks 'count' items taking one from each group in turn (groups = same key, e.g. the same table),
        /// so that every group gives about the same number.
        /// </summary>
        public static List<T> Balanced<T>(IEnumerable<T> items, System.Func<T, object> key, int count)
        {
            var groups = items.GroupBy(i => key(i) ?? i).Select(g => g.OrderBy(_ => Random.value).ToList()).OrderBy(_ => Random.value).ToList();
            var result = new List<T>();
            for (int round = 0; result.Count < count && groups.Any(g => g.Count > round); round++)
                foreach (var g in groups)
                    if (g.Count > round && result.Count < count) result.Add(g[round]);
            return result;
        }
    }
}
