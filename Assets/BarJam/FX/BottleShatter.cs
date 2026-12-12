using System.Collections;
using UnityEngine;

namespace BarJam.FX
{
    /// <summary>
    /// Put on a bottle. Call <see cref="Shatter()"/> (from a hit, a script, a UnityEvent...)
    /// to make it explode into glass. The bottle then respawns at its original spot.
    /// </summary>
    public class BottleShatter : MonoBehaviour
    {
        public GlassShatterFX fxPrefab;
        [Tooltip("Colour of the splashing liquid.")]
        public Color liquidColor = new Color(1f, 0.55f, 0.1f, 0.9f);
        [Tooltip("Effect size multiplier (1 = a normal bottle).")]
        public float scale = 1f;
        [Tooltip("Break automatically when hit harder than this speed (m/s). 0 = never.")]
        public float breakSpeed = 0f;
        [Tooltip("Seconds before the bottle comes back. 0 or less = it never respawns.")]
        public float respawnDelay = 3f;

        [Tooltip("Destroy the object after it shatters (for bottles that are spawned, like the ones the waiter brings).")]
        public bool destroyAfterShatter = false;

        /// <summary>Raised when the bottle shatters (a customer holding it can get angry).</summary>
        public System.Action shattered;

        bool _broken;
        Vector3 _homePos;
        Quaternion _homeRot;
        Renderer[] _renderers;
        Collider[] _colliders;
        bool[] _rendererWasOn, _colliderWasOn;
        Rigidbody _rb;

        void Awake()
        {
            _homePos = transform.position;
            _homeRot = transform.rotation;
            _renderers = GetComponentsInChildren<Renderer>(true);
            _colliders = GetComponentsInChildren<Collider>(true);
            _rendererWasOn = new bool[_renderers.Length];
            _colliderWasOn = new bool[_colliders.Length];
            _rb = GetComponent<Rigidbody>();
        }

        public bool IsBroken => _broken;

        /// <summary>Makes a broken bottle come back where it is (no teleport), for bottles that move.</summary>
        public void Restore()
        {
            if (!_broken) return;
            SetVisible(true);
            _broken = false;
        }

        public void Shatter() => Shatter(GetCenter(), Vector3.up);

        public void Shatter(Vector3 point, Vector3 normal)
        {
            if (_broken) return;
            _broken = true;
            shattered?.Invoke();
            GlassShatterFX.Spawn(fxPrefab, point, normal, liquidColor, scale);
            if (SoundManager.Instance != null)
                SoundManager.Instance.PlaySFX("Glass", point, volume: 0.5f);
            SetVisible(false);
            if (destroyAfterShatter) { Destroy(gameObject); return; }
            if (respawnDelay > 0f) StartCoroutine(Respawn());
        }

        IEnumerator Respawn()
        {
            yield return new WaitForSeconds(respawnDelay);
            transform.SetPositionAndRotation(_homePos, _homeRot);
            if (_rb != null) { _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero; }
            SetVisible(true);
            _broken = false;
        }

        void SetVisible(bool on)
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null) continue;
                if (!on) _rendererWasOn[i] = _renderers[i].enabled;
                _renderers[i].enabled = on ? _rendererWasOn[i] : false;
            }
            for (int i = 0; i < _colliders.Length; i++)
            {
                if (_colliders[i] == null) continue;
                if (!on) _colliderWasOn[i] = _colliders[i].enabled;
                _colliders[i].enabled = on ? _colliderWasOn[i] : false;
            }
        }

        Vector3 GetCenter()
        {
            var r = GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : transform.position;
        }

        void OnCollisionEnter(Collision c)
        {
            if (breakSpeed > 0f && c.relativeVelocity.magnitude >= breakSpeed)
            {
                var cp = c.GetContact(0);
                Shatter(cp.point, cp.normal);
            }
        }
    }
}
