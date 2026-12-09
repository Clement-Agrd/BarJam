using UnityEditor;
using UnityEngine;

namespace BarJam.FX.EditorTools
{
    /// <summary>Builds the GlassShatterFX prefab (materials, shard meshes, particle systems).</summary>
    public static class GlassShatterFXBuilder
    {
        const string Dir = "Assets/BarJam/FX";

        [MenuItem("BarJam/Build Glass Shatter FX")]
        public static string Build()
        {
            var shardMat = MakeMat("GlassShard", "Universal Render Pipeline/Particles/Lit", new Color(0.8f, 0.95f, 1f, 0.5f), 1f);
            var glintMat = MakeMat("GlassGlint", "Universal Render Pipeline/Particles/Unlit", new Color(1f, 1f, 1f, 1f), 0f);
            var liquidMat = MakeMat("GlassLiquid", "Universal Render Pipeline/Particles/Unlit", Color.white, 0f);
            var flashMat = MakeMat("GlassFlash", "Universal Render Pipeline/Particles/Unlit", new Color(1f, 1f, 1f, 0.6f), 0f);
            var shards = new[] { ShardMesh("ShardA", 0), ShardMesh("ShardB", 1), ShardMesh("ShardC", 2) };

            // round soft sprite so billboards are never square
            var dot = SoftDot();
            foreach (var m in new[] { glintMat, liquidMat, flashMat }) m.SetTexture("_BaseMap", dot);
            flashMat.SetColor("_BaseColor", new Color(1f, 0.97f, 0.9f, 0.35f));

            var root = new GameObject("GlassShatterFX");
            var fx = root.AddComponent<GlassShatterFX>();

            // 1. big shards (meshes, tumbling, bouncing on the floor)
            var shardsPS = MakePS(root, "Shards", 0.02f, 3.5f, 0.025f, 0.075f, 3f, 5f, 1.1f, 55);
            AddBurst(shardsPS, 45, 60);
            var r = shardsPS.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh; r.SetMeshes(shards); r.sharedMaterial = shardMat;
            Rot(shardsPS, 360f * 2f);
            Collide(shardsPS, 0.25f, 0.35f, 0.15f);
            Fade(shardsPS, 0.7f);

            // 2. tiny splinters / glitter
            var glint = MakePS(root, "Splinters", 0.8f, 5f, 0.004f, 0.012f, 0.7f, 1.6f, 0.9f, 80);
            AddBurst(glint, 90, 130);
            var gr = glint.GetComponent<ParticleSystemRenderer>(); gr.sharedMaterial = glintMat;
            Fade(glint, 0.3f);

            // 3. liquid splash (tinted at runtime)
            var liq = MakePS(root, "Liquid", 0.8f, 3.2f, 0.007f, 0.016f, 0.9f, 1.5f, 1.0f, 75);
            AddBurst(liq, 40, 55);
            var lr = liq.GetComponent<ParticleSystemRenderer>();
            lr.sharedMaterial = liquidMat; lr.renderMode = ParticleSystemRenderMode.Stretch; lr.velocityScale = 0.012f; lr.lengthScale = 1f;
            Collide(liq, 0f, 0f, 1f); // droplets splat on contact
            Fade(liq, 0.6f);

            // 4. flash
            var flash = MakePS(root, "Flash", 0f, 0f, 0.2f, 0.2f, 0.1f, 0.12f, 0f, 1);
            AddBurst(flash, 1, 1);
            flash.GetComponent<ParticleSystemRenderer>().sharedMaterial = flashMat;
            var fm = flash.main; fm.startColor = new Color(1f, 1f, 1f, 0.35f);
            Fade(flash, 0f);
            var fs = flash.shape; fs.enabled = false;

            fx.liquid = liq;
            fx.systems = new[] { shardsPS, glint, liq, flash };

            var path = Dir + "/GlassShatterFX.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return path;
        }

