using System.Collections;
using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>
    /// Two vikings meet, shove once, then walk around each other.
    /// Both need WindmillWalker and CharacterPush.
    /// </summary>
    public class PushLoop : MonoBehaviour
    {
        public Transform victim;
        [Tooltip("Distance between them when the pusher shoves (metres).")]
        public float shoveDistance = 0.8f;
        [Tooltip("Distance between them before they approach (metres).")]
        public float standOffDistance = 1.6f;
        public float walkSpeed = 1.8f;
        public Vector2 pause = new Vector2(0.4f, 1.0f);

        WindmillWalker _pw, _vw;
        CharacterPush _pp, _vp;
        Vector3 _pStart, _vStart;

        void Start()
        {
            if (victim == null) { enabled = false; return; }
            _pw = GetComponent<WindmillWalker>(); _vw = victim.GetComponent<WindmillWalker>();
            _pp = GetComponent<CharacterPush>(); _vp = victim.GetComponent<CharacterPush>();
            if (_pp == null) _pp = gameObject.AddComponent<CharacterPush>();
            if (_vp == null) _vp = victim.gameObject.AddComponent<CharacterPush>();
            _pw.externalSpeed = 0f; _vw.externalSpeed = 0f;
            _vStart = victim.position;
            Vector3 dir = Flat(_vStart - transform.position);
            _pStart = _vStart - dir * standOffDistance;
            transform.position = new Vector3(_pStart.x, transform.position.y, _pStart.z);
            StartCoroutine(Encounter());
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-6f ? Vector3.right : v.normalized; }

        IEnumerator Encounter()
        {
            yield return Wait(Random.Range(pause.x, pause.y));
            Vector3 dir = Flat(_vStart - _pStart);
            yield return MoveTo(transform, _pw, _vStart - dir * shoveDistance, victim, walkSpeed);
            yield return Wait(0.25f);
            _pp.Shove(_vp);
            yield return Wait(1.0f);

            Vector3 side = Vector3.Cross(Vector3.up, dir);
            StartCoroutine(Pass(transform, _pw, side, _vStart));
            yield return Pass(victim, _vw, -side, _pStart);
        }

        IEnumerator Pass(Transform actor, WindmillWalker walker, Vector3 side, Vector3 destination)
        {
            var drinker = actor.GetComponent<VikingDrinker>();
            bool wasPaused = drinker != null && drinker.paused;
            if (drinker != null) drinker.paused = true;
            yield return MoveTo(actor, walker, actor.position + side * 0.9f, null, walkSpeed);
            yield return MoveTo(actor, walker, destination + side * 0.9f, null, walkSpeed);
            if (actor.TryGetComponent(out CharacterPush push)) push.SetHome();
            if (drinker != null) drinker.paused = wasPaused;
        }

        // keeps both of them looking at each other
        IEnumerator Wait(float t)
        {
            for (float e = 0f; e < t; e += Time.deltaTime) { Face(transform, _pw, victim); Face(victim, _vw, transform); yield return null; }
        }

        IEnumerator MoveTo(Transform t, WindmillWalker w, Vector3 target, Transform lookAt, float speed)
        {
            target.y = t.position.y;
            float giveUp = Time.time + 6f;
            while (Time.time < giveUp)
            {
                Vector3 to = target - t.position; to.y = 0f;
                float d = to.magnitude;
                if (d < 0.05f) break;
                float sp = Mathf.Min(speed, d * 5f + 0.4f);
                w.externalSpeed = sp;
                t.position += to / d * Mathf.Min(sp * Time.deltaTime, d);
                if (lookAt != null) Face(t, w, lookAt);
                else FaceDirection(t, w, to / d);
                yield return null;
            }
            w.externalSpeed = 0f;
        }

        static void Face(Transform t, WindmillWalker w, Transform at)
        {
            FaceDirection(t, w, Flat(at.position - t.position));
        }

        static void FaceDirection(Transform t, WindmillWalker w, Vector3 d) =>
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(w.frontIsNegativeZ ? -d : d, Vector3.up), 540f * Time.deltaTime);
    }
}
