using System.Collections;
using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>
    /// A viking who keeps shoving another one: he steps up, pushes with both hands, the other one is knocked back,
    /// walks back to his place, and it starts again. Put it on the pusher and assign the victim.
    /// Both need WindmillWalker and CharacterPush.
    /// </summary>
    public class PushLoop : MonoBehaviour
    {
        public Transform victim;
        [Tooltip("Distance between them when the pusher shoves (metres).")]
        public float shoveDistance = 0.8f;
        [Tooltip("Distance between them when they stand off (metres).")]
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
            StartCoroutine(Loop());
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-6f ? Vector3.right : v.normalized; }

        IEnumerator Loop()
        {
            while (true)
            {
                yield return Wait(Random.Range(pause.x, pause.y));
                // the pusher steps up
                Vector3 dir = Flat(_vStart - _pStart);
                yield return MoveTo(transform, _pw, _vStart - dir * shoveDistance, victim, walkSpeed);
                yield return Wait(0.25f);
                // shove
                _pp.Shove(_vp);
                yield return Wait(1.3f);
                // the victim comes back to his place, the pusher goes back to his
                StartCoroutine(MoveTo(transform, _pw, _pStart, victim, walkSpeed * 0.8f));
                yield return MoveTo(victim, _vw, _vStart, transform, walkSpeed);
                yield return Wait(0.3f);
            }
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
                Face(t, w, lookAt);
                yield return null;
            }
            w.externalSpeed = 0f;
        }

        static void Face(Transform t, WindmillWalker w, Transform at)
        {
            Vector3 d = Flat(at.position - t.position);
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(w.frontIsNegativeZ ? -d : d, Vector3.up), 540f * Time.deltaTime);
        }
    }
}
