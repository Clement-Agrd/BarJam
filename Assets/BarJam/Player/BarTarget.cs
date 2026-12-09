using UnityEngine;

namespace BarJam
{
    [DisallowMultipleComponent]
    public sealed class BarTarget : MonoBehaviour
    {
        public enum TargetKind { Alcohol, Water, Customer }

        [SerializeField] private TargetKind kind;

        public TargetKind Kind => kind;

        public void Hit()
        {
            if (kind != TargetKind.Customer)
                gameObject.SetActive(false);
        }
    }
}
