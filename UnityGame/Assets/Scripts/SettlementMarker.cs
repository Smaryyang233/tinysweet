using UnityEngine;

namespace TinySweet.UnityGame
{
    public sealed class SettlementMarker : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [SerializeField] private int settlementIndex;
        [SerializeField] private Color accentColor = new Color(0.25f, 0.72f, 0.85f, 1f);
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
                float pulse = 1f + (_isNearby ? 0.14f : 0.06f) * Mathf.Sin(Time.time * 4.2f);
                beaconTransform.localScale = new Vector3(
                    _baseBeaconScale.x * pulse,
                    _baseBeaconScale.y * (_isNearby ? 1.22f : 1.08f),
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
            Color beaconColor = nearby
                ? Color.Lerp(accentColor, Color.white, 0.45f)
                : selected
                    ? Color.Lerp(accentColor, Color.white, 0.22f)
                    : accentColor;

            Color ringColor = nearby
                ? new Color(1f, 0.88f, 0.35f, 1f)
                : selected
                    ? Color.Lerp(accentColor, Color.white, 0.35f)
                    : Color.Lerp(accentColor, new Color(0.18f, 0.2f, 0.24f, 1f), 0.55f);

            if (beaconRenderer != null)
            {
                beaconRenderer.GetPropertyBlock(_beaconProps);
                _beaconProps.SetColor(BaseColorId, beaconColor);
                _beaconProps.SetColor(ColorId, beaconColor);
                beaconRenderer.SetPropertyBlock(_beaconProps);
            }

            if (ringRenderer != null)
            {
                ringRenderer.GetPropertyBlock(_ringProps);
                _ringProps.SetColor(BaseColorId, ringColor);
                _ringProps.SetColor(ColorId, ringColor);
                ringRenderer.SetPropertyBlock(_ringProps);
            }
        }
    }
}
