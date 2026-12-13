using UnityEngine;

namespace BarJam.Characters
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class BarNavigationObstacle : MonoBehaviour
    {
        internal BoxCollider Shape { get; private set; }

        private void Awake() => Shape = GetComponent<BoxCollider>();
    }
}
