using UnityEngine;

namespace TinySweet.UnityGame
{
    // References live on the streamed scene, so unloading it also removes access.
    public sealed class ShelterInterior : MonoBehaviour
    {
        [SerializeField] private Transform kitchen;
        [SerializeField] private Transform doorway;
        [SerializeField] private Transform bunk;

        public static ShelterInterior Current { get; private set; }
        public bool IsBound => kitchen != null && doorway != null && bunk != null;
        public Vector3 Market => kitchen.position + Vector3.left * 1.55f;
        public Vector3 Entrance => new Vector3(doorway.position.x, transform.position.y, doorway.position.z);
        public Vector3 Bedside => bunk.position + Vector3.forward * 1.6f;

        public void Configure(Transform stall, Transform lintel, Transform locker)
        {
            kitchen = stall;
            doorway = lintel;
            bunk = locker;
        }

        public ShelterResident[] Residents { get; private set; } = System.Array.Empty<ShelterResident>();
        private Font _face;

        private void OnEnable()
        {
            Current = this;
            Residents = GetComponentsInChildren<ShelterResident>();
            if (_face == null)
                _face = Font.CreateDynamicFontFromOSFont(new[] {
                    "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "DengXian",
                    "PingFang SC", "Noto Sans CJK SC", "WenQuanYi Zen Hei"
                }, 64);
            foreach (var label in GetComponentsInChildren<UnityEngine.UI.Text>(true))
                label.font = _face;
        }

        private void OnDestroy()
        {
            if (_face != null) Destroy(_face);
            _face = null;
        }

        private void OnDisable()
        {
            if (Current == this) Current = null;
        }

        public bool AtMarket(Vector3 player) => Vector3.Distance(player, Market) <= 3f;
        public bool AtBed(Vector3 player) => Vector3.Distance(player, Bedside) <= 2.5f;
        public bool AtDorm(Vector3 player) => Vector3.Distance(player, Entrance) <= 2.5f || AtBed(player);
        public bool InHall(Vector3 player)
        {
            Vector3 p = transform.InverseTransformPoint(player);
            return Mathf.Abs(p.x) < 18 && Mathf.Abs(p.z) < 18 && Mathf.Abs(p.y) < 3;
        }
    }
}
