using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using BarJam.Characters;

namespace BarJam
{
    /// <summary>
    /// Waiter mode, player side: a tray in front of the camera, drinks to refill at the service point
    /// and to put on the tables with the fire button.
    /// </summary>
    public sealed class WaiterPlayer : MonoBehaviour
    {
        [SerializeField] private BarWeapons weapons;
        [SerializeField] private BarRunState run;
        [SerializeField] private GameObject trayPrefab;
        [SerializeField] private Material markerMaterial;
        [Tooltip("The drinks the player can carry (alcohol only).")]
        public GameObject[] drinkPrefabs;
        [SerializeField] private GameObject barrelPrefab;
        [SerializeField] private GameObject boardPrefab;
        [SerializeField, Min(1)] private int capacity = 6;
        [SerializeField, Min(5f)] private float barrelSeconds = 25f;
        [SerializeField, Min(0.5f)] private float reach = 4.2f;
        [SerializeField, Min(0.5f)] private float refillRadius = 2.6f;
        [SerializeField, Min(0.05f)] private float refillInterval = 0.3f;

        private Transform holder;
        private Vector3 holderRest;
        private readonly List<GameObject> carried = new List<GameObject>();      // prefabs
        private readonly List<GameObject> visuals = new List<GameObject>();
        private GameObject marker;
        private float nextRefill;
        private float nextPlace;

        private enum Held { None, Barrel, Board }
        private Held holding;
        private GameObject heldVisual;
        private Transform barrelProp, boardProp;
        private float nextPickup;

        public bool Active { get; private set; }
        public int Carried => carried.Count;
        public int Capacity => capacity;

        /// <summary>Where the gunmen aim: the middle of the tray.</summary>
        public Vector3 TrayPoint => holder != null ? holder.position + Vector3.up * 0.1f : weapons.transform.position + Vector3.up * 1.2f;

        [Header("Shoving")]
        [SerializeField, Min(0.5f)] private float shoveReach = 2f;
        [SerializeField, Min(0.1f)] private float shoveCooldown = 0.9f;
        [SerializeField, Min(0f)] private float stunSeconds = 2.2f;
        [SerializeField, Min(0f)] private float trayHitPenalty = 3f;
        private float nextShove;
        private float bumpTime = -1f;

        // slots on the tray (local to the holder)
        private static readonly Vector3[] Slots =
        {
            new Vector3(-0.12f, 0.02f, -0.12f), new Vector3(0f, 0.02f, -0.12f), new Vector3(0.12f, 0.02f, -0.12f),
            new Vector3(-0.12f, 0.02f, 0.1f),   new Vector3(0f, 0.02f, 0.1f),   new Vector3(0.12f, 0.02f, 0.1f),
        };

        public void Begin(Vector3 refillPosition)
        {
            Active = true;
            weapons.Locked = true;
            weapons.FireOverride = OnFire;
            var armes = weapons.ViewModelRoot;
            if (armes != null) armes.SetActive(false);

            holder = new GameObject("WaiterTray").transform;
            holder.SetParent(weapons.View.transform, false);
            holder.localPosition = new Vector3(0.22f, -0.5f, 0.82f);
            holder.localRotation = Quaternion.Euler(18f, 0f, 0f);
            holderRest = holder.localPosition;
            var tray = Instantiate(trayPrefab, holder);
            tray.transform.localPosition = Vector3.zero;
            tray.transform.localRotation = Quaternion.identity;
            foreach (var c in tray.GetComponentsInChildren<Collider>()) Destroy(c);

            carried.Clear(); visuals.Clear();
            for (int i = 0; i < 3; i++) Load();
            BuildMarker(refillPosition);
            BuildProps(refillPosition);
            var barrelEvent = FindAnyObjectByType<BarrelEvent>();
            if (barrelEvent != null) barrelEvent.drank += OnSomeoneDrank;
            var contest = FindAnyObjectByType<ShotContest>();
            if (contest != null) contest.shotDrunk += OnSomeoneDrank;
            UpdateName();
        }

