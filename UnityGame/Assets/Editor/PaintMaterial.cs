using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace TinySweet.UnityGame.Editor
{
    // Converted assets are independent of the imported FBX/glTF sub-assets. In particular,
    // never change the input shader or enable Read/Write on an artist's texture.
    internal sealed class PaintMaterial
    {
        private readonly Material source;
        private readonly SerializedObject saved;

        private PaintMaterial(Material material)
        {
            source = material;
            saved = new SerializedObject(source);
        }

        internal static bool IsCompatible(Material material)
        {
            Shader shader = material.shader;
            if (!shader || shader.name.Contains("Error") || !shader.isSupported) return false;
            // glTFast ships multi-target Shader Graphs. GetTag can return an empty
            // tag for these before the first render, even with a supported URP pass.
            string path = AssetDatabase.GetAssetPath(shader);
            if (path.StartsWith("Packages/com.unity.cloud.gltfast/Runtime/Shader/glTF-", StringComparison.Ordinal) &&
                path.EndsWith(".shadergraph", StringComparison.Ordinal)) return true;
            string tag = material.GetTag("RenderPipeline", false, "");
            return tag == "UniversalPipeline" || tag == "UniversalRenderPipeline" ||
                shader.name.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal);
        }

        internal static Material Upgrade(Material source)
        {
            string path = null;
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long id))
            {
                const string folder = "Assets/Materials/ImportedPaint";
                if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Materials", "ImportedPaint");
                var version = AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(source));
                path = $"{folder}/{guid}_{id}_{version}.mat";
                var cached = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (cached != null && IsCompatible(cached)) return cached;
                if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                    path = AssetDatabase.GenerateUniqueAssetPath(path);
            }

            var result = new PaintMaterial(source).Convert(out Texture2D mask);
            if (path != null)
            {
                // Creating the .mat serializes immediately and drops transient texture
                // references. Bind again after the packed texture has a local file ID.
                bool useOcclusion = mask != null && result.GetTexture("_OcclusionMap") == mask;
                AssetDatabase.CreateAsset(result, path);
                if (mask != null)
                {
                    AssetDatabase.AddObjectToAsset(mask, result);
                    result.SetTexture("_MetallicGlossMap", mask);
                    if (useOcclusion) result.SetTexture("_OcclusionMap", mask);
                }
                EditorUtility.SetDirty(result);
                AssetDatabase.SaveAssetIfDirty(result);
            }
            return result;
        }

        // Missing shaders can retain their serialized properties even when HasProperty is false.
        private SerializedProperty Property(string group, string name)
        {
            var list = saved.FindProperty("m_SavedProperties." + group);
            for (int i = 0; list != null && i < list.arraySize; i++)
            {
                var pair = list.GetArrayElementAtIndex(i);
                if (pair.FindPropertyRelative("first").stringValue == name)
                    return pair.FindPropertyRelative("second");
            }
            return null;
        }

        private float Scalar(float fallback, params string[] names)
        {
            foreach (var name in names)
            {
                if (source.HasProperty(name)) return source.GetFloat(name);
                var value = Property("m_Floats", name);
                if (value != null) return value.floatValue;
            }
            return fallback;
        }

        private Color Tint(Color fallback, params string[] names)
        {
            foreach (var name in names)
            {
                if (source.HasProperty(name)) return source.GetColor(name);
                var value = Property("m_Colors", name);
                if (value != null) return value.colorValue;
            }
            return fallback;
        }

        private Texture Find(params string[] names)
        {
            foreach (var name in names)
            {
                var value = source.HasProperty(name) ? source.GetTexture(name) :
                    Property("m_TexEnvs", name)?.FindPropertyRelative("m_Texture").objectReferenceValue as Texture;
                if (value != null) return value;
            }
            return null;
        }

        private Material Convert(out Texture2D mask)
        {
            var lit = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = source.name + " (URP)" };
            foreach (var name in new[] { "_BaseMap", "_MainTex", "baseColorTexture", "_BaseColorMap", "_BaseColorTexture", "_AlbedoMap" })
            {
                Texture color = Find(name);
                if (!color) continue;
                lit.SetTexture("_BaseMap", color);
                lit.SetTexture("_MainTex", color);
                var env = Property("m_TexEnvs", name);
                if (env != null)
                {
                    lit.SetTextureScale("_BaseMap", env.FindPropertyRelative("m_Scale").vector2Value);
                    lit.SetTextureOffset("_BaseMap", env.FindPropertyRelative("m_Offset").vector2Value);
                }
                break;
            }
            lit.SetColor("_BaseColor", Tint(Color.white, "_BaseColor", "baseColorFactor", "_Color"));
            var normal = Find("_BumpMap", "normalTexture", "_NormalMap", "_NormalTexture");
            if (normal)
            {
                lit.SetTexture("_BumpMap", normal);
                lit.SetFloat("_BumpScale", Scalar(1, "_BumpScale", "normalTexture_scale", "_NormalScale"));
                lit.EnableKeyword("_NORMALMAP");
            }

            var metallicGloss = Find("_MetallicGlossMap", "_MaskMap");
            var orm = Find("metallicRoughnessTexture", "_MetallicRoughnessMap", "_MetallicRoughnessTexture", "_ORMMap");
            var metal = Find("_MetallicMap", "_MetalnessMap", "_MetallicTexture");
            var rough = Find("_RoughnessMap", "_RoughnessTexture");
            var smooth = Find("_SmoothnessMap", "_GlossMap", "_SmoothnessTexture");
            var ao = Find("_OcclusionMap");
            var aoRed = Find("occlusionTexture", "_AOMap", "_ORMMap");
            float metallic = Scalar(orm || metal ? 1 : 0, "metallicFactor", "_MetallicFactor", "_Metallic", "_Metalness");
            float roughness = Scalar(-1, "roughnessFactor", "_RoughnessFactor", "_Roughness");
            float gloss = roughness >= 0 ? 1 - roughness : Scalar(.5f, "_Smoothness", "_Glossiness");
            mask = null;
            if (smooth) gloss = Scalar(1, "_Smoothness", "_Glossiness", "_GlossMapScale");
            if (orm || rough || metal || smooth || aoRed)
            {
                mask = Pack(orm, metal, rough, smooth, aoRed, metallicGloss, metallic, roughness, gloss);
                if (aoRed) ao = mask;
                metallicGloss = mask;
                gloss = 1;
            }
            else if (metallicGloss)
            {
                gloss = Scalar(1, "_GlossMapScale", "_Smoothness");
                if (!ao && Find("_MaskMap")) ao = metallicGloss;
            }
            lit.SetFloat("_Metallic", metallic);
            lit.SetFloat("_Smoothness", gloss);
            if (metallicGloss)
            {
                lit.SetTexture("_MetallicGlossMap", metallicGloss);
                lit.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (Scalar(0, "_SmoothnessTextureChannel") == 1 && !orm && !rough && !smooth)
            {
                lit.SetFloat("_SmoothnessTextureChannel", 1);
                lit.SetFloat("_Smoothness", Scalar(gloss, "_GlossMapScale"));
                lit.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
            if (ao)
            {
                lit.SetTexture("_OcclusionMap", ao);
                lit.SetFloat("_OcclusionStrength", Scalar(1, "_OcclusionStrength", "occlusionTexture_strength"));
                lit.EnableKeyword("_OCCLUSIONMAP");
            }
            var emission = Find("_EmissionMap", "emissiveTexture", "_EmissiveColorMap");
            var radiance = Tint(emission ? Color.white : Color.black, "_EmissionColor", "emissiveFactor", "_EmissiveColor");
            if (emission || radiance.maxColorComponent > 0)
            {
                lit.SetTexture("_EmissionMap", emission);
                lit.SetColor("_EmissionColor", radiance);
                lit.EnableKeyword("_EMISSION");
            }
            lit.SetFloat("_Cull", Scalar(2, "_Cull", "_CullMode"));
            if (source.IsKeywordEnabled("_ALPHATEST_ON") || Scalar(0, "_AlphaClip", "_Mode") == 1)
            {
                lit.SetFloat("_AlphaClip", 1);
                lit.SetFloat("_Cutoff", Scalar(.5f, "_Cutoff", "alphaCutoff"));
                lit.EnableKeyword("_ALPHATEST_ON");
                lit.renderQueue = (int)RenderQueue.AlphaTest;
            }
            if (Scalar(0, "_Surface") == 1 || Scalar(0, "_Mode") >= 2)
            {
                lit.SetFloat("_Surface", 1);
                lit.SetFloat("_SrcBlend", (int)BlendMode.SrcAlpha);
                lit.SetFloat("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                lit.SetFloat("_ZWrite", 0);
                lit.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                lit.SetOverrideTag("RenderType", "Transparent");
                lit.renderQueue = (int)RenderQueue.Transparent;
            }
            return lit;
        }

        // Read in linear space even when the importer has disabled CPU access.
        private static Color32[] Read(Texture map, int width, int height)
        {
            if (!map) return null;
            if (map is Texture2D t && t.isReadable && !t.isDataSRGB && t.width == width && t.height == height)
                return t.GetPixels32();
            var previous = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var copy = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            try
            {
                Graphics.Blit(map, rt);
                RenderTexture.active = rt;
                copy.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(copy);
            }
        }

        private static Texture2D Pack(Texture orm, Texture metal, Texture rough, Texture smooth, Texture ao,
            Texture legacy, float metallic, float roughness, float gloss)
        {
            int w = 1, h = 1;
            foreach (var map in new[] { orm, metal, rough, smooth, ao, legacy })
            {
                if (!map) continue;
                w = Math.Max(w, map.width);
                h = Math.Max(h, map.height);
            }
            var combined = Read(orm, w, h);
            var m = Read(metal, w, h);
            var r = Read(rough, w, h);
            var g = Read(smooth, w, h);
            var o = ao == orm ? combined : Read(ao, w, h);
            var original = Read(legacy, w, h);
            var pixels = new Color32[w * h];
            for (int i = 0; i < pixels.Length; i++)
            {
                // glTF B = metallic, G = roughness. Lit reads R = metallic, A = smoothness.
                float red = combined != null ? metallic * combined[i].b / 255f :
                    m != null ? metallic * m[i].r / 255f : original != null ? original[i].r / 255f : metallic;
                float alpha = combined != null || r != null
                    ? 1 - (roughness < 0 ? 1 : roughness) * (combined != null ? combined[i].g : r[i].r) / 255f
                    : g != null ? gloss * g[i].r / 255f : original != null ? original[i].a / 255f : gloss;
                pixels[i] = new Color(red, o != null ? o[i].r / 255f : 1, 0, alpha);
            }
            var result = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "Metal AO Smoothness" };
            result.SetPixels32(pixels);
            result.Apply();
            return result;
        }
    }
}
