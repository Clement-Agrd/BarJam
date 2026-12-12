using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BarJam
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BarRunState))]
    public sealed class BarWeapons : MonoBehaviour
    {
        [Serializable]
        private struct Weapon
        {
            public string name;
            [Min(0.01f)] public float interval;
            [Range(0f, 45f)] public float spread;
            [Min(1)] public int projectiles;
            [Min(1f)] public float range;
            public bool repeatWhileHeld;
            public BarPistolProjectile projectilePrefab;
            public Transform muzzle;
            [Min(1f)] public float projectileSpeed;
        }

        public enum ShotResult { Miss, Alcohol, Error }

        [SerializeField] private Camera view;
        [SerializeField] private LayerMask hitLayers = Physics.DefaultRaycastLayers;
        [SerializeField] private Transform viewModel;
        [SerializeField] private GameObject[] models = Array.Empty<GameObject>();
        [SerializeField] private Weapon[] weapons =
        {
            new Weapon { name = "Pistolet", interval = 0.22f, spread = 1.65f, projectiles = 1, range = 28f, repeatWhileHeld = true, projectileSpeed = 34f },
            new Weapon { name = "Fusil de précision", interval = 0.9f, spread = 0f, projectiles = 1, range = 55f },
            new Weapon { name = "Fusil à pompe", interval = 0.8f, spread = 7f, projectiles = 8, range = 16f }
        };

        private readonly HashSet<BarTarget> targets = new();
        private BarRunState run;
        private Vector3 modelRestPosition;
        private int weaponIndex;
        private float nextShot;
        private float lastShot = float.NegativeInfinity;
        private float lastImpact = float.NegativeInfinity;

        public string WeaponName => weapons[weaponIndex].name;
        public float SecondsSinceShot => Time.time - lastShot;
        public float SecondsSinceImpact => Time.time - lastImpact;
        public ShotResult LastShotResult { get; private set; }

        private void Awake()
        {
            run = GetComponent<BarRunState>();
            if (viewModel != null)
                modelRestPosition = viewModel.localPosition;

            SelectRelative(0);
        }

        private void LateUpdate()
        {
            if (viewModel == null)
                return;

            float kick = 1f - Mathf.Clamp01(SecondsSinceShot / 0.16f);
            viewModel.localPosition = modelRestPosition + Vector3.back * (kick * 0.11f);
        }

        public void SelectRelative(int direction)
        {
            weaponIndex = (weaponIndex + direction + weapons.Length) % weapons.Length;
            for (int i = 0; i < models.Length; i++)
            {
                if (models[i] != null)
                    models[i].SetActive(i == weaponIndex);
            }
        }

        public void TryFire(bool pressed, bool held)
        {
            Weapon weapon = weapons[weaponIndex];
            if (run.IsGameOver || Time.time < nextShot || !(pressed || (held && weapon.repeatWhileHeld)))
                return;

            nextShot = Time.time + weapon.interval;
            lastShot = Time.time;
            Transform aim = view.transform;
            float spread = Mathf.Tan(weapon.spread * Mathf.Deg2Rad);
            if (weapon.projectilePrefab != null)
            {
                LaunchProjectile(weapon, aim, ShotDirection(aim, UnityEngine.Random.insideUnitCircle * spread));
                return;
                
                
            }

            

            targets.Clear();
            for (int i = 0; i < weapon.projectiles; i++)
            {
                Vector2 offset = weapon.projectiles > 1 && i == 0 ? Vector2.zero : UnityEngine.Random.insideUnitCircle * spread;
                if (Physics.Raycast(aim.position, ShotDirection(aim, offset), out RaycastHit hit, weapon.range, hitLayers, QueryTriggerInteraction.Ignore))
                    AddTarget(hit.collider);
            }

            ResolveTargets();
        }

        private void LaunchProjectile(Weapon weapon, Transform aim, Vector3 direction)
        {
            Vector3 origin = weapon.muzzle != null ? weapon.muzzle.position : aim.position;
            Vector3 destination = aim.position + direction * weapon.range;
            if (Physics.Raycast(aim.position, direction, out RaycastHit aimHit, weapon.range, hitLayers, QueryTriggerInteraction.Ignore))
            {
                destination = aimHit.point;
                if (aimHit.distance <= Vector3.Dot(origin - aim.position, direction))
                    origin = aim.position;
            }

            if (Physics.Linecast(aim.position, origin, hitLayers, QueryTriggerInteraction.Ignore))
                origin = aim.position;

            Quaternion rotation = Quaternion.LookRotation(destination - origin);
            BarPistolProjectile projectile = Instantiate(weapon.projectilePrefab, origin, rotation);
            if (projectile.gameObject.scene != gameObject.scene)
                SceneManager.MoveGameObjectToScene(projectile.gameObject, gameObject.scene);
            projectile.Launch(this, hitLayers, Mathf.Max(1f, weapon.projectileSpeed), weapon.range);
           
            SoundManager.Instance.PlaySFX("Gun", transform);
            
        }

        internal void ResolveProjectile(Collider hit)
        {
            if (run.IsGameOver)
                return;

            targets.Clear();
            if (hit != null)
                AddTarget(hit);
            ResolveTargets();
        }

        private void AddTarget(Collider hit)
        {
            if (hit.GetComponentInParent<BarTarget>() is BarTarget target && target.isActiveAndEnabled)
                targets.Add(target);
        }

        private void ResolveTargets()
        {
            int alcohol = 0;
            int water = 0;
            int customers = 0;
            foreach (BarTarget target in targets)
            {
                switch (target.Kind)
                {
                    case BarTarget.TargetKind.Alcohol: alcohol++; break;
                    case BarTarget.TargetKind.Water: water++; break;
                    case BarTarget.TargetKind.Customer: customers++; break;
                }

                target.Hit(weaponIndex);
            }

            lastImpact = Time.time;
            LastShotResult = water > 0 || customers > 0 ? ShotResult.Error : alcohol > 0 ? ShotResult.Alcohol : ShotResult.Miss;
            run.ResolveShot(alcohol, water, customers);
        }

        private static Vector3 ShotDirection(Transform aim, Vector2 offset)
        {
            return (aim.forward + aim.right * offset.x + aim.up * offset.y).normalized;
        }
    }
}
