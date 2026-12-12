using UnityEngine;

namespace BarJam.Characters
{
    public sealed class WaiterDoor : MonoBehaviour
    {
        [SerializeField] private Transform roomSide;
        [SerializeField] private Transform bend;
        [SerializeField] private Transform backstage;

        public Transform RoomSide => roomSide;
        public Transform Bend => bend;
        public Transform Backstage => backstage;

        public bool IsInside(Vector3 point) => Vector3.Dot(point - transform.position, transform.forward) > 0f;
    }
}
