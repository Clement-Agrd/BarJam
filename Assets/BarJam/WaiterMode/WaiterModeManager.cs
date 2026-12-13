using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using BarJam.Characters;

namespace BarJam
{
    /// <summary>
    /// Switches between the normal game (the player shoots) and the waiter mode
    /// (the player serves the drinks while a gunman tries to break the bottles).
    /// </summary>
    public sealed class WaiterModeManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private BarPlayerController player;
        [SerializeField] private BarWeapons weapons;
        [SerializeField] private BarRunState run;
        [SerializeField] private BonusManager effects;
        [SerializeField] private WaiterPlayer waiterPlayer;
        [SerializeField] private BonusDirector bonusDirector;
        [SerializeField] private GameObject saboteurPrefab;
        [SerializeField] private GameObject buttonPrefab;

        [Header("Layout")]
        [SerializeField] private Vector3 refillPoint = new Vector3(-9.5f, 0f, -9.7f);
        [SerializeField] private Vector3 exitButtonPosition = new Vector3(-11.4f, 0.95f, -9.7f);
        [SerializeField] private Vector3 saboteurStart = new Vector3(-2.5f, 0f, -3.5f);
        [SerializeField] private Rect zone = new Rect(-18f, -16f, 17f, 15f);
        [SerializeField, Min(0f)] private float startGauge = 70f;
        [Tooltip("The player appears this high above the floor and drops onto it.")]
        [SerializeField, Min(0f)] private float spawnHeight = 0.5f;

        [Header("Gunmen")]
        [SerializeField, Min(1)] private int startingGunmen = 4;
        [SerializeField, Min(1)] private int maxGunmen = 9;
        [SerializeField, Min(5f)] private float newGunmanEvery = 14f;

        private readonly List<GameObject> hiddenWaiters = new List<GameObject>();
        private Vector3 savedPosition;
        private float savedYaw;
        private float savedGauge;
        private readonly List<GameObject> gunmen = new List<GameObject>();
        private float nextGunman;
        private float modeStart;
        private EventDirector eventDirector;
        private GameObject walls;
        private GameObject exitButton;

        public bool WaiterModeActive { get; private set; }

        public void Toggle()
        {
            if (WaiterModeActive) Leave(); else Enter();
        }

        public void Enter()
        {
            if (WaiterModeActive || run.IsGameOver) return;
            WaiterModeActive = true;
            savedPosition = player.transform.position;
            savedYaw = player.transform.eulerAngles.y;
            savedGauge = run.Gauge;

            // the normal waiters and the bonus waiter step aside
            if (bonusDirector != null) bonusDirector.enabled = false;
            eventDirector = FindAnyObjectByType<EventDirector>();
            if (eventDirector != null) eventDirector.paused = true;
            foreach (var bonus in FindObjectsByType<BonusWaiter>(FindObjectsInactive.Exclude)) Destroy(bonus.gameObject);
            hiddenWaiters.Clear();
            foreach (var w in FindObjectsByType<WaiterServing>(FindObjectsInactive.Exclude))
            {
                w.AbortService();
                w.gameObject.SetActive(false);
                hiddenWaiters.Add(w.gameObject);
            }

            run.WaiterMode = true;
            BuildWalls();
            run.SetGauge(startGauge);
            run.ResetStreak();

            Teleport(new Vector3(refillPoint.x + 1.2f, spawnHeight, refillPoint.z), 180f);
            waiterPlayer.Begin(refillPoint);
            SpawnExitButton();
            modeStart = Time.time;
            nextGunman = Time.time + newGunmanEvery;
            for (int i = 0; i < startingGunmen; i++) SpawnSaboteur();
            effects.Say("Your turn to serve!", new Color(1f, 0.8f, 0.3f));
        }

        public void Leave()
        {
            if (!WaiterModeActive) return;
            WaiterModeActive = false;

            waiterPlayer.End();
            if (walls != null) Destroy(walls);
            run.WaiterMode = false;
            run.SetGauge(Mathf.Max(savedGauge, 30f));
            foreach (var g in gunmen) if (g != null) Destroy(g);
            gunmen.Clear();
            if (exitButton != null) Destroy(exitButton);
            foreach (var go in hiddenWaiters)
                if (go != null) go.SetActive(true);
            hiddenWaiters.Clear();
            if (bonusDirector != null) bonusDirector.enabled = true;
            if (eventDirector != null) eventDirector.paused = false;
            Teleport(savedPosition, savedYaw);
        }

