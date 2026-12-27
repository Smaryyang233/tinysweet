using TinySweet.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace TinySweet.UnityGame
{
    public sealed class ShelterResident : MonoBehaviour
    {
        [SerializeField] private int id;
        [SerializeField] private Text badge;
        [SerializeField] private Vector3 post;
        [SerializeField] private Vector3 rest;
        [SerializeField] private Vector3 quarters;
        private Canvas _plate;
        private World _lastWorld;
        private int _minute = -1;
        private bool _trusted, _stove;

        public int Id => id;
        public Text Badge => badge;

        public void Configure(int residentId, Text label, Vector3 station, Vector3 lounge, Vector3 dorm)
        {
            id = residentId;
            badge = label;
            post = station;
            rest = lounge;
            quarters = dorm;
            transform.localPosition = station;
        }

        public void Refresh(World world)
        {
            if (world == null || (_lastWorld == world && _minute == world.Minutes &&
                _trusted == world.Town.Trusted && _stove == world.Town.Stove)) return;
            _lastWorld = world;
            _minute = world.Minutes;
            _trusted = world.Town.Trusted;
            _stove = world.Town.Stove;
            int index = id - 1;
            var person = World.Neighbors[index];
            bool working = world.Working(index);
            var location = working ? post : world.Time < 360 || world.Time >= 1320 ? quarters : rest;
            if (id == 2 && world.Absent) location = new Vector3(-7, 0, 6);
            if (id == 4 && working && world.Substitute && world.Time < 900)
                location = VegetableStand;
            transform.localPosition = location;
            var aisle = new Vector3(0, 0, location.z < -9 ? -11 : 0) - location;
            transform.localRotation = Quaternion.LookRotation(aisle);
            badge.text = $"{person.Name}  ·  {person.Job}  {person.Start:00}–{person.End:00}\n" +
                $"{(working ? "在岗" : "离岗")}  {world.Routine(index)}";
        }

        public static Vector3 VegetableStand => new Vector3(10.5f, 0, 10.2f);

        private void LateUpdate()
        {
            Refresh(SocietyRuntime.Current?.World);
            var camera = Camera.main;
            if (camera == null) return;
            if (_plate == null) _plate = badge.transform.parent.GetComponent<Canvas>();
            var plate = _plate.transform;
            plate.rotation = camera.transform.rotation;
            float distance = Vector3.Distance(camera.transform.position, plate.position);
            plate.localScale = Vector3.one * Mathf.Clamp(distance * 0.00043f, 0.0021f, 0.005f);
            _plate.enabled = distance <= 18;
        }
    }
}
