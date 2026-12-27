using System;
using System.Collections;
using System.IO;
using System.Linq;
using TinySweet.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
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
            VerifyPaintImport("BLEND");
            VerifyPaintImport("MASK");
        }

        private static void VerifyPaintImport(string alphaMode)
        {
            // A real GLB with UVs and embedded PNGs, independent of local artist files.
            string folder = "Assets/PaintProbe_" + Guid.NewGuid().ToString("N");
            string path = folder + "/paint.glb";
            var previousSelection = Selection.activeObject;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var image = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
            string convertedPath = null;
            bool hadFolder = AssetDatabase.IsValidFolder("Assets/Materials/ImportedPaint");
            try
            {
                image.SetPixels32(Enumerable.Repeat(new Color32(202, 71, 35, 186), 16).ToArray());
                byte[] albedo = image.EncodeToPNG();
                image.SetPixels32(Enumerable.Repeat(new Color32(51, 102, 204, 255), 16).ToArray());
                byte[] orm = image.EncodeToPNG();
                image.SetPixels32(Enumerable.Repeat(new Color32(151, 128, 253, 255), 16).ToArray());
                byte[] normal = image.EncodeToPNG();
                int second = (60 + albedo.Length + 3) & ~3;
                int third = (second + orm.Length + 3) & ~3;
                byte[] bin = new byte[(third + normal.Length + 3) & ~3];
                Buffer.BlockCopy(new float[] { 0,0,0, 1,0,0, 0,1,0, 0,0, 1,0, 0,1 }, 0, bin, 0, 60);
                Buffer.BlockCopy(albedo, 0, bin, 60, albedo.Length);
                Buffer.BlockCopy(orm, 0, bin, second, orm.Length);
                Buffer.BlockCopy(normal, 0, bin, third, normal.Length);
                string json = @"{
                    ""asset"":{""version"":""2.0""},""scene"":0,""scenes"":[{""nodes"":[0]}],
                    ""nodes"":[{""mesh"":0}],""meshes"":[{""primitives"":[{""attributes"":{""POSITION"":0,""TEXCOORD_0"":1},""material"":0}]}],
                    ""accessors"":[{""bufferView"":0,""componentType"":5126,""type"":""VEC3"",""count"":3,""min"":[0,0,0],""max"":[1,1,0]},
                        {""bufferView"":1,""componentType"":5126,""type"":""VEC2"",""count"":3}],
                    ""extensionsUsed"":[""KHR_texture_transform""],
                    ""materials"":[{""name"":""Painted"",""alphaMode"":""MODE"",""alphaCutoff"":0.36,""doubleSided"":true,
                        ""normalTexture"":{""index"":2,""scale"":0.72,UV},
                        ""occlusionTexture"":{""index"":1,""strength"":0.68,UV},
                        ""pbrMetallicRoughness"":{""baseColorFactor"":[0.4,0.6,0.8,0.65],""metallicFactor"":0.5,""roughnessFactor"":0.75,
                        ""baseColorTexture"":{""index"":0,UV},""metallicRoughnessTexture"":{""index"":1,UV}}}],
                    ""textures"":[{""source"":0},{""source"":1},{""source"":2}],
                    ""images"":[{""bufferView"":2,""mimeType"":""image/png""},{""bufferView"":3,""mimeType"":""image/png""},
                        {""bufferView"":4,""mimeType"":""image/png""}],
                    ""buffers"":[{""byteLength"":SIZE}],""bufferViews"":[
                        {""buffer"":0,""byteLength"":36},{""buffer"":0,""byteOffset"":36,""byteLength"":24},
                        {""buffer"":0,""byteOffset"":60,""byteLength"":ALBEDO},
                        {""buffer"":0,""byteOffset"":SECOND,""byteLength"":ORM},
                        {""buffer"":0,""byteOffset"":THIRD,""byteLength"":NORMAL}]}"
                    .Replace("MODE", alphaMode)
                    .Replace("UV", @"""extensions"":{""KHR_texture_transform"":{""offset"":[0.125,0.25],""scale"":[2,0.5]}}")
                    .Replace("THIRD", third.ToString()).Replace("NORMAL", normal.Length.ToString())
                    .Replace("SIZE", bin.Length.ToString()).Replace("ALBEDO", albedo.Length.ToString())
                    .Replace("SECOND", second.ToString()).Replace("ORM", orm.Length.ToString());
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(path, WriteGlb(json, bin));
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Check(ModelSlotTool.IsPersistentModelAsset(model), "Paint GLB not imported");
                var original = model.GetComponentInChildren<Renderer>().sharedMaterial;
                var originalShader = original.shader;
                Check(originalShader.name.Contains("glTF-pbrMetallicRoughness"), "Expected glTFast PBR import shader");
                var albedoSource = original.GetTexture("baseColorTexture");
                var normalSource = original.GetTexture("normalTexture");
                var ormSource = original.GetTexture("metallicRoughnessTexture");
                Check(original.renderQueue == (alphaMode == "MASK" ? 2450 : 3000), "Unexpected GLB alpha mode");
                Check(albedoSource && normalSource && ormSource && original.GetTexture("occlusionTexture") == ormSource,
                    "Missing embedded GLB textures");

                ModelSlotTool.EnsureUrpMaterials(model, "asset-guard");
                Check(model.GetComponentInChildren<Renderer>().sharedMaterial == original, "Modified persistent GLB prefab");
                var slot = new GameObject("SmokeSlot").AddComponent<ModelSlot>();
                var placeholder = GameObject.CreatePrimitive(PrimitiveType.Cube);
                placeholder.transform.SetParent(slot.transform, false);
                slot.Configure("paint", ModelSlotCategory.Prop, placeholder.transform, null);
                Check(ModelSlotTool.ReplaceSlotWithAsset(slot, path), "GLB slot replacement failed");
                var upgraded = slot.CustomModelRoot.GetComponentInChildren<Renderer>().sharedMaterial;
                convertedPath = AssetDatabase.GetAssetPath(upgraded);
                Check(upgraded != original && convertedPath.StartsWith("Assets/Materials/ImportedPaint/"),
                    "Paint slot did not receive a persistent converted material");
                VerifyLitRenderer(slot.CustomModelRoot, original, upgraded);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Check(!slot.IsReplaced && placeholder.GetComponent<Renderer>().enabled && slot.SourceAssetPath == "",
                    "Paint slot grouped Undo failed");
                Check(ModelSlotTool.ReplaceSlotWithAsset(slot, path), "Repeat GLB replacement failed");
                VerifyLitRenderer(slot.CustomModelRoot, original, upgraded);

                var player = new GameObject("SmokePlayer").AddComponent<ThirdPersonController>();
                var mount = new GameObject("CharacterModelMount").transform;
                mount.SetParent(player.transform, false);
                var rootAnimator = player.gameObject.AddComponent<Animator>();
                player.Configure(null, mount, null, rootAnimator);
                Selection.activeObject = model;
                ModelSlotTool.ApplySelectedCharacterModelToPlayer();
                VerifyLitRenderer(player.CharacterModelMount, original, upgraded);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Check(mount.childCount == 0 && rootAnimator.enabled && player.BoundAnimator == rootAnimator,
                    "Paint character grouped Undo failed");
                Selection.activeObject = model;
                ModelSlotTool.ApplySelectedCharacterModelToPlayer();
                VerifyLitRenderer(player.CharacterModelMount, original, upgraded);
                Check(original.shader == originalShader && model.GetComponentInChildren<Renderer>().sharedMaterial == original &&
                    original.GetTexture("baseColorTexture") == albedoSource && original.GetTexture("normalTexture") == normalSource &&
                    original.GetTexture("metallicRoughnessTexture") == ormSource, "Paint import source changed");

                string scenePath = folder + "/mounted.unity";
                Check(EditorSceneManager.SaveScene(scene, scenePath), "Cannot save painted mounts");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                const ImportAssetOptions force = ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate;
                AssetDatabase.ImportAsset(path, force);
                AssetDatabase.ImportAsset(convertedPath, force);
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                var reloaded = AssetDatabase.LoadAssetAtPath<Material>(convertedPath);
                var imported = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<Renderer>().sharedMaterial;
                Check(imported.shader == originalShader && reloaded && PaintMaterial.Upgrade(imported) == reloaded,
                    "Paint source or conversion cache changed after reimport");
                VerifyLitRenderer(Object.FindFirstObjectByType<ModelSlot>().CustomModelRoot, imported, reloaded);
                VerifyLitRenderer(Object.FindFirstObjectByType<ThirdPersonController>().CharacterModelMount, imported, reloaded);
                Debug.Log($"TinySweet PASS PaintGLB {alphaMode} source={imported.shader.name} sourceIntact=True slot+player={reloaded.shader.name} " +
                    "albedo+normalRef tint UV_ST ORM=.4/.2/.7 doubleSided Undo=2 reuse reimport sceneReload");
            }
            finally
            {
                Selection.activeObject = previousSelection;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (image) Object.DestroyImmediate(image);
                if (!string.IsNullOrEmpty(convertedPath) && convertedPath.StartsWith("Assets/Materials/ImportedPaint/"))
                    AssetDatabase.DeleteAsset(convertedPath);
                if (!hadFolder && Directory.Exists("Assets/Materials/ImportedPaint") &&
                    Directory.GetFileSystemEntries("Assets/Materials/ImportedPaint").Length == 0)
                    AssetDatabase.DeleteAsset("Assets/Materials/ImportedPaint");
                AssetDatabase.DeleteAsset(folder);
            }
        }

        private static void VerifyLitRenderer(Transform mount, Material source, Material expected)
        {
            var material = mount.GetComponentInChildren<Renderer>().sharedMaterial;
            Check(material && material == expected && material.shader.name == "Universal Render Pipeline/Lit",
                $"Final renderer {mount.name} expected URP/Lit, got {material?.shader?.name}");
            Check(material.GetTexture("_BaseMap") == source.GetTexture("baseColorTexture") &&
                material.GetTexture("_BumpMap") == source.GetTexture("normalTexture") &&
                material.GetColor("_BaseColor") == source.GetColor("baseColorFactor") &&
                Mathf.Approximately(material.GetFloat("_BumpScale"), .72f) && material.IsKeywordEnabled("_NORMALMAP"),
                "Paint GLB color or normal reference/scale mismatch");
            Check(material.GetTextureScale("_BaseMap") == new Vector2(2, .5f) &&
                material.GetTextureOffset("_BaseMap") == new Vector2(.125f, .25f), "KHR_texture_transform UV mismatch");
            var mask = (Texture2D)material.GetTexture("_MetallicGlossMap");
            Check(mask && AssetDatabase.Contains(mask) && material.GetTexture("_OcclusionMap") == mask &&
                material.IsKeywordEnabled("_METALLICSPECGLOSSMAP") && material.IsKeywordEnabled("_OCCLUSIONMAP") &&
                Mathf.Approximately(material.GetFloat("_OcclusionStrength"), .68f) &&
                Mathf.Approximately(material.GetFloat("_Smoothness"), 1), "Missing persisted metallic/occlusion masks");
            Color pixel = mask.GetPixel(0, 0);
            Check(Mathf.Abs(pixel.r - .4f) < .015f && Mathf.Abs(pixel.g - .2f) < .015f &&
                Mathf.Abs(pixel.a - .7f) < .015f, "Paint GLB packed mask " + pixel);
            Check(material.GetFloat("_Cull") == 0 && Mathf.Approximately(material.GetColor("_BaseColor").a, .65f),
                "GLB double-sided or alpha factor lost");
            if (source.renderQueue == 2450)
            {
                Check(material.GetFloat("_Surface") == 0 && material.GetFloat("_ZWrite") == 1 &&
                    material.renderQueue == 2450 && material.IsKeywordEnabled("_ALPHATEST_ON") &&
                    Mathf.Approximately(material.GetFloat("_Cutoff"), .36f) &&
                    material.GetTag("RenderType", false) == "TransparentCutout", "GLB mask or alpha cutoff lost");
                return;
            }
            Check(material.GetFloat("_Surface") == 1 && material.GetFloat("_ZWrite") == 0 &&
                material.renderQueue == 3000 &&
                material.GetFloat("_SrcBlend") == (int)UnityEngine.Rendering.BlendMode.SrcAlpha &&
                material.GetFloat("_DstBlend") == (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha &&
                material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") && material.GetTag("RenderType", false) == "Transparent",
                "GLB transparency or double-sided state lost");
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
