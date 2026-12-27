using System;
using System.Collections;
using System.IO;
using System.Linq;
using TinySweet.Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TinySweet.UnityGame.Editor
{
    public static partial class CoreSmoke
    {
        private static void VerifyPaint()
        {
            foreach (string json in new[] { null, "", " \t\n " })
            {
                try
                {
                    SettlementLore.Parse(json);
                    throw new Exception("Empty lore accepted");
                }
                catch (InvalidDataException) { }
            }
            Debug.Log("TinySweet PASS LoreEmpty null empty whitespace InvalidDataException");
            foreach (bool standard in new[] { true, false })
            {
                var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                var renderer = probe.GetComponent<Renderer>();
                var source = new Material(Shader.Find(standard ? "Standard" : "Hidden/TinySweet/PaintProbe"));
                var pixels = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                Material converted = null;
                Texture2D packed = null;
                try
                {
                    var color = new Color(.32f, .45f, .82f, 1);
                    pixels.SetPixels32(Enumerable.Repeat(new Color32(51, 102, 204, 127), 4).ToArray());
                    pixels.Apply();
                    string map = standard ? "_MainTex" : "_BaseMap";
                    source.SetTexture(map, pixels);
                    source.SetTextureScale(map, new Vector2(2, 3));
                    source.SetTextureOffset(map, new Vector2(.25f, .5f));
                    source.SetColor(standard ? "_Color" : "_BaseColor", color);
                    source.SetTexture(standard ? "_BumpMap" : "_NormalMap", pixels);
                    source.SetFloat(standard ? "_BumpScale" : "_NormalScale", .64f);
                    if (standard)
                    {
                        source.SetTexture("_MetallicGlossMap", pixels);
                        source.SetFloat("_GlossMapScale", .67f);
                        source.SetFloat("_Metallic", .34f);
                        source.SetTexture("_EmissionMap", pixels);
                        source.SetColor("_EmissionColor", color);
                    }
                    else
                    {
                        source.SetTexture("metallicRoughnessTexture", pixels);
                        source.SetTexture("occlusionTexture", pixels);
                        source.SetFloat("metallicFactor", .5f);
                        source.SetFloat("roughnessFactor", .75f);
                    }
                    renderer.sharedMaterial = source;
                    ModelSlotTool.EnsureUrpMaterials(probe, "smoke");
                    converted = renderer.sharedMaterial;
                    Check(converted != source && converted.shader.name == "Universal Render Pipeline/Lit" &&
                        source.GetTexture(map) == pixels && converted.GetTexture("_BaseMap") == pixels &&
                        converted.GetColor("_BaseColor") == color &&
                        converted.GetTextureScale("_BaseMap") == new Vector2(2, 3) &&
                        converted.GetTextureOffset("_BaseMap") == new Vector2(.25f, .5f) &&
                        converted.GetTexture("_BumpMap") == pixels && Mathf.Approximately(converted.GetFloat("_BumpScale"), .64f) &&
                        converted.IsKeywordEnabled("_NORMALMAP") && converted.IsKeywordEnabled("_METALLICSPECGLOSSMAP"),
                        "Paint texture/normal or tint conversion " + map);
                    if (standard)
                        Check(converted.GetTexture("_MetallicGlossMap") == pixels && Mathf.Approximately(converted.GetFloat("_Smoothness"), .67f) &&
                            Mathf.Approximately(converted.GetFloat("_Metallic"), .34f) && converted.GetTexture("_EmissionMap") == pixels &&
                            converted.IsKeywordEnabled("_EMISSION"), "Standard gloss, metallic or emission");
                    else
                    {
                        packed = (Texture2D)converted.GetTexture("_MetallicGlossMap");
                        var pixel = packed.GetPixel(0, 0);
                        Check(Mathf.Abs(pixel.r - .4f) < .005f && Mathf.Abs(pixel.a - .7f) < .005f &&
                            Mathf.Abs(pixel.g - .2f) < .005f && converted.GetTexture("_OcclusionMap") == packed,
                            "Incorrect glTF B/G, AO or perceptual smoothness " + pixel);
                    }
                    ModelSlotTool.EnsureUrpMaterials(probe, "smoke");
                    Check(renderer.sharedMaterial == converted, "URP Lit reconverted");
                    Debug.Log($"TinySweet PASS Paint {map}->URP/Lit reference tint UV normal metallic smoothness " +
                        (standard ? "glossScale emission" : "ORM B*.5=R.4 1-G*.75=A.7 AO=.2") + " idempotent");
                }
                finally
                {
                    Object.DestroyImmediate(probe);
                    if (converted && converted != source) Object.DestroyImmediate(converted);
                    if (packed && packed != pixels) Object.DestroyImmediate(packed);
                    Object.DestroyImmediate(source);
                    Object.DestroyImmediate(pixels);
                }
            }
        }

        private static void VerifyPaintImport()
        {
            // A real GLB with UVs and embedded PNGs, independent of local artist files.
            string folder = "Assets/PaintProbe_" + Guid.NewGuid().ToString("N");
            string path = folder + "/paint.glb";
            var image = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
            GameObject instance = null;
            string convertedPath = null;
            bool hadFolder = AssetDatabase.IsValidFolder("Assets/Materials/ImportedPaint");
            try
            {
                image.SetPixels32(Enumerable.Repeat(new Color32(202, 71, 35, 255), 16).ToArray());
                byte[] albedo = image.EncodeToPNG();
                image.SetPixels32(Enumerable.Repeat(new Color32(51, 102, 204, 255), 16).ToArray());
                byte[] orm = image.EncodeToPNG();
                int second = (60 + albedo.Length + 3) & ~3;
                byte[] bin = new byte[(second + orm.Length + 3) & ~3];
                Buffer.BlockCopy(new float[] { 0,0,0, 1,0,0, 0,1,0, 0,0, 1,0, 0,1 }, 0, bin, 0, 60);
                Buffer.BlockCopy(albedo, 0, bin, 60, albedo.Length);
                Buffer.BlockCopy(orm, 0, bin, second, orm.Length);
                string json = @"{
                    ""asset"":{""version"":""2.0""},""scene"":0,""scenes"":[{""nodes"":[0]}],
                    ""nodes"":[{""mesh"":0}],""meshes"":[{""primitives"":[{""attributes"":{""POSITION"":0,""TEXCOORD_0"":1},""material"":0}]}],
                    ""accessors"":[{""bufferView"":0,""componentType"":5126,""type"":""VEC3"",""count"":3,""min"":[0,0,0],""max"":[1,1,0]},
                        {""bufferView"":1,""componentType"":5126,""type"":""VEC2"",""count"":3}],
                    ""materials"":[{""pbrMetallicRoughness"":{""baseColorTexture"":{""index"":0},""metallicRoughnessTexture"":{""index"":1}}}],
                    ""textures"":[{""source"":0},{""source"":1}],
                    ""images"":[{""bufferView"":2,""mimeType"":""image/png""},{""bufferView"":3,""mimeType"":""image/png""}],
                    ""buffers"":[{""byteLength"":SIZE}],""bufferViews"":[
                        {""buffer"":0,""byteLength"":36},{""buffer"":0,""byteOffset"":36,""byteLength"":24},
                        {""buffer"":0,""byteOffset"":60,""byteLength"":ALBEDO},
                        {""buffer"":0,""byteOffset"":SECOND,""byteLength"":ORM}]}"
                    .Replace("SIZE", bin.Length.ToString()).Replace("ALBEDO", albedo.Length.ToString())
                    .Replace("SECOND", second.ToString()).Replace("ORM", orm.Length.ToString());
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(path, WriteGlb(json, bin));
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Check(ModelSlotTool.IsPersistentModelAsset(model), "Paint GLB not imported");
                instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
                var renderer = instance.GetComponentInChildren<Renderer>();
                var original = renderer.sharedMaterial;
                var color = original.GetTexture("baseColorTexture");
                Check(color && original.GetTexture("metallicRoughnessTexture"), "Missing embedded PNGs");
                Debug.Log($"PaintGLB source={original.shader.name} shader={AssetDatabase.GetAssetPath(original.shader)} supported={original.shader.isSupported} pipeline={original.GetTag("RenderPipeline", false, "")}");
                ModelSlotTool.EnsureUrpMaterials(instance, "paint");
                if (renderer.sharedMaterial != original) convertedPath = AssetDatabase.GetAssetPath(renderer.sharedMaterial);
                Check(renderer.sharedMaterial == original && original.GetTexture("baseColorTexture") == color,
                    "Compatible glTFast shader overwritten");
                // Exercise serialization of an upgrade independently of the native glTF shader.
                var legacy = new Material(Shader.Find("Hidden/TinySweet/PaintProbe"));
                legacy.SetTexture("_BaseMap", color);
                legacy.SetTexture("metallicRoughnessTexture", original.GetTexture("metallicRoughnessTexture"));
                AssetDatabase.CreateAsset(legacy, folder + "/legacy.mat");
                AssetDatabase.SaveAssetIfDirty(legacy);
                renderer.sharedMaterial = legacy;
                ModelSlotTool.EnsureUrpMaterials(instance, "paint");
                var upgraded = renderer.sharedMaterial;
                convertedPath = AssetDatabase.GetAssetPath(upgraded);
                Check(upgraded != legacy && !string.IsNullOrEmpty(convertedPath) && upgraded.GetTexture("_BaseMap") == color &&
                    upgraded.GetTexture("_MetallicGlossMap") && AssetDatabase.Contains(upgraded.GetTexture("_MetallicGlossMap")) && PaintMaterial.Upgrade(legacy) == upgraded,
                    "Paint material did not persist or was not reused");
                AssetDatabase.ImportAsset(convertedPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var reloaded = AssetDatabase.LoadAssetAtPath<Material>(convertedPath);
                Check(reloaded.GetTexture("_BaseMap") == color && reloaded.GetTexture("_MetallicGlossMap") != null &&
                    reloaded.IsKeywordEnabled("_METALLICSPECGLOSSMAP"), "Lost painted sub-assets after reimport");
                Debug.Log($"TinySweet PASS PaintGLB glTFast={original.shader.name} embeddedAlbedo+MR sourceIntact persistentMask reuse=True");
            }
            finally
            {
                if (instance) Object.DestroyImmediate(instance);
                Object.DestroyImmediate(image);
                if (!string.IsNullOrEmpty(convertedPath) && convertedPath.StartsWith("Assets/Materials/ImportedPaint/"))
                    AssetDatabase.DeleteAsset(convertedPath);
                if (!hadFolder && Directory.Exists("Assets/Materials/ImportedPaint") &&
                    Directory.GetFileSystemEntries("Assets/Materials/ImportedPaint").Length == 0)
                    AssetDatabase.DeleteAsset("Assets/Materials/ImportedPaint");
                AssetDatabase.DeleteAsset(folder);
            }
        }

        private static void VerifyNeighborhood(ShelterInterior hall, string stage)
        {
            var materials = hall.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Distinct().ToArray();
            foreach (string key in new[] { "ConcreteWall", "ConcreteFloor", "RustedSteel", "BlastGate", "HazardCurb",
                         "WornTarp", "NavyTarp", "AgedWood" })
            {
                var mat = materials.Single(m => m.name == "Mat_" + key);
                Check(mat.shader.name == "Universal Render Pipeline/Lit" && mat.GetTexture("_BaseMap") &&
                    mat.GetTexture("_BumpMap") && mat.GetTexture("_MetallicGlossMap") &&
                    mat.IsKeywordEnabled("_NORMALMAP") && mat.IsKeywordEnabled("_METALLICSPECGLOSSMAP"), "PBR " + key);
            }
            var labels = hall.GetComponentsInChildren<Text>();
            foreach (string title in new[] { "07 号闸门", "林岚厨房", "许禾菜摊", "07-B 宿舍" })
            {
                var label = labels.Single(l => l.text == title);
                Check(label.material.shader.name == "UI/Default" &&
                    Vector3.Dot(label.transform.forward, label.transform.position.normalized) > .6f,
                    "Sign shader/aisle orientation " + title);
            }
            var people = hall.GetComponentsInChildren<ShelterResident>().OrderBy(r => r.Id).ToArray();
            Check(people.Select(r => r.Id).SequenceEqual(Enumerable.Range(1, 6)) &&
                people.Select(r => r.transform.Find("Workwear/Jacket").GetComponent<Renderer>().sharedMaterial.color)
                    .Distinct().Count() == 6, "Neighbor IDs or coats");
            if (Application.isPlaying)
            {
                foreach (var person in people)
                {
                    person.Refresh(SocietyRuntime.Current.World);
                    Check(person.Badge.text.Contains(ExpectedNeighbors[person.Id - 1]) &&
                        person.Badge.text.Contains(SocietyRuntime.Current.World.Routine(person.Id - 1)),
                        "Badge missing " + person.Id);
                }
                foreach (var label in labels)
                {
                    var font = label.font;
                    Check(font != null, "Missing font " + label.text);
                    font.RequestCharactersInTexture(label.text, label.fontSize, label.fontStyle);
                    foreach (char ch in label.text.Where(c => !char.IsWhiteSpace(c)))
                        Check(font.GetCharacterInfo(ch, out var glyph, label.fontSize, label.fontStyle) && glyph.advance > 0,
                            "Missing glyph " + ch);
                }
                Debug.Log($"TinySweet PASS ChineseGlyphs signs=4 badges=6 font={labels[0].font.name} advance>0");
            }
            Debug.Log($"TinySweet PASS Neighborhood_{stage} PBR=8 signs=4 errorShaders=0 coats=6 IDs=1..6");
        }

        // Optional real camera readback in a GPU batch run. Keep captures outside Assets.
        private static IEnumerable CaptureViews(ThirdPersonCamera follow)
        {
            string folder = Environment.GetEnvironmentVariable("TINYSWEET_SMOKE_VIEWS");
            if (string.IsNullOrWhiteSpace(folder)) yield break;
            Directory.CreateDirectory(folder);
            var camera = Camera.main;
            var target = new RenderTexture(1440, 900, 24);
            var frame = new Texture2D(1440, 900, TextureFormat.RGB24, false);
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            follow.enabled = false;
            try
            {
                camera.targetTexture = target;
                foreach (var shot in new[] {
                    ("hall", new Vector3(.3f, 2.2f, 4), new Vector3(0, 2.6f, 16)),
                    ("kitchen", new Vector3(4, 1.65f, 5.5f), new Vector3(10, 1.6f, 5.2f)),
                    ("produce", new Vector3(5.7f, 1.7f, 9.5f), new Vector3(11, 1.7f, 10.4f)),
                    ("dorm", new Vector3(-2, 1.7f, -2), new Vector3(-2, 2, -9)) })
                {
                    camera.transform.position = shot.Item2;
                    camera.transform.LookAt(shot.Item3);
                    yield return null;
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    RenderTexture.active = target;
                    frame.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                    frame.Apply();
                    File.WriteAllBytes(Path.Combine(folder, shot.Item1 + ".png"), frame.EncodeToPNG());
                    RenderTexture.active = active;
                }
                Debug.Log("TinySweet PASS CaptureViews " + folder);
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = active;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(frame);
                follow.enabled = true;
                follow.SnapToTarget();
            }
        }
    }
}
