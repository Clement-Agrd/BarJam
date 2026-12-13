using System.Collections;
using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>
    /// The bonus waiter: wears a hat, juggles with shakers and strolls around the room.
    /// Shoot him to get a bonus. Needs WaiterServing (with holdServing) for the walking.
    /// </summary>
    [RequireComponent(typeof(WaiterServing))]
    public sealed class BonusWaiter : MonoBehaviour, IShotReaction
    {
        [Header("Juggling")]
        public GameObject shakerPrefab;
        [Min(1)] public int shakerCount = 2;
        [Min(0.2f)] public float throwTime = 0.85f;
        [Min(0f)] public float throwHeight = 0.8f;
        [Min(0.1f)] public float shakerScale = 1.6f;
        public Vector3 leftHandPose = new Vector3(1.0f, 2.0f, -0.9f);
        public Vector3 rightHandPose = new Vector3(-1.0f, 2.0f, -0.9f);

        [Header("Hat")]
        public Transform hat;

        // set by the director
        [HideInInspector] public BonusManager manager;
        [HideInInspector] public Rect zone;
        [HideInInspector] public float lifetime = 35f;
        [HideInInspector] public Transform[] tourPoints;

        private WaiterServing serving;
        private Transform leftHand, rightHand;
        private Transform[] shakers;
        private float phase;
        private bool shot;
        private bool fleeing;

        private void Start()
        {
            serving = GetComponent<WaiterServing>();
            leftHand = transform.Find("left_hand");
            rightHand = transform.Find("right_hand");
            shakers = new Transform[shakerCount];
            for (int i = 0; i < shakerCount; i++)
            {
                var s = Instantiate(shakerPrefab, transform.position + Vector3.up * 2f, transform.rotation);
                s.transform.localScale *= shakerScale;
                foreach (var c in s.GetComponentsInChildren<Collider>()) Destroy(c);
                // a generous hitbox around the shaker
                var box = s.AddComponent<BoxCollider>();
                var meshBounds = s.GetComponent<MeshFilter>().sharedMesh.bounds;
                box.center = meshBounds.center; box.size = meshBounds.size * 1.7f;
                s.AddComponent<BarTarget>().Configure(BarTarget.TargetKind.Bonus);
                s.AddComponent<BonusShaker>().owner = this;
                shakers[i] = s.transform;
            }
            phase = Random.value;
            StartCoroutine(tourPoints != null && tourPoints.Length > 0 ? TourRoom() : Stroll());
        }

        // ------------------------------------------------------------------ walking around

        private IEnumerator TourRoom()
        {
            yield return null;
            float end = Time.time + lifetime;
            bool CanTour() => !shot && Time.time < end;

            yield return serving.EnterRoom(CanTour);
            foreach (var point in tourPoints)
            {
                if (!CanTour()) break;
                if (point != null) yield return serving.WalkTo(point.position, CanTour);
            }

            if (shot) yield break;
            yield return serving.ReturnToDoor();
            if (!shot) Destroy(gameObject);
        }

        private IEnumerator Stroll()
        {
            float end = Time.time + lifetime;
            while (Time.time < end && !shot)
            {
                Vector3 target = PickPoint();
                yield return serving.WalkTo(target, () => !shot && Time.time < end);
                if (shot) yield break;

                // stops and shows the act to the player
                var player = FindAnyObjectByType<BarPlayerController>();
                if (player != null)
                {
                    Vector3 toPlayer = player.transform.position - transform.position; toPlayer.y = 0f;
                    if (toPlayer.sqrMagnitude > 0.01f) yield return serving.FaceDirection(toPlayer.normalized, () => !shot);
                }
                yield return new WaitForSeconds(Random.Range(1.2f, 3f));
            }

            if (shot) yield break;
            yield return Leave();
        }

        // he tips his hat and disappears in a puff of confetti
        private IEnumerator Leave()
        {
            yield return serving.FaceDirection(Vector3.back, () => !shot);
            if (shot) yield break;
            if (manager != null) manager.Burst(transform.position + Vector3.up * 1.2f, new Color(0.9f, 0.9f, 1f), new Color(0.6f, 0.6f, 0.8f), 40, 2.5f, 0.8f, 0.07f);
            var start = transform.localScale;
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                transform.localScale = start * (1f - t / 0.3f);
                yield return null;
            }
            Destroy(gameObject);
        }

        private Vector3 PickPoint()
        {
            var tables = FindObjectsByType<CustomerTable>(FindObjectsInactive.Exclude);
            for (int attempt = 0; attempt < 40; attempt++)
            {
                var p = new Vector3(Random.Range(zone.xMin, zone.xMax), transform.position.y, Random.Range(zone.yMin, zone.yMax));
                bool free = true;
                foreach (var t in tables)
                    if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(t.Center.x, t.Center.z)) < t.Radius + 1.3f) { free = false; break; }
                if (free && serving.extraObstacles != null)
                    foreach (var r in serving.extraObstacles)
                    {
                        if (r == null) continue;
                        var b = r.bounds; b.Expand(new Vector3(2.2f, 10f, 2.2f));
                        if (b.Contains(new Vector3(p.x, b.center.y, p.z))) { free = false; break; }
                    }
                if (free && (p - transform.position).magnitude > 2.5f) return p;
            }
            return transform.position;
        }

        // ------------------------------------------------------------------ juggling

        private void LateUpdate()
        {
            if (shot || shakers == null || leftHand == null || rightHand == null) return;

            phase += Time.deltaTime / throwTime;
            float bob = Mathf.Sin(phase * Mathf.PI * 2f);
            leftHand.localPosition = leftHandPose + new Vector3(0f, 0.18f * bob, 0f);
            rightHand.localPosition = rightHandPose + new Vector3(0f, -0.18f * bob, 0f);

            for (int i = 0; i < shakers.Length; i++)
            {
                if (shakers[i] == null) continue;
                float cycle = phase + i * 0.5f;
                int leg = Mathf.FloorToInt(cycle) & 1;
                float p = cycle - Mathf.Floor(cycle);
                Vector3 from = HandPoint(leg == 0 ? rightHand : leftHand);
                Vector3 to = HandPoint(leg == 0 ? leftHand : rightHand);
                float height = throwHeight * (i == 0 ? 1f : 0.7f);
                shakers[i].position = Vector3.Lerp(from, to, p) + Vector3.up * (height * 4f * p * (1f - p));
                shakers[i].rotation = Quaternion.Euler(0f, transform.eulerAngles.y, (leg == 0 ? -1f : 1f) * (p * 360f + i * 90f));
            }
        }

        private static Vector3 HandPoint(Transform hand) => hand.position + Vector3.up * 0.08f;

        // ------------------------------------------------------------------ shot

        /// <summary>A shaker was hit: the bonus drops.</summary>
        public void ShakerHit()
        {
            if (shot) return;
            shot = true;
            StopAllCoroutines();
            if (manager != null) manager.Award(transform.position);
            StartCoroutine(Vanish());
        }

        /// <summary>The waiter himself was hit (the shot missed the shakers): he runs away and disappears.</summary>
        public void OnShot()
        {
            if (shot || fleeing) return;
            fleeing = true;
            StopAllCoroutines();
            StartCoroutine(Flee());
        }

        private IEnumerator Flee()
        {
            if (manager != null) manager.Say("He is running!", new Color(1f, 0.5f, 0.4f));
            var player = FindAnyObjectByType<BarPlayerController>();
            Vector3 away = player != null ? transform.position - player.transform.position : -transform.forward;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right;

            // runs for a moment, then vanishes
            float previousSpeed = serving.walkSpeed;
            serving.walkSpeed = 4.2f;
            float end = Time.time + 2.2f;
            Vector3 target = new Vector3(
                Mathf.Clamp(transform.position.x + away.x * 8f, zone.xMin - 2f, zone.xMax + 2f), transform.position.y,
                Mathf.Clamp(transform.position.z + away.z * 8f, zone.yMin - 2f, zone.yMax + 2f));
            yield return serving.WalkTo(target, () => !shot && Time.time < end);
            serving.walkSpeed = previousSpeed;
            if (!shot) yield return Leave();
        }

        private IEnumerator Vanish()
        {
            Vector3 top = transform.position + Vector3.up * 1.5f;
            if (manager != null) manager.Burst(top, new Color(1f, 0.9f, 0.4f), new Color(1f, 0.3f, 0.5f), 70, 4.5f, 1f, 0.09f);

            // the hat and the shakers fall down
            var pieces = new System.Collections.Generic.List<Transform>();
            var velocities = new System.Collections.Generic.List<Vector3>();
            var spins = new System.Collections.Generic.List<Vector3>();
            if (hat != null) { hat.SetParent(null, true); pieces.Add(hat); }
            foreach (var s in shakers) if (s != null) pieces.Add(s);
            for (int i = 0; i < pieces.Count; i++)
            {
                velocities.Add(new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(3.5f, 5f), Random.Range(-1.5f, 1.5f)));
                spins.Add(Random.insideUnitSphere * 600f);
            }

            var start = transform.localScale;
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                if (transform != null)
                {
                    float k = Mathf.Clamp01(1f - t / 0.3f);
                    transform.localScale = start * k;
                }
                for (int i = 0; i < pieces.Count; i++)
                {
                    if (pieces[i] == null) continue;
                    velocities[i] += Physics.gravity * Time.deltaTime;
                    Vector3 p = pieces[i].position + velocities[i] * Time.deltaTime;
                    if (p.y < 0.05f) { p.y = 0.05f; velocities[i] = Vector3.zero; spins[i] = Vector3.zero; }
                    pieces[i].position = p;
                    pieces[i].Rotate(spins[i] * Time.deltaTime);
                }
                yield return null;
            }
            foreach (var piece in pieces) if (piece != null) Destroy(piece.gameObject);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (shakers == null) return;
            foreach (var s in shakers) if (s != null) Destroy(s.gameObject);
        }
    }
}
