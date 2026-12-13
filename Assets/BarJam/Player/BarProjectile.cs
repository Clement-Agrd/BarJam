using UnityEngine;

namespace BarJam
{
    public sealed class BarProjectile : MonoBehaviour
    {
        private const float TracerLength = 1.9f;

        private BarWeapons.Shot shot;
        private LayerMask hitLayers;
        private float speed;
        private float remainingRange;
        private bool visualOnly;
        private Vector3 tracerStart;
        private float tracerRange;
        private float tracerDistance;

        internal void Launch(BarWeapons.Shot ownerShot, LayerMask layers, float travelSpeed, float range, bool visualOnly)
        {
            shot = ownerShot;
            hitLayers = layers;
            speed = travelSpeed;
            remainingRange = range;
            this.visualOnly = visualOnly;
        }

        internal void LaunchTracer(float travelSpeed, float range)
        {
            speed = Mathf.Max(1f, travelSpeed);
            tracerStart = transform.position;
            tracerRange = range;
            SetTracerSegment(0f, 0f);
        }

        private void Update()
        {
            if (tracerRange > 0f)
            {
                if (Time.timeScale > 0f)
                    AdvanceTracer(Time.unscaledDeltaTime);
                return;
            }

            if (shot == null || (!visualOnly && !shot.IsActive))
            {
                Destroy(gameObject);
                return;
            }

            if (Time.timeScale <= 0f)
                return;

            float step = Mathf.Min(speed * Time.unscaledDeltaTime, remainingRange);
            Vector3 direction = transform.forward;
            if (Physics.Raycast(transform.position, direction, out RaycastHit hit, step, hitLayers, QueryTriggerInteraction.Ignore))
            {
                if (!visualOnly) shot.Resolve(hit.collider);
                Destroy(gameObject);
                return;
            }

            transform.position += direction * step;
            remainingRange -= step;
            if (remainingRange <= 0f)
            {
                if (!visualOnly) shot.Resolve(null);
                Destroy(gameObject);
            }
        }

        private void AdvanceTracer(float deltaTime)
        {
            float next = tracerDistance + speed * deltaTime;
            // Show the last stretch for one rendered frame even on short shots.
            tracerDistance = tracerDistance < tracerRange ? Mathf.Min(next, tracerRange) : next;
            float tail = Mathf.Max(0f, tracerDistance - TracerLength);
            float head = Mathf.Min(tracerDistance, tracerRange);
            if (tail >= tracerRange)
            {
                Destroy(gameObject);
                return;
            }

            SetTracerSegment(tail, head);
        }

        private void SetTracerSegment(float tail, float head)
        {
            transform.position = tracerStart + transform.forward * ((tail + head) * 0.5f);
            Vector3 scale = transform.localScale;
            scale.z = Mathf.Max(0.001f, head - tail);
            transform.localScale = scale;
        }
    }
}