        public void End()
        {
            var barrelEvent = FindAnyObjectByType<BarrelEvent>();
            if (barrelEvent != null) barrelEvent.drank -= OnSomeoneDrank;
            var contest = FindAnyObjectByType<ShotContest>();
            if (contest != null) contest.shotDrunk -= OnSomeoneDrank;
            Active = false;
            weapons.Locked = false;
            weapons.FireOverride = null;
            weapons.NameOverride = null;
            var armes = weapons.ViewModelRoot;
            if (armes != null) armes.SetActive(true);
            if (holder != null) Destroy(holder.gameObject);
            if (heldVisual != null) Destroy(heldVisual);
            holding = Held.None;
            if (marker != null) Destroy(marker);
            carried.Clear(); visuals.Clear();
        }

        private void UpdateName() =>
            weapons.NameOverride = holding == Held.None ? $"Tray  {carried.Count}/{capacity}" : (holding == Held.Barrel ? "Barrel: click to place" : "Shot board: click to place");

        // ------------------------------------------------------------------ refill

        private void Update()
        {
            if (!Active) return;
            HandleShove();
            CheckPickup();
            AnimateBump();
            if (marker != null)
            {
                marker.transform.GetChild(1).Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
                Vector3 flat = weapons.transform.position - marker.transform.position; flat.y = 0f;
                if (flat.magnitude < refillRadius && carried.Count < capacity && Time.time >= nextRefill)
                {
                    nextRefill = Time.time + refillInterval;
                    Load();
                    UpdateName();
                }
            }
        }

        private void Load()
        {
            if (carried.Count >= capacity || drinkPrefabs == null || drinkPrefabs.Length == 0) return;
            var prefab = drinkPrefabs[Random.Range(0, drinkPrefabs.Length)];
            carried.Add(prefab);

            var visual = Instantiate(prefab, holder);
            foreach (var c in visual.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var t in visual.GetComponentsInChildren<BarTarget>()) Destroy(t);
            foreach (var s in visual.GetComponentsInChildren<BarJam.FX.BottleShatter>()) Destroy(s);
            visual.transform.localRotation = Quaternion.identity;
            var bounds = Bounds(visual);
            visual.transform.position += holder.TransformPoint(Slots[visuals.Count]) - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            visuals.Add(visual);
            StartCoroutine(Pop(visual.transform));
        }

        // ------------------------------------------------------------------ placing a drink

        private void OnFire(bool pressed, bool held)
        {
            if (!pressed || !Active || run.IsGameOver || Time.time < nextPlace) return;
            if (holding != Held.None) { PlaceSupply(); return; }
            if (carried.Count == 0) return;

            if (!TryFindSpot(out CustomerTable table, out Vector3 spot)) return;
            nextPlace = Time.time + 0.2f;

            int last = carried.Count - 1;
            var prefab = carried[last];
            carried.RemoveAt(last);
            Destroy(visuals[last]); visuals.RemoveAt(last);

            var drink = Instantiate(prefab);
            var b = Bounds(drink);
            drink.transform.position += new Vector3(spot.x - b.center.x, spot.y - b.min.y, spot.z - b.center.z);
            table.AddDrink(drink);
            StartCoroutine(Pop(drink.transform));
            run.ResolveShot(1, 0, 0);
            UpdateName();
        }

        private bool TryFindSpot(out CustomerTable found, out Vector3 spot, System.Func<CustomerTable, bool> filter = null, bool ignoreDrinks = false)
        {
            found = null; spot = default;
            var cam = weapons.View.transform;
            Vector3 dir = cam.forward;
            if (dir.y > -0.02f) return false;

            float bestT = float.MaxValue;
            foreach (var table in FindObjectsByType<CustomerTable>(FindObjectsInactive.Exclude))
            {
                float t = (table.TopY - cam.position.y) / dir.y;
                if (t <= 0f || t > reach) continue;
                Vector3 p = cam.position + dir * t;
                Vector3 offset = p - table.Center; offset.y = 0f;
                if (offset.magnitude > table.Radius - 0.12f) continue;
                if (t >= bestT || (filter != null && !filter(table))) continue;

                bool free = true;
                foreach (var d in ignoreDrinks ? new List<GameObject>() : table.drinks)
                {
                    if (d == null) continue;
                    Vector3 a = d.transform.position - p; a.y = 0f;
                    if (a.magnitude < 0.22f) { free = false; break; }
                }
                if (!free) continue;
                bestT = t; found = table; spot = new Vector3(p.x, table.TopY, p.z);
            }
            return found != null;
        }


        // ------------------------------------------------------------------ barrels and boards of shots

