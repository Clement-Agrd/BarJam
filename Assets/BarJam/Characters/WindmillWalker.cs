using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>
    /// Cartoon walk: the two feet turn like a windmill (a vertical circle, one opposite the other)
    /// and tilt like a real step. Optionally the whole character runs around in a circle,
    /// and the feet speed follows the movement speed (walk or sprint).
    /// Put it on the root of a character that has children named "foot_left" and "foot_right".
    /// </summary>
    public class WindmillWalker : MonoBehaviour
    {
        [Header("Feet")]
        public Transform footLeft;
        public Transform footRight;
        [Tooltip("Radius of the feet circle, in the character's local units.")]
        public float footRadius = 0.3f;
        [Tooltip("Extra distance between each foot and the body (sideways), in local units.")]
        public float footSpread = 0.3f;
        [Tooltip("Feet turns per second when the character does not move (or when 'Sync Feet To Speed' is off).")]
        public float footTurnsPerSecond = 1.2f;
        [Tooltip("The model's front is its local -Z axis (the tie points to -Z).")]
        public bool frontIsNegativeZ = true;
        [Tooltip("Feet turn the other way (backwards windmill).")]
        public bool reverseFeet = false;
        [Tooltip("Toes pitch up when the foot lands and down when it pushes off (degrees).")]
        public float footTilt = 25f;

        [Header("Walk in circles")]
        public bool walkInCircle = false;
        [Tooltip("Radius of the circle path, in metres.")]
        public float circleRadius = 1.5f;
        [Tooltip("Moving speed in m/s. About 1.2 = walk, 4 or more = sprint.")]
        public float walkSpeed = 1.2f;
        public bool clockwise = true;
        [Tooltip("Where the circle centre is, relative to the starting point (world axes). Zero = (radius, 0, 0).")]
        public Vector3 centerOffset = Vector3.zero;
        [Tooltip("The feet turn faster the faster the character moves (no foot sliding).")]
        public bool syncFeetToSpeed = true;

        Vector3 _footLeftHome, _footRightHome;
        Quaternion _footLeftRot, _footRightRot;
        Vector3 _center;
        float _angle, _phase;

        void Reset() { AutoFindFeet(); }

        void AutoFindFeet()
        {
            if (footLeft == null) footLeft = FindDeep(transform, "foot_left");
            if (footRight == null) footRight = FindDeep(transform, "foot_right");
        }

        static Transform FindDeep(Transform root, string n)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == n) return t;
            return null;
        }

        void Start()
        {
            AutoFindFeet();
            if (footLeft) { _footLeftHome = Spread(footLeft.localPosition); _footLeftRot = footLeft.localRotation; }
            if (footRight) { _footRightHome = Spread(footRight.localPosition); _footRightRot = footRight.localRotation; }

            Vector3 offset = centerOffset == Vector3.zero ? new Vector3(circleRadius, 0f, 0f) : centerOffset;
            _center = transform.position + offset;
            Vector3 rel = transform.position - _center;
            _angle = Mathf.Atan2(rel.z, rel.x);
        }

        Vector3 Spread(Vector3 home)
        {
            home.x += Mathf.Sign(home.x) * footSpread;
            return home;
        }

        void Update()
        {
            float turns = footTurnsPerSecond;
            bool moving = true;
            float speed = -1f;
            if (externalSpeed >= 0f) speed = externalSpeed;                       // driven by another script (WaiterServing)
            else if (walkInCircle) { MoveOnCircle(); if (syncFeetToSpeed) speed = walkSpeed; }

            if (speed >= 0f)
            {
                // the foot on the ground goes back at the speed the body goes forward:
                // omega * (radius in metres) = speed  ->  turns/s = speed / (2 * pi * radius)
                float worldRadius = Mathf.Max(0.01f, footRadius * transform.lossyScale.y);
                turns = speed / (2f * Mathf.PI * worldRadius);
                moving = speed > 0.05f;
            }
            _blend = Mathf.MoveTowards(_blend, moving ? 1f : 0f, 6f * Time.deltaTime); // feet settle on the ground when standing still
            AnimateFeet(turns);
        }

        /// <summary>Set by another script to drive the feet from a real speed (m/s). Negative = not driven.</summary>
        [HideInInspector] public float externalSpeed = -1f;
        float _blend = 1f;

        void MoveOnCircle()
        {
            float dir = clockwise ? -1f : 1f;
            _angle += dir * (walkSpeed / Mathf.Max(0.05f, circleRadius)) * Time.deltaTime;
            Vector3 pos = _center + new Vector3(Mathf.Cos(_angle), 0f, Mathf.Sin(_angle)) * circleRadius;
            pos.y = transform.position.y;

            // tangent = running direction
            Vector3 tangent = new Vector3(-Mathf.Sin(_angle), 0f, Mathf.Cos(_angle)) * dir;
            transform.position = pos;
            if (tangent.sqrMagnitude > 1e-6f)
                transform.rotation = Quaternion.LookRotation(frontIsNegativeZ ? -tangent : tangent, Vector3.up);
        }

        void AnimateFeet(float turnsPerSecond)
        {
            _phase += (reverseFeet ? -1f : 1f) * turnsPerSecond * Time.deltaTime * Mathf.PI * 2f;
            float fwd = frontIsNegativeZ ? -1f : 1f; // local forward axis sign on Z
            SetFoot(footLeft, _footLeftHome, _footLeftRot, _phase, fwd);
            SetFoot(footRight, _footRightHome, _footRightRot, _phase + Mathf.PI, fwd);
        }

        void SetFoot(Transform foot, Vector3 home, Quaternion homeRot, float phase, float fwd)
        {
            if (foot == null) return;
            // circle in the Y/Z plane, resting on the ground at its lowest point
            float y = footRadius * _blend * (1f - Mathf.Cos(phase));
            float z = -fwd * footRadius * _blend * Mathf.Sin(phase); // foot moves backwards while on the ground
            foot.localPosition = home + new Vector3(0f, y, z);
            // toes up when landing (front of the circle), down when pushing off (back)
            foot.localRotation = Quaternion.Euler(fwd * footTilt * _blend * -Mathf.Sin(phase), 0f, 0f) * homeRot;
        }
    }
}
