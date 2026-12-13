using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using BarJam.Characters;

namespace BarJam
{
    /// <summary>
    /// Waiter mode: a gunman walks around the room and shoots the bottles standing on the tables,
    /// or the drinks on the player's tray. A red laser shows his target before each shot: stand in the line of fire
    /// to protect it, or shove him to make him lose his aim.
    /// </summary>
    [RequireComponent(typeof(WaiterServing))]
    public sealed class Saboteur : MonoBehaviour
    {
        [HideInInspector] public BarRunState run;
        [HideInInspector] public BarWeapons player;
        [HideInInspector] public WaiterPlayer waiter;
        [HideInInspector] public BonusManager effects;
        [HideInInspector] public Rect zone;
        [HideInInspector] public float rampStart = -1f;

        [Header("Difficulty (it gets harder with time)")]
        public Vector2 aimTime = new Vector2(1.1f, 0.45f);         // start / after "rampSeconds"
        public Vector2 cooldown = new Vector2(2.2f, 0.7f);
        public Vector2 trayChance = new Vector2(0.15f, 0.4f);       // chance to aim at the player's tray instead of a bottle
        public float rampSeconds = 75f;
        public float walkSpeed = 3.6f;
        public Vector2 shootDistance = new Vector2(4f, 9f);

        private static readonly HashSet<BarTarget> claimed = new HashSet<BarTarget>();
        private static float nextTrayAttack;                      // the gunmen take turns on the tray

        private WaiterServing serving;
        private Transform rightHand;
        private Vector3 rightHandRest;
        private LineRenderer laser;
        private BarTarget current;
        private float startTime;

        private void Start()
        {
            serving = GetComponent<WaiterServing>();
            serving.walkSpeed = walkSpeed;
            rightHand = transform.Find("right_hand");
            rightHandRest = rightHand.localPosition;
            startTime = rampStart >= 0f ? rampStart : Time.time;

            var pistol = player.PistolModel;
            if (pistol != null)
            {
                var gun = Instantiate(pistol, rightHand);
                gun.SetActive(true);
                foreach (var c in gun.GetComponentsInChildren<Collider>()) Destroy(c);
                gun.transform.localPosition = new Vector3(0f, 0.1f, -0.2f);
                gun.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                gun.transform.localScale = Vector3.one * (1.2f / rightHand.lossyScale.x);
            }

            laser = new GameObject("Laser").AddComponent<LineRenderer>();
            laser.transform.SetParent(transform, false);
            laser.positionCount = 2; laser.startWidth = laser.endWidth = 0.02f;
            laser.sharedMaterial = new Material(effects.FxMaterial);
            laser.sharedMaterial.SetColor("_BaseColor", new Color(1f, 0.1f, 0.05f, 1f));
            laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            laser.enabled = false;

            StartCoroutine(Hunt(Random.Range(0.8f, 2.5f)));
        }

        private float Ramp => Mathf.Clamp01((Time.time - startTime) / rampSeconds);
        private Vector3 Muzzle => transform.position + Vector3.up * 1.0f;

        /// <summary>The player shoved him: he loses his aim, drops his target and needs a moment to recover.</summary>
        public void Stun(float seconds)
        {
            StopAllCoroutines();
            Release();
            laser.enabled = false;
            rightHand.localPosition = rightHandRest;
            StartCoroutine(Hunt(seconds));
        }

