using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using BarJam.FX;

namespace BarJam.FXEditor
{
    /// <summary>
    /// Builds low-poly candles and flames on the candle posts of the "chandelieer" object, with flickering lights and embers.
    /// Menu: BarJam / Build Chandelier Flames. Safe to run again (it rebuilds everything).
    /// </summary>
    public static class ChandelierBuilder
    {
        const string Dir = "Assets/BarJam/Chandelier";

        // measured on the model: tier ring radius, post-top height, post count (angles 22.5 + 45k degrees)
        struct Tier { public float radius, topY; }
        static readonly Tier[] Tiers = { new Tier { radius = 0.88f, topY = 0.34f }, new Tier { radius = 0.52f, topY = 0.52f }, new Tier { radius = 0.315f, topY = 0.64f } };
        static readonly Vector2 Centre = new Vector2(-9.10f, 2.14f);

        [MenuItem("BarJam/Build Chandelier Flames")]
        public static void Build()
        {
            var chand = GameObject.Find("chandelieer");
            if (chand == null) { Debug.LogError("No 'chandelieer' object in the scene."); return; }
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/BarJam", "Chandelier");

            // ---- clean previous build
            var old = GameObject.Find("Chandelier_Flames");
            if (old != null) Object.DestroyImmediate(old);

            // ---- materials / meshes
            var gold = Mat("Chandelier_Gold", "Universal Render Pipeline/Lit", m => { m.SetColor("_BaseColor", new Color(0.96f, 0.72f, 0.22f)); m.SetFloat("_Metallic", 0.85f); m.SetFloat("_Smoothness", 0.55f); });
            var wax = Mat("Candle_Wax", "Universal Render Pipeline/Lit", m => { m.SetColor("_BaseColor", new Color(0.96f, 0.91f, 0.76f)); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.25f); });
            var flameOuter = Mat("Flame_Outer", "Universal Render Pipeline/Unlit", m => m.SetColor("_BaseColor", new Color(1f, 0.46f, 0.08f)));
            var flameInner = Mat("Flame_Inner", "Universal Render Pipeline/Unlit", m => m.SetColor("_BaseColor", new Color(1f, 0.88f, 0.35f)));
            var ember = Mat("Ember", "Universal Render Pipeline/Unlit", m => m.SetColor("_BaseColor", new Color(1f, 0.55f, 0.12f)));
            var candleMesh = Save(HexPrism(0.04f, 0.1f), "Candle_Mesh");
            var flameMesh = Save(Flame(), "Flame_Mesh");

            // gold look on the chandelier itself
            chand.GetComponent<Renderer>().sharedMaterial = gold;

            // ---- a root that holds the chandelier and its flames (so they move together)
            var root = GameObject.Find("Chandelier");
            if (root == null) { root = new GameObject("Chandelier"); root.transform.position = chand.transform.position; }
            if (chand.transform.parent != root.transform) chand.transform.SetParent(root.transform, true);
            var flames = new GameObject("Chandelier_Flames");
            flames.transform.SetParent(root.transform, false);
            flames.transform.position = Vector3.zero;

            for (int ti = 0; ti < Tiers.Length; ti++)
            {
                var tier = Tiers[ti];
                for (int k = 0; k < 8; k++)
                {
                    float a = (22.5f + 45f * k) * Mathf.Deg2Rad;
                    var pos = new Vector3(Centre.x + Mathf.Cos(a) * tier.radius, tier.topY - 0.01f, Centre.y + Mathf.Sin(a) * tier.radius);

                    var candle = new GameObject("Candle_" + ti + "_" + k);
                    candle.transform.SetParent(flames.transform, false);
                    candle.transform.position = pos;
                    candle.AddComponent<MeshFilter>().sharedMesh = candleMesh;
                    candle.AddComponent<MeshRenderer>().sharedMaterial = wax;

                    var flame = new GameObject("Flame");
                    flame.transform.SetParent(candle.transform, false);
                    flame.transform.localPosition = new Vector3(0f, 0.1f, 0f);
                    flame.AddComponent<MeshFilter>().sharedMesh = flameMesh;
                    var fr = flame.AddComponent<MeshRenderer>(); fr.sharedMaterial = flameOuter;
                    fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    flame.AddComponent<CandleFlame>();

                    var core = new GameObject("Core");
                    core.transform.SetParent(flame.transform, false);
                    core.transform.localScale = new Vector3(0.55f, 0.6f, 0.55f);
                    core.AddComponent<MeshFilter>().sharedMesh = flameMesh;
                    var cr = core.AddComponent<MeshRenderer>(); cr.sharedMaterial = flameInner;
                    cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }

                // one warm flickering light and one stream of embers per tier
                var lightGo = new GameObject("Light_" + ti);
                lightGo.transform.SetParent(flames.transform, false);
                lightGo.transform.position = new Vector3(Centre.x, tier.topY + 0.3f, Centre.y);
                var l = lightGo.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, 0.6f, 0.25f); l.intensity = 1.4f - ti * 0.3f; l.range = 3.2f - ti * 0.4f; l.shadows = LightShadows.None;
                var lf = lightGo.AddComponent<CandleFlame>(); lf.flickerLight = l; lf.lightOnly = true; lf.flickerSpeed = 5f + ti;

