using UnityEngine;

namespace BarJam
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class BarSlideTable : MonoBehaviour
    {
        internal bool TryGetSlide(BoxCollider surface, Vector3 feet, Vector3 approach, float reach, float maxRise,
            out Vector3 entry, out float distance)
        {
            Bounds bounds = surface.bounds;
            Vector3 atTableHeight = new(feet.x, bounds.center.y, feet.z);
            Vector3 edge = surface.ClosestPoint(atTableHeight);
            Vector3 toEdge = Vector3.ProjectOnPlane(edge - atTableHeight, Vector3.up);
            Vector3 across = toEdge.normalized;
            float rise = bounds.max.y - feet.y;

            entry = new Vector3(edge.x, bounds.max.y, edge.z);
            distance = 0f;
            if (rise <= 0.05f || rise > maxRise || toEdge.sqrMagnitude > reach * reach || Vector3.Dot(across, approach) < 0.3f)
                return false;

            float traceDistance = bounds.size.magnitude + reach;
            var reverseRay = new Ray(atTableHeight + across * traceDistance, -across);
            if (!surface.Raycast(reverseRay, out RaycastHit farEdge, traceDistance))
                return false;

            distance = traceDistance - farEdge.distance;
            return true;
        }
    }
}
