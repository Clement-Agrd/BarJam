using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BarJam.FX;
using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>
    /// Two vikings and up to three spectators gather while a waiter brings a fresh board.
    /// Afterwards the board disappears and everyone returns to what they were doing.
    /// </summary>
    public class ShotContest : MonoBehaviour
    {
        [Header("Scene")]
        public WaiterServing bringer;
        [Tooltip("Template for each board and its shot glasses.")]
        public Transform board;
        [Tooltip("The table the board is put on.")]
        public Renderer contestTable;
        public Transform[] shots;

        [Header("Contest")]
        [Range(0f, 1f)] public float crowdShare = 0.8f;
        public float crowdRadius = 3.2f;
        public float duelistDistance = 1.15f;
        public float runSpeed = 5f;
        public float vikingSpeed = 4f;
        [Tooltip("Seconds between attempts when this contest schedules itself (0 = one attempt).")]
        public float repeatDelay = 35f;
        [Tooltip("Hand speed of the duelists (lower = faster).")]
        public Vector2 duelistSpeed = new Vector2(0.28f, 0.42f);
        public float shotDrinkTime = 0.25f;

        class Person
        {
            public Transform t; public WindmillWalker walker; public VikingDrinker drinker;
            public Vector3 homePos; public Quaternion homeRot; public float homeExt;
            public Transform leftHand, rightHand; public Vector3 leftRest, rightRest;
        }

        bool _carrying, _cheering;
        Transform _wLeft, _wRight;
        Vector3 _wLeftRest, _wRightRest;
        int _moving, _countA, _countB;
        int[] _shotIndices;
        Transform _activeBoard;
        Transform[] _activeShots;
        WaiterServing _carrier;

        Vector3? _topOverride;

        /// <summary>Raised each time a duelist has drunk a shot.</summary>
        public System.Action shotDrunk;

        /// <summary>The shots of the board that stands on a table, while the contest runs.</summary>
        public IEnumerable<BarTarget> LiveShots => _activeShots == null
            ? Enumerable.Empty<BarTarget>()
            : _activeShots.Where(s => s != null && s.gameObject.activeSelf).Select(s => s.GetComponent<BarTarget>()).Where(t => t != null);

        public bool CanRunAt(CustomerTable table)
        {
            if (IsRunning || table.eventLock || board == null) return false;
            return FindObjectsByType<VikingDrinker>(FindObjectsInactive.Exclude)
                .Count(v => v.table == table && v.isActiveAndEnabled && !v.paused && v.GetComponent<PushLoop>() == null && v.GetComponent<PushVictim>() == null) >= 2;
        }

        Vector3 TableTop
        {
            get
            {
                if (_topOverride.HasValue) return _topOverride.Value;
                var b = contestTable.bounds;
                return new Vector3(b.center.x, b.max.y, b.center.z);
            }
        }

        [Tooltip("If off, an EventDirector decides when the contest starts (it calls RunEvent).")]
        public bool autoRun = true;
        public bool IsRunning { get; private set; }
        internal int StartedCount { get; private set; }

        void Awake()
        {
            if (board == null) return;

            var hierarchy = board.GetComponentsInChildren<Transform>(true);
            _shotIndices = (shots ?? System.Array.Empty<Transform>()).Where(s => s != null)
                .Select(s => System.Array.IndexOf(hierarchy, s)).Where(i => i >= 0).ToArray();
            board.gameObject.SetActive(false);
        }

        IEnumerator Start()
        {
            yield return null; yield return null;           // let the others initialise
            if (bringer != null && bringer.holdServing) bringer.BeginServing();
            if (!autoRun) yield break;
            if (repeatDelay > 0f) yield return new WaitForSeconds(Random.Range(repeatDelay * .65f, repeatDelay * 1.35f));
            while (true)
            {
                yield return RunEvent();
                if (repeatDelay <= 0f) yield break;
                yield return new WaitForSeconds(Random.Range(repeatDelay * .65f, repeatDelay * 1.35f));
            }
        }

        /// <summary>Brings a new board and runs one contest.</summary>
        public IEnumerator RunEvent()
        {
            if (IsRunning) yield break;
            if (board == null || contestTable == null || _shotIndices == null || _shotIndices.Length == 0) { Debug.LogWarning("ShotContest: missing references.", this); yield break; }
            var serviceTable = contestTable.GetComponentInParent<CustomerTable>();
            if (serviceTable != null && serviceTable.eventLock) yield break;

            Vector3 center = TableTop;
            var drinkers = FindObjectsByType<VikingDrinker>(FindObjectsInactive.Exclude)
                .Where(v => v.isActiveAndEnabled && !v.paused && v.GetComponent<PushLoop>() == null && v.GetComponent<PushVictim>() == null)
                .OrderBy(v => (v.transform.position - center).sqrMagnitude).ToArray();
            var duelists = drinkers.Where(v => serviceTable == null || v.table == serviceTable).Take(2)
                .OrderBy(v => v.transform.position.x).ToArray();
            if (duelists.Length < 2) yield break;
            var carrier = bringer != null && bringer.CanCarryBarrel && bringer.IsBackstage
                ? bringer : WaiterServing.FindAvailableCarrier();
            if (carrier == null) yield break;

            IsRunning = true;
            StartedCount++;
            _carrier = carrier;
            carrier.noShove = true;
            carrier.AbortService();

            int spectatorCount = Mathf.Clamp(Mathf.RoundToInt(drinkers.Length * crowdShare) - 2, 0, 3);
            var crowd = drinkers.Where(v => v != duelists[0] && v != duelists[1]).Take(spectatorCount).Select(CreatePerson).ToArray();
            var a = CreatePerson(duelists[0]);
            var b = CreatePerson(duelists[1]);
            var participants = new[] { a, b }.Concat(crowd).ToArray();
            foreach (var participant in participants) participant.drinker.paused = true;

            if (serviceTable != null)
            {
                serviceTable.eventLock = true;
                serviceTable.ClearDrinks();
            }

            Gather(a, b, crowd);
            yield return BringBoard();
            StartCoroutine(RestoreService(carrier));
            while (_moving > 0) yield return null;
            yield return RunContest(a, b, crowd, participants);
            if (serviceTable != null) serviceTable.eventLock = false;
            _carrier = null;
            IsRunning = false;
        }

        /// <summary>
        /// The player puts a fresh board on a table: the same contest as the normal game, without a waiter bringing the board.
        /// "navigator" is any active waiter, used to find paths.
        /// </summary>
        public IEnumerator RunDelivered(CustomerTable serviceTable, WaiterServing navigator)
        {
            if (navigator == null || _shotIndices == null || _shotIndices.Length == 0 || !CanRunAt(serviceTable)) yield break;

            Vector3 top = new Vector3(serviceTable.Center.x, serviceTable.TopY, serviceTable.Center.z);
            _topOverride = top;
            Vector3 center = top;
            var drinkers = FindObjectsByType<VikingDrinker>(FindObjectsInactive.Exclude)
                .Where(v => v.isActiveAndEnabled && !v.paused && v.GetComponent<PushLoop>() == null && v.GetComponent<PushVictim>() == null)
                .OrderBy(v => (v.transform.position - center).sqrMagnitude).ToArray();
            var duelists = drinkers.Where(v => v.table == serviceTable).Take(2).OrderBy(v => v.transform.position.x).ToArray();
            if (duelists.Length < 2) { _topOverride = null; yield break; }

            IsRunning = true;
            StartedCount++;
            _carrier = navigator;
            serviceTable.eventLock = true;
            serviceTable.ClearDrinks();

            int spectatorCount = Mathf.Clamp(Mathf.RoundToInt(drinkers.Length * crowdShare) - 2, 0, 3);
            var crowd = drinkers.Where(v => v != duelists[0] && v != duelists[1]).Take(spectatorCount).Select(CreatePerson).ToArray();
            var a = CreatePerson(duelists[0]);
            var b = CreatePerson(duelists[1]);
            var participants = new[] { a, b }.Concat(crowd).ToArray();
            foreach (var participant in participants) participant.drinker.paused = true;

            // the board appears on the table
            _activeBoard = Instantiate(board, top, Quaternion.identity);
            _activeBoard.name = board.name + " · Concours";
            var hierarchy = _activeBoard.GetComponentsInChildren<Transform>(true);
            _activeShots = _shotIndices.Select(i => hierarchy[i]).ToArray();
            foreach (var shot in _activeShots)
            {
                if (shot.TryGetComponent(out BottleShatter shatter)) shatter.respawnDelay = 0f;
                if (shot.TryGetComponent(out BarTarget shotTarget)) shotTarget.Configure(BarTarget.TargetKind.Alcohol);
            }
            _activeBoard.gameObject.SetActive(true);
            StartCoroutine(PopBoard(_activeBoard));

            Gather(a, b, crowd);
            while (_moving > 0) yield return null;
            yield return RunContest(a, b, crowd, participants);
            serviceTable.eventLock = false;
            _topOverride = null;
            _carrier = null;
            IsRunning = false;
        }

        static IEnumerator PopBoard(Transform t)
        {
            Vector3 full = t.localScale;
            for (float k = 0f; k < 0.25f; k += Time.deltaTime)
            {
                if (t == null) yield break;
                t.localScale = full * Mathf.SmoothStep(0f, 1f, k / 0.25f);
                yield return null;
            }
            if (t != null) t.localScale = full;
        }

        static Person CreatePerson(VikingDrinker drinker)
        {
            var person = new Person
            {
                t = drinker.transform, walker = drinker.GetComponent<WindmillWalker>(), drinker = drinker,
                leftHand = drinker.transform.Find("left_hand"), rightHand = drinker.transform.Find("right_hand"),
            };
            person.homePos = person.t.position;
            person.homeRot = person.t.rotation;
            person.homeExt = person.walker.externalSpeed;
            if (person.leftHand) person.leftRest = person.leftHand.localPosition;
            if (person.rightHand) person.rightRest = person.rightHand.localPosition;
            return person;
        }

        void LateUpdate()
        {
            if (!_carrying || _carrier == null || _activeBoard == null) return;
            var w = _carrier.transform;
            _activeBoard.SetPositionAndRotation(BoardCarryPosition(w), w.rotation);
            if (_wLeft) _wLeft.position = _activeBoard.position - _activeBoard.right * 0.3f - Vector3.up * 0.01f;
            if (_wRight) _wRight.position = _activeBoard.position + _activeBoard.right * 0.3f - Vector3.up * 0.01f;
        }

        static Vector3 BoardCarryPosition(Transform waiter) => waiter.TransformPoint(new Vector3(0f, 2f, -1.5f));

        // ------------------------------------------------------------------ the waiter brings the board

        IEnumerator BringBoard()
        {
            var w = _carrier.transform;
            _wLeft = w.Find("left_hand"); _wRight = w.Find("right_hand");
            _wLeftRest = _wLeft.localPosition; _wRightRest = _wRight.localPosition;

            yield return _carrier.ReturnToDoor();
            yield return _carrier.PutTrayDown();

            _activeBoard = Instantiate(board, BoardCarryPosition(w), w.rotation);
            _activeBoard.name = board.name + " · Concours";
            var hierarchy = _activeBoard.GetComponentsInChildren<Transform>(true);
            _activeShots = _shotIndices.Select(i => hierarchy[i]).ToArray();
            foreach (var shot in _activeShots)
                if (shot.TryGetComponent(out BottleShatter shatter))
                    shatter.respawnDelay = 0f;
            _activeBoard.gameObject.SetActive(true);
            _carrying = true;

            Vector3 top = TableTop;
            Vector3 stand = new Vector3(top.x, 0f, top.z + contestTable.bounds.extents.z + 0.5f);
            float oldSpeed = _carrier.walkSpeed;
            _carrier.walkSpeed = runSpeed;
            yield return _carrier.EnterRoom();
            yield return _carrier.WalkTo(stand);
            _carrier.walkSpeed = oldSpeed;
            yield return _carrier.FaceDirection(top - w.position);

            _carrying = false;
            Vector3 from = _activeBoard.position; Quaternion fromRot = _activeBoard.rotation;
            Vector3 over = new Vector3(top.x, top.y + 0.35f, top.z);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.6f);
                _activeBoard.position = Vector3.Lerp(from, over, k); _activeBoard.rotation = Quaternion.Slerp(fromRot, Quaternion.identity, k);
                if (_wLeft) _wLeft.position = _activeBoard.position + Vector3.left * 0.3f;
                if (_wRight) _wRight.position = _activeBoard.position + Vector3.right * 0.3f;
                yield return null;
            }
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                _activeBoard.position = Vector3.Lerp(over, top, t / 0.3f);
                yield return null;
            }
            _activeBoard.SetPositionAndRotation(top, Quaternion.identity);
            _wLeft.localPosition = _wLeftRest; _wRight.localPosition = _wRightRest;
        }

        static IEnumerator RestoreService(WaiterServing carrier)
        {
            yield return carrier.ReturnToDoor();
            yield return carrier.PickTrayUp();
            carrier.noShove = false;
            carrier.BeginServing();
        }

        // ------------------------------------------------------------------ the contest

        void Gather(Person a, Person b, Person[] crowd)
        {
            Vector3 top = TableTop;
            var c = new Vector3(top.x, 0f, top.z);
            Vector3 west = c + Vector3.left * duelistDistance, east = c + Vector3.right * duelistDistance;
            _moving = 0;
            StartCoroutine(Go(a, west, Vector3.right, vikingSpeed * 1.25f));
            StartCoroutine(Go(b, east, Vector3.left, vikingSpeed * 1.25f));
            for (int i = 0; i < crowd.Length; i++)
            {
                float t = (i + 0.5f) / crowd.Length * 280f;
                float ang = (t < 140f ? 20f + t : 200f + (t - 140f)) * Mathf.Deg2Rad;
                Vector3 pos = c + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (crowdRadius + Random.Range(-0.1f, 0.3f));
                StartCoroutine(Go(crowd[i], pos, c - pos, vikingSpeed));
            }
        }

        IEnumerator RunContest(Person a, Person b, Person[] crowd, Person[] participants)
        {
            Vector3 top = TableTop;
            // the shots are shared: the western half is for 'a', the eastern half for 'b'
            var live = _activeShots.Where(s => s != null && s.gameObject.activeSelf &&
                (!s.TryGetComponent(out BottleShatter shatter) || !shatter.IsBroken)).ToList();
            var mineA = live.Where(s => s.position.x <= top.x).OrderBy(s => (s.position - a.t.position).sqrMagnitude).ToList();
            var mineB = live.Where(s => s.position.x > top.x).OrderBy(s => (s.position - b.t.position).sqrMagnitude).ToList();
            while (mineA.Count > mineB.Count + 1) { var m = mineA[mineA.Count - 1]; mineA.RemoveAt(mineA.Count - 1); mineB.Add(m); }
            while (mineB.Count > mineA.Count + 1) { var m = mineB[mineB.Count - 1]; mineB.RemoveAt(mineB.Count - 1); mineA.Add(m); }

            _cheering = true;
            foreach (var p in crowd) StartCoroutine(Cheer(p));

            // ready... go!
            yield return new WaitForSeconds(0.35f);
            float finishA = -1f, finishB = -1f, t0 = Time.time; _countA = 0; _countB = 0;
            StartCoroutine(Duel(a, mineA, v => { finishA = Time.time - t0; }, n => _countA = n));
            StartCoroutine(Duel(b, mineB, v => { finishB = Time.time - t0; }, n => _countB = n));
            while (finishA < 0f || finishB < 0f) yield return null;
            Destroy(_activeBoard.gameObject);
            _activeBoard = null;
            _activeShots = null;

            // the winner raises his arms
            var winner = _countA != _countB ? (_countA > _countB ? a : b) : (finishA <= finishB ? a : b);
            yield return Victory(winner);
            _cheering = false;
            yield return null;

            // everybody goes back
            _moving = 0;
            foreach (var p in participants)
                StartCoroutine(Go(p, p.homePos, Vector3.zero, vikingSpeed, true));
            while (_moving > 0) yield return null;
            foreach (var participant in participants) participant.drinker.paused = false;
        }

        IEnumerator Duel(Person p, List<Transform> mine, System.Action<Person> done, System.Action<int> count)
        {
            float speed = Random.Range(duelistSpeed.x, duelistSpeed.y);
            int drunk = 0;
            foreach (var s in mine)
            {
                var sh = s != null ? s.GetComponent<BottleShatter>() : null;
                if (s == null || !s.gameObject.activeSelf || (sh != null && sh.IsBroken)) continue;   // broken by the player: nothing to drink
                yield return p.drinker.DrinkRoutine(s.gameObject, speed, shotDrinkTime, false);
                drunk++; count(drunk);
                shotDrunk?.Invoke();
            }
            done(p);
        }

        IEnumerator Victory(Person p)
        {
            if (p.leftHand == null || p.rightHand == null) yield break;
            Vector3 l0 = p.leftHand.position, r0 = p.rightHand.position;
            Vector3 lt = p.t.position + Vector3.up * 2.0f + p.t.right * 0.35f, rt = p.t.position + Vector3.up * 2.0f - p.t.right * 0.35f;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.35f);
                p.leftHand.position = Vector3.Lerp(l0, lt, k); p.rightHand.position = Vector3.Lerp(r0, rt, k);
                yield return null;
            }
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                float bob = Mathf.Abs(Mathf.Sin(t * 9f)) * 0.12f;
                p.leftHand.position = lt + Vector3.up * bob; p.rightHand.position = rt + Vector3.up * bob;
                yield return null;
            }
            p.leftHand.localPosition = p.leftRest; p.rightHand.localPosition = p.rightRest;
        }

        IEnumerator Cheer(Person p)
        {
            if (p.rightHand == null) yield break;
            float phase = Random.value * 6f, rate = Random.Range(6f, 9f);
            yield return new WaitForSeconds(Random.value * 0.5f);
            while (_cheering)
            {
                float up = Mathf.Max(0f, Mathf.Sin(Time.time * rate + phase));
                p.rightHand.position = p.t.TransformPoint(p.rightRest) + Vector3.up * (0.25f + up * 0.35f);
                yield return null;
            }
            p.rightHand.localPosition = p.rightRest;
        }

        // walks to 'pos' (avoiding the tables), then looks toward 'look' (zero = back to his own rotation)
        IEnumerator Go(Person p, Vector3 pos, Vector3 look, float speed, bool returning = false)
        {
            _moving++;
            if (!returning)
            {
                float deadline = Time.time + 8f;
                while (!p.drinker.IsIdleWhilePaused && Time.time < deadline) yield return null;
            }
            pos.y = p.t.position.y;
            var path = _carrier.PlanPath(p.t.position, pos);
            float giveUp = Time.time + Mathf.Max(3f, Vector3.Distance(p.t.position, pos) / speed * 2f + 2f);
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 target = path[i];
                while (true)
                {
                    Vector3 to = target - p.t.position; to.y = 0f;
                    float d = to.magnitude;
                    if (d < 0.06f || Time.time > giveUp) break;
                    Vector3 dirTo = _carrier.Steer(p.t, to / d, out bool tooClose);
                    float sp = Mathf.Min(speed, d * 6f + 0.6f) * (tooClose ? 0.5f : 1f);
                    p.walker.externalSpeed = sp;
                    p.t.position += dirTo * Mathf.Min(sp * Time.deltaTime, d);
                    p.t.rotation = Quaternion.RotateTowards(p.t.rotation, Face(p, dirTo), 540f * Time.deltaTime);
                    yield return null;
                }
            }
            p.t.position = new Vector3(pos.x, p.t.position.y, pos.z);
            p.walker.externalSpeed = 0f;

            // turn to the final direction
            Quaternion end = returning ? p.homeRot : Face(p, look);
            for (int i = 0; i < 90 && Quaternion.Angle(p.t.rotation, end) > 1f; i++)
            {
                p.t.rotation = Quaternion.RotateTowards(p.t.rotation, end, 540f * Time.deltaTime);
                yield return null;
            }
            p.t.rotation = end;
            if (returning)
            {
                p.walker.externalSpeed = p.homeExt;
                if (p.drinker != null) p.drinker.ResetFacing();
            }
            else if (p.drinker != null) p.drinker.FaceDirection(look);
            _moving--;
        }

        static Quaternion Face(Person p, Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return p.t.rotation;
            return Quaternion.LookRotation(p.walker.frontIsNegativeZ ? -dir.normalized : dir.normalized, Vector3.up);
        }

    }
}
