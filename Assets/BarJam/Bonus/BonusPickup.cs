using UnityEngine;

namespace BarJam
{
    /// <summary>A bonus floating above the floor: walk over it to collect it.</summary>
    public sealed class BonusPickup : MonoBehaviour
    {
        private BonusManager manager;
        private BarWeapons weapons;
        private BonusManager.Kind kind;
        private float lifeEnd;
        private float baseY;
        private bool billboard;
        private Renderer[] renderers;
        private Light glow;

        public void Init(BonusManager owner, BarWeapons player, BonusManager.Kind bonus, float lifeSeconds, bool faceCamera)
        {
            manager = owner;
            weapons = player;
            kind = bonus;
            billboard = faceCamera;
            lifeEnd = Time.unscaledTime + lifeSeconds;
            baseY = transform.position.y;
            renderers = GetComponentsInChildren<Renderer>();
            glow = GetComponentInChildren<Light>();
        }

        private void Update()
        {
            if (weapons == null) { Destroy(gameObject); return; }

            float t = Time.unscaledTime;
            Vector3 p = transform.position;
            p.y = baseY + 0.95f + Mathf.Sin(t * 2.6f) * 0.12f;
            transform.position = p;
            if (billboard)
            {
                Vector3 away = transform.position - weapons.View.transform.position; away.y = 0f;
                if (away.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(away);
            }
            else transform.Rotate(0f, 70f * Time.unscaledDeltaTime, 0f, Space.World);
            if (glow != null) glow.intensity = 2.5f + Mathf.Sin(t * 5f);

            float left = lifeEnd - t;
            if (left < 5f)
            {
                bool visible = Mathf.Repeat(t * 6f, 1f) > 0.35f;
                foreach (var r in renderers) r.enabled = visible;
            }
            if (left <= 0f) { Destroy(gameObject); return; }

            Vector3 flat = weapons.transform.position - transform.position; flat.y = 0f;
            if (flat.sqrMagnitude < 1.5f * 1.5f)
            {
                manager.Collect(kind, transform.position);
                Destroy(gameObject);
            }
        }
    }
}
