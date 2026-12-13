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
            public bool bonusOnly;
        }

        public enum ShotResult { Miss, Alcohol, Error, Damaged }

        [SerializeField] private Camera view;
        [SerializeField] private LayerMask hitLayers = Physics.DefaultRaycastLayers;
        [SerializeField] private Transform viewModel;
        [SerializeField] private GameObject[] models = Array.Empty<GameObject>();
        [SerializeField] private Weapon[] weapons =
        {
            new Weapon { name = "Pistol", interval = 0.22f, spread = 1.35f, projectiles = 1, range = 28f, repeatWhileHeld = true, projectileSpeed = 34f, projectileScale = 1f },
            new Weapon { name = "Sniper rifle", interval = 0.6f, spread = 0f, projectiles = 1, range = 55f, projectileSpeed = 84f, projectileScale = 1.5f, aimFieldOfView = 22f, damageProfile = DamageProfile.Rifle },
            new Weapon { name = "Shotgun", interval = 0.8f, spread = 5f, projectiles = 7, range = 10f, projectileSpeed = 42f, projectileScale = 0.6f, damageProfile = DamageProfile.Shotgun }
        };

        [Header("Dégâts du fusil à pompe")]
        [Tooltip("Demi-angle du cône de dégâts en degrés. La dispersion visuelle se règle dans Weapons.")]
        [SerializeField, Range(0.5f, 60f)] private float shotgunDamageHalfAngle = 5f;
        [SerializeField, Min(0.1f)] private float shotgunDamageRange = 10f;
        [Tooltip("Distance maximale entre la caméra et la surface touchée pour casser un tonneau intact en un tir.")]
        [SerializeField, Min(0f)] private float shotgunPointBlankDistance = 1.15f;
        [Tooltip("Multiplicateur des dégâts sur les tonneaux au bout du cône.")]
        [SerializeField, Range(0.1f, 1f)] private float shotgunFarDamageScale = 0.5f;

        internal sealed class Shot
        {
            private readonly BarWeapons owner;
            private readonly int weaponIndex;
            private readonly int projectileCount;
            private readonly bool preserveStreakOnMiss;
            private readonly Dictionary<BarTarget, float> targets = new();
            private int remainingProjectiles;
            private int pelletHits;

            public bool IsActive => owner != null && !owner.run.IsGameOver;

            public Shot(BarWeapons owner, int weaponIndex, int projectiles, bool preserveStreakOnMiss)
            {
                this.owner = owner;
                this.weaponIndex = weaponIndex;
                projectileCount = projectiles;
                remainingProjectiles = projectiles;
                this.preserveStreakOnMiss = preserveStreakOnMiss;
            }

            public void Resolve(Collider hit)
            {
                if (!IsActive)
                    return;

                if (hit != null && hit.GetComponentInParent<BarTarget>() is BarTarget target && target.isActiveAndEnabled)
                {
                    pelletHits++;
                    targets.TryAdd(target, 0f);
                }

                if (--remainingProjectiles != 0)
                    return;

                bool fullVolley = projectileCount > 1 && pelletHits == projectileCount && targets.Count == 1;
                Finish(fullVolley);
            }

            public void ResolveCone(Vector3 origin, Vector3 direction)
            {
                if (!IsActive) return;

                owner.FindConeTargets(origin, direction, targets);
                Finish(useConeDamage: true);
            }

            private void Finish(bool fullVolley = false, bool useConeDamage = false)
            {
                int alcohol = 0;
                int water = 0;
                int customers = 0;
                foreach (var hit in targets)
                {
                    BarTarget struckTarget = hit.Key;
                    if (struckTarget == null || !struckTarget.isActiveAndEnabled)
                        continue;

                    bool hitResolved = useConeDamage
                        ? owner.ApplyConeHit(struckTarget, weaponIndex, hit.Value)
                        : struckTarget.ApplyHit(fullVolley ? -1 : weaponIndex);
                    if (!hitResolved)
                        continue;

                    switch (struckTarget.Kind)
                    {
                        case BarTarget.TargetKind.Alcohol:
                        case BarTarget.TargetKind.Soda: alcohol++; break;
                        case BarTarget.TargetKind.Water: water++; break;
                        case BarTarget.TargetKind.Customer: customers++; break;
                    }
                }

                owner.ResolveShot(alcohol, water, customers, targets.Count > 0, preserveStreakOnMiss);
            }
        }

        private BarRunState run;
        private float normalFieldOfView;
        private Vector3 modelRestPosition;
        private int weaponIndex;
        private float nextShot;
        private float lastShot = float.NegativeInfinity;
        private float lastImpact = float.NegativeInfinity;
        private readonly RaycastHit[] minigunHits = new RaycastHit[16];

        public string WeaponName => string.IsNullOrEmpty(NameOverride) ? weapons[weaponIndex].name : NameOverride;

        /// <summary>Another mode (the waiter mode) can replace the shooting: set a handler for the fire button.</summary>
        public System.Action<bool, bool> FireOverride;
        [System.NonSerialized] public string NameOverride;
        public bool Locked;
        public GameObject ViewModelRoot => viewModel != null ? viewModel.gameObject : null;
        public GameObject PistolModel => models.Length > 0 ? models[0] : null;
        public string WeaponName => weapons[weaponIndex].name;
        public float SecondsSinceShot => Time.unscaledTime - lastShot;
        public float SecondsSinceImpact => Time.unscaledTime - lastImpact;
        public ShotResult LastShotResult { get; private set; }
        public bool IsAiming { get; private set; }
        public Camera View => view;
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
            if (viewModel == null || Time.timeScale <= 0f)
                return;

            float kick = 1f - Mathf.Clamp01(SecondsSinceShot / 0.16f);
            viewModel.localPosition = modelRestPosition + Vector3.back * (kick * (MinigunActive ? 0.03f : 0.11f));
            SpinBarrels();
        }

        public void SelectRelative(int direction)
        {
            int count = weapons.Length;
            if (direction != 0)
            {
                if (MinigunActive) return;          // the bonus weapon cannot be swapped away
                do weaponIndex = (weaponIndex + direction + count) % count;
                while (weapons[weaponIndex].bonusOnly);
            }
            ShowCurrentModel();
        }

        private void ShowCurrentModel()
        {
            for (int i = 0; i < models.Length; i++)
            {
                if (models[i] != null)
                    models[i].SetActive(i == weaponIndex);
            }
        }

        // ------------------------------------------------------------------ minigun bonus

        private float minigunUntil;
        private int weaponBeforeMinigun;
        private float barrelSpin;

        public bool MinigunActive => minigunUntil > 0f;
        public float MinigunTimeLeft => MinigunActive ? Mathf.Max(0f, minigunUntil - Time.unscaledTime) : 0f;

        /// <summary>Gives the minigun (the weapon flagged "bonusOnly") for a limited time.</summary>
        public void GrantMinigun(float seconds)
        {
            int bonus = System.Array.FindIndex(weapons, w => w.bonusOnly);
            if (bonus < 0) return;
            if (!MinigunActive) weaponBeforeMinigun = weaponIndex;
            weaponIndex = bonus;
            minigunUntil = Time.unscaledTime + seconds;
            ShowCurrentModel();
        }

        private void EndMinigun()
        {
            minigunUntil = 0f;
            weaponIndex = weaponBeforeMinigun;
            ShowCurrentModel();
        }

        private void Update()
        {
            if (MinigunActive && (Time.unscaledTime >= minigunUntil || run.IsGameOver))
                EndMinigun();
        }

        private void SpinBarrels()
        {
            if (!MinigunActive || weaponIndex >= models.Length || models[weaponIndex] == null) return;
            var barrels = models[weaponIndex].transform.Find("Minigun_canon");
            if (barrels == null) return;
            float target = SecondsSinceShot < 0.2f ? 1500f : 0f;
            barrelSpin = Mathf.MoveTowards(barrelSpin, target, 3200f * Time.unscaledDeltaTime);
            // the barrels turn around their own long axis, through the centre of the mesh
            var filter = barrels.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return;
            Bounds bounds = filter.sharedMesh.bounds;
            Vector3 size = bounds.size;
            Vector3 localAxis = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
            barrels.RotateAround(barrels.TransformPoint(bounds.center), barrels.TransformDirection(localAxis), barrelSpin * Time.unscaledDeltaTime);
        }

        internal void UpdateAim(bool held, float deltaTime)
        {
            if (Locked) held = false;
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
            if (FireOverride != null) { FireOverride(pressed, held); return; }
            Weapon weapon = weapons[weaponIndex];
            float now = Time.unscaledTime;
            if (run.IsGameOver || Time.timeScale <= 0f || now < nextShot || !(pressed || (held && weapon.repeatWhileHeld)))
                return;

            Physics.SyncTransforms();      // moving targets (juggled shakers) must be where the player sees them
            nextShot = now + weapon.interval;
            lastShot = now;
            Transform aim = view.transform;
            float spread = Mathf.Tan(weapon.spread * Mathf.Deg2Rad);
            int projectileCount = Mathf.Max(1, weapon.projectiles);
            Vector2 aimOffset = projectileCount == 1 && spread > 0f ? UnityEngine.Random.insideUnitCircle * spread : Vector2.zero;
            Vector3 direction = aim.rotation * new Vector3(aimOffset.x, aimOffset.y, 1f).normalized;
            Vector3 origin = aim.position;
            Vector3 scanDirection = direction;              // straight from the camera, before the muzzle correction
            if (weapon.projectilePrefab != null && !weapon.bonusOnly)
                AimFromMuzzle(weapon, aim, ref origin, ref direction);

            int damageIndex = weapon.damageProfile == DamageProfile.FromSlot ? weaponIndex : (int)weapon.damageProfile - 1;
            bool useConeDamage = damageIndex == (int)DamageProfile.Shotgun - 1;
            bool hitscan = weapon.aimFieldOfView > 0f;      // zoom weapon = hit scan
            var shot = new Shot(this, damageIndex, projectileCount, weapon.bonusOnly);
            if (useConeDamage) shot.ResolveCone(aim.position, aim.forward);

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

                if (weapon.bonusOnly)
                    FireMinigunRound(weapon, shot, aim, pelletDirection);
                else if (hitscan)
                {
                    // instant hit from the camera (the sniper): no travel time
                    shot.Resolve(Physics.Raycast(aim.position, i == 0 ? scanDirection : pelletDirection, out RaycastHit scanHit, weapon.range, hitLayers,
                        QueryTriggerInteraction.Ignore) ? scanHit.collider : null);
                }
                else
                if (weapon.projectilePrefab != null)
                    LaunchProjectile(weapon, shot, origin, pelletDirection, useConeDamage);
                else if (!useConeDamage)
                    shot.Resolve(Physics.Raycast(origin, pelletDirection, out RaycastHit hit, weapon.range, hitLayers,
                        QueryTriggerInteraction.Ignore) ? hit.collider : null);
            }
            EjectCasing(weapon, aim);
            if (SoundManager.Instance != null)
                SoundManager.Instance.PlaySFX(projectileCount > 1 ? "Shotgun" : "Gun",
                    pitch: weapon.aimFieldOfView > 0f ? 0.78f : 1f, volume: 0.55f);
        }

        private void FireMinigunRound(Weapon weapon, Shot shot, Transform aim, Vector3 direction)
        {
            bool hitTarget = TryFindMinigunHit(aim.position, direction, weapon.range, out RaycastHit hit);
            if (weapon.projectilePrefab != null)
            {
                float distance = hitTarget ? hit.distance : weapon.range;
                Vector3 end = aim.position + direction * distance;
                Vector3 start = aim.position;
                if (weapon.muzzle != null)
                {
                    Vector3 toMuzzle = weapon.muzzle.position - start;
                    if (Vector3.Dot(toMuzzle, direction) < distance &&
                        !TryFindMinigunHit(start, toMuzzle.normalized, toMuzzle.magnitude, out _))
                        start = weapon.muzzle.position;
                }

                Vector3 travel = end - start;
                float length = travel.magnitude;
                if (length > 0.01f)
                {
                    Vector3 forward = travel / length;
                    // The viewmodel muzzle can sit off the aiming ray. Clip its tracer against intervening scenery.
                    if (TryFindMinigunHit(start, forward, length, out RaycastHit obstruction))
                        length = obstruction.distance;
                    if (length > 0.01f)
                        CreateProjectile(weapon, start, forward).LaunchTracer(weapon.projectileSpeed, length);
                }
            }

            shot.Resolve(hitTarget ? hit.collider : null);
        }

        private bool TryFindMinigunHit(Vector3 origin, Vector3 direction, float range, out RaycastHit nearest)
        {
            if (!Physics.Raycast(origin, direction, out nearest, range, hitLayers, QueryTriggerInteraction.Ignore))
                return false;
            if (!MinigunPassesThrough(nearest.collider))
                return true;

            int count = Physics.RaycastNonAlloc(origin, direction, minigunHits, range, hitLayers, QueryTriggerInteraction.Ignore);
            RaycastHit[] hits = minigunHits;
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(origin, direction, range, hitLayers, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }

            nearest = default;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.distance >= distance || MinigunPassesThrough(hit.collider))
                    continue;

                distance = hit.distance;
                nearest = hit;
            }
            return nearest.collider != null;
        }

        private static bool MinigunPassesThrough(Collider collider) =>
            collider.GetComponentInParent<BarTarget>() is BarTarget target &&
            target.Kind is not (BarTarget.TargetKind.Alcohol or BarTarget.TargetKind.Soda);

        private void FindConeTargets(Vector3 origin, Vector3 direction, Dictionary<BarTarget, float> targets)
        {
            Physics.SyncTransforms();
            float coneCosine = Mathf.Cos(shotgunDamageHalfAngle * Mathf.Deg2Rad);
            Vector3 absoluteDirection = new(Mathf.Abs(direction.x), Mathf.Abs(direction.y), Mathf.Abs(direction.z));
            foreach (var collider in Physics.OverlapSphere(origin, shotgunDamageRange, hitLayers, QueryTriggerInteraction.Ignore))
            {
                if (collider.GetComponentInParent<BarTarget>() is not BarTarget target || !target.isActiveAndEnabled)
                    continue;

                Bounds bounds = collider.bounds;
                float depth = Vector3.Dot(bounds.center - origin, direction);
                float depthRadius = Vector3.Dot(bounds.extents, absoluteDirection);
                bool exactClosestPoint = collider is BoxCollider or SphereCollider or CapsuleCollider or MeshCollider { convex: true };
                // Sample points toward the axis as well as the centre so the cone can clip the edge of a target.
                Vector3 closest = ClosestPoint(origin);
                float nearest = float.PositiveInfinity;
                if (exactClosestPoint && (closest - origin).sqrMagnitude <= 0.000001f && depth > 0f)
                    nearest = 0f;
                else
                {
                    TestPoint(closest);
                    TestPoint(ClosestPoint(AxisPoint(depth - depthRadius)));
                    TestPoint(ClosestPoint(AxisPoint(depth)));
                    TestPoint(ClosestPoint(AxisPoint(depth + depthRadius)));
                    TestPoint(bounds.center);
                }

                if (nearest < float.PositiveInfinity &&
                    (!targets.TryGetValue(target, out float previous) || nearest < previous))
                    targets[target] = nearest;

                Vector3 AxisPoint(float along) => origin + direction * Mathf.Clamp(along, 0f, shotgunDamageRange);

                Vector3 ClosestPoint(Vector3 point) =>
                    exactClosestPoint ? collider.ClosestPoint(point) : bounds.ClosestPoint(point);

                void TestPoint(Vector3 point)
                {
                    Vector3 offset = point - origin;
                    if (offset.sqrMagnitude < 0.000001f) return;

                    Vector3 ray = offset.normalized;
                    if (Vector3.Dot(ray, direction) < coneCosine ||
                        !Physics.Raycast(origin, ray, out RaycastHit hit, shotgunDamageRange, hitLayers, QueryTriggerInteraction.Ignore) ||
                        hit.collider.GetComponentInParent<BarTarget>() != target)
                        return;

                    nearest = Mathf.Min(nearest, hit.distance);
                }
            }
        }

        private bool ApplyConeHit(BarTarget target, int damageIndex, float distance)
        {
            if (distance <= shotgunPointBlankDistance) return target.ApplyHit(-1);

            float progress = Mathf.InverseLerp(shotgunPointBlankDistance, shotgunDamageRange, distance);
            float strength = Mathf.Lerp(1.6f, shotgunFarDamageScale, progress);
            return target.ApplyHit(damageIndex, strength);
        }

        private void EjectCasing(Weapon weapon, Transform aim)
        {
            if (weapon.casingModel == null) return;

            Vector3 from = aim.TransformPoint(new Vector3(0.26f, -0.22f, 0.65f));
            if (weapon.bonusOnly && weapon.muzzle != null)
                from = weapon.muzzle.position + aim.right * 0.04f - aim.up * 0.08f - aim.forward * 0.28f;
            var casing = Instantiate(weapon.casingModel, from, aim.rotation);
            if (casing.scene != gameObject.scene)
                SceneManager.MoveGameObjectToScene(casing, gameObject.scene);
            casing.transform.localScale *= Mathf.Max(0.01f, weapon.casingScale);
            Destroy(casing, 1f);
            StartCoroutine(FlyCasing(casing.transform, aim.right * 2.2f + aim.up * 1.4f));
        }

        private static IEnumerator FlyCasing(Transform casing, Vector3 velocity)
        {
            for (float elapsed = 0f; casing != null && elapsed < 1f;)
            {
                float step = Time.timeScale > 0f ? Time.unscaledDeltaTime : 0f;
                elapsed += step;
                velocity += Physics.gravity * step;
                casing.position += velocity * step;
                casing.Rotate(new Vector3(460f, 320f, 260f) * step);
                yield return null;
            }
            if (casing != null)
                Destroy(casing.gameObject);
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

        private BarProjectile CreateProjectile(Weapon weapon, Vector3 origin, Vector3 direction)
        {
            BarProjectile projectile = Instantiate(weapon.projectilePrefab, origin, Quaternion.LookRotation(direction));
            if (projectile.gameObject.scene != gameObject.scene)
                SceneManager.MoveGameObjectToScene(projectile.gameObject, gameObject.scene);
            projectile.transform.localScale *= weapon.projectileScale > 0f ? weapon.projectileScale : 1f;
            return projectile;
        }

        private void LaunchProjectile(Weapon weapon, Shot shot, Vector3 origin, Vector3 direction, bool visualOnly)
        {
            CreateProjectile(weapon, origin, direction)
                .Launch(shot, hitLayers, Mathf.Max(1f, weapon.projectileSpeed), weapon.range, visualOnly);
        }

        private void ResolveShot(int alcohol, int water, int customers, bool hitTarget, bool preserveStreakOnMiss)
        {
            lastImpact = Time.unscaledTime;
            if (hitTarget && alcohol == 0 && water == 0 && customers == 0)
            {
                LastShotResult = ShotResult.Damaged;
                return;
            }

            LastShotResult = water > 0 || customers > 0 ? ShotResult.Error : alcohol > 0 ? ShotResult.Alcohol : ShotResult.Miss;
            if (!preserveStreakOnMiss || LastShotResult != ShotResult.Miss)
                run.ResolveShot(alcohol, water, customers);
        }
    }
}
