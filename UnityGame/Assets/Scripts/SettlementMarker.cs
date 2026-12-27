using UnityEngine;

namespace TinySweet.UnityGame
{
    public sealed class SettlementMarker : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private int settlementIndex;
        [SerializeField] private Color accentColor = new Color(0.58f, 0.44f, 0.26f, 1f);
        [SerializeField] private Renderer beaconRenderer;
        [SerializeField] private Transform beaconTransform;
        [SerializeField] private Renderer ringRenderer;

        private MaterialPropertyBlock _beaconProps;
        private MaterialPropertyBlock _ringProps;
        private Vector3 _baseBeaconScale = Vector3.one;
        private bool _initializedScale;
        private bool _isNearby;
        private bool _isSelected;

        public int SettlementIndex => settlementIndex;
        public Color AccentColor => accentColor;

        public void Configure(int index, Color color, Renderer beacon, Transform beaconPivot, Renderer ring)
        {
            settlementIndex = index;
            accentColor = color;
            beaconRenderer = beacon;
            beaconTransform = beaconPivot;
            ringRenderer = ring;
        }

        private void Awake()
        {
            EnsureInit();
            ApplyVisuals(false, false);
        }

        private void Update()
        {
            if (!_initializedScale || beaconTransform == null)
            {
                return;
            }

            if (_isNearby || _isSelected)
            {
                float pulse = 1f + (_isNearby ? 0.06f : 0.03f) * Mathf.Sin(Time.time * 2.4f);
                beaconTransform.localScale = new Vector3(
                    _baseBeaconScale.x * pulse,
                    _baseBeaconScale.y * (_isNearby ? 1.08f : 1.03f),
                    _baseBeaconScale.z * pulse);
            }
            else
            {
                beaconTransform.localScale = _baseBeaconScale;
            }
        }

        public void SetHighlighted(bool nearby, bool selected)
        {
            EnsureInit();
            if (_isNearby == nearby && _isSelected == selected)
            {
                return;
            }

            _isNearby = nearby;
            _isSelected = selected;
            ApplyVisuals(nearby, selected);
        }

        private void EnsureInit()
        {
            if (_beaconProps == null)
            {
                _beaconProps = new MaterialPropertyBlock();
            }

            if (_ringProps == null)
            {
                _ringProps = new MaterialPropertyBlock();
            }

            if (!_initializedScale && beaconTransform != null)
            {
                _baseBeaconScale = beaconTransform.localScale;
                _initializedScale = true;
            }
        }

        private void ApplyVisuals(bool nearby, bool selected)
        {
            Color lampColor = nearby
                ? Color.Lerp(accentColor, new Color(0.95f, 0.72f, 0.36f, 1f), 0.55f)
                : selected
                    ? Color.Lerp(accentColor, new Color(0.84f, 0.70f, 0.48f, 1f), 0.30f)
                    : Color.Lerp(accentColor, new Color(0.24f, 0.25f, 0.26f, 1f), 0.35f);

            Color emission = nearby
                ? lampColor * 1.4f
                : selected
                    ? lampColor * 0.75f
                    : lampColor * 0.25f;

            Color trimColor = nearby
                ? new Color(0.68f, 0.54f, 0.30f, 1f)
                : selected
                    ? Color.Lerp(accentColor, new Color(0.45f, 0.44f, 0.42f, 1f), 0.45f)
                    : new Color(0.28f, 0.29f, 0.30f, 1f);

            if (beaconRenderer != null)
            {
                beaconRenderer.GetPropertyBlock(_beaconProps);
                _beaconProps.SetColor(BaseColorId, lampColor);
                _beaconProps.SetColor(ColorId, lampColor);
                _beaconProps.SetColor(EmissionColorId, emission);
                beaconRenderer.SetPropertyBlock(_beaconProps);
            }

            if (ringRenderer != null)
            {
                ringRenderer.GetPropertyBlock(_ringProps);
                _ringProps.SetColor(BaseColorId, trimColor);
                _ringProps.SetColor(ColorId, trimColor);
                ringRenderer.SetPropertyBlock(_ringProps);
            }
        }
    }
}