        private void BuildProps(Vector3 origin)
        {
            if (barrelPrefab != null)
            {
                var barrel = Instantiate(barrelPrefab, marker.transform);
                Strip(barrel);
                barrel.transform.position = origin + new Vector3(3.6f, 0f, 1f);
                barrel.transform.position += Vector3.up * (-Bounds(barrel).min.y);
                barrelProp = barrel.transform;
            }
            if (boardPrefab != null)
            {
                var pedestal = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pedestal.transform.SetParent(marker.transform, false);
                pedestal.transform.position = origin + new Vector3(3.6f, 0.45f, -1.2f);
                pedestal.transform.localScale = new Vector3(0.9f, 0.9f, 0.45f);
                Destroy(pedestal.GetComponent<Collider>());
                Colorize(pedestal, new Color(0.35f, 0.2f, 0.1f, 1f));

                var board = Instantiate(boardPrefab, marker.transform);
                Strip(board);
                board.transform.position = pedestal.transform.position + Vector3.up * 0.45f;
                board.transform.position += Vector3.up * (0.9f - Bounds(board).min.y);
                boardProp = board.transform;
            }
        }

        private static void Strip(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var t in go.GetComponentsInChildren<BarTarget>()) Destroy(t);
            foreach (var s in go.GetComponentsInChildren<BarJam.FX.BottleShatter>()) Destroy(s);
        }

        private void CheckPickup()
        {
            if (holding != Held.None || Time.time < nextPickup) return;
            Vector3 me = weapons.transform.position;
            if (Near(barrelProp, me)) Take(Held.Barrel);
            else if (Near(boardProp, me)) Take(Held.Board);
        }

        private static bool Near(Transform prop, Vector3 me)
        {
            if (prop == null) return false;
            Vector3 d = prop.position - me; d.y = 0f;
            return d.magnitude < 1.7f;
        }

        private void Take(Held what)
        {
            holding = what;
            if (holder != null) holder.gameObject.SetActive(false);           // both hands carry the item
            var prefab = what == Held.Barrel ? barrelPrefab : boardPrefab;
            heldVisual = Instantiate(prefab, weapons.View.transform);
            Strip(heldVisual);
            heldVisual.transform.localRotation = Quaternion.Euler(what == Held.Barrel ? 0f : 12f, what == Held.Barrel ? 20f : 0f, 0f);
            heldVisual.transform.localPosition = what == Held.Barrel ? new Vector3(0f, -0.5f, 1.1f) : new Vector3(0f, -0.5f, 0.95f);
            heldVisual.transform.localScale *= what == Held.Barrel ? 0.75f : 1f;
            StartCoroutine(Pop(heldVisual.transform));
            UpdateName();
            var announcer = FindAnyObjectByType<BonusManager>();
            if (announcer != null) announcer.Say(what == Held.Barrel ? "A barrel!" : "A shot board!", new Color(1f, 0.8f, 0.3f));
        }

        private void PlaceSupply()
        {
            var navigator = FindObjectsByType<WaiterServing>(FindObjectsInactive.Exclude).FirstOrDefault();
            var barrelEvent = FindAnyObjectByType<BarrelEvent>();
            var contest = FindAnyObjectByType<ShotContest>();
            if (navigator == null) return;

            bool barrel = holding == Held.Barrel;
            System.Func<CustomerTable, bool> canRun = t => barrel ? (barrelEvent != null && barrelEvent.CanRunAt(t)) : (contest != null && contest.CanRunAt(t));
            if (!TryFindSpot(out CustomerTable table, out Vector3 spot, canRun, true)) return;
            nextPlace = Time.time + 0.3f;

            // the normal game's own events: the vikings gather around the barrel / the board
            if (barrel) StartCoroutine(barrelEvent.RunDelivered(table, navigator, barrelSeconds));
            else StartCoroutine(contest.RunDelivered(table, navigator));

            if (heldVisual != null) Destroy(heldVisual);
            holding = Held.None;
            if (holder != null) holder.gameObject.SetActive(true);
            nextPickup = Time.time + 4f;
            UpdateName();
        }

        private void OnSomeoneDrank()
        {
            if (!Active || run.IsGameOver) return;
            run.ResolveShot(1, 0, 0);
        }

        // ------------------------------------------------------------------ shoving and being shot

