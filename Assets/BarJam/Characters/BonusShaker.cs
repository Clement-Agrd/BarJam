using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>A shaker of the bonus waiter: hitting it gives the bonus.</summary>
    public sealed class BonusShaker : MonoBehaviour, IShotReaction
    {
        [HideInInspector] public BonusWaiter owner;

        public void OnShot()
        {
            if (owner != null) owner.ShakerHit();
        }
    }
}
