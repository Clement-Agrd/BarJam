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
            if (kind == TargetKind.Customer)
            {
                // customers do not disappear, but they can react (a viking getting red...)
                foreach (var reaction in GetComponents<IShotReaction>())
                    reaction.OnShot();
                return;
            }

            // Bottles with a BottleShatter explode into glass; everything else just disappears.
            if (TryGetComponent(out BarJam.FX.BottleShatter shatter))
                shatter.Shatter();
            else
                gameObject.SetActive(false);
        }
    }
}
