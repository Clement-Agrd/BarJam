using UnityEngine;

namespace BarJam
{
    [DisallowMultipleComponent]
    public sealed class BarSlideTable : MonoBehaviour
    {
        internal bool TryGetSlide(Collider surface, Vector3 feet, Vector3 approach, float reach, float maxRise,
            out Vector3 entry, out Vector3 direction, out float distance)
        {
            Bounds bounds = surface.bounds;
            float tabletopHeight = bounds.max.y - Mathf.Min(0.03f, bounds.extents.y * 0.25f);
            Vector3 atTableHeight = new(feet.x, tabletopHeight, feet.z);
            Vector3 edge = surface.ClosestPoint(atTableHeight);
            Vector3 toEdge = Vector3.ProjectOnPlane(edge - atTableHeight, Vector3.up);
            float rise = bounds.max.y - feet.y;

            entry = Vector3.zero;
            direction = Vector3.zero;
            distance = 0f;
            if (rise <= 0.05f || rise > maxRise || toEdge.sqrMagnitude > reach * reach ||
                Vector3.Dot(toEdge.normalized, approach) < 0.3f)
                return false;

            float traceDistance = bounds.size.magnitude + reach;
            RaycastHit nearEdge = default;
            Vector3 across = Vector3.zero;
            float exit = 0f;
            if (TryCross(approach) || TryCross(toEdge.normalized))
            {
                entry = new Vector3(nearEdge.point.x, bounds.max.y, nearEdge.point.z);
                direction = across;
                distance = exit;
                return true;
            }
            return false;

            bool TryCross(Vector3 heading)
            {
                if (!surface.Raycast(new Ray(atTableHeight, heading), out nearEdge, reach))
                    return false;
                var reverseRay = new Ray(atTableHeight + heading * traceDistance, -heading);
                if (!surface.Raycast(reverseRay, out RaycastHit farEdge, traceDistance))
                    return false;
                across = heading;
                exit = traceDistance - farEdge.distance;
                return exit - nearEdge.distance >= 0.3f;
            }
        }
    }
}
