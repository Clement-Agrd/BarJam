using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>
    /// Barrel event. A waiter puts his tray down, a barrel appears on his shoulder (Z rotated 90 degrees, hands flat under it),
    /// he carries it to a table and stands it on the tabletop. Vikings gather around, serve themselves a drink from it,
    /// and serve themselves again each time they finish, until the player breaks the barrel
    /// (the barrel's BarTarget decides how many hits that takes).
    /// </summary>
    public class BarrelEvent : MonoBehaviour
    {
        public enum Kind { Water, Beer }

        [Header("Prefabs")]
        public GameObject waterBarrelPrefab;
        public GameObject beerBarrelPrefab;
        [Tooltip("Cup / bottle the vikings drink from the water barrel.")]
        public GameObject waterCupPrefab;
        [Tooltip("Cup the vikings drink from the beer barrel.")]
        public GameObject beerCupPrefab;

        [Header("Carrying")]
        [Tooltip("Barrel centre relative to the waiter: right, up, back (metres).")]
        public Vector3 shoulderOffset = new Vector3(0.32f, 1.32f, 0.0f);
        public float carrySpeed = 1.9f;

        [Header("Vikings")]
        public int vikingCount = 5;
        public float gatherRadius = 1.4f;
        public float vikingSpeed = 2.6f;
        [Tooltip("Pause before a viking serves himself again (seconds).")]
        public Vector2 refillPause = new Vector2(0.1f, 0.35f);
        public float drinkSeconds = 0.5f;
        [Tooltip("Hand speed when drinking (lower = faster, 1 = normal).")]
        public float drinkSpeed = 0.45f;
        [Tooltip("The event ends by itself after this many seconds (0 = only when the player breaks the barrel).")]
        public float maxDuration = 0f;
        [Tooltip("Same for the water barrel: the vikings drink for this long, then it is taken away.")]
        public float waterMaxDuration = 10f;

        class Viking
        {
            public Transform t; public WindmillWalker walker; public VikingDrinker drinker;
            public Vector3 homePos; public Quaternion homeRot; public float homeExt;
        }

        // carrying state
        WaiterServing _carrier;
        Transform _barrel, _wL, _wR;
        int _mode;                       // 0 none, 1 on the shoulder, 2 being put down
        bool _broken, _stop;
        int _moving, _drinking;
        readonly List<GameObject> _cups = new List<GameObject>();
        bool BarrelAvailable => !_broken && _barrel != null && _barrel.gameObject.activeInHierarchy;

        public IEnumerator Run(Kind kind)
        {
            var tables = FindObjectsByType<CustomerTable>(FindObjectsInactive.Exclude).ToList();
            var prefab = kind == Kind.Water ? waterBarrelPrefab : beerBarrelPrefab;
            var cupPrefab = kind == Kind.Water ? waterCupPrefab : beerCupPrefab;
            if (tables.Count == 0 || prefab == null || cupPrefab == null) yield break;
            var table = tables[Random.Range(0, tables.Count)];

            // 1. a waiter with an empty tray (otherwise the first one, his drinks disappear)
            WaiterServing carrier = null;
            for (float t = 0f; t < 15f && carrier == null; t += 0.5f)
            {
                var free = FindObjectsByType<WaiterServing>(FindObjectsInactive.Exclude)
                    .Where(w => w.enabled && !w.holdServing && !w.noShove && !w.freeze && w.TrayEmpty).ToList();
                if (free.Count > 0) carrier = free[Random.Range(0, free.Count)];
                else yield return new WaitForSeconds(0.5f);
            }
            if (carrier == null)
            {
                var any = FindObjectsByType<WaiterServing>(FindObjectsInactive.Exclude).Where(w => w.enabled && !w.holdServing && !w.noShove).ToList();
                if (any.Count == 0) yield break;
                carrier = any[Random.Range(0, any.Count)];
            }
            _carrier = carrier; _broken = false; _stop = false; _moving = 0; _drinking = 0; _cups.Clear();
            carrier.noShove = true;
            carrier.AbortService();
            table.eventLock = true;
            table.ClearDrinks();                                    // what was on the table disappears
            var w0 = carrier.transform;
            _wL = w0.Find("left_hand"); _wR = w0.Find("right_hand");
            Vector3 wLRest = _wL.localPosition, wRRest = _wR.localPosition;

            // 2. the vikings who will drink: the closest drinkers to the table
            // the vikings are taken evenly from all the tables, and placed around the barrel in the order of their direction
            Vector2 tc = new Vector2(table.Center.x, table.Center.z);
            var pool = FindObjectsByType<VikingDrinker>(FindObjectsInactive.Exclude)
                .Where(v => v.GetComponent<PushLoop>() == null && v.GetComponent<PushVictim>() == null);
            var vikings = EventUtil.Balanced(pool, v => v.table, vikingCount)
                .OrderBy(v => (Mathf.Atan2(v.transform.position.z - tc.y, v.transform.position.x - tc.x) * Mathf.Rad2Deg - 90f + 720f) % 360f)
                .Select(v => new Viking
                {
                    t = v.transform, walker = v.GetComponent<WindmillWalker>(), drinker = v,
                    homePos = v.transform.position, homeRot = v.transform.rotation, homeExt = v.GetComponent<WindmillWalker>().externalSpeed,
                }).ToList();
            foreach (var v in vikings) v.drinker.paused = true;

            // 3. he puts the tray down, the barrel appears on his shoulder
            yield return carrier.PutTrayDown();
            _barrel = Instantiate(prefab).transform;
            _barrel.gameObject.name = prefab.name;
            Vector3 fullScale = _barrel.localScale;
            _mode = 1;
            var bt = _barrel.GetComponent<BarTarget>();
            var bs = _barrel.GetComponent<BarJam.FX.BottleShatter>();
            if (bs != null) bs.shattered += () => _broken = true;
            for (float t = 0f; t < 0.35f && BarrelAvailable; t += Time.deltaTime)
            {
                _barrel.localScale = fullScale * Mathf.SmoothStep(0f, 1f, t / 0.35f);
                yield return null;
            }
            if (BarrelAvailable)
            {
                _barrel.localScale = fullScale;
                if (bt != null) bt.damaged += _ => StartCoroutine(Wobble(fullScale));
            }

            // 4. he carries it to the table; the vikings go there too
            if (BarrelAvailable)
            {
                Vector3 center = new Vector3(table.Center.x, 0f, table.Center.z);
                for (int i = 0; i < vikings.Count; i++)
                {
                    float ang = (90f + 360f * (i + 0.5f) / vikings.Count) * Mathf.Deg2Rad;        // the +Z side stays free for the waiter
                    Vector3 pos = center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * gatherRadius;
                    StartCoroutine(Gather(vikings[i], pos, center - pos));
                }
                float oldSpeed = carrier.walkSpeed;
                carrier.walkSpeed = carrySpeed;
                yield return carrier.WalkTo(table.StandPoint(table.Center, 0.75f));
                carrier.walkSpeed = oldSpeed;
            }

            // 5. he puts the barrel on the table
            if (BarrelAvailable)
            {
                yield return carrier.FaceDirection(table.Center - w0.position);
                _mode = 2;
                yield return PutOnTable(table);
            }
            _mode = 0;
            _wL.localPosition = wLRest; _wR.localPosition = wRRest;          // hands back to their place
            StartCoroutine(CarrierBack(carrier));

            // 6. the vikings serve themselves until the barrel is broken
            while (_moving > 0) yield return null;
            if (BarrelAvailable)
            {
                Vector3 top = new Vector3(table.Center.x, table.TopY, table.Center.z);
                foreach (var v in vikings) StartCoroutine(DrinkLoop(v, top, cupPrefab));
                float t0 = Time.time;
                float limit = kind == Kind.Water ? waterMaxDuration : maxDuration;
                while (BarrelAvailable && (limit <= 0f || Time.time < t0 + limit)) yield return null;
            }
            _stop = true;
            if (!_broken && _barrel != null) Destroy(_barrel.gameObject);       // nobody broke it: the barrel is taken away
            for (float t = 0f; t < 5f && _drinking > 0; t += Time.deltaTime) yield return null;
            foreach (var c in _cups) if (c != null) Destroy(c);

            // 7. everybody goes back
            _moving = 0;
            foreach (var v in vikings) StartCoroutine(Return(v));
            while (_moving > 0) yield return null;
            foreach (var v in vikings) v.drinker.paused = false;
            table.eventLock = false;
        }

        // ------------------------------------------------------------------ carrying

        void LateUpdate()
        {
            if (_mode == 0 || !BarrelAvailable || _carrier == null) return;
            var w = _carrier.transform;
            Vector3 right = -w.right;                                       // the model's front is -Z, its right is -X
            if (_mode == 1)
            {
                _barrel.position = w.position + right * shoulderOffset.x + Vector3.up * shoulderOffset.y + w.forward * shoulderOffset.z;
                _barrel.rotation = w.rotation * Quaternion.Euler(0f, 0f, 90f);      // Z at 90 degrees: the barrel lies across the shoulders
            }
            var b = BoundsOf(_barrel.gameObject);
            if (_mode == 1)
            {
                // both hands flat under the barrel
                float y = b.min.y - 0.045f;
                if (_wR) _wR.position = new Vector3(b.center.x, y, b.center.z) + right * 0.12f;
                if (_wL) _wL.position = new Vector3(b.center.x, y, b.center.z) - right * 0.12f;
            }
            else
            {
                // barrel upright: hands flat against its sides
                float side = Mathf.Max(b.extents.x, b.extents.z) + 0.05f;
                Vector3 c = new Vector3(b.center.x, b.center.y - 0.05f, b.center.z);
                if (_wR) _wR.position = c + right * side;
                if (_wL) _wL.position = c - right * side;
            }
        }

        IEnumerator PutOnTable(CustomerTable table)
        {
            if (!BarrelAvailable) yield break;

            Vector3 from = _barrel.position; Quaternion fromRot = _barrel.rotation;
            Quaternion upRot = Quaternion.identity;
            // where the barrel stands once upright: its bottom on the tabletop, its centre over the table centre
            _barrel.rotation = upRot;
            var b = BoundsOf(_barrel.gameObject);
            Vector3 pivotToCenter = b.center - _barrel.position;
            float bottom = _barrel.position.y - b.min.y;
            _barrel.rotation = fromRot;
            Vector3 final = new Vector3(table.Center.x - pivotToCenter.x, table.TopY + bottom, table.Center.z - pivotToCenter.z);
            Vector3 over = final + Vector3.up * 0.3f;

            const float T1 = 1.0f, T2 = 0.35f;
            for (float t = 0f; t < T1 && BarrelAvailable; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / T1);
                _barrel.position = Vector3.Lerp(from, over, k);
                _barrel.rotation = Quaternion.Slerp(fromRot, upRot, k);
                yield return null;
            }
            for (float t = 0f; t < T2 && BarrelAvailable; t += Time.deltaTime)
            {
                _barrel.position = Vector3.Lerp(over, final, t / T2);
                yield return null;
            }
            if (BarrelAvailable)
            {
                _barrel.position = final;
                _barrel.rotation = upRot;
            }
        }

        IEnumerator CarrierBack(WaiterServing carrier)
        {
            var w = carrier.transform;
            // hands back to their place, then fetch the tray
            Vector3 trayAt = carrier.TrayWorldPos;
            float oldSpeed = carrier.walkSpeed;
            carrier.walkSpeed = 3.2f;
            yield return carrier.WalkTo(new Vector3(trayAt.x, 0f, trayAt.z) + Vector3.forward * 0.55f);
            carrier.walkSpeed = oldSpeed;
            yield return carrier.PickTrayUp();
            carrier.noShove = false;
            yield return carrier.WalkTo(carrier.Home);
            carrier.BeginServing();
        }

        IEnumerator Wobble(Vector3 baseScale)
        {
            for (float t = 0f; t < 0.2f; t += Time.deltaTime)
            {
                if (!BarrelAvailable) yield break;
                _barrel.localScale = baseScale * (1f + 0.07f * Mathf.Sin(t / 0.2f * Mathf.PI));
                yield return null;
            }
            if (BarrelAvailable) _barrel.localScale = baseScale;
        }

        // ------------------------------------------------------------------ vikings

        IEnumerator DrinkLoop(Viking v, Vector3 top, GameObject cupPrefab)
        {
            _drinking++;
            while (!_stop && BarrelAvailable)
            {
                yield return new WaitForSeconds(Random.Range(refillPause.x, refillPause.y));
                if (_stop || !BarrelAvailable) break;
                // he serves himself: a cup appears on the table in front of him
                Vector3 dir = v.t.position - top; dir.y = 0f; dir.Normalize();
                var cup = Instantiate(cupPrefab);
                cup.name = cupPrefab.name;
                var b = BoundsOf(cup);
                Vector3 spot = top + dir * 0.5f;
                cup.transform.position += new Vector3(spot.x - b.center.x, top.y - b.min.y, spot.z - b.center.z);
                _cups.Add(cup);
                StartCoroutine(Pop(cup));
                yield return new WaitForSeconds(0.25f);
                if (_stop || !BarrelAvailable) break;
                if (cup == null) continue;
                yield return v.drinker.DrinkRoutine(cup, drinkSpeed, drinkSeconds, true);
            }
            _drinking--;
        }

        static IEnumerator Pop(GameObject go)
        {
            Vector3 full = go.transform.localScale;
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                if (go == null) yield break;
                go.transform.localScale = full * Mathf.SmoothStep(0f, 1f, t / 0.25f);
                yield return null;
            }
            if (go != null) go.transform.localScale = full;
        }

        IEnumerator Gather(Viking v, Vector3 pos, Vector3 look)
        {
            _moving++;
            float wait = 0f;
            while (wait < 8f && BarrelAvailable && !v.drinker.IsIdleWhilePaused) { wait += Time.deltaTime; yield return null; }
            if (BarrelAvailable) yield return Walk(v, pos, stopIfBarrelGone: true);
            if (BarrelAvailable) v.drinker.FaceDirection(look);
            _moving--;
        }

        IEnumerator Return(Viking v)
        {
            _moving++;
            yield return Walk(v, v.homePos);
            Quaternion end = v.homeRot;
            for (int i = 0; i < 90 && Quaternion.Angle(v.t.rotation, end) > 1f; i++)
            {
                v.t.rotation = Quaternion.RotateTowards(v.t.rotation, end, 540f * Time.deltaTime);
                yield return null;
            }
            v.t.rotation = end;
            v.walker.externalSpeed = v.homeExt;
            v.drinker.ResetFacing();
            _moving--;
        }

        // walks to 'pos' avoiding tables and other characters
        IEnumerator Walk(Viking v, Vector3 pos, bool stopIfBarrelGone = false)
        {
            pos.y = v.t.position.y;
            var path = _carrier.PlanPath(v.t.position, pos);
            float giveUp = Time.time + 20f;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 target = path[i];
                while (Time.time < giveUp)
                {
                    if (stopIfBarrelGone && !BarrelAvailable)
                    {
                        v.walker.externalSpeed = 0f;
                        yield break;
                    }
                    Vector3 to = target - v.t.position; to.y = 0f;
                    float d = to.magnitude;
                    if (d < 0.06f) break;
                    Vector3 dir = _carrier.Steer(v.t, to / d, out bool tooClose);
                    float sp = Mathf.Min(vikingSpeed, d * 6f + 0.6f) * (tooClose ? 0.5f : 1f);
                    v.walker.externalSpeed = sp;
                    v.t.position += dir * Mathf.Min(sp * Time.deltaTime, d);
                    v.t.rotation = Quaternion.RotateTowards(v.t.rotation, Quaternion.LookRotation(v.walker.frontIsNegativeZ ? -dir : dir, Vector3.up), 540f * Time.deltaTime);
                    yield return null;
                }
            }
            if (!stopIfBarrelGone || BarrelAvailable)
                v.t.position = new Vector3(pos.x, v.t.position.y, pos.z);
            v.walker.externalSpeed = 0f;
        }

        static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
