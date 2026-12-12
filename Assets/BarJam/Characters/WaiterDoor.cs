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
        [SerializeField, Range(35f, 75f)] private float swingAngle = 58f;
        [SerializeField, Min(1f)] private float swingSpeed = 420f;

        private const float PushDistance = 0.9f;
        private const float ClearanceDistance = 0.43f;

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

        internal bool PreparePassage(Transform waiter, bool towardRoom, float step)
        {
            if (leftHinge == null || rightHinge == null) return true;

            float direction = towardRoom ? 1f : -1f;
            float distance = -direction * Vector3.Dot(waiter.position - transform.position, transform.forward);
            if (Mathf.Abs(distance) >= PushDistance) return true;

            bool needsClearance = distance >= 0f && distance - step <= ClearanceDistance;
            if (passageOwner != null && passageOwner != waiter && Time.time < holdUntil)
                return !needsClearance;

            passageOwner = waiter;
            float opening = needsClearance ? 1f : Mathf.InverseLerp(PushDistance, ClearanceDistance, Mathf.Abs(distance));
            requestedAngle = direction * swingAngle * Mathf.SmoothStep(0f, 1f, opening);
            holdUntil = Time.time + 0.12f;
            return !needsClearance || angle * direction >= swingAngle - 6f;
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
