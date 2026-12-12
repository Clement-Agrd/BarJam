using System.Collections;
using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>
    /// A character who is blocked by another one shoves him: the shover thrusts his hands forward, the other one
    /// is knocked back (slides away and leans backward). A customer who was standing at his table walks back to it.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class CharacterPush : MonoBehaviour
    {
        [Tooltip("Seconds blocked before shoving.")]
        public float blockedTime = 2f;
        public float cooldown = 1.5f;
        [Tooltip("How far the knocked character slides (metres).")]
        public float knockDistance = 1.0f;
        public float knockTime = 0.4f;
        [Tooltip("Backward lean when knocked (degrees).")]
        public float leanAngle = 24f;
        public float shoveReach = 0.5f;

        float _blocked, _cool;
        Vector3 _knockDir; float _knockT = -1f;
        Vector3 _leanAxis; float _leanT = -1f;
        const float LeanTime = 0.75f, ShoveTime = 0.5f;
        float _shoveT = -1f; Vector3 _shoveDir; CharacterPush _shoveTarget; bool _shoveHit;
        Quaternion _applied = Quaternion.identity;
        Transform _lh, _rh; Vector3 _lhRest, _rhRest;
        Vector3 _home; VikingDrinker _drinker; CharacterController _cc;

        void Start()
        {
            _lh = transform.Find("left_hand"); _rh = transform.Find("right_hand");
            if (_lh) _lhRest = _lh.localPosition;
            if (_rh) _rhRest = _rh.localPosition;
            _drinker = GetComponent<VikingDrinker>();
            _cc = GetComponent<CharacterController>();
            _home = transform.position;
        }

        public bool IsKnocked => _knockT >= 0f;

        /// <summary>Called every frame while this character cannot get past 'other'.</summary>
        public void Blocked(CharacterPush other, float dt)
        {
            if (other != null && GetComponent<VikingRage>() != null && other.GetComponent<VikingRage>() != null)
            {
                Free();
                return;
            }
            _blocked += dt;
            if (_blocked < blockedTime || _cool > 0f || other == null) return;
            _blocked = 0f; _cool = cooldown;
            Shove(other);
        }

        /// <summary>Shoves 'other' right now (hands go to his chest, he is knocked back).</summary>
        public void Shove(CharacterPush other)
        {
            if (other == null || !CanShove(other)) return;
            var waiter = GetComponent<WaiterServing>();
            if (waiter != null && (waiter.noShove || waiter.IsReturning)) return;
            if (waiter != null && waiter.enabled)
            {
                if (!_busy) _waiterShove = StartCoroutine(WaiterShove(waiter, other));
                return;
            }
            DoShove(other);
        }

        bool _busy;
        Coroutine _waiterShove;

        internal void CancelWaiterShove()
        {
            if (_waiterShove != null) StopCoroutine(_waiterShove);
            _waiterShove = null;
            _busy = false;
            _shoveT = -1f;
            _shoveTarget = null;
            if (_lh != null) _lh.localPosition = _lhRest;
            if (_rh != null) _rh.localPosition = _rhRest;
        }

        /// <summary>A viking only shoves the player and other vikings, never a waiter.</summary>
        bool CanShove(CharacterPush other)
        {
            bool iAmViking = GetComponent<VikingRage>() != null;
            if (iAmViking && other.GetComponent<WaiterServing>() != null) return false;
            return true;
        }

        IEnumerator WaiterShove(WaiterServing waiter, CharacterPush other)
        {
            _busy = true;
            waiter.freeze = true;
            // turn toward the other one
            for (int i = 0; i < 40 && other != null; i++)
            {
                Vector3 d = other.transform.position - transform.position; d.y = 0f;
                if (d.sqrMagnitude < 1e-4f) break;
                var want = Quaternion.LookRotation(-d.normalized, Vector3.up);    // front of the model is -Z
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 720f * Time.deltaTime);
                if (Quaternion.Angle(transform.rotation, want) < 3f) break;
                yield return null;
            }
            yield return waiter.PutTrayDown();
            if (other != null) DoShove(other);
            yield return new WaitForSeconds(ShoveTime + 0.5f);
            yield return waiter.PickTrayUp();
            waiter.freeze = false;
            _cool = cooldown;
            _busy = false;
            _waiterShove = null;
        }

        void DoShove(CharacterPush other)
        {
            if (other == null || !CanShove(other)) return;
            Vector3 dir = other.transform.position - transform.position; dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) dir = transform.right;
            dir.Normalize();
            _shoveT = 0f; _shoveDir = dir; _shoveTarget = other; _shoveHit = false;
        }

        public void Free() { _blocked = 0f; }

        internal void SetHome() => _home = transform.position;

        public void Knock(Vector3 dir)
        {
            _knockDir = dir; _knockT = 0f;
            _leanAxis = Vector3.Cross(Vector3.up, dir).normalized; _leanT = _cc != null ? -1f : 0f;   // the player does not lean (the camera would tilt)
        }

        void Update()
        {
            // remove last frame's lean before the other scripts move this character
            if (_applied != Quaternion.identity) { transform.rotation = Quaternion.Inverse(_applied) * transform.rotation; _applied = Quaternion.identity; }
            float dt = Time.deltaTime;
            if (_cool > 0f) _cool -= dt;

            if (_knockT >= 0f)
            {
                _knockT += dt;
                float k = 1f - _knockT / knockTime;
                if (k <= 0f) _knockT = -1f;
                else
                {
                    float speed = 2f * knockDistance / knockTime * k;     // linear slow-down
                    float step = speed * dt;
                    Vector3 o = transform.position + Vector3.up * 0.5f;
                    bool blockedWall = Physics.Raycast(o, _knockDir, out var hit, step + 0.35f, ~0, QueryTriggerInteraction.Ignore)
                                       && hit.collider.GetComponentInParent<WindmillWalker>() == null && hit.collider.transform.root != transform.root;
                    if (blockedWall) _knockT = -1f;
                    else if (_cc != null) _cc.Move(_knockDir * step);       // the player moves through his CharacterController
                    else transform.position += _knockDir * step;
                }
            }
            else if (_drinker != null && !_drinker.paused)
            {
                // a customer pushed away from his table walks back to it
                Vector3 to = _home - transform.position; to.y = 0f;
                if (to.sqrMagnitude > 0.0004f) transform.position += Vector3.ClampMagnitude(to, 1.2f * dt);
            }
        }

        void LateUpdate()
        {
            if (_leanT >= 0f)
            {
                _leanT += Time.deltaTime;
                if (_leanT >= LeanTime) _leanT = -1f;
                else
                {
                    float a = leanAngle * Mathf.Sin(Mathf.PI * _leanT / LeanTime);
                    _applied = Quaternion.AngleAxis(a, _leanAxis);
                    transform.rotation = _applied * transform.rotation;
                }
            }
            if (_shoveT >= 0f)
            {
                _shoveT += Time.deltaTime;
                if (_shoveT >= ShoveTime || _shoveTarget == null)
                {
                    _shoveT = -1f; _shoveTarget = null;
                    if (_lh) _lh.localPosition = _lhRest; if (_rh) _rh.localPosition = _rhRest;
                }
                else
                {
                    float f = Mathf.Sin(Mathf.PI * _shoveT / ShoveTime);
                    // both hands go to the other one's chest and push; he is knocked back when they land
                    Vector3 chest = _shoveTarget.transform.position + Vector3.up * 1.0f - _shoveDir * 0.3f;
                    Vector3 side = Vector3.Cross(Vector3.up, _shoveDir) * 0.2f;
                    if (_lh) _lh.position = Vector3.Lerp(transform.TransformPoint(_lhRest), chest - side, f);
                    if (_rh) _rh.position = Vector3.Lerp(transform.TransformPoint(_rhRest), chest + side, f);
                    if (!_shoveHit && _shoveT >= ShoveTime * 0.5f)
                    {
                        _shoveHit = true;
                        _shoveTarget.Knock(_shoveDir);
                    }
                }
            }
        }
    }
}
