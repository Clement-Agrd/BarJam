using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>
    /// A waiter collects a barrel behind a door and carries it to a table. Vikings gather around, serve themselves a drink from it,
    /// and serve themselves again each time they finish, until the player breaks the barrel
    /// (the barrel's BarTarget decides how many hits that takes).
    /// </summary>
    public class BarrelEvent : MonoBehaviour
    {
        public enum Kind { Water, Beer }

        /// <summary>Raised each time a viking has drunk a cup from the barrel.</summary>
        public System.Action drank;
        /// <summary>The barrel put on a table by the player (waiter mode), while it stands.</summary>
        public BarTarget PlayerBarrel { get; private set; }
        public bool CanRunAt(CustomerTable table) =>
            !table.eventLock && table.seats.Exists(v => v != null && v.isActiveAndEnabled && !v.paused);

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
        [Range(1, 4)] public int vikingCount = 4;
        public float gatherRadius = 1.4f;
        public float vikingSpeed = 4f;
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
            public Coroutine gather, drink;
            public bool drinkingFromBarrel;
        }

        // carrying state
        WaiterServing _carrier;
        Transform _barrel, _wL, _wR;
        int _mode;                       // 0 none, 1 on the shoulder, 2 being put down
        bool _broken, _stop;
        int _moving;
        readonly List<GameObject> _cups = new List<GameObject>();
        bool BarrelAvailable => !_broken && _barrel != null && _barrel.gameObject.activeInHierarchy;

        public IEnumerator Run(Kind kind)
        {
            var prefab = kind == Kind.Water ? waterBarrelPrefab : beerBarrelPrefab;
            var cupPrefab = kind == Kind.Water ? waterCupPrefab : beerCupPrefab;
            if (prefab == null || cupPrefab == null) yield break;

            var carrier = WaiterServing.FindAvailableCarrier();
            var retryDelay = new WaitForSeconds(0.25f);
            for (int attempt = 0; attempt < 24 && carrier == null; attempt++)
            {
                yield return retryDelay;
                carrier = WaiterServing.FindAvailableCarrier();
            }
            if (carrier == null) yield break;

            var tables = FindObjectsByType<CustomerTable>(FindObjectsInactive.Exclude)
                .Where(t => !t.eventLock && t.seats.Exists(v => v != null && v.isActiveAndEnabled && !v.paused)).ToList();
            if (tables.Count == 0) yield break;
            var table = tables[Random.Range(0, tables.Count)];

            _carrier = carrier; _broken = false; _stop = false; _moving = 0; _cups.Clear();
            carrier.noShove = true;
            carrier.AbortService();
            table.eventLock = true;
            table.ClearDrinks();                                    // what was on the table disappears
            var w0 = carrier.transform;
            _wL = w0.Find("left_hand"); _wR = w0.Find("right_hand");
            Vector3 wLRest = _wL.localPosition, wRRest = _wR.localPosition;

            yield return carrier.ReturnToDoor();
            yield return carrier.PutTrayDown();
            _barrel = Instantiate(prefab, ShoulderPosition(w0), ShoulderRotation(w0)).transform;
            _barrel.gameObject.name = prefab.name;
            _mode = 1;
            Vector3 fullScale = _barrel.localScale;
            if (_barrel.TryGetComponent(out BarJam.FX.BottleShatter shatter)) shatter.shattered += () => _broken = true;
            if (_barrel.TryGetComponent(out BarTarget target)) target.damaged += _ => StartCoroutine(Wobble(fullScale));

            Vector2 tc = new Vector2(table.Center.x, table.Center.z);
            var pool = FindObjectsByType<VikingDrinker>(FindObjectsInactive.Exclude)
                .Where(v => v.isActiveAndEnabled && !v.paused && v.GetComponent<PushLoop>() == null && v.GetComponent<PushVictim>() == null)
                .OrderBy(v => (v.transform.position - table.Center).sqrMagnitude);
            var vikings = pool.Take(Mathf.Clamp(vikingCount, 1, 4))
                .OrderBy(v => (Mathf.Atan2(v.transform.position.z - tc.y, v.transform.position.x - tc.x) * Mathf.Rad2Deg - 90f + 720f) % 360f)
                .Select(v => new Viking
                {
                    t = v.transform, walker = v.GetComponent<WindmillWalker>(), drinker = v,
                    homePos = v.transform.position, homeRot = v.transform.rotation, homeExt = v.GetComponent<WindmillWalker>().externalSpeed,
                }).ToList();
            foreach (var v in vikings) v.drinker.paused = true;

            var canDeliver = new System.Func<bool>(() => BarrelAvailable);
            Vector3 center = new Vector3(table.Center.x, 0f, table.Center.z);
            for (int i = 0; i < vikings.Count; i++)
            {
                float ang = (90f + 360f * (i + 0.5f) / vikings.Count) * Mathf.Deg2Rad;
                Vector3 pos = center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * gatherRadius;
                vikings[i].gather = StartCoroutine(Gather(vikings[i], pos, center - pos));
            }

            float oldSpeed = carrier.walkSpeed;
            carrier.walkSpeed = carrySpeed;
            yield return carrier.EnterRoom(canDeliver);
            bool reachedTable = false;
            if (BarrelAvailable) yield return carrier.WalkToTable(table, 0.75f, canDeliver, () => reachedTable = true);
            carrier.walkSpeed = oldSpeed;

            // 5. he puts the barrel on the table
            if (reachedTable && BarrelAvailable)
            {
                yield return carrier.FaceDirection(table.Center - w0.position, canDeliver);
                if (BarrelAvailable)
                {
                    _mode = 2;
                    yield return PutOnTable(table);
                }
            }
            bool returnUndelivered = !reachedTable && BarrelAvailable;
            if (!returnUndelivered)
            {
                _mode = 0;
                _wL.localPosition = wLRest; _wR.localPosition = wRRest;
                StartCoroutine(CarrierBack(carrier));
            }

            // 6. the vikings serve themselves until the barrel is broken
            while (reachedTable && _moving > 0 && BarrelAvailable) yield return null;
            if (reachedTable && BarrelAvailable)
            {
                Vector3 top = new Vector3(table.Center.x, table.TopY, table.Center.z);
                foreach (var v in vikings) v.drink = StartCoroutine(DrinkLoop(v, top, cupPrefab));
                float t0 = Time.time;
                float limit = kind == Kind.Water ? waterMaxDuration : maxDuration;
                while (BarrelAvailable && (limit <= 0f || Time.time < t0 + limit)) yield return null;
            }
            _stop = true;
            foreach (var v in vikings)
            {
                if (v.gather != null) StopCoroutine(v.gather);
                if (v.drink != null) StopCoroutine(v.drink);
                if (v.drinkingFromBarrel) v.drinker.ResetEventDrinkPose();
            }
            foreach (var c in _cups) if (c != null) Destroy(c);

            // 7. everybody goes back
            _moving = 0;
            foreach (var v in vikings) StartCoroutine(Return(v));
            if (reachedTable && BarrelAvailable) yield return RetrieveBarrel(table, canDeliver);
            table.eventLock = false;
            if (returnUndelivered)
            {
                yield return carrier.ReturnToDoor();
                _mode = 0;
                _wL.localPosition = wLRest; _wR.localPosition = wRRest;
                if (BarrelAvailable) Destroy(_barrel.gameObject);
                yield return ResumeService(carrier);
            }
            while (_moving > 0) yield return null;
        }

        /// <summary>
        /// The barrel is already on the table (the player brought it): the vikings gather around it and serve themselves
        /// until it is broken or "duration" has passed. "navigator" is any active waiter, used to find paths.
        /// </summary>
        public IEnumerator RunDelivered(CustomerTable table, WaiterServing navigator, float duration)
        {
            var prefab = beerBarrelPrefab;
            var cupPrefab = beerCupPrefab;
            if (prefab == null || cupPrefab == null || navigator == null || !CanRunAt(table)) yield break;

            _carrier = navigator; _broken = false; _stop = false; _moving = 0; _mode = 0; _cups.Clear();
            table.eventLock = true;
            table.ClearDrinks();

            _barrel = Instantiate(prefab).transform;
            _barrel.gameObject.name = prefab.name;
            var bounds = BoundsOf(_barrel.gameObject);
            _barrel.position += new Vector3(table.Center.x - bounds.center.x, table.TopY - bounds.min.y, table.Center.z - bounds.center.z);
            Vector3 fullScale = _barrel.localScale;
            if (_barrel.TryGetComponent(out BarJam.FX.BottleShatter shatter)) shatter.shattered += () => _broken = true;
            if (_barrel.TryGetComponent(out BarTarget target))
            {
                target.Configure(BarTarget.TargetKind.Alcohol);
                target.damaged += _ => StartCoroutine(Wobble(fullScale));
                PlayerBarrel = target;
            }
            StartCoroutine(Pop(_barrel.gameObject));

            Vector2 tc = new Vector2(table.Center.x, table.Center.z);
            var vikings = FindObjectsByType<VikingDrinker>(FindObjectsInactive.Exclude)
                .Where(v => v.isActiveAndEnabled && !v.paused && v.GetComponent<PushLoop>() == null && v.GetComponent<PushVictim>() == null)
                .OrderBy(v => (v.transform.position - table.Center).sqrMagnitude)
                .Take(Mathf.Clamp(vikingCount, 1, 4))
                .OrderBy(v => (Mathf.Atan2(v.transform.position.z - tc.y, v.transform.position.x - tc.x) * Mathf.Rad2Deg - 90f + 720f) % 360f)
                .Select(v => new Viking
                {
                    t = v.transform, walker = v.GetComponent<WindmillWalker>(), drinker = v,
                    homePos = v.transform.position, homeRot = v.transform.rotation, homeExt = v.GetComponent<WindmillWalker>().externalSpeed,
                }).ToList();
            foreach (var v in vikings) v.drinker.paused = true;

            Vector3 center = new Vector3(table.Center.x, 0f, table.Center.z);
            for (int i = 0; i < vikings.Count; i++)
            {
                float ang = (90f + 360f * (i + 0.5f) / vikings.Count) * Mathf.Deg2Rad;
                Vector3 pos = center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * gatherRadius;
                vikings[i].gather = StartCoroutine(Gather(vikings[i], pos, center - pos));
            }
            while (_moving > 0 && BarrelAvailable) yield return null;

            if (BarrelAvailable)
            {
                Vector3 top = new Vector3(table.Center.x, table.TopY, table.Center.z);
                foreach (var v in vikings) v.drink = StartCoroutine(DrinkLoop(v, top, cupPrefab));
                float t0 = Time.time;
                while (BarrelAvailable && Time.time < t0 + duration) yield return null;
            }

            _stop = true;
            foreach (var v in vikings)
            {
                if (v.gather != null) StopCoroutine(v.gather);
                if (v.drink != null) StopCoroutine(v.drink);
                if (v.drinkingFromBarrel) v.drinker.ResetEventDrinkPose();
            }
            foreach (var c in _cups) if (c != null) Destroy(c);

            _moving = 0;
            foreach (var v in vikings) StartCoroutine(Return(v));
            if (BarrelAvailable)
            {
                for (float t = 0f; t < 0.4f && BarrelAvailable; t += Time.deltaTime)
                {
                    _barrel.localScale = fullScale * (1f - t / 0.4f);
                    yield return null;
                }
                if (BarrelAvailable) Destroy(_barrel.gameObject);
            }
            PlayerBarrel = null;
            table.eventLock = false;
            while (_moving > 0) yield return null;
        }

        Vector3 ShoulderPosition(Transform waiter) => waiter.position - waiter.right * shoulderOffset.x
            + Vector3.up * shoulderOffset.y + waiter.forward * shoulderOffset.z;

        static Quaternion ShoulderRotation(Transform waiter) => waiter.rotation * Quaternion.Euler(0f, 0f, 90f);

        // ------------------------------------------------------------------ carrying

        void LateUpdate()
        {
            if (_mode == 0 || !BarrelAvailable || _carrier == null) return;
            var w = _carrier.transform;
            Vector3 right = -w.right;                                       // the model's front is -Z, its right is -X
            if (_mode == 1)
            {
                _barrel.position = ShoulderPosition(w);
                _barrel.rotation = ShoulderRotation(w);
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
            yield return carrier.ReturnToDoor();
            yield return ResumeService(carrier);
        }

        static IEnumerator ResumeService(WaiterServing carrier)
        {
            yield return carrier.PickTrayUp();
            carrier.noShove = false;
            carrier.BeginServing();
        }

        IEnumerator RetrieveBarrel(CustomerTable table, System.Func<bool> canContinue)
        {
            var retryDelay = new WaitForSeconds(0.25f);
            while (BarrelAvailable)
            {
                var carrier = WaiterServing.FindAvailableCarrier();
                if (carrier != null) yield return CollectBarrel(carrier, table, canContinue);
                if (BarrelAvailable) yield return retryDelay;
            }
        }

        IEnumerator CollectBarrel(WaiterServing carrier, CustomerTable table, System.Func<bool> canContinue)
        {
            carrier.noShove = true;
            carrier.AbortService();
            yield return carrier.ReturnToDoor();
            if (BarrelAvailable) yield return carrier.PutTrayDown();
            if (BarrelAvailable) yield return carrier.EnterRoom(canContinue);
            bool reachedTable = false;
            if (BarrelAvailable) yield return carrier.WalkToTable(table, 0.75f, canContinue, () => reachedTable = true);
            if (reachedTable && BarrelAvailable) yield return carrier.FaceDirection(table.Center - carrier.transform.position, canContinue);
            Vector3 leftRest = default, rightRest = default;
            bool pickedUp = reachedTable && BarrelAvailable;
            if (pickedUp)
            {
                var waiter = carrier.transform;
                _carrier = carrier;
                _wL = waiter.Find("left_hand"); _wR = waiter.Find("right_hand");
                leftRest = _wL.localPosition;
                rightRest = _wR.localPosition;
                Vector3 from = _barrel.position;
                Quaternion rotation = _barrel.rotation;
                for (float t = 0f; t < 0.3f && BarrelAvailable; t += Time.deltaTime)
                {
                    float progress = Mathf.Clamp01(t / 0.3f);
                    _barrel.SetPositionAndRotation(Vector3.Lerp(from, ShoulderPosition(waiter), progress),
                        Quaternion.Slerp(rotation, ShoulderRotation(waiter), progress));
                    yield return null;
                }

                _mode = 1;
            }
            yield return carrier.ReturnToDoor();
            _mode = 0;
            if (pickedUp)
            {
                _wL.localPosition = leftRest;
                _wR.localPosition = rightRest;
            }
            if (pickedUp && BarrelAvailable) Destroy(_barrel.gameObject);
            yield return ResumeService(carrier);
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
                v.drinkingFromBarrel = true;
                yield return v.drinker.DrinkRoutine(cup, drinkSpeed, drinkSeconds, true);
                drank?.Invoke();
                v.drinkingFromBarrel = false;
            }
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
            v.drinker.paused = false;
            _moving--;
        }

        // walks to 'pos' avoiding tables and other characters
        IEnumerator Walk(Viking v, Vector3 pos, bool stopIfBarrelGone = false)
        {
            pos.y = v.t.position.y;
            var navigator = _carrier;
            var path = navigator.PlanPath(v.t.position, pos);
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
                    Vector3 dir = navigator.Steer(v.t, to / d, out bool tooClose);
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
