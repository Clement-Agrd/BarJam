using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>
    /// The waiter loads 1 to 3 random drinks on the tray (right hand), picks an occupied table, walks there
    /// (going around tables and customers), takes the drinks one by one with the left hand and puts them
    /// on the table next to a customer. Then he comes back and starts again.
    /// Needs: child "left_hand" and a tray under "right_hand". Uses WindmillWalker for the feet.
    /// </summary>
    [RequireComponent(typeof(WindmillWalker))]
    public class WaiterServing : MonoBehaviour
    {
        private const int TrayCapacity = 3;

        [Header("Drinks")]
        [Tooltip("Random drinks that can appear on the tray (alcohol and non-alcohol).")]
        public GameObject[] drinkPrefabs;
        [Range(1, TrayCapacity)] public int minDrinks = 1;
        [Range(1, TrayCapacity)] public int maxDrinks = TrayCapacity;
        [Tooltip("Pause with an empty tray before a new load.")]
        public Vector2 reloadDelay = new Vector2(1f, 2.5f);

        [Header("Tables")]
        [Tooltip("The waiter stops this far from the table edge (metres).")]
        public float standDistance = 0.6f;
        [Tooltip("Minimum gap between two drinks on a table (metres).")]
        public float drinkSpacing = 0.28f;
        [Tooltip("Things the waiter walks around (old tables, barrels...). Tables and customers are avoided automatically.")]
        public Renderer[] extraObstacles;
        public float obstacleMargin = 0.45f;

        [Tooltip("If true the waiter does not start serving by himself (call BeginServing()).")]
        public bool holdServing;

        [Header("Movement")]
        public float walkSpeed = 2.4f;
        public float turnSpeed = 540f;
        [Tooltip("Waiters steer around each other within this distance (metres).")]
        public float avoidRadius = 1.3f;
        [Tooltip("Waiters are never closer than this (metres).")]
        public float minSeparation = 0.75f;
        [Tooltip("Seconds for one hand move.")]
        public float handMoveTime = 0.45f;
        [SerializeField] private WaiterDoor serviceDoor;
        [SerializeField, Min(0.1f)] private float returnSpeed = 5.2f;

        /// <summary>All active waiters, so they can avoid each other.</summary>

        // other waiters, refreshed twice a second
        WindmillWalker[] _others = new WindmillWalker[0];
        float _othersTime = -1f;
        readonly List<Transform> _otherT = new List<Transform>();
        /// <summary>Every character and the player: nobody walks through them.</summary>
        List<Transform> OthersT { get { var _ = All; return _otherT; } }
        WindmillWalker[] All
        {
            get
            {
                if (Time.time - _othersTime > 0.5f)
                {
                    _others = FindObjectsByType<WindmillWalker>(FindObjectsInactive.Exclude); _othersTime = Time.time;
                    _otherT.Clear();
                    foreach (var o in _others) _otherT.Add(o.transform);
                    var pl = FindAnyObjectByType<BarJam.BarPlayerController>();
                    if (pl != null) _otherT.Add(pl.transform);
                }
                return _others;
            }
        }

        WindmillWalker _walker;
        Transform _leftHand, _tray;
        Vector3 _leftHandRestLocal;
        Vector3 _home;
        CustomerTable _lastTable;
        readonly List<GameObject> _onTray = new List<GameObject>();
        GameObject _held;
        Vector3 _heldOffset;

        void Start()
        {
            _walker = GetComponent<WindmillWalker>();
            _walker.walkInCircle = false;
            _walker.externalSpeed = 0f;

            _leftHand = transform.Find("left_hand");
            var rh = transform.Find("right_hand");
            if (rh != null && rh.childCount > 0) _tray = rh.GetChild(0);
            if (_leftHand != null) _leftHandRestLocal = _leftHand.localPosition;
            if (serviceDoor != null)
                transform.SetPositionAndRotation(serviceDoor.Backstage.position, serviceDoor.RoomSide.rotation);
            _home = transform.position;

            if (_leftHand == null || _tray == null || drinkPrefabs == null || drinkPrefabs.Length == 0
                || FindObjectsByType<CustomerTable>(FindObjectsInactive.Exclude).Length == 0)
            {
                Debug.LogWarning("WaiterServing: missing left_hand, tray, drink prefabs or CustomerTable.", this);
                enabled = false;
                return;
            }
            if (!holdServing) StartCoroutine(ServeLoop());
        }

        // ------------------------------------------------------------------ tray put down / picked up (for shoving)

        /// <summary>While true the waiter stands still (he is busy, for example shoving someone).</summary>
        [HideInInspector] public bool freeze;
        bool _trayDown;
        Transform _trayParent;
        Vector3 _trayPos, _trayScale;
        Quaternion _trayRot;

        /// <summary>He puts the tray (and the drinks on it) on the floor next to him.</summary>
        public IEnumerator PutTrayDown()
        {
            if (_tray == null || _trayDown) yield break;
            var rh = transform.Find("right_hand");
            Vector3 rest = rh.localPosition;
            _trayParent = _tray.parent; _trayPos = _tray.localPosition; _trayRot = _tray.localRotation; _trayScale = _tray.localScale;
            _trayDown = true;
            Vector3 target = transform.position - transform.right * 0.9f;
            yield return MoveTransform(rh, transform.position + Vector3.up * 0.25f - transform.right * 0.5f, 0.3f);
            var rs = _tray.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            _onTray.RemoveAll(d => d == null);
            foreach (var d in _onTray) d.transform.SetParent(_tray, true);      // the drinks stay on the tray
            _tray.SetParent(null, true);
            _tray.position += new Vector3(target.x - b.center.x, 0.02f - b.min.y, target.z - b.center.z);
            yield return MoveTransform(rh, transform.TransformPoint(rest), 0.25f);
            rh.localPosition = rest;
        }

        /// <summary>He takes the tray (and its drinks) back in his right hand.</summary>
        public IEnumerator PickTrayUp()
        {
            if (_tray == null || !_trayDown) yield break;
            var rh = transform.Find("right_hand");
            Vector3 rest = rh.localPosition;
            yield return MoveTransform(rh, _tray.position + Vector3.up * 0.15f, 0.3f);
            var drinks = new List<Transform>();
            foreach (Transform c in _tray) drinks.Add(c);
            _tray.SetParent(_trayParent, false);
            _tray.localPosition = _trayPos; _tray.localRotation = _trayRot; _tray.localScale = _trayScale;
            yield return MoveTransform(rh, transform.TransformPoint(rest), 0.25f);
            rh.localPosition = rest;
            _trayDown = false;
        }

        static IEnumerator MoveTransform(Transform t, Vector3 target, float time)
        {
            Vector3 from = t.position;
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                t.position = Vector3.Lerp(from, target, Mathf.SmoothStep(0f, 1f, e / time));
                yield return null;
            }
            t.position = target;
        }

        public Vector3 Home => _home;

        /// <summary>True when the tray is empty and he holds nothing: a good moment to give him another job.</summary>
        public bool TrayEmpty => !HasServiceDrinks() && !_trayDown;
        public bool IsBackstage => serviceDoor != null && !serviceDoor.IsInside(transform.position);

        /// <summary>World position of the tray (when he put it down).</summary>
        public Vector3 TrayWorldPos => _tray != null ? _tray.position : transform.position;
        public bool TrayIsDown => _trayDown;
        public bool IsReturning { get; private set; }
        public bool CanCarryBarrel => isActiveAndEnabled && _walker != null && !holdServing && !noShove && !freeze && !_trayDown && !IsReturning;
        private float TravelSpeed => IsReturning ? Mathf.Max(walkSpeed, returnSpeed) : walkSpeed;

        public void AssignDoor(WaiterDoor door) => serviceDoor = door;

        /// <summary>He cannot shove anybody (he is busy with an event).</summary>
        [HideInInspector] public bool noShove;

        /// <summary>Stops the service at once (drinks he carried disappear) so that he can be given another job.</summary>
        public void AbortService()
        {
            StopAllCoroutines();
            IsReturning = false;
            foreach (var d in _onTray) if (d != null) Destroy(d);
            _onTray.Clear();
            if (_held != null) Destroy(_held);
            _held = null;
            if (_leftHand != null) _leftHand.localPosition = _leftHandRestLocal;
            _walker.externalSpeed = 0f;
            freeze = false;
        }
        public void BeginServing()
        {
            holdServing = false;
            StopAllCoroutines();
            IsReturning = false;
            StartCoroutine(ServeLoop());
        }

        void LateUpdate()
        {
            // the drink follows the left hand while it holds it
            if (_held != null)
                _held.transform.position = _leftHand.position + _heldOffset;
        }

        // ------------------------------------------------------------------ main loop

        IEnumerator ServeLoop()
        {
            // not all waiters leave at the same time
            yield return new WaitForSeconds(Random.Range(0f, 2.5f));
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(reloadDelay.x, reloadDelay.y));
                var table = ChooseTable();
                if (table == null) continue;

                int upperLimit = Mathf.Clamp(maxDrinks, 1, TrayCapacity);
                int lowerLimit = Mathf.Clamp(minDrinks, 1, upperLimit);
                yield return LoadTray(Random.Range(lowerLimit, upperLimit + 1));
                if (HasServiceDrinks()) yield return EnterRoom(HasServiceDrinks);

                // serve drinks one by one, each at a free spot next to a customer
                while (true)
                {
                    _onTray.RemoveAll(d => !IsDrinkIntact(d));
                    if (_onTray.Count == 0) break;
                    if (table.eventLock || !table.HasCustomers)
                    {
                        foreach (var item in _onTray) if (item != null) Destroy(item);
                        _onTray.Clear();
                        break;
                    }
                    var drink = _onTray[0];

                    Vector3 spot = table.PickSpot(drinkSpacing);
                    Vector3 stand = FreeStand(table.StandPoint(spot, standDistance));
                    yield return WalkTo(stand, HasServiceDrinks);
                    if (!HasServiceDrinks()) break;
                    Vector3 toTable = table.Center - transform.position; toTable.y = 0f;
                    yield return FaceDirection(toTable.sqrMagnitude > 0.01f ? toTable.normalized : Vector3.back, HasServiceDrinks);
                    if (table.eventLock || !table.HasCustomers) continue;
                    yield return PlaceWithLeftHand(drink, spot, table);
                }

                _lastTable = table;
                yield return ReturnToDoor();
            }
        }

        CustomerTable ChooseTable()
        {
            var all = new List<CustomerTable>(FindObjectsByType<CustomerTable>(FindObjectsInactive.Exclude));
            if (all.Count == 0) return null;
            all.RemoveAll(t => t.eventLock || !t.HasCustomers);
            if (all.Count == 0) return null;
            if (all.Count > 1) all.Remove(_lastTable);          // not always the same table
            return all[Random.Range(0, all.Count)];
        }

        // ------------------------------------------------------------------ tray

        IEnumerator LoadTray(int n)
        {
            n = Mathf.Min(n, TrayCapacity - _onTray.Count);
            if (n <= 0) yield break;

            var tb = TrayBounds();
            int cols = Mathf.Min(n, 4);
            int rows = Mathf.CeilToInt(n / (float)cols);
            float dx = Mathf.Min(0.16f, tb.size.x * 0.8f / cols);
            float dz = Mathf.Min(0.16f, tb.size.z * 0.8f / rows);
            var ps = transform.lossyScale;

            for (int i = 0; i < n; i++)
            {
                var prefab = drinkPrefabs[Random.Range(0, drinkPrefabs.Length)];
                var go = Instantiate(prefab, transform);
                go.name = prefab.name;
                go.transform.rotation = prefab.transform.rotation;
                go.transform.localScale = new Vector3(prefab.transform.lossyScale.x / ps.x, prefab.transform.lossyScale.y / ps.y, prefab.transform.lossyScale.z / ps.z);

                int col = i % cols, row = i / cols;
                int inRow = row < rows - 1 ? cols : n - (rows - 1) * cols;
                float cx = (col - (inRow - 1) * 0.5f) * dx;
                float cz = (row - (rows - 1) * 0.5f) * dz;
                Vector3 centre = tb.center + transform.right * cx + transform.forward * cz;
                PlaceOnSurface(go, tb.max.y, centre);
                go.transform.SetParent(_tray, true);                // glued to the tray: it follows every move of the hand
                _onTray.Add(go);
                StartCoroutine(Pop(go));
                yield return new WaitForSeconds(0.12f);
            }
            yield return new WaitForSeconds(0.3f);
        }

        Bounds TrayBounds()
        {
            var rs = _tray.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static IEnumerator Pop(GameObject go)
        {
            if (go == null) yield break;
            Vector3 full = go.transform.localScale;
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                if (go == null) yield break;
                go.transform.localScale = full * Mathf.SmoothStep(0f, 1f, t / 0.25f);
                yield return null;
            }
            if (go != null) go.transform.localScale = full;
        }

        // ------------------------------------------------------------------ left hand

        IEnumerator PlaceWithLeftHand(GameObject drink, Vector3 tableSpot, CustomerTable table)
        {
            bool CanPlaceDrink() => IsDrinkIntact(drink) && !table.eventLock;
            if (!CanPlaceDrink()) yield break;

            Bounds db = ObjectBounds(drink);
            float footToPivot = drink.transform.position.y - db.min.y;       // distance from pivot to the bottom of the drink
            Vector3 pickAbove = drink.transform.position + Vector3.up * 0.25f;

            // 1. reach above the drink on the tray, then down to it
            yield return MoveHand(pickAbove, handMoveTime, CanPlaceDrink);
            if (!CanPlaceDrink()) { yield return GiveUp(drink); yield break; }
            yield return MoveHand(drink.transform.position + Vector3.up * (footToPivot * 0.4f), handMoveTime * 0.5f, CanPlaceDrink);
            if (!CanPlaceDrink()) { yield return GiveUp(drink); yield break; }

            // 2. grab it
            _onTray.Remove(drink);
            _held = drink;
            _heldOffset = drink.transform.position - _leftHand.position; // keeps the drink exactly where it is in the hand
            yield return MoveHand(_leftHand.position + Vector3.up * 0.3f, handMoveTime * 0.6f, CanPlaceDrink);
            if (!CanPlaceDrink()) { yield return GiveUp(drink); yield break; }

            // 3. carry it over the table spot, lower it
            Vector3 overSpot = new Vector3(tableSpot.x, tableSpot.y + footToPivot + 0.35f, tableSpot.z) - _heldOffset;
            yield return MoveHand(overSpot, handMoveTime * 1.4f, CanPlaceDrink);
            if (!CanPlaceDrink()) { yield return GiveUp(drink); yield break; }
            Vector3 lowered = new Vector3(tableSpot.x, tableSpot.y + footToPivot + 0.02f, tableSpot.z) - _heldOffset;
            yield return MoveHand(lowered, handMoveTime * 0.6f, CanPlaceDrink);
            if (!CanPlaceDrink() || !table.HasCustomers)
            {
                yield return GiveUp(drink);
                yield break;
            }

            // 4. release it on the table
            _held = null;
            drink.transform.SetParent(null, true);
            drink.transform.position = new Vector3(tableSpot.x, tableSpot.y + footToPivot, tableSpot.z);
            table.AddDrink(drink);

            // 5. hand goes back to its place at the waiter's side
            if (HasServiceDrinks()) yield return MoveHand(RestWorldPos() + Vector3.up * 0.15f, handMoveTime * 0.6f, HasServiceDrinks);
            _leftHand.localPosition = _leftHandRestLocal;
        }

        // the drink was destroyed (shot) before it reached the table: the hand just goes back
        IEnumerator GiveUp(GameObject drink)
        {
            _onTray.Remove(drink);
            _held = null;
            if (IsDrinkIntact(drink)) Destroy(drink);
            if (HasServiceDrinks()) yield return MoveHand(RestWorldPos() + Vector3.up * 0.15f, handMoveTime * 0.6f, HasServiceDrinks);
            _leftHand.localPosition = _leftHandRestLocal;
        }

        private bool HasServiceDrinks() => IsDrinkIntact(_held) || _onTray.Exists(IsDrinkIntact);

        private static bool IsDrinkIntact(GameObject drink) => drink != null && drink.activeInHierarchy &&
            (!drink.TryGetComponent<FX.BottleShatter>(out var shatter) || !shatter.IsBroken);

        Vector3 RestWorldPos() => transform.TransformPoint(_leftHandRestLocal);

        IEnumerator MoveHand(Vector3 target, float time, System.Func<bool> canContinue = null)
        {
            Vector3 from = _leftHand.position;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                if (canContinue != null && !canContinue()) yield break;
                _leftHand.position = Vector3.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / time));
                yield return null;
            }
            _leftHand.position = target;
        }

        // ------------------------------------------------------------------ walking

        public IEnumerator WalkTo(Vector3 target, System.Func<bool> canContinue = null)
        {
            target.y = transform.position.y;
            var path = PlanPath(transform.position, target);
            for (int i = 1; i < path.Count; i++)
            {
                if (canContinue != null && !canContinue()) break;
                yield return WalkStraight(path[i], canContinue);
            }
            _walker.externalSpeed = 0f;
        }

        public IEnumerator EnterRoom(System.Func<bool> canContinue = null)
        {
            if (!IsBackstage) yield break;
            yield return WalkDoorSegment(serviceDoor.Bend.position, canContinue);
            yield return WalkDoorSegment(serviceDoor.RoomSide.position, canContinue);
        }

        public IEnumerator ReturnToDoor()
        {
            IsReturning = true;
            if (freeze)
            {
                if (TryGetComponent(out CharacterPush push)) push.CancelWaiterShove();
                freeze = false;
                RestoreTray();
            }

            if (serviceDoor == null)
                yield return WalkTo(_home);
            else if ((transform.position - _home).sqrMagnitude > 0.01f)
            {
                if (serviceDoor.IsInside(transform.position))
                {
                    yield return WalkTo(serviceDoor.RoomSide.position);
                    yield return WalkDoorSegment(serviceDoor.RoomSide.position);
                }
                yield return WalkDoorSegment(serviceDoor.Bend.position);
                yield return WalkDoorSegment(serviceDoor.Backstage.position);
            }
            IsReturning = false;
        }

        private IEnumerator WalkDoorSegment(Vector3 target, System.Func<bool> canContinue = null)
        {
            target.y = transform.position.y;
            while ((target - transform.position).sqrMagnitude > 0.0025f && (canContinue == null || canContinue()))
            {
                RotateToward(target - transform.position);
                _walker.externalSpeed = TravelSpeed;
                transform.position = Vector3.MoveTowards(transform.position, target, TravelSpeed * Time.deltaTime);
                yield return null;
            }
            _walker.externalSpeed = 0f;
        }

        private void RestoreTray()
        {
            if (_tray == null || !_trayDown) return;
            _tray.SetParent(_trayParent, false);
            _tray.SetLocalPositionAndRotation(_trayPos, _trayRot);
            _tray.localScale = _trayScale;
            _trayDown = false;
        }

        /// <summary>Steers 'self' away from every other character (waiters, vikings) so nobody walks through anybody.</summary>
        public Vector3 Steer(Transform self, Vector3 desired, out bool close)
        {
            Vector3 steer = Vector3.zero;
            Transform nearest = null; float nearestD = float.MaxValue;
            close = false;
            foreach (var other in OthersT)
            {
                if (other == null || other == self) continue;
                Vector3 away = self.position - other.position; away.y = 0f;
                float d = away.magnitude;
                if (d >= avoidRadius || d < 1e-4f) continue;
                float w = 1f - d / avoidRadius;
                // go around on the right-hand side, so two characters facing each other do not block
                Vector3 side = Vector3.Cross(Vector3.up, desired);
                bool ahead = Vector3.Dot(-away, desired) > 0f;
                steer += away.normalized * w * 1.5f + (ahead ? side * w * 1.2f : Vector3.zero);
                if (d < minSeparation) { close = true; self.position += away.normalized * (minSeparation - d) * 0.5f; if (d < nearestD) { nearestD = d; nearest = other; } }
            }
            // blocked for a while: shove the one in the way
            var me = self.GetComponent<CharacterPush>();
            if (me == null) me = self.gameObject.AddComponent<CharacterPush>();
            if (close && nearest != null)
            {
                var op = nearest.GetComponent<CharacterPush>();
                if (op == null) op = nearest.gameObject.AddComponent<CharacterPush>();
                me.Blocked(op, Time.deltaTime);
            }
            else me.Free();
            return steer == Vector3.zero ? desired : (desired + steer).normalized;
        }

        IEnumerator WalkStraight(Vector3 target, System.Func<bool> canContinue)
        {
            target.y = transform.position.y;
            float blocked = 0f;
            float deadline = Time.time + Mathf.Max(3f, Vector3.Distance(transform.position, target) / Mathf.Max(TravelSpeed, 0.1f) * 2f + 2f);
            while (Time.time < deadline && (canContinue == null || canContinue()))
            {
                if (freeze) { _walker.externalSpeed = 0f; yield return null; continue; }
                Vector3 to = target - transform.position; to.y = 0f;
                float dist = to.magnitude;
                if (dist < 0.05f) break;
                if (blocked > 3.5f && dist < 0.6f) break;                   // someone is standing on the spot: stop next to it

                Vector3 desired = to / dist;
                Vector3 dir = Steer(transform, desired, out bool close);
                blocked = close ? blocked + Time.deltaTime : 0f;

                float speed = Mathf.Min(TravelSpeed, dist * 6f + 0.6f);     // slow down when arriving
                if (close) speed *= 0.5f;
                _walker.externalSpeed = speed;
                float step = Mathf.Min(speed * Time.deltaTime, dist);
                transform.position += dir * step;
                RotateToward(dir);
                if (_leftHand != null && _held == null) _leftHand.localPosition = _leftHandRestLocal;
                yield return null;
            }
            if ((target - transform.position).sqrMagnitude < 0.0025f) transform.position = target;
        }

        // moves the stand point sideways if another waiter is already standing there
        Vector3 FreeStand(Vector3 stand)
        {
            foreach (float off in new[] { 0f, 0.8f, -0.8f, 1.6f, -1.6f })
            {
                var c = stand + Vector3.right * off;
                bool free = true;
                foreach (var o in All)
                {
                    if (o == null || o.transform == transform) continue;
                    Vector3 d = o.transform.position - c; d.y = 0f;
                    if (d.magnitude < 0.8f) { free = false; break; }
                }
                if (free) return c;
            }
            return stand;
        }

        public IEnumerator FaceDirection(Vector3 dir, System.Func<bool> canContinue = null)
        {
            _walker.externalSpeed = 0f;
            for (int i = 0; i < 90 && Quaternion.Angle(transform.rotation, FaceRotation(dir)) > 1f; i++)
            {
                if (canContinue != null && !canContinue()) yield break;
                RotateToward(dir);
                yield return null;
            }
            transform.rotation = FaceRotation(dir);
        }

        // the model's front is its local -Z axis
        Quaternion FaceRotation(Vector3 dir) =>
            Quaternion.LookRotation(_walker.frontIsNegativeZ ? -dir : dir, Vector3.up);

        void RotateToward(Vector3 dir)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, FaceRotation(dir), turnSpeed * Time.deltaTime);
        }

        // ------------------------------------------------------------------ going around obstacles

        struct Rect2 { public float minX, maxX, minZ, maxZ; }

        List<Rect2> CollectObstacles()
        {
            var list = new List<Rect2>();
            foreach (var t in FindObjectsByType<CustomerTable>(FindObjectsInactive.Exclude))
            {
                var c = t.Center; float r = t.Radius + obstacleMargin * 0.5f;
                list.Add(new Rect2 { minX = c.x - r, maxX = c.x + r, minZ = c.z - r, maxZ = c.z + r });
            }
            foreach (var v in FindObjectsByType<VikingDrinker>(FindObjectsInactive.Exclude))
            {
                var p = v.transform.position; float r = 0.55f;
                list.Add(new Rect2 { minX = p.x - r, maxX = p.x + r, minZ = p.z - r, maxZ = p.z + r });
            }
            if (extraObstacles != null)
                foreach (var rend in extraObstacles)
                {
                    if (rend == null) continue;
                    var b = rend.bounds;
                    list.Add(new Rect2 { minX = b.min.x - obstacleMargin, maxX = b.max.x + obstacleMargin, minZ = b.min.z - obstacleMargin, maxZ = b.max.z + obstacleMargin });
                }
            return list;
        }

        static bool Inside(Vector3 p, Rect2 r) => p.x > r.minX && p.x < r.maxX && p.z > r.minZ && p.z < r.maxZ;

        // slab test: does the segment a-b cross the rectangle?
        static bool Crosses(Vector3 a, Vector3 b, Rect2 r)
        {
            float t0 = 0f, t1 = 1f;
            float dx = b.x - a.x, dz = b.z - a.z;
            if (!Clip(-dx, a.x - r.minX, ref t0, ref t1)) return false;
            if (!Clip(dx, r.maxX - a.x, ref t0, ref t1)) return false;
            if (!Clip(-dz, a.z - r.minZ, ref t0, ref t1)) return false;
            if (!Clip(dz, r.maxZ - a.z, ref t0, ref t1)) return false;
            return t1 - t0 > 1e-4f;
        }

        static bool Clip(float p, float q, ref float t0, ref float t1)
        {
            if (Mathf.Abs(p) < 1e-6f) return q >= 0f;
            float r = q / p;
            if (p < 0f) { if (r > t1) return false; if (r > t0) t0 = r; }
            else { if (r < t0) return false; if (r < t1) t1 = r; }
            return true;
        }

        public List<Vector3> PlanPath(Vector3 from, Vector3 to)
        {
            var obstacles = CollectObstacles();
            // an obstacle that already contains the start or the end point cannot be avoided: ignore it
            obstacles.RemoveAll(o => Inside(from, o) || Inside(to, o));

            var path = new List<Vector3> { from, to };
            for (int iter = 0; iter < 12; iter++)
            {
                bool changed = false;
                for (int i = 0; i < path.Count - 1 && !changed; i++)
                {
                    foreach (var o in obstacles)
                    {
                        if (!Crosses(path[i], path[i + 1], o)) continue;
                        const float pad = 0.12f;
                        var corners = new[]
                        {
                            new Vector3(o.minX - pad, from.y, o.minZ - pad), new Vector3(o.minX - pad, from.y, o.maxZ + pad),
                            new Vector3(o.maxX + pad, from.y, o.minZ - pad), new Vector3(o.maxX + pad, from.y, o.maxZ + pad),
                        };
                        float best = float.MaxValue; Vector3 bestC = corners[0];
                        foreach (var c in corners)
                        {
                            float len = Vector3.Distance(path[i], c) + Vector3.Distance(c, path[i + 1]);
                            if (len < best) { best = len; bestC = c; }
                        }
                        path.Insert(i + 1, bestC);
                        changed = true;
                        break;
                    }
                }
                if (!changed) break;
            }
            return path;
        }

        // ------------------------------------------------------------------ helpers

        static Bounds ObjectBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Moves the object so its lowest point rests at height y, centred on xz.</summary>
        static void PlaceOnSurface(GameObject go, float y, Vector3 centre)
        {
            var b = ObjectBounds(go);
            go.transform.position += new Vector3(centre.x - b.center.x, y - b.min.y, centre.z - b.center.z);
        }
    }
}
