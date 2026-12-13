using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BarJam
{
    /// <summary>Gives a random bonus when the bonus waiter is shot: bomb, slow motion, double score or minigun.</summary>
    public sealed class BonusManager : MonoBehaviour
    {
        public enum Kind { Bomb, SlowMotion, ScoreBoost, Minigun }

        [SerializeField] private BarRunState run;
        [SerializeField] private BarWeapons weapons;
        [SerializeField] private BonusHud hud;
        [SerializeField] private GameObject minigunPrefab;
        [SerializeField] private GameObject hourglassPrefab;
        [SerializeField] private GameObject grenadePrefab;
        [SerializeField] private GameObject scoreModelPrefab;
        [Tooltip("Particles/Unlit material used for the bursts.")]
        [SerializeField] private Material fxMaterial;
        public Material FxMaterial => fxMaterial;

        [Header("Bomb")]
        [SerializeField, Min(1f)] private float bombWaveSpeed = 26f;
        [Header("Slow motion")]
        [SerializeField, Range(0.05f, 1f)] private float slowScale = 0.35f;
        [SerializeField, Min(1f)] private float slowSeconds = 9f;
        [Header("Score")]
        [SerializeField, Min(1f)] private float scoreFactor = 2f;
        [SerializeField, Min(1f)] private float scoreSeconds = 15f;
        [Header("Minigun")]
        [SerializeField, Min(1f)] private float minigunSeconds = 18f;
        [SerializeField, Min(1f)] private float pickupLifetime = 25f;

        private Kind? last;
        private Coroutine slowRoutine;
        private float slowEnd;
        private GameObject hourglass;
        private readonly List<string> lines = new List<string>();

        /// <summary>The bonus waiter was shot: a random bonus drops where he stood.</summary>
        /// <summary>Shows a short message in the middle of the screen.</summary>
        public void Say(string text, Color color) => hud.Announce(text, color);

        public void Award(Vector3 origin)
        {
            var options = System.Enum.GetValues(typeof(Kind)).Cast<Kind>().Where(k => k != last).ToList();
            Kind kind = options[Random.Range(0, options.Count)];
            last = kind;
            hud.Announce("A bonus!", new Color(1f, 0.9f, 0.4f));
            Drop(kind, origin);
        }

        /// <summary>Puts a bonus floating above the floor at the given position.</summary>
        public void Drop(Kind kind, Vector3 position)
        {
            position.y = 0f;
            GameObject item = null;
            bool faceCamera = false;
            Color light = Color.white;
            switch (kind)
            {
                case Kind.Bomb: item = Instantiate(grenadePrefab); item.transform.localScale *= 1.6f; light = new Color(1f, 0.45f, 0.1f); break;
                case Kind.SlowMotion:
                    item = Instantiate(hourglassPrefab); item.transform.localScale = Vector3.one * 0.9f;
                    light = new Color(0.4f, 0.8f, 1f); break;
                case Kind.ScoreBoost: item = Instantiate(scoreModelPrefab); item.transform.localScale *= 1.6f; light = new Color(1f, 0.85f, 0.2f); break;
                case Kind.Minigun: item = Instantiate(minigunPrefab); light = new Color(1f, 0.35f, 0.25f); break;
            }
            RemoveVisualColliders(item);
            item.transform.position = position;

            var glow = item.GetComponentInChildren<Light>();
            if (glow == null)
            {
                glow = new GameObject("Glow").AddComponent<Light>();
                glow.transform.SetParent(item.transform, false);
                glow.transform.localPosition = Vector3.up * 0.3f;
                glow.type = LightType.Point; glow.range = 5f; glow.shadows = LightShadows.None;
            }
            glow.color = light;
            item.AddComponent<EmissiveCycle>().SetLight(glow);

            item.AddComponent<BonusPickup>().Init(this, weapons, kind, pickupLifetime, faceCamera);
            Burst(position + Vector3.up * 0.9f, light, Color.white, 40, 3f, 0.8f, 0.1f);
        }

        /// <summary>Drops a bonus a few metres in front of the player (debug).</summary>
        public void DropAhead(Kind kind)
        {
            Vector3 forward = weapons.View.transform.forward; forward.y = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, forward.normalized);
            Drop(kind, weapons.transform.position + forward.normalized * 4f + side * ((int)kind - 1.5f) * 2f);
        }

        public void Collect(Kind kind, Vector3 position)
        {
            Burst(position + Vector3.up * 0.9f, new Color(1f, 0.9f, 0.5f), Color.white, 40, 5f, 0.6f, 0.1f);
            switch (kind)
            {
                case Kind.Bomb: hud.Announce("Boom!", new Color(1f, 0.45f, 0.1f)); StartCoroutine(Bomb(position)); break;
                case Kind.SlowMotion: hud.Announce("Easy now...", new Color(0.4f, 0.8f, 1f)); StartSlowMotion(); break;
                case Kind.ScoreBoost:
                    hud.Announce("Points x" + scoreFactor.ToString("0") + "!", new Color(1f, 0.85f, 0.2f));
                    run.StartScoreBoost(scoreSeconds, scoreFactor);
                    break;
                case Kind.Minigun: hud.Announce("The minigun!", new Color(1f, 0.3f, 0.25f)); weapons.GrantMinigun(minigunSeconds); break;
            }
        }

        // ------------------------------------------------------------------ bomb

        private IEnumerator Bomb(Vector3 origin)
        {
            Burst(origin + Vector3.up, new Color(1f, 0.8f, 0.3f), new Color(1f, 0.25f, 0.05f), 260, bombWaveSpeed, 0.7f, 0.35f);
            var flash = new GameObject("BombFlash").AddComponent<Light>();
            flash.transform.position = origin + Vector3.up * 1.5f;
            flash.type = LightType.Point; flash.color = new Color(1f, 0.7f, 0.3f); flash.range = 30f; flash.intensity = 12f;
            Destroy(flash.gameObject, 0.5f);

            var targets = FindObjectsByType<BarTarget>(FindObjectsInactive.Exclude)
                .Where(t => t.Kind == BarTarget.TargetKind.Alcohol && t.isActiveAndEnabled)
                .OrderBy(t => Flat(t.transform.position - origin).sqrMagnitude)
                .ToList();

            float radius = 0f;
            int index = 0, broken = 0;
            while (index < targets.Count)
            {
                radius += bombWaveSpeed * Time.deltaTime;
                while (index < targets.Count && (targets[index] == null || Flat(targets[index].transform.position - origin).magnitude <= radius))
                {
                    var target = targets[index++];
                    if (target == null || !target.isActiveAndEnabled) continue;
                    var shatter = target.GetComponent<BarJam.FX.BottleShatter>();
                    if (shatter != null && shatter.IsBroken) continue;
                    Burst(target.transform.position, new Color(1f, 0.9f, 0.5f), new Color(1f, 0.4f, 0.1f), 14, 4f, 0.5f, 0.12f);
                    target.Hit();
                    broken++;
                }
                yield return null;
            }
            if (broken > 0) run.ResolveShot(broken, 0, 0);
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ------------------------------------------------------------------ slow motion

        private void StartSlowMotion()
        {
            slowEnd = Time.unscaledTime + slowSeconds;
            if (slowRoutine == null) slowRoutine = StartCoroutine(SlowMotion());
        }

        private IEnumerator SlowMotion()
        {
            if (hourglassPrefab != null && weapons != null)
            {
                hourglass = Instantiate(hourglassPrefab, weapons.View.transform);
                RemoveVisualColliders(hourglass);
                hourglass.AddComponent<EmissiveCycle>();
                hourglass.transform.localPosition = new Vector3(0.45f, 0.3f, 1.1f);
                hourglass.transform.localScale = Vector3.one * 0.16f;
            }

            const float easeIn = 0.25f;
            const float easeOut = 0.4f;
            float start = Time.unscaledTime;
            while (true)
            {
                float now = Time.unscaledTime;
                if (Time.timeScale <= 0f)
                {
                    start += Time.unscaledDeltaTime;
                    slowEnd += Time.unscaledDeltaTime;
                }
                else if (now < start + easeIn)
                    SetTimeScale(Mathf.Lerp(1f, slowScale, (now - start) / easeIn));
                else if (now < slowEnd)
                {
                    SetTimeScale(slowScale);
                    if (hourglass != null) hourglass.transform.Rotate(0f, 120f * Time.unscaledDeltaTime, 0f, Space.Self);
                }
                else if (now < slowEnd + easeOut)
                    SetTimeScale(Mathf.Lerp(slowScale, 1f, (now - slowEnd) / easeOut));
                else
                    break;

                yield return null;
            }
            SetTimeScale(1f);
            if (hourglass != null) Destroy(hourglass);
            slowRoutine = null;
        }

        private static void SetTimeScale(float scale)
        {
            Time.timeScale = scale;
            Time.fixedDeltaTime = 0.02f * scale;
        }

        private static void RemoveVisualColliders(GameObject visual)
        {
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
                Destroy(collider);
            }
        }

        private void OnDisable()
        {
            if (slowRoutine != null) SetTimeScale(1f);
        }

        // ------------------------------------------------------------------ effects

        /// <summary>A short burst of little cubes (confetti, sparks, shock wave when the speed is high).</summary>
        public void Burst(Vector3 position, Color from, Color to, int count, float speed, float life, float size)
        {
            var go = new GameObject("Burst");
            go.transform.position = position;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false;
            main.duration = 0.1f;
            main.startLifetime = life;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.8f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(from, to);
            main.gravityModifier = 0.4f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count;
            var emission = ps.emission; emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.15f;
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            r.sharedMaterial = fxMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            Destroy(go, life + 1f);
        }

        private void Update()
        {
            lines.Clear();
            if (run != null && run.ScoreBoostLeft > 0f) lines.Add($"Points x{scoreFactor:0}   {run.ScoreBoostLeft:0} s");
            if (slowRoutine != null) lines.Add($"Slow motion   {Mathf.Max(0f, slowEnd - Time.unscaledTime):0} s");
            if (weapons != null && weapons.MinigunActive) lines.Add($"Minigun   {weapons.MinigunTimeLeft:0} s");
            hud.SetEffects(lines);
        }
    }
}