                var psGo = new GameObject("Embers_" + ti);
                psGo.transform.SetParent(flames.transform, false);
                psGo.transform.position = new Vector3(Centre.x, tier.topY + 0.22f, Centre.y);
                psGo.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                BuildEmbers(psGo, tier.radius, ember);
            }

            EditorUtility.SetDirty(chand);
            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        static void BuildEmbers(GameObject go, float radius, Material mat)
        {
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true; main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            var em = ps.emission; em.rateOverTime = 3f + radius * 4f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 4f; sh.radius = radius; sh.radiusThickness = 0.15f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.75f, 0.25f), 0f), new GradientColorKey(new Color(1f, 0.25f, 0.05f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));
            var vel = ps.noise; vel.enabled = true; vel.strength = 0.06f; vel.frequency = 0.8f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");          // little cubes: low-poly sparks
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ assets

        static Material Mat(string name, string shader, System.Action<Material> setup)
        {
            string path = Dir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find(shader);
            setup(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Mesh Save(Mesh mesh, string name)
        {
            string path = Dir + "/" + name + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null) { old.Clear(); EditorUtility.CopySerialized(mesh, old); Object.DestroyImmediate(mesh); return old; }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // flat-shaded hexagonal prism, standing on y = 0
        static Mesh HexPrism(float radius, float height)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            const int S = 6;
            for (int i = 0; i < S; i++)
            {
                float a0 = i * Mathf.PI * 2f / S, a1 = (i + 1) * Mathf.PI * 2f / S;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius), p1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                Quad(v, n, t, p0, p1, p1 + Vector3.up * height, p0 + Vector3.up * height);
                Tri(v, n, t, Vector3.up * height, p0 + Vector3.up * height, p1 + Vector3.up * height, false);
            }
            return Make("Candle_Mesh", v, n, t);
        }

        // flat-shaded low-poly flame (6 sides, teardrop), standing on y = 0
        static Mesh Flame()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            const int S = 6;
            float[] ys = { 0f, 0.035f, 0.075f };
            float[] rs = { 0.026f, 0.038f, 0.024f };
            Vector3 tip = new Vector3(0.006f, 0.14f, 0f);
            Vector3 Ring(int ring, int i) { float a = (i + ring * 0.5f) * Mathf.PI * 2f / S; return new Vector3(Mathf.Cos(a) * rs[ring], ys[ring], Mathf.Sin(a) * rs[ring]); }
            for (int i = 0; i < S; i++)
            {
                for (int r = 0; r < 2; r++) Quad(v, n, t, Ring(r, i), Ring(r, i + 1), Ring(r + 1, i + 1), Ring(r + 1, i));
                Tri(v, n, t, Ring(2, i), Ring(2, i + 1), tip, true);
                Tri(v, n, t, Vector3.zero, Ring(0, i + 1), Ring(0, i), true);
            }
            return Make("Flame_Mesh", v, n, t);
        }

        static void Tri(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 a, Vector3 b, Vector3 c, bool flip)
        {
            Vector3 nor = Vector3.Cross(b - a, c - a).normalized;
            if (flip) { }
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); n.Add(nor); n.Add(nor); n.Add(nor);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        static void Quad(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Tri(v, n, t, a, b, c, false); Tri(v, n, t, a, c, d, false);
        }

        static Mesh Make(string name, List<Vector3> v, List<Vector3> n, List<int> t)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
