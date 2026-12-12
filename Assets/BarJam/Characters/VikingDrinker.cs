using System.Collections;
using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>
    /// A customer standing next to the table: when the waiter puts a drink within reach,
    /// he grabs it with his right hand, brings it to his mouth, tilts it to drink and the drink is gone.
    /// Needs a child "right_hand" and a head object (default "tete").
    /// </summary>
    [RequireComponent(typeof(WindmillWalker))]
    public class VikingDrinker : MonoBehaviour
    {
        public CustomerTable table;
        [Tooltip("Hand used to drink.")]
        public string handName = "right_hand";
        [Tooltip("Head object, used to find the mouth.")]
        public string headName = "tete";
        [Tooltip("Direction the viking looks at (world), usually toward the table.")]
        public Vector3 lookDirection = Vector3.right;
        [Tooltip("Drinks must be within this distance (metres) to be picked up.")]
        public float reach = 1.9f;
        [Tooltip("Seconds before he reacts to a new drink.")]
        public Vector2 reactionDelay = new Vector2(0.8f, 2.0f);
        [Tooltip("Seconds spent drinking with the drink tilted.")]
        public float drinkTime = 1.8f;
        [Tooltip("How far the drink is tilted when drinking (degrees).")]
        public float tiltAngle = 100f;
        public float handMoveTime = 0.5f;
        [SerializeField] private BarRunState runState;

        WindmillWalker _walker;
        Transform _hand, _head;
        Vector3 _handRestLocal;
        GameObject _held;
        Vector3 _heldOffset;
        Quaternion _heldBaseRot, _handBaseRot, _handRestRot;
        Vector3 _topVec;
        float _tilt;
        Vector3 _front;

        void Start()
        {
            _walker = GetComponent<WindmillWalker>();
            _walker.externalSpeed = 0f; // stands still, feet on the ground

            _hand = transform.Find(handName);
            _head = transform.Find(headName);
            if (_hand == null || _head == null || table == null)
            {
                Debug.LogWarning("VikingDrinker: missing hand, head or table.", this);
                enabled = false;
                return;
            }
            _handRestLocal = _hand.localPosition;
            _handRestRot = _hand.localRotation;

            Vector3 look = new Vector3(lookDirection.x, 0f, lookDirection.z).normalized;
            transform.rotation = Quaternion.LookRotation(_walker.frontIsNegativeZ ? -look : look, Vector3.up);
            _front = look;
            StartCoroutine(Loop());
        }

        void LateUpdate()
        {
            if (_held == null) return;
            // tilt the drink toward the mouth: its top turns toward the face (-front).
            // The hand tilts with it, so it stays glued to the drink.
            Quaternion tilt = TiltRotation(_tilt);
            _hand.rotation = tilt * _handBaseRot;
            _held.transform.position = _hand.position + tilt * _heldOffset;
            _held.transform.rotation = tilt * _heldBaseRot;
        }

        Quaternion TiltRotation(float angle)
        {
            Vector3 axis = Vector3.Cross(Vector3.up, -_front).normalized;
            return Quaternion.AngleAxis(angle, axis);
        }

        /// <summary>While true he stops looking for drinks (a contest, for example).</summary>
        [HideInInspector] public bool paused;
        bool _idle;
        /// <summary>True once he is paused and has finished what he was doing.</summary>
        public bool IsIdleWhilePaused => !enabled || (paused && _idle);

        /// <summary>Turns him toward 'dir' (also used to find his mouth).</summary>
        public void FaceDirection(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return;
            _front = dir.normalized;
            transform.rotation = Quaternion.LookRotation(_walker.frontIsNegativeZ ? -_front : _front, Vector3.up);
        }

        public void ResetFacing() => FaceDirection(lookDirection);

        internal void ResetEventDrinkPose()
        {
            _held = null;
            _tilt = 0f;
            if (_hand != null) _hand.SetLocalPositionAndRotation(_handRestLocal, _handRestRot);
        }

        IEnumerator Loop()
        {
            while (true)
            {
                if (paused)
                {
                    _idle = true;
                    while (paused) yield return null;
                    _idle = false;
                }
                yield return new WaitForSeconds(0.4f);
                if (paused) continue;
                GameObject drink = FindDrink();
                if (drink == null) continue;

                yield return new WaitForSeconds(Random.Range(reactionDelay.x, reactionDelay.y));
                if (paused || drink == null || !table.TryTakeDrink(drink)) continue;
                yield return DrinkRoutine(drink, 1f, drinkTime, true);
            }
        }

        /// <summary>Takes 'drink' with the hand, lifts it to the mouth, tilts it, drinks it. moveScale below 1 = faster.</summary>
        public IEnumerator DrinkRoutine(GameObject drink, float moveScale, float drinkSecs, bool destroyAfter)
        {
            if (drink == null) yield break;
            float mt = handMoveTime * moveScale;

            // 1. reach the drink
            yield return MoveHand(drink.transform.position + Vector3.up * 0.3f, mt);
            if (drink == null) { yield return ReturnHand(moveScale); yield break; }
            yield return MoveHand(HandPointFor(drink), mt * 0.5f);
            if (drink == null) { yield return ReturnHand(moveScale); yield break; }

            // 2. grab it (it stays exactly where it is in the hand)
            _held = drink;
            _heldOffset = drink.transform.position - _hand.position;
            _heldBaseRot = drink.transform.rotation;
            _handBaseRot = _hand.rotation;
            _topVec = Vector3.up * (DrinkBounds(drink).max.y - drink.transform.position.y); // pivot -> opening
            _tilt = 0f;

            // 3. lift it to the mouth
            yield return MoveHand(_hand.position + Vector3.up * 0.25f, mt * 0.6f);
            yield return MoveHand(MouthPoint(), mt * 1.4f);

            // 4. tilt and drink
            float tin = 0.5f * moveScale;
            for (float t = 0f; t < tin; t += Time.deltaTime) { _tilt = Mathf.SmoothStep(0f, tiltAngle, t / tin); yield return null; }
            _tilt = tiltAngle;
            if (runState != null && drink != null && drink.TryGetComponent(out BarTarget target) && target.Kind == BarTarget.TargetKind.Alcohol)
                yield return DrinkAlcohol(drink, drinkSecs);
            else
                yield return new WaitForSeconds(drinkSecs);
            float tout = 0.4f * moveScale;
            for (float t = 0f; t < tout; t += Time.deltaTime) { _tilt = Mathf.SmoothStep(tiltAngle, 0f, t / tout); yield return null; }
            _tilt = 0f;

            // 5. the drink is gone
            var gone = _held; _held = null;
            yield return Shrink(gone, 0.25f * moveScale);
            if (gone != null) { if (destroyAfter) Destroy(gone); else gone.SetActive(false); }

            yield return ReturnHand(moveScale);
        }

        IEnumerator DrinkAlcohol(GameObject drink, float remaining)
        {
            var shatter = drink.GetComponent<FX.BottleShatter>();
            while (remaining > 0f)
            {
                yield return null;
                if (drink == null || !drink.activeInHierarchy || (shatter != null && shatter.IsBroken))
                    yield break;

                float consumedTime = Mathf.Min(remaining, Time.deltaTime);
                runState.ReportDrinking(consumedTime);
                remaining -= consumedTime;
            }
        }

        GameObject FindDrink()
        {
            GameObject best = null; float bestDist = reach;
            foreach (var d in table.drinks)
            {
                if (d == null) continue;
                Vector3 a = d.transform.position - transform.position; a.y = 0f;
                float dist = a.magnitude;
                if (dist <= bestDist) { bestDist = dist; best = d; }
            }
            return best;
        }

        // hand goes to the drink with its top surface under the drink's lower part
        Vector3 HandPointFor(GameObject drink)
        {
            var rs = drink.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return new Vector3(b.center.x, b.min.y + b.size.y * 0.4f, b.center.z);
        }

        Vector3 MouthPoint()
        {
            var r = _head.GetComponent<Renderer>();
            float radius = r != null ? Mathf.Max(r.bounds.extents.x, r.bounds.extents.z) : 0.4f;
            Vector3 mouth = _head.position + _front * radius * 0.95f + Vector3.down * radius * 0.35f;
            // place the hand so that, once tilted, the drink's opening touches the mouth
            return mouth - TiltRotation(tiltAngle) * (_heldOffset + _topVec);
        }

        static Bounds DrinkBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        IEnumerator ReturnHand(float scale = 1f)
        {
            // the hand straightens up again while it goes back to its place
            Quaternion from = _hand.localRotation;
            Vector3 fromPos = _hand.position;
            Vector3 target = transform.TransformPoint(_handRestLocal) + Vector3.up * 0.1f;
            float time = handMoveTime * 0.7f * scale;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / time);
                _hand.position = Vector3.Lerp(fromPos, target, k);
                _hand.localRotation = Quaternion.Slerp(from, _handRestRot, k);
                yield return null;
            }
            _hand.localPosition = _handRestLocal;
            _hand.localRotation = _handRestRot;
        }

        IEnumerator MoveHand(Vector3 target, float time)
        {
            Vector3 from = _hand.position;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                _hand.position = Vector3.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / time));
                yield return null;
            }
            _hand.position = target;
        }

        static IEnumerator Shrink(GameObject go, float time)
        {
            if (go == null) yield break;
            Vector3 full = go.transform.localScale;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                if (go == null) yield break;
                go.transform.localScale = full * (1f - Mathf.SmoothStep(0f, 1f, t / time));
                yield return null;
            }
        }
    }
}
