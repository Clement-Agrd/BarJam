using UnityEngine;

namespace BarJam
{
    /// <summary>The button: shooting it (or pressing it in waiter mode) switches the game mode.</summary>
    public sealed class WaiterModeButton : MonoBehaviour, IShotReaction
    {
        [HideInInspector] public WaiterModeManager manager;
        [SerializeField] private float pulseSpeed = 2.5f;
        private Vector3 baseScale;

        private void Awake() => baseScale = transform.localScale;

        private void Update()
        {
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * pulseSpeed) * 0.06f;
            transform.localScale = baseScale * pulse;
        }

        public void OnShot()
        {
            if (manager != null) manager.Toggle();
        }
    }
}
