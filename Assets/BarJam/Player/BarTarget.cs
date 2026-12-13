using UnityEngine;

namespace BarJam
{
    [DisallowMultipleComponent]
    public sealed class BarTarget : MonoBehaviour
    {
        public enum TargetKind { Alcohol, Water, Customer, Soda, Bonus }

        [SerializeField] private TargetKind kind;
        [Tooltip("Hits needed to break this target, per weapon (0 = Pistolet, 1 = Fusil de précision, 2 = Fusil à pompe). " +
                 "Empty = breaks at the first hit. Hits from different weapons add up.")]
        [SerializeField] private int[] hitsToBreak = new int[0];
        private float nextScream;

        public TargetKind Kind => kind;

        /// <summary>Sets the kind of a target created from code.</summary>
        public void Configure(TargetKind newKind) => kind = newKind;

        /// <summary>0 = intact, 1 = broken.</summary>
        public float Damage { get; private set; }

        /// <summary>Raised when the target is hit but survives (argument: total damage, 0..1).</summary>
        public System.Action<float> damaged;

        /// <summary>Hit that breaks the target at once.</summary>
        public void Hit() => Hit(-1);

        public void Hit(int weaponIndex) => ApplyHit(weaponIndex);

        internal bool ApplyHit(int weaponIndex, float strength = 1f)
        {
            if (kind == TargetKind.Bonus)
            {
                // the bonus waiter: no penalty, he just reacts (and gives his bonus)
                foreach (var reaction in GetComponents<IShotReaction>())
                    reaction.OnShot();
                return true;
            }

            if (kind == TargetKind.Customer)
            {
                // customers do not disappear, but they can react (a viking getting red...)
                foreach (var reaction in GetComponents<IShotReaction>())
                    reaction.OnShot();
                if (SoundManager.Instance != null && Time.time >= nextScream)
                {
                    nextScream = Time.time + 0.55f;
                    SoundManager.Instance.PlaySFX($"Scream{Random.Range(1, 6)}", transform.position, volume: 0.62f);
                }
                return true;
            }

            TryGetComponent(out BarJam.FX.BottleShatter shatter);
            if (shatter != null && shatter.IsBroken)
                return false;

            // tough targets (barrels) need several hits, depending on the weapon
            if (weaponIndex >= 0 && hitsToBreak != null && weaponIndex < hitsToBreak.Length && hitsToBreak[weaponIndex] > 1)
            {
                Damage += strength / hitsToBreak[weaponIndex];
                if (Damage < 0.999f)
                {
                    damaged?.Invoke(Damage);
                    return false;
                }
            }
            Damage = 1f;

            // Bottles with a BottleShatter explode into glass; everything else just disappears.
            if (shatter != null)
                shatter.Shatter();
            else
                gameObject.SetActive(false);

            return true;
        }
    }
}
