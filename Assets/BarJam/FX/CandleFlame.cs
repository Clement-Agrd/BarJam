using UnityEngine;

namespace BarJam.FX
{
    /// <summary>
    /// Makes a low-poly flame flicker (height, sway) and/or flickers a light. Every flame has its own random phase.
    /// Put it on the flame mesh; assign 'flickerLight' to also flicker a light (use 'lightOnly' on a light object).
    /// </summary>
    public class CandleFlame : MonoBehaviour
    {
        public Light flickerLight;
        public bool lightOnly;
        public float flickerSpeed = 6f;
        [Tooltip("How much the flame grows and shrinks (0.2 = 20%).")]
        public float heightAmount = 0.22f;
        [Tooltip("Sway of the flame tip (degrees).")]
        public float sway = 7f;
        [Tooltip("How much the light intensity varies (0.25 = 25%).")]
        public float lightAmount = 0.25f;

        Vector3 _scale; Quaternion _rot; float _seed, _lightBase;

        void Start()
        {
            _scale = transform.localScale; _rot = transform.localRotation;
            _seed = Random.value * 100f;
            if (flickerLight != null) _lightBase = flickerLight.intensity;
        }

        void Update()
        {
            float t = Time.time * flickerSpeed + _seed;
            float n = Mathf.PerlinNoise(t, 0.37f) * 2f - 1f;
            float n2 = Mathf.PerlinNoise(0.81f, t * 1.3f) * 2f - 1f;
            if (!lightOnly)
            {
                transform.localScale = new Vector3(_scale.x * (1f - n * 0.1f), _scale.y * (1f + n * heightAmount), _scale.z * (1f - n * 0.1f));
                transform.localRotation = _rot * Quaternion.Euler(n2 * sway, 0f, n * sway);
            }
            if (flickerLight != null) flickerLight.intensity = _lightBase * (1f + n * lightAmount);
        }
    }
}
