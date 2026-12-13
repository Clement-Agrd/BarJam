using UnityEngine;
using UnityEngine.InputSystem;

namespace BarJam
{
    /// <summary>
    /// Test keys for the bonuses (Editor and development builds only):
    /// F1 bonus waiter, F2 bomb, F3 slow motion, F4 score x2, F5 minigun,
    /// F6 hit a shaker (bonus), F7 hit the waiter himself (he runs away).
    /// </summary>
    public sealed class BonusDebug : MonoBehaviour
    {
        [SerializeField] private BonusManager manager;
        [SerializeField] private BarJam.Characters.BonusDirector director;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void Start()
        {
            Debug.Log("Bonus test keys: F1 bonus waiter | F2 bomb | F3 slow motion | F4 score x2 | F5 minigun | F6 hit a shaker (bonus) | F7 hit the waiter (he runs away)");
        }

        private void Update()
        {
            var keys = Keyboard.current;
            if (keys == null) return;

            if (keys.f1Key.wasPressedThisFrame) director.Spawn();
            if (keys.f2Key.wasPressedThisFrame) manager.DropAhead(BonusManager.Kind.Bomb);
            if (keys.f3Key.wasPressedThisFrame) manager.DropAhead(BonusManager.Kind.SlowMotion);
            if (keys.f4Key.wasPressedThisFrame) manager.DropAhead(BonusManager.Kind.ScoreBoost);
            if (keys.f5Key.wasPressedThisFrame) manager.DropAhead(BonusManager.Kind.Minigun);
            if (keys.f6Key.wasPressedThisFrame)
            {
                var shaker = FindAnyObjectByType<BarJam.Characters.BonusShaker>();
                if (shaker != null) shaker.GetComponent<BarTarget>().Hit();
            }
            if (keys.f7Key.wasPressedThisFrame)
            {
                var waiter = FindAnyObjectByType<BarJam.Characters.BonusWaiter>();
                if (waiter != null) waiter.GetComponent<BarTarget>().Hit();
            }
        }
#endif
    }
}
