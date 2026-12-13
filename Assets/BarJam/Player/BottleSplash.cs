using UnityEngine;
using UnityEngine.UI;

namespace BarJam
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BottleSplash : MaskableGraphic
    {
        private const int DropsPerPop = 14;
        private const float JetDuration = 0.46f;
        private const float DropGravity = 400f;
        private static readonly Color Foam = new Color(0.79f, 0.94f, 1f);

        private struct Drop
        {
            public Vector2 velocity;
            public float age;
            public float lifetime;
            public float radius;
        }

        private readonly Drop[] drops = new Drop[DropsPerPop * 4];
        private int nextDrop;
        private float jetAge = JetDuration;
        private float jetLean;

        public void Emit()
        {
            jetAge = 0f;
            jetLean = Random.Range(6f, 16f);
            for (int i = 0; i < DropsPerPop; i++)
            {
                float side = Random.Range(-1f, 1f);
                drops[nextDrop] = new Drop
                {
                    velocity = new Vector2(jetLean * 0.5f + side * 95f,
                        Random.Range(95f, 165f) - Mathf.Abs(side) * 22f),
                    age = -Random.Range(0f, 0.18f),
                    lifetime = Random.Range(0.61f, 0.9f),
                    radius = Random.Range(1.7f, 4.2f)
                };
                nextDrop = (nextDrop + 1) % drops.Length;
            }

            SetVerticesDirty();
        }

        public void Advance(float dt)
        {
            bool redraw = jetAge < JetDuration;
            jetAge += dt;
            for (int i = 0; i < drops.Length; i++)
            {
                if (drops[i].age >= drops[i].lifetime)
                    continue;

                drops[i].age += dt;
                redraw = true;
            }

            if (redraw)
                SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (jetAge < JetDuration)
                DrawJet(mesh);

            foreach (Drop drop in drops)
            {
                if (drop.age < 0f || drop.age >= drop.lifetime)
                    continue;

                float progress = drop.age / drop.lifetime;
                Vector2 center = drop.velocity * drop.age + Vector2.down * (0.5f * DropGravity * drop.age * drop.age);
                Vector2 direction = (drop.velocity + Vector2.down * (DropGravity * drop.age)).normalized;
                float radius = drop.radius * Mathf.Lerp(1f, 0.6f, progress);
                Color tint = Color.Lerp(color, Foam, 0.22f);
                tint.a *= 1f - Mathf.InverseLerp(0.56f, 1f, progress);
                DrawDrop(mesh, center, direction, radius, tint);
            }
        }

        private void DrawJet(VertexHelper mesh)
        {
            const int segments = 5;
            float progress = jetAge / JetDuration;
            float height = Mathf.Lerp(10f, 34f, Mathf.Sin(Mathf.PI * progress));
            Color tint = Color.Lerp(color, Foam, 0.27f);
            tint.a *= 1f - Mathf.InverseLerp(0.50f, 1f, progress);
            Color highlight = Color.Lerp(tint, Foam, 0.55f);
            highlight.a = tint.a;

            for (int i = 0; i <= segments; i++)
            {
                float y = i / (float)segments;
                float center = jetLean * y * y;
                float width = Mathf.Lerp(5f, 0.4f, y) * (1f - 0.55f * progress);
                mesh.AddVert(new Vector3(center - width, y * height), tint, Vector2.zero);
                mesh.AddVert(new Vector3(center, y * height), highlight, Vector2.zero);
                mesh.AddVert(new Vector3(center + width, y * height), tint, Vector2.zero);
                if (i == 0)
                    continue;

                int below = (i - 1) * 3;
                int above = i * 3;
                mesh.AddTriangle(below, above, above + 1);
                mesh.AddTriangle(above + 1, below + 1, below);
                mesh.AddTriangle(below + 1, above + 1, above + 2);
                mesh.AddTriangle(above + 2, below + 2, below + 1);
            }
        }

        private static void DrawDrop(VertexHelper mesh, Vector2 center, Vector2 direction, float radius, Color tint)
        {
            const int sides = 8;
            int start = mesh.currentVertCount;
            Color core = Color.Lerp(tint, Foam, 0.48f);
            core.a = tint.a;
            mesh.AddVert(center, core, Vector2.zero);

            Vector2 across = new Vector2(direction.y, -direction.x);
            for (int i = 0; i < sides; i++)
            {
                float angle = i * (2f * Mathf.PI / sides);
                Vector2 offset = radius * (across * Mathf.Cos(angle) + direction * (1.7f * Mathf.Sin(angle)));
                mesh.AddVert(center + offset, tint, Vector2.zero);
                mesh.AddTriangle(start, start + 1 + (i + 1) % sides, start + 1 + i);
            }
        }
    }
}