        private void HandleShove()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null || !mouse.rightButton.wasPressedThisFrame || Cursor.lockState != CursorLockMode.Locked) return;
            if (Time.time < nextShove || run.IsGameOver) return;
            nextShove = Time.time + shoveCooldown;
            bumpTime = 0f;

            Vector3 forward = weapons.View.transform.forward; forward.y = 0f; forward.Normalize();
            foreach (var gunman in FindObjectsByType<Saboteur>(FindObjectsInactive.Exclude))
            {
                Vector3 to = gunman.transform.position - weapons.transform.position; to.y = 0f;
                if (to.magnitude > shoveReach || Vector3.Dot(to.normalized, forward) < 0.35f) continue;
                var push = gunman.GetComponent<CharacterPush>();
                if (push != null) push.Knock(to.normalized);
                gunman.Stun(stunSeconds);
            }
        }

        // the tray jerks forward when shoving
        private void AnimateBump()
        {
            if (bumpTime < 0f || holder == null) return;
            bumpTime += Time.deltaTime;
            float f = Mathf.Sin(Mathf.PI * Mathf.Clamp01(bumpTime / 0.25f));
            holder.localPosition = holderRest + new Vector3(0f, 0.05f * f, 0.3f * f);
            if (bumpTime >= 0.25f) { bumpTime = -1f; holder.localPosition = holderRest; }
        }

        /// <summary>A gunman hit the tray: one of the drinks breaks.</summary>
        public void TrayHit()
        {
            if (!Active || carried.Count == 0) return;
            int last = carried.Count - 1;
            var broken = visuals[last];
            if (broken != null)
            {
                var fx = FindAnyObjectByType<BonusManager>();
                if (fx != null) fx.Burst(broken.transform.position, new Color(0.9f, 0.9f, 1f), new Color(1f, 0.8f, 0.4f), 26, 3.5f, 0.6f, 0.05f);
                Destroy(broken);
            }
            carried.RemoveAt(last); visuals.RemoveAt(last);
            run.Hurt(trayHitPenalty);
            UpdateName();
            var announcer = FindAnyObjectByType<BonusManager>();
            if (announcer != null) announcer.Say("Tray hit!", new Color(1f, 0.4f, 0.3f));
        }
        // ------------------------------------------------------------------ helpers

        private void BuildMarker(Vector3 position)
        {
            marker = new GameObject("RefillPoint");
            marker.transform.position = position;

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.transform.SetParent(marker.transform, false);
            ring.transform.localScale = new Vector3(refillRadius * 2f, 0.02f, refillRadius * 2f);
            Destroy(ring.GetComponent<Collider>());
            Colorize(ring, new Color(1f, 0.65f, 0.15f, 1f));

            var spin = new GameObject("Spin").transform;
            spin.SetParent(marker.transform, false);
            spin.localPosition = Vector3.up * 1.2f;
            var tray = Instantiate(trayPrefab, spin);
            tray.transform.localPosition = Vector3.zero;
            foreach (var c in tray.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var prefab in drinkPrefabs.Take(3))
            {
                var d = Instantiate(prefab, spin);
                foreach (var c in d.GetComponentsInChildren<Collider>()) Destroy(c);
                foreach (var t in d.GetComponentsInChildren<BarTarget>()) Destroy(t);
                foreach (var s in d.GetComponentsInChildren<BarJam.FX.BottleShatter>()) Destroy(s);
                d.transform.localPosition = new Vector3((spin.childCount - 2) * 0.14f - 0.1f, 0.02f, 0f);
            }

            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(marker.transform, false);
            light.transform.localPosition = Vector3.up * 1.5f;
            light.type = LightType.Point; light.color = new Color(1f, 0.7f, 0.3f); light.range = 6f; light.intensity = 3f;
            light.shadows = LightShadows.None;
        }

        private void Colorize(GameObject g, Color color)
        {
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = new Material(markerMaterial);
            r.sharedMaterial.SetColor("_BaseColor", color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        private static IEnumerator Pop(Transform t)
        {
            if (t == null) yield break;
            Vector3 full = t.localScale;
            for (float k = 0f; k < 0.2f; k += Time.deltaTime)
            {
                if (t == null) yield break;
                t.localScale = full * Mathf.SmoothStep(0f, 1f, k / 0.2f);
                yield return null;
            }
            if (t != null) t.localScale = full;
        }
    }
}
