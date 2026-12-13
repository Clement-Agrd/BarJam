using UnityEngine;
using UnityEngine.UI;

namespace BarJam
{
    /// <summary>
    /// Scope overlay shown while aiming with a zoom weapon (the sniper): displays the reticle image and darkens
    /// everything outside the circle. Built at runtime under the HUD canvas.
    /// </summary>
    public sealed class SniperScope : MonoBehaviour
    {
        [SerializeField] private BarWeapons weapons;
        [Tooltip("Reticle image (Carabine_cible).")]
        [SerializeField] private Sprite reticle;
        [Tooltip("Circle centre in the image, 0..1 (x from the left, y from the bottom).")]
        [SerializeField] private Vector2 circleCentre = new Vector2(0.506f, 0.534f);
        [Tooltip("Circle radius as a fraction of the image height.")]
        [SerializeField, Range(0.05f, 0.6f)] private float circleRadius = 0.31f;
        [SerializeField] private Color outside = Color.black;
        [Tooltip("Hide this object while the scope is up (the small crosshair).")]
        [SerializeField] private GameObject hideWhileScoped;

        private RectTransform root;
        private bool shown;

        private void Awake()
        {
            var canvas = GetComponentInParent<Canvas>();
            var go = new GameObject("SniperScope", typeof(RectTransform));
            root = go.GetComponent<RectTransform>();
            root.SetParent(canvas.transform, false);
            root.SetAsFirstSibling();
            Stretch(root);

            aspect = reticle != null ? reticle.rect.width / reticle.rect.height : 16f / 9f;
            pic = Rect("Reticle", root);
            var pi = pic.gameObject.AddComponent<Image>(); pi.sprite = reticle; pi.raycastTarget = false;
            hole = Rect("Hole", root);
            var holeImg = hole.gameObject.AddComponent<RawImage>(); holeImg.texture = DiscMask(); holeImg.color = outside; holeImg.raycastTarget = false;
            panels = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                var p = Rect("Panel" + i, root);
                var img = p.gameObject.AddComponent<Image>(); img.color = outside; img.raycastTarget = false;
                panels[i] = p;
            }
            root.gameObject.SetActive(false);
        }

        private RectTransform hole, pic; private RectTransform[] panels; private float aspect;

        private void LateUpdate()
        {
            bool on = weapons != null && weapons.IsAiming;
            if (on != shown)
            {
                shown = on;
                root.gameObject.SetActive(on);
                if (hideWhileScoped != null) hideWhileScoped.SetActive(!on);
            }
            if (!on) return;

            float H = root.rect.height, W = root.rect.width, imgW = H * aspect;
            // the image is shifted so that the centre of its crosshair sits exactly at the screen centre (where the shot goes)
            Vector2 shift = new Vector2((0.5f - circleCentre.x) * imgW, (0.5f - circleCentre.y) * H);
            Place(pic, new Vector2(-imgW / 2f, -H / 2f) + shift, new Vector2(imgW / 2f, H / 2f) + shift);
            Vector2 c = Vector2.zero;
            float r = circleRadius * H;
            Place(hole, c - Vector2.one * r, c + Vector2.one * r);
            // four black panels around the hole's square
            const float M = 4000f; // panels go far beyond the screen so the black always fills it
            Place(panels[0], new Vector2(-M, -M), new Vector2(c.x - r, M));
            Place(panels[1], new Vector2(c.x + r, -M), new Vector2(M, M));
            Place(panels[2], new Vector2(c.x - r, -M), new Vector2(c.x + r, c.y - r));
            Place(panels[3], new Vector2(c.x - r, c.y + r), new Vector2(c.x + r, M));
        }

        private static void Place(RectTransform p, Vector2 min, Vector2 max)
        {
            p.anchorMin = p.anchorMax = new Vector2(0.5f, 0.5f);
            p.pivot = new Vector2(0.5f, 0.5f);
            p.sizeDelta = new Vector2(Mathf.Max(0f, max.x - min.x), Mathf.Max(0f, max.y - min.y));
            p.anchoredPosition = (min + max) * 0.5f;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>(); rt.SetParent(parent, false); return rt;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static Texture2D DiscMask()
        {
            const int N = 256;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                    float a = Mathf.Clamp01((d - 0.985f) / 0.015f); // transparent inside, opaque outside
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            t.SetPixels32(px); t.Apply();
            return t;
        }
    }
}
