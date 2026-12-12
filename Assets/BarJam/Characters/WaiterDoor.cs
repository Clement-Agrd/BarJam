using UnityEngine;

namespace BarJam.Characters
{
    public sealed class WaiterDoor : MonoBehaviour
    {
        [SerializeField] private Transform roomSide;
        [SerializeField] private Transform bend;
        [SerializeField] private Transform backstage;
        [SerializeField] private Transform leftHinge;
        [SerializeField] private Transform rightHinge;
        [SerializeField, Range(60f, 115f)] private float swingAngle = 95f;
        [SerializeField, Min(1f)] private float swingSpeed = 360f;

        private Quaternion leftClosed;
        private Quaternion rightClosed;
        private Transform passageOwner;
        private float angle, requestedAngle, holdUntil;

        public Transform RoomSide => roomSide;
        public Transform Bend => bend;
        public Transform Backstage => backstage;

        public bool IsInside(Vector3 point) => Vector3.Dot(point - transform.position, transform.forward) > 0f;

        private void Awake()
        {
            if (leftHinge != null) leftClosed = leftHinge.localRotation;
            if (rightHinge != null) rightClosed = rightHinge.localRotation;
        }

        internal bool PreparePassage(Transform waiter, bool towardRoom)
        {
            if (leftHinge == null || rightHinge == null) return true;

            float requested = towardRoom ? swingAngle : -swingAngle;
            if (passageOwner != null && passageOwner != waiter && Time.time < holdUntil)
                return false;

            passageOwner = waiter;
            requestedAngle = requested;
            holdUntil = Time.time + 0.6f;
            return Mathf.Abs(angle - requestedAngle) <= 8f;
        }

        private void Update()
        {
            if (leftHinge == null || rightHinge == null) return;
            float target = Time.time < holdUntil ? requestedAngle : 0f;
            if (angle == target) return;

            angle = Mathf.MoveTowards(angle, target, swingSpeed * Time.deltaTime);
            leftHinge.localRotation = leftClosed * Quaternion.Euler(0f, -angle, 0f);
            rightHinge.localRotation = rightClosed * Quaternion.Euler(0f, angle, 0f);
        }
    }
}
