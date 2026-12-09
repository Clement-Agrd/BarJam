using UnityEngine;

namespace BarJam
{
    public sealed class BarPistolProjectile : MonoBehaviour
    {
        private BarWeapons owner;
        private LayerMask hitLayers;
        private float speed;
        private float remainingRange;

        internal void Launch(BarWeapons shooter, LayerMask layers, float travelSpeed, float range)
        {
            owner = shooter;
            hitLayers = layers;
            speed = travelSpeed;
            remainingRange = range;
        }

        private void Update()
        {
            if (owner == null)
            {
                Destroy(gameObject);
                return;
            }

            float step = Mathf.Min(speed * Time.deltaTime, remainingRange);
            Vector3 direction = transform.forward;
            if (Physics.Raycast(transform.position, direction, out RaycastHit hit, step, hitLayers, QueryTriggerInteraction.Ignore))
            {
                owner.ResolveProjectile(hit.collider);
                Destroy(gameObject);
                return;
            }

            transform.position += direction * step;
            remainingRange -= step;
            if (remainingRange <= 0f)
            {
                owner.ResolveProjectile(null);
                Destroy(gameObject);
            }
        }
    }
}