        private void Update()
        {
            if (!WaiterModeActive) return;
            if (run.IsGameOver) return;

            // safety net: if the player ever ends up below the floor, bring him back to the service point
            if (player.transform.position.y < -1f) Teleport(new Vector3(refillPoint.x + 1.2f, spawnHeight, refillPoint.z), 180f);
            gunmen.RemoveAll(g => g == null);
            if (Time.time >= nextGunman && gunmen.Count < maxGunmen)
            {
                nextGunman = Time.time + newGunmanEvery;
                SpawnSaboteur();
            }

            // pressing the exit button: look at it, close enough, fire
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && exitButton != null && Cursor.lockState == CursorLockMode.Locked)
            {
                var cam = weapons.View.transform;
                if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
                    && hit.collider.GetComponentInParent<WaiterModeButton>() != null)
                    Leave();
            }
        }

        // ------------------------------------------------------------------ keeping the player on the floor

        private void BuildWalls()
        {
            walls = new GameObject("WaiterModeWalls");
            const float half = 18.4f;              // the floor plane is about 18.7 m from the centre
            const float thickness = 1f, height = 8f;
            AddWall(new Vector3(0f, height / 2f, half + thickness / 2f), new Vector3(half * 2f + 2f, height, thickness));
            AddWall(new Vector3(0f, height / 2f, -half - thickness / 2f), new Vector3(half * 2f + 2f, height, thickness));
            AddWall(new Vector3(half + thickness / 2f, height / 2f, 0f), new Vector3(thickness, height, half * 2f + 2f));
            AddWall(new Vector3(-half - thickness / 2f, height / 2f, 0f), new Vector3(thickness, height, half * 2f + 2f));
        }

        private void AddWall(Vector3 centre, Vector3 size)
        {
            var box = walls.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
        }

        private void Teleport(Vector3 position, float yaw)
        {
            var motor = player.GetComponent<CharacterController>();
            motor.enabled = false;
            player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            motor.enabled = true;
            player.StopFalling();
            Physics.SyncTransforms();
        }

        private void SpawnExitButton()
        {
            exitButton = Instantiate(buttonPrefab, exitButtonPosition, Quaternion.identity);
            exitButton.transform.localScale = Vector3.one * 5f;
            SetupButton(exitButton);
        }

        public void SetupButton(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            var box = go.AddComponent<BoxCollider>();
            var filter = go.GetComponentInChildren<MeshFilter>();
            box.center = new Vector3(0f, 0.02f, 0f);
            box.size = new Vector3(0.18f, 0.1f, 0.18f);
            go.AddComponent<BarTarget>().Configure(BarTarget.TargetKind.Bonus);
            var button = go.AddComponent<WaiterModeButton>();
            button.manager = this;
        }

        private void SpawnSaboteur()
        {
            Vector2 offset = Random.insideUnitCircle * 1.8f;
            var gunmanObject = Instantiate(saboteurPrefab, saboteurStart + new Vector3(offset.x, 0f, offset.y), Quaternion.identity);
            gunmen.Add(gunmanObject);
            var bonus = gunmanObject.GetComponent<BonusWaiter>();
            if (bonus != null) DestroyImmediate(bonus);
            var target = gunmanObject.GetComponent<BarTarget>();
            if (target != null) DestroyImmediate(target);

            var serving = gunmanObject.GetComponent<WaiterServing>();
            serving.holdServing = true;
            var template = hiddenWaiters.Count > 0 ? hiddenWaiters[0].GetComponent<WaiterServing>() : null;
            if (template != null)
            {
                gunmanObject.transform.localScale = template.transform.localScale;
                serving.extraObstacles = template.extraObstacles;
                serving.obstacleMargin = template.obstacleMargin;
                serving.drinkPrefabs = template.drinkPrefabs;
            }
            Disguise(gunmanObject);

            var gunman = gunmanObject.AddComponent<Saboteur>();
            gunman.run = run;
            gunman.player = weapons;
            gunman.effects = effects;
            gunman.waiter = waiterPlayer;
            gunman.zone = zone;
            gunman.rampStart = modeStart;
        }

        // the gunmen are not waiters: no hat, and a red outfit
        private static void Disguise(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name.ToLowerInvariant();
                if (n.Contains("chapeau") || n.Contains("hat")) { r.gameObject.SetActive(false); continue; }
                var materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || !materials[i].HasProperty("_BaseColor")) continue;
                    var block = new MaterialPropertyBlock();
                    r.GetPropertyBlock(block, i);
                    Color c = materials[i].GetColor("_BaseColor");
                    block.SetColor("_BaseColor", Color.Lerp(c, new Color(0.75f, 0.08f, 0.08f), 0.7f));
                    r.SetPropertyBlock(block, i);
                }
            }
        }

        private void OnDisable()
        {
            if (WaiterModeActive && player != null && gameObject.scene.isLoaded) Leave();
        }
    }
}
