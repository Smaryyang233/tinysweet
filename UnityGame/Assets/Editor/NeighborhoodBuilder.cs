using TinySweet.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace TinySweet.UnityGame.Editor
{
    public static partial class SceneBuilder
    {
        private static Text Plate(Transform parent, string caption, Vector3 local, float yaw, bool badge)
        {
            var canvas = new GameObject(badge ? "Badge" : "Sign_" + caption, typeof(RectTransform), typeof(Canvas));
            var rect = (RectTransform)canvas.transform;
            rect.SetParent(parent, false);
            rect.localPosition = local;
            rect.localRotation = Quaternion.Euler(0, yaw, 0);
            rect.localScale = Vector3.one * (badge ? .003f : .005f);
            rect.sizeDelta = badge ? new Vector2(720, 162) : new Vector2(510, 126);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var panel = canvas.AddComponent<Image>();
            panel.raycastTarget = false;
            panel.color = badge ? new Color32(13, 25, 29, 224) : new Color32(23, 49, 53, 255);
            var label = new GameObject("Lettering", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(rect, false);
            label.rectTransform.sizeDelta = rect.sizeDelta;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.color = badge ? new Color32(255, 240, 201, 255) : new Color32(255, 211, 127, 255);
            label.fontSize = badge ? 48 : 86;
            label.fontStyle = badge ? FontStyle.Normal : FontStyle.Bold;
            label.raycastTarget = false;
            label.text = caption;
            return label;
        }

        private static void BuildNeighborhood(Transform root, WastelandTextureGenerator.MaterialSet mats)
        {
            void Sign(string name, Vector3 point, float yaw)
            {
                var frame = new GameObject("Enamel_" + name).transform;
                frame.SetParent(root, false);
                frame.localPosition = point;
                frame.localRotation = Quaternion.Euler(0, yaw, 0);
                CreateBox("Backing", frame, Vector3.zero, new Vector3(2.78f, .78f, .12f), mats.RustedSteel, false);
                CreateBox("Trim", frame, new Vector3(0, -.35f, -.067f), new Vector3(2.74f, .07f, .016f), mats.HazardCurb, false);
                Plate(frame, name, Vector3.back * .073f, 0, false);
            }
            Sign("07 号闸门", new Vector3(0, 5.29f, 17.33f), 0);
            Sign("林岚厨房", new Vector3(10.49f, 3.08f, 4.2f), 90);
            Sign("许禾菜摊", new Vector3(11.28f, 3.08f, 10.5f), 90);
            Sign("07-B 宿舍", new Vector3(-2, 3.22f, -8.49f), 180);

            // Produce trays stay on the permanent north counter, clear of model slots.
            for (int bin = 0; bin < 3; bin++)
            {
                float z = 9.65f + bin * .84f;
                CreateBox("Tray", root, new Vector3(12.04f, .979f, z), new Vector3(.62f, .11f, .77f), mats.AgedWood, false);
                for (int index = 0; index < 9; index++)
                {
                    var veg = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.DestroyImmediate(veg.GetComponent<Collider>());
                    veg.name = "Produce";
                    veg.transform.SetParent(root, false);
                    veg.transform.localPosition = new Vector3(11.86f + index % 3 * .17f, 1.09f, z - .2f + index / 3 * .2f);
                    veg.transform.localScale = new Vector3(.16f, .135f, .18f);
                    veg.GetComponent<Renderer>().sharedMaterial = mats.Coats[bin == 2 ? 3 : bin];
                }
            }

            var posts = new[] {
                new Vector3(9.75f, 0, 5.98f), ShelterResident.VegetableStand,
                new Vector3(10.2f, 0, -8.5f), new Vector3(6.5f, 0, 7.6f),
                new Vector3(-5.2f, 0, 6.4f), new Vector3(9.6f, 0, -1.8f)
            };
            for (int i = 0; i < posts.Length; i++)
            {
                var resident = new GameObject($"Resident_{i + 1}_{World.Neighbors[i].Name}").transform;
                resident.SetParent(root, false);
                var body = new GameObject("Workwear").transform;
                body.SetParent(resident, false);
                body.localScale = Vector3.one * new[] { .97f, .94f, 1.04f, .96f, .99f, 1.01f }[i];
                var coat = mats.Coats[i];
                var pants = i % 2 == 0 ? mats.NavyTarp : mats.WornTarp;
                var leather = mats.SurvivorBoots;
                var skin = mats.SurvivorSkin;
                void Shape(string part, Vector3 at, Vector3 size, Material fabric, float roll = 0)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.DestroyImmediate(go.GetComponent<Collider>());
                    go.name = part;
                    go.transform.SetParent(body, false);
                    go.transform.localPosition = at;
                    go.transform.localScale = size;
                    go.transform.localRotation = Quaternion.Euler(0, 0, roll);
                    go.GetComponent<Renderer>().sharedMaterial = fabric;
                }
                void Patch(string part, Vector3 at, Vector3 size, Material fabric) =>
                    CreateBox(part, body, at, size, fabric, false);
                Shape("Jacket", new Vector3(0, 1.15f, 0), new Vector3(.49f, .76f, .35f), coat);
                Shape("Hem", new Vector3(0, .91f, 0), new Vector3(.48f, .32f, .36f), coat);
                CreateCylinder("Webbing", body, new Vector3(0, .97f, 0), new Vector3(.49f, .047f, .37f), leather, false);
                Patch("Buckle", new Vector3(0, .97f, .187f), new Vector3(.1f, .06f, .022f), mats.BlastGate);
                Patch("Pouch", new Vector3(-.194f, .93f, .13f), new Vector3(.15f, .17f, .1f), pants);
                Shape("Face", new Vector3(0, 1.593f, .018f), new Vector3(.24f, .318f, .251f), skin);
                Shape("Hair", new Vector3(0, 1.664f, -.016f), new Vector3(.27f, .232f, .278f), leather);
                Shape("Collar", new Vector3(0, 1.448f, 0), new Vector3(.33f, .16f, .33f), pants);
                Shape("Nose", new Vector3(0, 1.57f, .137f), new Vector3(.045f, .057f, .047f), skin);
                Shape("Mouth", new Vector3(0, 1.525f, .132f), new Vector3(.062f, .009f, .01f), leather);
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side * .119f;
                    Shape("Brow", new Vector3(x * .43f, 1.606f, .133f), new Vector3(.06f, .015f, .014f), leather);
                    Shape("Eye", new Vector3(x * .43f, 1.583f, .132f), new Vector3(.029f, .019f, .016f), leather);
                    Shape("Sleeve", new Vector3(x * 2.12f, 1.18f, 0), new Vector3(.163f, .54f, .20f), coat, side * 9);
                    Shape("Glove", new Vector3(x * 2.39f, .91f, .035f), new Vector3(.116f, .197f, .14f), leather);
                    Shape("Trouser", new Vector3(x, .55f, 0), new Vector3(.21f, .903f, .26f), pants, side * 2);
                    Shape("Boot", new Vector3(x, .161f, .004f), new Vector3(.192f, .31f, .216f), leather);
                    Shape("Toe", new Vector3(x, .081f, .058f), new Vector3(.2f, .16f, .32f), leather);
                    if (i < 2) Patch("Strap", new Vector3(x, 1.28f, .132f), new Vector3(.04f, .28f, .044f), pants);
                }
                if (i < 2) Patch("Apron", new Vector3(0, .936f, .192f), new Vector3(.327f, .628f, .035f), i == 0 ? mats.NavyTarp : mats.WornTarp);
                Patch("ChestPocket", new Vector3(-.107f, 1.298f, .144f), new Vector3(.123f, .1f, .03f), pants);
                Patch("PocketFlap", new Vector3(-.107f, 1.343f, .161f), new Vector3(.126f, .035f, .014f), leather);
                if (i == 3) Patch("Courier pack", new Vector3(0, 1.18f, -.19f), new Vector3(.4f, .5f, .21f), mats.WornTarp);
                if (i == 4) Patch("Medical band", new Vector3(.25f, 1.224f, 0), new Vector3(.155f, .096f, .204f), mats.Coats[0]);
                if (i == 5) Shape("Beard", new Vector3(0, 1.486f, .095f), new Vector3(.21f, .137f, .129f), mats.ConcreteWall);
                if (i == 0 || i == 2 || i == 5)
                {
                    Shape("Cap", new Vector3(0, 1.72f, 0), new Vector3(.298f, .18f, .304f), i == 2 ? mats.Coats[3] : coat);
                    Shape("Brim", new Vector3(0, 1.665f, .081f), new Vector3(.318f, .024f, .31f), leather);
                }
                else Shape("Bun", new Vector3(0, 1.68f, -.147f), Vector3.one * .147f, leather);
                var badge = Plate(resident, World.Neighbors[i].Name, new Vector3(0, 2.18f, 0), 0, true);
                resident.gameObject.AddComponent<ShelterResident>().Configure(i + 1, badge, posts[i],
                    new Vector3(-7.4f + i * 2.6f, 0, -6.3f), new Vector3(-4f + i * 1.4f, 0, -14.6f));
            }
        }
    }
}
