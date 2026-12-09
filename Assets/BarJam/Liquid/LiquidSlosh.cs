using UnityEngine;

namespace BarJam.Liquid
{
    /// <summary>
    /// Makes the liquid inside a bottle/glass slosh when the object moves or rotates.
    /// Drives the "BarJam/LiquidWobble" shader through a MaterialPropertyBlock.
    /// </summary>
    [ExecuteAlways]
    public class LiquidSlosh : MonoBehaviour
    {
        [Tooltip("How strongly acceleration pushes the liquid.")]
        public float sensitivity = 0.15f;
        [Tooltip("Spring stiffness: higher = faster oscillation.")]
        public float stiffness = 60f;
        [Tooltip("Damping: higher = settles faster.")]
        public float damping = 3.5f;
        [Tooltip("Max slope of the liquid surface.")]
        public float maxSlope = 0.4f;

        static readonly int WobbleId = Shader.PropertyToID("_Wobble");
        const string ShaderName = "BarJam/LiquidWobble";

        Renderer[] _renderers;
        MaterialPropertyBlock _mpb;
        Vector3 _lastPos, _lastVel;
        Quaternion _lastRot;
        Vector2 _slope, _slopeVel;
        bool _init;

        void OnEnable() { _init = false; }

        void Init()
        {
            var all = GetComponentsInChildren<Renderer>(true);
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var r in all)
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.shader != null && m.shader.name == ShaderName) { list.Add(r); break; }
            _renderers = list.ToArray();
            _mpb = new MaterialPropertyBlock();
            _lastPos = transform.position;
            _lastRot = transform.rotation;
            _lastVel = Vector3.zero;
            _init = true;
        }

        void LateUpdate()
        {
            if (!_init) Init();
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (dt > 0.1f) dt = 0.1f;

            Vector3 vel = (transform.position - _lastPos) / dt;
            Vector3 acc = (vel - _lastVel) / dt;
            _lastPos = transform.position;
            _lastVel = vel;

            // angular velocity (world) from rotation delta
            Quaternion dq = transform.rotation * Quaternion.Inverse(_lastRot);
            _lastRot = transform.rotation;
            dq.ToAngleAxis(out float angDeg, out Vector3 axis);
            if (angDeg > 180f) angDeg -= 360f;
            Vector3 angVel = axis * (angDeg * Mathf.Deg2Rad / dt);

            // liquid lags behind: push opposite to acceleration; tipping adds slope too
            Vector2 push = new Vector2(-acc.x, -acc.z) * sensitivity * 0.1f
                         + new Vector2(angVel.z, -angVel.x) * sensitivity * 0.1f;
            push = Vector2.ClampMagnitude(push, 200f);

            _slopeVel += (push - _slope * stiffness - _slopeVel * damping) * dt;
            _slope += _slopeVel * dt;
            _slope = Vector2.ClampMagnitude(_slope, maxSlope);

            var w = new Vector4(_slope.x, 0f, _slope.y, 0f);
            foreach (var r in _renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetVector(WobbleId, w);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
