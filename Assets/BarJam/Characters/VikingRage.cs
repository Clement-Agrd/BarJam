using UnityEngine;

namespace BarJam.Characters
{
    /// <summary>
    /// The more the viking is shot (or has the drink in his hand shot), the redder his skin gets.
    /// Tints the head and the hands through a MaterialPropertyBlock (no material is modified).
    /// </summary>
    public class VikingRage : MonoBehaviour, IShotReaction
    {
        [Tooltip("Children that make the skin.")]
        public string[] skinParts = { "tete", "tête", "left_hand", "right_hand" };
        [Tooltip("Colour when fully angry.")]
        public Color rageColor = new Color(0.9f, 0.05f, 0.03f, 1f);
        [Tooltip("Number of hits needed to become completely red.")]
        public int hitsToMaxRed = 6;
        [Tooltip("Rage lost per second (0 = he never calms down).")]
        public float calmPerSecond = 0f;
        [Tooltip("How fast the colour follows the rage.")]
        public float blendSpeed = 4f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        Renderer[] _renderers;
        Color[] _baseColors;
        MaterialPropertyBlock _mpb;
        float _rage, _shown;

        /// <summary>0 = normal skin, 1 = completely red.</summary>
        public float Rage => _rage;

        void Start()
        {
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var n in skinParts)
            {
                var t = transform.Find(n);
                if (t == null) continue;
                var r = t.GetComponent<Renderer>();
                if (r != null && !list.Contains(r)) list.Add(r);
            }
            _renderers = list.ToArray();
            _baseColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                var m = _renderers[i].sharedMaterial;
                _baseColors[i] = m != null && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
            }
            _mpb = new MaterialPropertyBlock();
        }

        public void OnShot() => AddHit(1);

        public void AddHit(int hits)
        {
            _rage = Mathf.Clamp01(_rage + hits / (float)Mathf.Max(1, hitsToMaxRed));
        }

        void Update()
        {
            if (_renderers == null) return;
            if (calmPerSecond > 0f) _rage = Mathf.Max(0f, _rage - calmPerSecond * Time.deltaTime);
            _shown = Mathf.MoveTowards(_shown, _rage, blendSpeed * Time.deltaTime * 0.25f);
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null) continue;
                Color c = Color.Lerp(_baseColors[i], rageColor, _shown);
                _renderers[i].GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, c);
                _mpb.SetColor(ColorId, c);
                _renderers[i].SetPropertyBlock(_mpb);
            }
        }
    }
}
