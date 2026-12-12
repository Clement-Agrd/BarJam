using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>
    /// Shot-drinking contest. The waiter who spawns holding the shot board puts his tray down, runs to the contest table
    /// and puts the board on it. Two vikings drink the shots as fast as they can, and up to three vikings gather
    /// around the table to watch. Afterwards everybody goes back to what he was doing. It starts again after a while.
    /// </summary>
    public class ShotContest : MonoBehaviour
    {
        [Header("Scene")]
        public WaiterServing bringer;
        [Tooltip("Root of the board (its children are the shot glasses).")]
        public Transform board;
        [Tooltip("The table the board is put on.")]
        public Renderer contestTable;
        public Transform[] shots;

        [Header("Contest")]
        [Range(0f, 1f)] public float crowdShare = 0.8f;
        public float crowdRadius = 3.2f;
        public float duelistDistance = 1.15f;
        public float runSpeed = 5f;
        public float vikingSpeed = 2.6f;
        [Tooltip("Seconds between two contests (0 = only one).")]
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

        readonly List<Vector3> _shotPos = new List<Vector3>();
        readonly List<Quaternion> _shotRot = new List<Quaternion>();
        readonly List<Vector3> _shotScale = new List<Vector3>();
        bool _carrying, _cheering;
        Transform _wLeft, _wRight;
        Vector3 _wLeftRest, _wRightRest;
        int _moving, _countA, _countB;

        Vector3 TableTop
        {
            get { var b = contestTable.bounds; return new Vector3(b.center.x, b.max.y, b.center.z); }
        }

        [Tooltip("If off, an EventDirector decides when the contest starts (it calls RunEvent).")]
        public bool autoRun = true;
        bool _init, _brought;

        IEnumerator Start()
        {
            yield return null; yield return null;           // let the others initialise
            if (!autoRun) yield break;
            while (true)
            {
                yield return RunEvent();
                if (repeatDelay <= 0f) yield break;
                yield return new WaitForSeconds(repeatDelay);
            }
        }

        /// <summary>One whole event: the waiter brings the board (the first time only), then the contest.</summary>
        public IEnumerator RunEvent()
        {
            if (bringer == null || board == null || contestTable == null) { Debug.LogWarning("ShotContest: missing references.", this); yield break; }
            var serviceTable = contestTable.GetComponentInParent<CustomerTable>();
            if (serviceTable != null && serviceTable.eventLock) yield break;

            Vector3 center = TableTop;
            var drinkers = FindObjectsByType<VikingDrinker>(FindObjectsInactive.Exclude)
                .Where(v => v.isActiveAndEnabled && !v.paused && v.GetComponent<PushLoop>() == null && v.GetComponent<PushVictim>() == null)
                .OrderBy(v => (v.transform.position - center).sqrMagnitude).ToArray();
            var duelists = drinkers.Where(v => serviceTable == null || v.table == serviceTable).Take(2)
                .OrderBy(v => v.transform.position.x).ToArray();
            if (duelists.Length < 2) yield break;

            int spectatorCount = Mathf.Clamp(Mathf.RoundToInt(drinkers.Length * crowdShare) - 2, 0, 3);
            var crowd = drinkers.Where(v => v != duelists[0] && v != duelists[1]).Take(spectatorCount).Select(CreatePerson).ToArray();
            var a = CreatePerson(duelists[0]);
            var b = CreatePerson(duelists[1]);
            var participants = new[] { a, b }.Concat(crowd).ToArray();
            foreach (var participant in participants) participant.drinker.paused = true;

            if (!_init)
            {
                _init = true;
                foreach (var s in shots) { _shotPos.Add(s.localPosition); _shotRot.Add(s.localRotation); _shotScale.Add(s.localScale); }
            }
            if (serviceTable != null)
            {
                serviceTable.eventLock = true;
                serviceTable.ClearDrinks();
            }

            if (!_brought)
            {
                _brought = true;
                bringer.noShove = true;
                yield return BringBoard();
                bringer.noShove = false;
            }
            yield return RunContest(a, b, crowd, participants);
            if (serviceTable != null) serviceTable.eventLock = false;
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
            if (!_carrying || bringer == null) return;
            var w = bringer.transform;
            board.position = w.TransformPoint(new Vector3(0f, 2.0f, -1.5f));
            board.rotation = w.rotation;
            if (_wLeft) _wLeft.position = board.position + board.right * -0.3f + Vector3.up * -0.01f;
            if (_wRight) _wRight.position = board.position + board.right * 0.3f + Vector3.up * -0.01f;
        }

        // ------------------------------------------------------------------ the waiter brings the board

        IEnumerator BringBoard()
        {
            var w = bringer.transform;
            _wLeft = w.Find("left_hand"); _wRight = w.Find("right_hand");
            _wLeftRest = _wLeft.localPosition; _wRightRest = _wRight.localPosition;

            // 1. he puts his tray down on the floor next to him
            Transform tray = _wRight.childCount > 0 ? _wRight.GetChild(0) : null;
            Transform trayParent = _wRight; Vector3 trayPos = default; Quaternion trayRot = default; Vector3 trayScale = default;
            if (tray != null)
            {
                trayPos = tray.localPosition; trayRot = tray.localRotation; trayScale = tray.localScale;
                Vector3 target = w.position - w.right * 0.9f;
                yield return MoveTransform(_wRight, w.position + Vector3.up * 0.25f + (-w.right) * 0.5f, 0.35f);
                var rs = tray.GetComponentsInChildren<Renderer>();
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                tray.SetParent(null, true);
                tray.position += new Vector3(target.x - b.center.x, 0.02f - b.min.y, target.z - b.center.z);
                yield return MoveTransform(_wRight, _wRight.parent.TransformPoint(_wRightRest), 0.3f);
                _wRight.localPosition = _wRightRest;
            }

            // 2. the board goes in his hands, he runs to the contest table
            board.position = w.TransformPoint(new Vector3(0f, 2.0f, -1.5f));
            _carrying = true;

            Vector3 top = TableTop;
            Vector3 stand = new Vector3(top.x, 0f, top.z + contestTable.bounds.extents.z + 0.5f);
            float oldSpeed = bringer.walkSpeed;
            bringer.walkSpeed = runSpeed;
            yield return bringer.EnterRoom();
            yield return bringer.WalkTo(stand);
            bringer.walkSpeed = oldSpeed;
            yield return bringer.FaceDirection(top - w.position);

            // 3. he puts it down
            _carrying = false;
            Vector3 from = board.position; Quaternion fromRot = board.rotation;
            Vector3 over = new Vector3(top.x, top.y + 0.35f, top.z);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.6f);
                board.position = Vector3.Lerp(from, over, k); board.rotation = Quaternion.Slerp(fromRot, Quaternion.identity, k);
                if (_wLeft) _wLeft.position = board.position + Vector3.left * 0.3f;
                if (_wRight) _wRight.position = board.position + Vector3.right * 0.3f;
                yield return null;
            }
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                board.position = Vector3.Lerp(over, top, t / 0.3f);
                yield return null;
            }
            board.position = top; board.rotation = Quaternion.identity;
            _wLeft.localPosition = _wLeftRest; _wRight.localPosition = _wRightRest;

            // 4. back to work: he takes his tray again
            bringer.walkSpeed = runSpeed;
            yield return bringer.ReturnToDoor();
            bringer.walkSpeed = oldSpeed;
            if (tray != null)
            {
                tray.SetParent(trayParent, false);
                tray.localPosition = trayPos; tray.localRotation = trayRot; tray.localScale = trayScale;
            }
            yield return bringer.WalkTo(bringer.Home);
            bringer.BeginServing();
        }

        IEnumerator MoveTransform(Transform t, Vector3 target, float time)
        {
            Vector3 from = t.position;
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                t.position = Vector3.Lerp(from, target, Mathf.SmoothStep(0f, 1f, e / time));
                yield return null;
            }
            t.position = target;
        }

        // ------------------------------------------------------------------ the contest

        IEnumerator RunContest(Person a, Person b, Person[] crowd, Person[] participants)
        {
            RefillShots();
            Vector3 top = TableTop;
            var c = new Vector3(top.x, 0f, top.z);

            float wait = 0f;
            while (wait < 8f && participants.Any(v => !v.drinker.IsIdleWhilePaused)) { wait += Time.deltaTime; yield return null; }

            // everybody goes to his place
            Vector3 west = c + Vector3.left * duelistDistance, east = c + Vector3.right * duelistDistance;
            _moving = 0;
            StartCoroutine(Go(a, west, Vector3.right, vikingSpeed * 1.4f));
            StartCoroutine(Go(b, east, Vector3.left, vikingSpeed * 1.4f));
            for (int i = 0; i < crowd.Length; i++)
            {
                float t = (i + 0.5f) / crowd.Length * 280f;
                float ang = (t < 140f ? 20f + t : 200f + (t - 140f)) * Mathf.Deg2Rad;
                Vector3 pos = c + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (crowdRadius + Random.Range(-0.1f, 0.3f));
                StartCoroutine(Go(crowd[i], pos, c - pos, vikingSpeed));
            }
            while (_moving > 0) yield return null;

            // the shots are shared: the western half is for 'a', the eastern half for 'b'
            var live = shots.Where(s => s.gameObject.activeSelf && (s.GetComponent<BarJam.FX.BottleShatter>() == null || !s.GetComponent<BarJam.FX.BottleShatter>().IsBroken)).ToList();
            var mineA = live.Where(s => s.position.x <= top.x).OrderBy(s => (s.position - a.t.position).sqrMagnitude).ToList();
            var mineB = live.Where(s => s.position.x > top.x).OrderBy(s => (s.position - b.t.position).sqrMagnitude).ToList();
            while (mineA.Count > mineB.Count + 1) { var m = mineA[mineA.Count - 1]; mineA.RemoveAt(mineA.Count - 1); mineB.Add(m); }
            while (mineB.Count > mineA.Count + 1) { var m = mineB[mineB.Count - 1]; mineB.RemoveAt(mineB.Count - 1); mineA.Add(m); }

            _cheering = true;
            foreach (var p in crowd) StartCoroutine(Cheer(p));

            // ready... go!
            yield return new WaitForSeconds(1.0f);
            float finishA = -1f, finishB = -1f, t0 = Time.time; _countA = 0; _countB = 0;
            StartCoroutine(Duel(a, mineA, v => { finishA = Time.time - t0; }, n => _countA = n));
            StartCoroutine(Duel(b, mineB, v => { finishB = Time.time - t0; }, n => _countB = n));
            while (finishA < 0f || finishB < 0f) yield return null;

            // the winner raises his arms
            var winner = _countA != _countB ? (_countA > _countB ? a : b) : (finishA <= finishB ? a : b);
            yield return Victory(winner);
            yield return new WaitForSeconds(1.2f);
            _cheering = false;
            yield return new WaitForSeconds(0.3f);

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
                var sh = s != null ? s.GetComponent<BarJam.FX.BottleShatter>() : null;
                if (s == null || !s.gameObject.activeSelf || (sh != null && sh.IsBroken)) continue;   // broken by the player: nothing to drink
                yield return p.drinker.DrinkRoutine(s.gameObject, speed, shotDrinkTime, false);
                drunk++; count(drunk);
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
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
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
            pos.y = p.t.position.y;
            var path = bringer.PlanPath(p.t.position, pos);
            float giveUp = Time.time + 20f;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 target = path[i];
                while (true)
                {
                    Vector3 to = target - p.t.position; to.y = 0f;
                    float d = to.magnitude;
                    if (d < 0.06f || Time.time > giveUp) break;
                    Vector3 dirTo = bringer.Steer(p.t, to / d, out bool tooClose);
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

        void RefillShots()
        {
            for (int i = 0; i < shots.Length; i++)
            {
                var s = shots[i];
                bool wasGone = !s.gameObject.activeSelf;
                var sh = s.GetComponent<BarJam.FX.BottleShatter>();
                if (sh != null) sh.Restore();
                s.gameObject.SetActive(true);
                s.localPosition = _shotPos[i]; s.localRotation = _shotRot[i];
                if (wasGone) StartCoroutine(Pop(s, _shotScale[i])); else s.localScale = _shotScale[i];
            }
        }

        static IEnumerator Pop(Transform t, Vector3 full)
        {
            for (float e = 0f; e < 0.3f; e += Time.deltaTime)
            {
                if (t == null) yield break;
                t.localScale = full * Mathf.SmoothStep(0f, 1f, e / 0.3f);
                yield return null;
            }
            if (t != null) t.localScale = full;
        }
    }
}
