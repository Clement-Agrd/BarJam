using UnityEngine;

namespace BarJam
{
    public sealed class BarProjectile : MonoBehaviour
    {
        private BarWeapons.Shot shot;
        private LayerMask hitLayers;
        private float speed;
        private float remainingRange;
        private bool visualOnly;

        internal void Launch(BarWeapons.Shot ownerShot, LayerMask layers, float travelSpeed, float range, bool visualOnly)
        {
            shot = ownerShot;
            hitLayers = layers;
            speed = travelSpeed;
            remainingRange = range;
            this.visualOnly = visualOnly;
        }

        private void Update()
        {
            if (shot == null || (!visualOnly && !shot.IsActive))
            {
                Destroy(gameObject);
                return;
            }

            float step = Mathf.Min(speed * Time.deltaTime, remainingRange);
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
    }
}
