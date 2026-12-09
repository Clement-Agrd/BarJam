using UnityEngine;

namespace BarJam.FX
{
    /// <summary>
    /// Glass explosion effect (shards, glitter, liquid splash, flash).
    /// Spawn it from the GlassShatterFX prefab; it plays once and destroys itself.
    /// </summary>
    public class GlassShatterFX : MonoBehaviour
    {
        [Tooltip("Particle system tinted with the bottle's liquid colour.")]
        public ParticleSystem liquid;
        [Tooltip("All particle systems played by the effect (including liquid).")]
        public ParticleSystem[] systems;
        [Tooltip("Seconds before the effect object is destroyed.")]
        public float lifetime = 6f;

        /// <summary>Instantiates the prefab at <paramref name="position"/>, spraying around <paramref name="direction"/>.</summary>
        public static GlassShatterFX Spawn(GlassShatterFX prefab, Vector3 position, Vector3 direction, Color liquidColor, float scale = 1f)
        {
            if (prefab == null) return null;
            if (direction.sqrMagnitude < 1e-6f) direction = Vector3.up;
            var fx = Instantiate(prefab, position, Quaternion.LookRotation(direction.normalized));
            fx.transform.localScale = Vector3.one * scale;
            fx.Play(liquidColor);
            return fx;
        }

        public void Play(Color liquidColor)
        {
            if (liquid != null)
            {
                var main = liquid.main;
                main.startColor = new ParticleSystem.MinMaxGradient(liquidColor);
            }
            foreach (var s in systems)
                if (s != null) s.Play(true);
            Destroy(gameObject, lifetime);
        }
    }
}
