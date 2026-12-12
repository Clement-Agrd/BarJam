using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BarJam
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BarRunState))]
    public sealed class BarWeapons : MonoBehaviour
    {
        private enum DamageProfile { FromSlot, Pistol, Rifle, Shotgun }

        [Serializable]
        private struct Weapon
        {
            public string name;
            [Min(0.01f)] public float interval;
            [Range(0f, 45f)] public float spread;
            [Min(1)] public int projectiles;
            [Min(1f)] public float range;
            public bool repeatWhileHeld;
            public BarProjectile projectilePrefab;
            public Transform muzzle;
            [Min(1f)] public float projectileSpeed;
            [Min(0.1f)] public float projectileScale;
            [Range(0f, 90f)] public float aimFieldOfView;
            public DamageProfile damageProfile;
            public GameObject casingModel;
            [Min(0.01f)] public float casingScale;
        }

        public enum ShotResult { Miss, Alcohol, Error, Damaged }

        [SerializeField] private Camera view;
        [SerializeField] private LayerMask hitLayers = Physics.DefaultRaycastLayers;
        [SerializeField] private Transform viewModel;
        [SerializeField] private GameObject[] models = Array.Empty<GameObject>();
        [SerializeField] private Weapon[] weapons =
        {
            new Weapon { name = "Pistolet", interval = 0.22f, spread = 1.35f, projectiles = 1, range = 28f, repeatWhileHeld = true, projectileSpeed = 34f, projectileScale = 1f },
            new Weapon { name = "Fusil de précision", interval = 0.6f, spread = 0f, projectiles = 1, range = 55f, projectileSpeed = 84f, projectileScale = 1.5f, aimFieldOfView = 40f, damageProfile = DamageProfile.Rifle },
            new Weapon { name = "Fusil à pompe", interval = 0.8f, spread = 5f, projectiles = 7, range = 10f, projectileSpeed = 42f, projectileScale = 0.6f, damageProfile = DamageProfile.Shotgun }
        };

        internal sealed class Shot
        {
            private readonly BarWeapons owner;
            private readonly int weaponIndex;
            private readonly int projectileCount;
            private readonly HashSet<BarTarget> targets = new();
            private int remainingProjectiles;
            private int pelletHits;

            public bool IsActive => owner != null && !owner.run.IsGameOver;

            public Shot(BarWeapons owner, int weaponIndex, int projectiles)
            {
                this.owner = owner;
                this.weaponIndex = weaponIndex;
                projectileCount = projectiles;
                remainingProjectiles = projectiles;
            }

            public void Resolve(Collider hit)
            {
                if (!IsActive)
                    return;

                if (hit != null && hit.GetComponentInParent<BarTarget>() is BarTarget target && target.isActiveAndEnabled)
                {
                    pelletHits++;
                    targets.Add(target);
                }

                if (--remainingProjectiles != 0)
                    return;

                bool fullVolley = projectileCount > 1 && pelletHits == projectileCount && targets.Count == 1;
                int alcohol = 0;
                int water = 0;
                int customers = 0;
                foreach (BarTarget struckTarget in targets)
                {
                    if (struckTarget == null || !struckTarget.isActiveAndEnabled)
                        continue;

                    if (!struckTarget.ApplyHit(fullVolley ? -1 : weaponIndex))
                        continue;

                    switch (struckTarget.Kind)
                    {
                        case BarTarget.TargetKind.Alcohol:
                        case BarTarget.TargetKind.Soda: alcohol++; break;
                        case BarTarget.TargetKind.Water: water++; break;
                        case BarTarget.TargetKind.Customer: customers++; break;
                    }
                }

                owner.ResolveShot(alcohol, water, customers, pelletHits > 0);
            }
        }

        private BarRunState run;
        private float normalFieldOfView;
        private Vector3 modelRestPosition;
        private int weaponIndex;
        private float nextShot;
        private float lastShot = float.NegativeInfinity;
        private float lastImpact = float.NegativeInfinity;

        public string WeaponName => weapons[weaponIndex].name;
        public float SecondsSinceShot => Time.time - lastShot;
        public float SecondsSinceImpact => Time.time - lastImpact;
        public ShotResult LastShotResult { get; private set; }
        public bool IsAiming { get; private set; }
        internal float AimSensitivity => Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * 0.5f) /
            Mathf.Tan(normalFieldOfView * Mathf.Deg2Rad * 0.5f);

        private void Awake()
        {
            run = GetComponent<BarRunState>();
            normalFieldOfView = view.fieldOfView;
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

        internal void UpdateAim(bool held, float deltaTime)
        {
            float zoom = weapons[weaponIndex].aimFieldOfView;
            IsAiming = held && zoom > 0f;
            view.fieldOfView = Mathf.MoveTowards(view.fieldOfView, IsAiming ? zoom : normalFieldOfView, 200f * deltaTime);
        }

        internal void ResetAim()
        {
            IsAiming = false;
            if (normalFieldOfView > 0f) view.fieldOfView = normalFieldOfView;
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
            int projectileCount = Mathf.Max(1, weapon.projectiles);
            Vector2 aimOffset = projectileCount == 1 && spread > 0f ? UnityEngine.Random.insideUnitCircle * spread : Vector2.zero;
            Vector3 direction = aim.rotation * new Vector3(aimOffset.x, aimOffset.y, 1f).normalized;
            Vector3 origin = aim.position;
            if (weapon.projectilePrefab != null)
                AimFromMuzzle(weapon, aim, ref origin, ref direction);

            int damageIndex = weapon.damageProfile == DamageProfile.FromSlot ? weaponIndex : (int)weapon.damageProfile - 1;
            var shot = new Shot(this, damageIndex, projectileCount);
            Quaternion cone = Quaternion.LookRotation(direction, aim.up);
            float firstAngle = projectileCount > 1 ? UnityEngine.Random.Range(0f, 2f * Mathf.PI) : 0f;
            for (int i = 0; i < projectileCount; i++)
            {
                Vector3 pelletDirection = direction;
                if (i > 0)
                {
                    float angle = firstAngle + (i - 1) * (2f * Mathf.PI / (projectileCount - 1));
                    pelletDirection = cone * new Vector3(Mathf.Cos(angle) * spread, Mathf.Sin(angle) * spread, 1f).normalized;
                }

                if (weapon.projectilePrefab != null)
                    LaunchProjectile(weapon, shot, origin, pelletDirection);
                else
                    shot.Resolve(Physics.Raycast(origin, pelletDirection, out RaycastHit hit, weapon.range, hitLayers,
                        QueryTriggerInteraction.Ignore) ? hit.collider : null);
            }
            EjectCasing(weapon, aim);
        }

        private void EjectCasing(Weapon weapon, Transform aim)
        {
            if (weapon.casingModel == null) return;

            Vector3 from = aim.TransformPoint(new Vector3(0.26f, -0.22f, 0.65f));
            var casing = Instantiate(weapon.casingModel, from, aim.rotation);
            if (casing.scene != gameObject.scene)
                SceneManager.MoveGameObjectToScene(casing, gameObject.scene);
            casing.transform.localScale *= Mathf.Max(0.01f, weapon.casingScale);
            Destroy(casing, 1f);
            StartCoroutine(FlyCasing(casing.transform, aim.right * 2.2f + aim.up * 1.4f));
        }

        private static IEnumerator FlyCasing(Transform casing, Vector3 velocity)
        {
            while (casing != null)
            {
                float step = Time.deltaTime;
                velocity += Physics.gravity * step;
                casing.position += velocity * step;
                casing.Rotate(new Vector3(460f, 320f, 260f) * step);
                yield return null;
            }
        }

        private void AimFromMuzzle(Weapon weapon, Transform aim, ref Vector3 origin, ref Vector3 direction)
        {
            if (weapon.muzzle == null || Physics.Linecast(origin, weapon.muzzle.position, hitLayers, QueryTriggerInteraction.Ignore))
                return;

            Vector3 muzzle = weapon.muzzle.position;
            Vector3 destination = aim.position + direction * weapon.range;
            if (Physics.Raycast(aim.position, direction, out RaycastHit aimHit, weapon.range, hitLayers, QueryTriggerInteraction.Ignore))
            {
                if (aimHit.distance <= Vector3.Dot(muzzle - aim.position, direction))
                    return;

                destination = aimHit.point;
            }

            origin = muzzle;
            direction = (destination - muzzle).normalized;
        }

        private void LaunchProjectile(Weapon weapon, Shot shot, Vector3 origin, Vector3 direction)
        {
            BarProjectile projectile = Instantiate(weapon.projectilePrefab, origin, Quaternion.LookRotation(direction));
            if (projectile.gameObject.scene != gameObject.scene)
                SceneManager.MoveGameObjectToScene(projectile.gameObject, gameObject.scene);
            projectile.transform.localScale *= weapon.projectileScale > 0f ? weapon.projectileScale : 1f;
            projectile.Launch(shot, hitLayers, Mathf.Max(1f, weapon.projectileSpeed), weapon.range);
        }

        private void ResolveShot(int alcohol, int water, int customers, bool hitTarget)
        {
            lastImpact = Time.time;
            if (hitTarget && alcohol == 0 && water == 0 && customers == 0)
            {
                LastShotResult = ShotResult.Damaged;
                return;
            }

            LastShotResult = water > 0 || customers > 0 ? ShotResult.Error : alcohol > 0 ? ShotResult.Alcohol : ShotResult.Miss;
            run.ResolveShot(alcohol, water, customers);
        }
    }
}