        private IEnumerator Hunt(float delay)
        {
            yield return new WaitForSeconds(delay);
            while (!run.IsGameOver)
            {
                Release();
                bool aimAtTray = waiter != null && waiter.Active && waiter.Carried > 0 && Time.time >= nextTrayAttack && Random.value < Mathf.Lerp(trayChance.x, trayChance.y, Ramp);
                BarTarget bottle = null;
                if (!aimAtTray)
                {
                    bottle = ChooseBottle();
                    if (bottle == null) { yield return new WaitForSeconds(0.6f); continue; }
                    current = bottle; claimed.Add(bottle);
                }

                // position with a clear line to the target
                Vector3 focus = aimAtTray ? waiter.TrayPoint : Center(bottle);
                if (!TryFindStand(focus, out Vector3 stand)) { yield return new WaitForSeconds(0.4f); continue; }
                yield return serving.WalkTo(stand, () => !run.IsGameOver && (aimAtTray || bottle != null));
                if (!aimAtTray && bottle == null) continue;

                // aims: red laser, which follows the target
                Vector3 toward = (aimAtTray ? waiter.TrayPoint : Center(bottle)) - transform.position; toward.y = 0f;
                if (toward.sqrMagnitude > 0.01f) yield return serving.FaceDirection(toward.normalized);
                rightHand.localPosition = new Vector3(-0.9f, 2.1f, -1.2f);
                float aim = Mathf.Lerp(aimTime.x, aimTime.y, Ramp);
                laser.enabled = true;
                float blockedFor = 0f;
                bool aborted = false;
                for (float t = 0f; t < aim && !run.IsGameOver; t += Time.deltaTime)
                {
                    if (!aimAtTray && bottle == null) { aborted = true; break; }
                    Vector3 point = aimAtTray ? waiter.TrayPoint : Center(bottle);
                    laser.SetPosition(0, Muzzle);
                    laser.SetPosition(1, point);
                    laser.startWidth = laser.endWidth = Mathf.Lerp(0.01f, 0.035f, t / aim);

                    // somebody (or the player) stepped into the line: after a moment he gives up and moves
                    blockedFor = LineBlocked(Muzzle, point, bottle) ? blockedFor + Time.deltaTime : 0f;
                    if (blockedFor > 0.45f) { aborted = true; break; }
                    yield return null;
                }
                laser.enabled = false;

                if (!aborted && !run.IsGameOver)
                {
                    if (aimAtTray) { nextTrayAttack = Time.time + Mathf.Lerp(3f, 1.5f, Ramp); ShootTray(); } else Shoot(bottle);
                    rightHand.localPosition = rightHandRest;
                    yield return new WaitForSeconds(Mathf.Lerp(cooldown.x, cooldown.y, Ramp));
                }
                rightHand.localPosition = rightHandRest;
            }
            laser.enabled = false;
        }

        // ------------------------------------------------------------------ shooting