        static ParticleSystem MakePS(GameObject parent, string name, float vMin, float vMax, float sMin, float sMax,
                                     float lMin, float lMax, float gravity, float coneAngle)
        {
            var go = new GameObject(name); go.transform.SetParent(parent.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.duration = 0.5f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startSpeed = new ParticleSystem.MinMaxCurve(vMin, vMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sMin, sMax);
            main.startLifetime = new ParticleSystem.MinMaxCurve(lMin, lMax);
            main.gravityModifier = gravity;
            main.maxParticles = 400;
            main.startRotation3D = false;
            var em = ps.emission; em.rateOverTime = 0;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.04f; sh.radiusThickness = 1f;
            sh.randomDirectionAmount = 0.25f;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        static void AddBurst(ParticleSystem ps, short min, short max)
        {
            var em = ps.emission; em.SetBursts(new[] { new ParticleSystem.Burst(0f, min, max) });
        }

        static void Rot(ParticleSystem ps, float deg)
        {
            var m = ps.main; m.startRotation3D = true;
            m.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2);
            m.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2);
            m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2);
            var rol = ps.rotationOverLifetime; rol.enabled = true; rol.separateAxes = true;
            rol.x = new ParticleSystem.MinMaxCurve(-deg * Mathf.Deg2Rad, deg * Mathf.Deg2Rad);
            rol.y = new ParticleSystem.MinMaxCurve(-deg * Mathf.Deg2Rad, deg * Mathf.Deg2Rad);
            rol.z = new ParticleSystem.MinMaxCurve(-deg * Mathf.Deg2Rad, deg * Mathf.Deg2Rad);
        }

        static void Collide(ParticleSystem ps, float bounce, float dampen, float lifetimeLoss)
        {
            var c = ps.collision; c.enabled = true; c.type = ParticleSystemCollisionType.World; c.mode = ParticleSystemCollisionMode.Collision3D;
            c.bounce = bounce; c.dampen = dampen; c.lifetimeLoss = lifetimeLoss; c.radiusScale = 0.5f;
            c.quality = ParticleSystemCollisionQuality.High; c.maxCollisionShapes = 256;
            c.collidesWith = ~0;
        }

        static void Fade(ParticleSystem ps, float startFade)
        {
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, startFade), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        static Material MakeMat(string name, string shader, Color c, float smooth)
        {
            var p = Dir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, p); } else m.shader = Shader.Find(shader);
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_ZWrite", 0);
            m.SetFloat("_Cull", 0); m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetColor("_BaseColor", c); if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            m.renderQueue = 3000; EditorUtility.SetDirty(m); return m;
        }

        static Texture2D SoftDot()
        {
            const string p = Dir + "/SoftDot.png";
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            System.IO.File.WriteAllBytes(p, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(p);
            var imp = (TextureImporter)AssetImporter.GetAtPath(p);
            imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        static Mesh ShardMesh(string name, int kind)
        {
            Vector3[] v; int[] t;
            if (kind == 0) { v = new[] { new Vector3(0, .5f, 0), new Vector3(-.4f, -.4f, 0), new Vector3(.5f, -.3f, 0) }; t = new[] { 0, 1, 2 }; }
            else if (kind == 1) { v = new[] { new Vector3(0, .6f, 0), new Vector3(-.12f, -.5f, 0), new Vector3(.15f, -.45f, 0) }; t = new[] { 0, 1, 2 }; }
            else { v = new[] { new Vector3(-.35f, .1f, 0), new Vector3(.1f, .45f, 0), new Vector3(.45f, -.1f, 0), new Vector3(-.05f, -.4f, 0) }; t = new[] { 0, 1, 2, 0, 2, 3 }; }
            var m = new Mesh { name = name }; m.vertices = v; m.triangles = t; m.RecalculateNormals(); m.RecalculateBounds();
            var p = Dir + "/" + name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(p) != null) AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(m, p); return m;
        }
    }
}