        private bool LineBlocked(Vector3 from, Vector3 to, BarTarget bottle)
        {
            if (!Physics.Linecast(from, to, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (hit.collider.transform.root == transform.root) return false;
            if (bottle != null && hit.collider.GetComponentInParent<BarTarget>() == bottle) return false;
            if (bottle == null && hit.collider.transform.root == player.transform.root) return false;       // the player himself: the tray is reached
            return true;
        }

        private void Shoot(BarTarget target)
        {
            if (target == null) return;
            Physics.SyncTransforms();
            Vector3 from = Muzzle, to = Center(target);
            bool blocked = LineBlocked(from, to, target);
            Vector3 end = to;
            if (blocked && Physics.Linecast(from, to, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) end = hit.point;

            Fire(from, end);
            if (blocked)
            {
                effects.Burst(end, new Color(1f, 0.9f, 0.5f), new Color(1f, 0.5f, 0.2f), 12, 3f, 0.4f, 0.06f);
                effects.Say("Blocked!", new Color(0.5f, 1f, 0.6f));
                return;
            }
            target.Hit();
            run.BottleLost();
            effects.Say("One bottle less...", new Color(1f, 0.4f, 0.3f));
        }

        private void ShootTray()
        {
            Physics.SyncTransforms();
            Vector3 from = Muzzle, to = waiter.TrayPoint;
            bool blocked = LineBlocked(from, to, null);
            Vector3 end = to;
            if (blocked && Physics.Linecast(from, to, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) end = hit.point;

            Fire(from, end);
            if (blocked)
            {
                effects.Burst(end, new Color(1f, 0.9f, 0.5f), new Color(1f, 0.5f, 0.2f), 12, 3f, 0.4f, 0.06f);
                return;
            }
            waiter.TrayHit();
            nextTrayAttack = Time.time + Mathf.Lerp(3f, 1.5f, Ramp);
        }

        private void Fire(Vector3 from, Vector3 to)
        {
            StartCoroutine(Tracer(from, to));
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySFX("Gun", from, volume: 0.6f);
        }

        private IEnumerator Tracer(Vector3 from, Vector3 to)
        {
            var line = new GameObject("Tracer").AddComponent<LineRenderer>();
            line.positionCount = 2; line.startWidth = line.endWidth = 0.05f;
            line.SetPosition(0, from); line.SetPosition(1, to);
            line.sharedMaterial = new Material(effects.FxMaterial);
            line.sharedMaterial.SetColor("_BaseColor", new Color(1f, 0.9f, 0.4f, 1f));
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            yield return new WaitForSeconds(0.07f);
            Destroy(line.gameObject);
        }

        private static Vector3 Center(BarTarget t)
        {
            if (t == null) return Vector3.zero;
            var c = t.GetComponentInChildren<Collider>();
            return c != null ? c.bounds.center : t.transform.position;
        }

        // ------------------------------------------------------------------ choosing a bottle and a firing position

        private BarTarget ChooseBottle()
        {
            var bottles = FindObjectsByType<CustomerTable>(FindObjectsInactive.Exclude)
                .SelectMany(t => t.drinks)
                .Where(d => d != null && d.activeInHierarchy)
                .Select(d => d.GetComponent<BarTarget>())
                .Where(t => t != null && t.Kind == BarTarget.TargetKind.Alcohol && t.isActiveAndEnabled)
                .Where(t => { var s = t.GetComponent<BarJam.FX.BottleShatter>(); return s == null || !s.IsBroken; })
                .ToList();
            var barrelEvent = FindAnyObjectByType<BarrelEvent>();
            if (barrelEvent != null && barrelEvent.PlayerBarrel != null && barrelEvent.PlayerBarrel.isActiveAndEnabled) bottles.Add(barrelEvent.PlayerBarrel);
            var contest = FindAnyObjectByType<ShotContest>();
            if (contest != null) bottles.AddRange(contest.LiveShots.Where(s => s.isActiveAndEnabled && (s.GetComponent<BarJam.FX.BottleShatter>() == null || !s.GetComponent<BarJam.FX.BottleShatter>().IsBroken)));
            bottles.RemoveAll(b => claimed.Contains(b));          // two gunmen never aim at the same bottle
            return bottles.Count == 0 ? null : bottles[Random.Range(0, bottles.Count)];
        }

        private bool TryFindStand(Vector3 focus, out Vector3 stand)
        {
            var tables = FindObjectsByType<CustomerTable>(FindObjectsInactive.Exclude);
            for (int attempt = 0; attempt < 30; attempt++)
            {
                float angle = Random.value * Mathf.PI * 2f;
                float distance = Random.Range(shootDistance.x, shootDistance.y);
                var p = new Vector3(focus.x + Mathf.Cos(angle) * distance, 0f, focus.z + Mathf.Sin(angle) * distance);
                if (!zone.Contains(new Vector2(p.x, p.z))) continue;

                bool free = true;
                foreach (var t in tables)
                    if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(t.Center.x, t.Center.z)) < t.Radius + 1.2f) { free = false; break; }
                if (!free) continue;

                // a clear line to the target (only the tables block it)
                Vector3 muzzle = p + Vector3.up * 1.0f;
                if (Physics.Linecast(muzzle, focus, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && Vector3.Distance(hit.point, focus) > 0.35f && hit.collider.transform.root != player.transform.root) continue;
                stand = p;
                return true;
            }
            stand = default;
            return false;
        }

        private void Release()
        {
            if (current != null) claimed.Remove(current);
            current = null;
            claimed.RemoveWhere(b => b == null);
        }

        private void OnDestroy()
        {
            Release();
            if (laser != null) Destroy(laser.gameObject);
        }
    }
}
