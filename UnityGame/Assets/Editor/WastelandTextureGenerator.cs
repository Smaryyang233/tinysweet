using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TinySweet.UnityGame.Editor
{
    /// <summary>
    /// Deterministically generates compact (256x256) seamless weathered PBR texture sets
    /// (Albedo, Normal, Metallic/Smoothness Mask) and URP Lit materials for the post-apocalyptic wasteland.
    /// </summary>
    public static class WastelandTextureGenerator
    {
        public const string TexturesFolder = "Assets/Textures/Wasteland";
        public const string MaterialsFolder = "Assets/Materials/Wasteland";
        private const int TexSize = 256;

        public sealed class MaterialSet
        {
            public Material ConcreteWall;
            public Material ConcreteFloor;
            public Material ShelterTile;
            public Material RustedSteel;
            public Material BlastGate;
            public Material WastelandGround;
            public Material WornTarp;
            public Material NavyTarp;
            public Material[] Coats;
            public Material AgedWood;
            public Material HazardCurb;
            public Material LampEmissive;
            public Material SurvivorJacket;
            public Material SurvivorGear;
            public Material SurvivorSkin;
            public Material SurvivorBoots;
            public Material BeaconLamp;
        }

        private static Color Pigment(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        private enum SurfacePattern
        {
            ConcreteWall,
            ConcreteFloor,
            ShelterTile,
            RustedSteel,
            BlastGate,
            WastelandGround,
            WornTarp,
            AgedWood,
            HazardCurb
        }

        private struct SurfaceSpec
        {
            public string Key;
            public string MaterialName;
            public SurfacePattern Pattern;
            public int Seed;
            public Color BaseA;
            public Color BaseB;
            public Color Accent;
            public float MetallicMin;
            public float MetallicMax;
            public float SmoothMin;
            public float SmoothMax;
            public float BumpScale;
            public Vector2 Tiling;
        }

        [MenuItem("TinySweet/Materials/Regenerate Wasteland PBR Textures & Materials")]
        public static void RegenerateMenu()
        {
            GenerateAll();
            Debug.Log("TinySweet WastelandTextureGenerator PASS: regenerated all weathered PBR textures and URP materials.");
        }

        public static MaterialSet GenerateAll()
        {
            EnsureFolder(TexturesFolder);
            EnsureFolder(MaterialsFolder);

            var specs = new[]
            {
                new SurfaceSpec
                {
                    Key = "ConcreteWall",
                    MaterialName = "Mat_ConcreteWall",
                    Pattern = SurfacePattern.ConcreteWall,
                    Seed = 1101,
                    BaseA = Pigment(0xaaa799),
                    BaseB = Pigment(0x686e68),
                    Accent = Pigment(0x515e35),
                    MetallicMin = 0.0f, MetallicMax = 0.04f,
                    SmoothMin = 0.08f, SmoothMax = 0.22f,
                    BumpScale = 0.85f,
                    Tiling = new Vector2(1.5f, 1.5f)
                },
                new SurfaceSpec
                {
                    Key = "ConcreteFloor",
                    MaterialName = "Mat_ConcreteFloor",
                    Pattern = SurfacePattern.ConcreteFloor,
                    Seed = 2203,
                    BaseA = Pigment(0x878578),
                    BaseB = Pigment(0x555b58),
                    Accent = Pigment(0x38342c),
                    MetallicMin = 0.0f, MetallicMax = 0.05f,
                    SmoothMin = 0.10f, SmoothMax = 0.26f,
                    BumpScale = 0.90f,
                    Tiling = new Vector2(6f, 6f)
                },
                new SurfaceSpec
                {
                    Key = "ShelterTile",
                    MaterialName = "Mat_ShelterTile",
                    Pattern = SurfacePattern.ShelterTile,
                    Seed = 3307,
                    BaseA = Pigment(0x878272),
                    BaseB = Pigment(0x5d6665),
                    Accent = Pigment(0x383733),
                    MetallicMin = 0.0f, MetallicMax = 0.06f,
                    SmoothMin = 0.14f, SmoothMax = 0.30f,
                    BumpScale = 0.70f,
                    Tiling = new Vector2(5f, 5f)
                },
                new SurfaceSpec
                {
                    Key = "RustedSteel",
                    MaterialName = "Mat_RustedSteel",
                    Pattern = SurfacePattern.RustedSteel,
                    Seed = 4409,
                    BaseA = Pigment(0xd26c34),
                    BaseB = Pigment(0x823826),
                    Accent = Pigment(0x4c4541),
                    MetallicMin = 0.03f, MetallicMax = 0.75f,
                    SmoothMin = 0.14f, SmoothMax = 0.42f,
                    BumpScale = 0.95f,
                    Tiling = new Vector2(2f, 2f)
                },
                new SurfaceSpec
                {
                    Key = "BlastGate",
                    MaterialName = "Mat_BlastGate",
                    Pattern = SurfacePattern.BlastGate,
                    Seed = 5519,
                    BaseA = Pigment(0x61767b),
                    BaseB = Pigment(0x36464e),
                    Accent = Pigment(0xae522d),
                    MetallicMin = 0.14f, MetallicMax = 0.78f,
                    SmoothMin = 0.16f, SmoothMax = 0.40f,
                    BumpScale = 1.15f,
                    Tiling = new Vector2(2f, 2f)
                },
                new SurfaceSpec
                {
                    Key = "WastelandGround",
                    MaterialName = "Mat_WastelandGround",
                    Pattern = SurfacePattern.WastelandGround,
                    Seed = 6637,
                    BaseA = new Color(0.28f, 0.26f, 0.22f, 1f),
                    BaseB = new Color(0.19f, 0.18f, 0.15f, 1f),
                    Accent = new Color(0.24f, 0.21f, 0.17f, 1f),
                    MetallicMin = 0.0f, MetallicMax = 0.02f,
                    SmoothMin = 0.05f, SmoothMax = 0.15f,
                    BumpScale = 1.10f,
                    Tiling = new Vector2(120f, 120f)
                },
                new SurfaceSpec
                {
                    Key = "WornTarp",
                    MaterialName = "Mat_WornTarp",
                    Pattern = SurfacePattern.WornTarp,
                    Seed = 7741,
                    BaseA = Pigment(0x829056),
                    BaseB = Pigment(0x445235),
                    Accent = Pigment(0xb29a69),
                    MetallicMin = 0.0f, MetallicMax = 0.02f,
                    SmoothMin = 0.05f, SmoothMax = 0.14f,
                    BumpScale = 0.75f,
                    Tiling = new Vector2(2f, 2f)
                },
                new SurfaceSpec
                {
                    Key = "AgedWood",
                    MaterialName = "Mat_AgedWood",
                    Pattern = SurfacePattern.AgedWood,
                    Seed = 8861,
                    BaseA = Pigment(0xc18a54),
                    BaseB = Pigment(0x794126),
                    Accent = Pigment(0x4a311b),
                    MetallicMin = 0.0f, MetallicMax = 0.02f,
                    SmoothMin = 0.07f, SmoothMax = 0.18f,
                    BumpScale = 0.90f,
                    Tiling = new Vector2(1.5f, 1.5f)
                },
                new SurfaceSpec
                {
                    Key = "HazardCurb",
                    MaterialName = "Mat_HazardCurb",
                    Pattern = SurfacePattern.HazardCurb,
                    Seed = 9973,
                    BaseA = Pigment(0xe4b341),
                    BaseB = Pigment(0x282726),
                    Accent = Pigment(0x706659),
                    MetallicMin = 0.0f, MetallicMax = 0.05f,
                    SmoothMin = 0.08f, SmoothMax = 0.20f,
                    BumpScale = 0.75f,
                    Tiling = new Vector2(3f, 1f)
                }
            };

            var cloth = Array.Find(specs, s => s.Pattern == SurfacePattern.WornTarp);
            cloth.Key = "NavyTarp";
            cloth.MaterialName = "Mat_NavyTarp";
            cloth.BaseA = Pigment(0x416883);
            cloth.BaseB = Pigment(0x182f49);
            cloth.Accent = Pigment(0x799399);
            cloth.Seed += 31;
            var canvas = cloth;
            canvas.Key = "Canvas";
            canvas.MaterialName = "Mat_Canvas";
            canvas.BaseA = Pigment(0xfbf5e5);
            canvas.BaseB = Pigment(0xbab1a6);
            canvas.Accent = Pigment(0x726755);
            specs = new List<SurfaceSpec>(specs) { cloth, canvas }.ToArray();

            // Step 1: Write deterministic PNG files to disk
            var pendingTexturePaths = new List<(string albedo, string normal, string mask)>(specs.Length);
            foreach (var spec in specs)
            {
                string albedoPath = $"{TexturesFolder}/Tex_{spec.Key}_Albedo.png";
                string normalPath = $"{TexturesFolder}/Tex_{spec.Key}_Normal.png";
                string maskPath = $"{TexturesFolder}/Tex_{spec.Key}_Mask.png";
                WriteSurfaceTextures(spec, albedoPath, normalPath, maskPath);
                pendingTexturePaths.Add((albedoPath, normalPath, maskPath));
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // Step 2: Configure TextureImporters cleanly
            foreach (var paths in pendingTexturePaths)
            {
                ConfigureImporter(paths.albedo, isNormal: false, sRgb: true);
                ConfigureImporter(paths.normal, isNormal: true, sRgb: false);
                ConfigureImporter(paths.mask, isNormal: false, sRgb: false);
            }

            // Step 3: Build URP Lit materials
            var mats = new Dictionary<string, Material>(StringComparer.Ordinal);
            foreach (var spec in specs)
            {
                string albedoPath = $"{TexturesFolder}/Tex_{spec.Key}_Albedo.png";
                string normalPath = $"{TexturesFolder}/Tex_{spec.Key}_Normal.png";
                string maskPath = $"{TexturesFolder}/Tex_{spec.Key}_Mask.png";

                Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
                Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                Texture2D mask = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);

                Material mat = CreateOrUpdatePbrMaterial(
                    $"{MaterialsFolder}/{spec.MaterialName}.mat",
                    Color.white,
                    albedo,
                    normal,
                    mask,
                    spec.BumpScale,
                    metallicFallback: (spec.MetallicMin + spec.MetallicMax) * 0.5f,
                    smoothnessFallback: 1.0f,
                    tiling: spec.Tiling,
                    emissive: null);

                mats[spec.MaterialName] = mat;
            }

            // Practical warm tungsten emissive lamp & muted weathered survivor fallback gear materials
            Texture2D tarpAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/Tex_WornTarp_Albedo.png");
            Texture2D tarpNormal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/Tex_WornTarp_Normal.png");
            Texture2D steelAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/Tex_RustedSteel_Albedo.png");
            Texture2D steelNormal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/Tex_RustedSteel_Normal.png");

            var result = new MaterialSet
            {
                ConcreteWall = mats["Mat_ConcreteWall"],
                ConcreteFloor = mats["Mat_ConcreteFloor"],
                ShelterTile = mats["Mat_ShelterTile"],
                RustedSteel = mats["Mat_RustedSteel"],
                BlastGate = mats["Mat_BlastGate"],
                WastelandGround = mats["Mat_WastelandGround"],
                WornTarp = mats["Mat_WornTarp"],
                AgedWood = mats["Mat_AgedWood"],
                HazardCurb = mats["Mat_HazardCurb"],
                LampEmissive = CreateOrUpdatePbrMaterial(
                    $"{MaterialsFolder}/Mat_LampEmissive.mat",
                    new Color(0.95f, 0.82f, 0.56f, 1f),
                    null, null, null, 0f, 0.05f, 0.35f, Vector2.one,
                    emissive: new Color(2.4f, 1.55f, 0.72f, 1f)),
                SurvivorJacket = CreateOrUpdatePbrMaterial(
                    $"{MaterialsFolder}/Mat_SurvivorJacket.mat",
                    new Color(0.55f, 0.56f, 0.54f, 1f),
                    tarpAlbedo, tarpNormal, null, 0.55f, 0.02f, 0.14f, new Vector2(2f, 2f), null),
                SurvivorGear = CreateOrUpdatePbrMaterial(
                    $"{MaterialsFolder}/Mat_SurvivorGear.mat",
                    new Color(0.62f, 0.64f, 0.56f, 1f),
                    tarpAlbedo, tarpNormal, null, 0.60f, 0.08f, 0.16f, new Vector2(2f, 2f), null),
                SurvivorSkin = CreateOrUpdatePbrMaterial(
                    $"{MaterialsFolder}/Mat_SurvivorSkin.mat",
                    new Color(0.58f, 0.47f, 0.39f, 1f),
                    null, null, null, 0f, 0.0f, 0.18f, Vector2.one, null),
                SurvivorBoots = CreateOrUpdatePbrMaterial(
                    $"{MaterialsFolder}/Mat_SurvivorBoots.mat",
                    new Color(0.42f, 0.40f, 0.38f, 1f),
                    steelAlbedo, steelNormal, null, 0.45f, 0.12f, 0.20f, new Vector2(1f, 1f), null),
                BeaconLamp = CreateOrUpdatePbrMaterial(
                    $"{MaterialsFolder}/Mat_BeaconLamp.mat",
                    new Color(0.70f, 0.54f, 0.30f, 1f),
                    null, null, null, 0f, 0.10f, 0.35f, Vector2.one,
                    emissive: new Color(1.35f, 0.85f, 0.35f, 1f))
            };

            result.NavyTarp = mats["Mat_NavyTarp"];
            int[] dyes = { 0xc55435, 0x81a357, 0x457fa6, 0xe1a13c, 0xe4e5d6, 0x804865 };
            result.Coats = new Material[dyes.Length];
            var fabric = mats["Mat_Canvas"];
            for (int i = 0; i < dyes.Length; i++)
                result.Coats[i] = CreateOrUpdatePbrMaterial($"{MaterialsFolder}/Mat_Coat_{i+1}.mat", Pigment(dyes[i]),
                    (Texture2D)fabric.GetTexture("_BaseMap"), (Texture2D)fabric.GetTexture("_BumpMap"),
                    (Texture2D)fabric.GetTexture("_MetallicGlossMap"), .58f, 0, 1, Vector2.one, null);

            AssetDatabase.SaveAssets();
            return result;
        }

        private static void WriteSurfaceTextures(SurfaceSpec spec, string albedoPath, string normalPath, string maskPath)
        {
            var albedoColors = new Color32[TexSize * TexSize];
            var maskColors = new Color32[TexSize * TexSize];
            var heights = new float[TexSize * TexSize];

            for (int y = 0; y < TexSize; y++)
            {
                float v = y / (float)TexSize;
                for (int x = 0; x < TexSize; x++)
                {
                    float u = x / (float)TexSize;
                    float nCoarse = PeriodicFbm(u, v, 4, 3, spec.Seed);
                    float nFine = PeriodicFbm(u, v, 16, 3, spec.Seed + 97);
                    float nMicro = PeriodicValueNoise(u * 48f, v * 48f, 48, spec.Seed + 211);

                    float h = nCoarse * 0.55f + nFine * 0.32f + nMicro * 0.13f;
                    Color col = Color.Lerp(spec.BaseB, spec.BaseA, Mathf.Clamp01(nCoarse * 0.72f + nFine * 0.28f));
                    float metalT = nFine;
                    float smoothT = 0.5f * (1f - nFine) + 0.5f * nCoarse;

                    switch (spec.Pattern)
                    {
                        case SurfacePattern.ConcreteWall:
                        {
                            // Horizontal formwork seam + vertical rain streaks + tie holes
                            float seamY = Mathf.Abs(((v * 2f) % 1f) - 0.5f);
                            float seam = seamY > 0.485f ? 1f : 0f;
                            float streak = PeriodicFbm(u * 6f, v, 12, 2, spec.Seed + 313);
                            float wet = Mathf.InverseLerp(.46f, .78f, .65f * streak + .35f * nCoarse);
                            float grime = wet * .48f + Mathf.InverseLerp(.62f, .74f, h + seam * .1f) * .68f;
                            smoothT = wet;
                            col *= 1f - .23f * wet;
                            col = Color.Lerp(col, spec.Accent, grime + seam * 0.45f);
                            // Tie holes in 2x2 grid
                            float gx = ((u * 2f) % 1f) - 0.5f;
                            float gy = ((v * 2f) % 1f) - 0.5f;
                            float dHole = Mathf.Sqrt(gx * gx + gy * gy);
                            if (dHole < 0.032f)
                            {
                                col *= 0.45f;
                                h -= 0.35f;
                            }
                            h -= seam * 0.25f;
                            break;
                        }
                        case SurfacePattern.ConcreteFloor:
                        {
                            // Slab expansion joints + oil stains + fine aggregate
                            float jx = Mathf.Abs(((u * 2f) % 1f) - 0.5f);
                            float jy = Mathf.Abs(((v * 2f) % 1f) - 0.5f);
                            float joint = (jx > 0.488f || jy > 0.488f) ? 1f : 0f;
                            float oil = Mathf.InverseLerp(0.62f, 0.85f, PeriodicFbm(u, v, 3, 2, spec.Seed + 419));
                            col = Color.Lerp(col, spec.Accent, oil * 0.50f + joint * 0.52f);
                            h -= joint * 0.32f;
                            smoothT = Mathf.Lerp(smoothT, 0.85f, oil * 0.55f);
                            break;
                        }
                        case SurfacePattern.ShelterTile:
                        {
                            float tx = Mathf.Abs(((u * 4f) % 1f) - 0.5f);
                            float ty = Mathf.Abs(((v * 4f) % 1f) - 0.5f);
                            float grout = (tx > 0.468f || ty > 0.468f) ? 1f : 0f;
                            int cellX = Mathf.FloorToInt(u * 4f);
                            int cellY = Mathf.FloorToInt(v * 4f);
                            float tileVar = Hash2(cellX, cellY, spec.Seed + 503);
                            col = Color.Lerp(spec.BaseB, spec.BaseA, Mathf.Clamp01(0.25f + tileVar * 0.55f + (nFine - 0.5f) * 0.35f));
                            col = Color.Lerp(col, spec.Accent, grout * 0.65f);
                            h = h * 0.6f - grout * 0.30f;
                            smoothT = Mathf.Lerp(smoothT, 0.1f, grout);
                            break;
                        }
                        case SurfacePattern.RustedSteel:
                        {
                            float brush = PeriodicValueNoise(u * 8f, v * 64f, 64, spec.Seed + 607);
                            float rustMask = Mathf.InverseLerp(0.53f, 0.69f, h);
                            col = Color.Lerp(col, spec.Accent, rustMask * 0.82f);
                            col *= 0.90f + 0.16f * brush;
                            metalT = Mathf.Lerp(0.05f, 0.95f, rustMask);
                            smoothT = Mathf.Lerp(0.18f, 0.80f, rustMask);
                            h = h * 0.55f + rustMask * 0.25f + brush * 0.10f;
                            break;
                        }
                        case SurfacePattern.BlastGate:
                        {
                            // Heavy corrugated steel panels + rivet bands + rust patches
                            float rib = Mathf.Sin(v * Mathf.PI * 16f) * 0.5f + 0.5f;
                            float panelSeam = Mathf.Abs(((u * 2f) % 1f) - 0.5f) > 0.48f ? 1f : 0f;
                            float rustMask = Mathf.InverseLerp(0.56f, 0.80f, nCoarse * 0.65f + nFine * 0.35f);
                            col = Color.Lerp(spec.BaseB, spec.BaseA, 0.35f + 0.65f * rib);
                            col = Color.Lerp(col, spec.Accent, rustMask * 0.78f);
                            col *= 1f - panelSeam * 0.38f;
                            metalT = Mathf.Lerp(0.92f, 0.15f, rustMask);
                            smoothT = Mathf.Lerp(0.72f, 0.15f, rustMask);
                            h = rib * 0.52f + nFine * 0.28f - panelSeam * 0.35f;
                            break;
                        }
                        case SurfacePattern.WastelandGround:
                        {
                            float gravel = PeriodicValueNoise(u * 32f, v * 32f, 32, spec.Seed + 709);
                            float crackRidge = 1f - Mathf.Abs(PeriodicFbm(u, v, 8, 2, spec.Seed + 733) * 2f - 1f);
                            float crack = Mathf.SmoothStep(0.86f, 0.97f, crackRidge);
                            col = Color.Lerp(col, spec.Accent, gravel * 0.40f);
                            col *= 1f - crack * 0.32f;
                            h = nCoarse * 0.45f + gravel * 0.35f - crack * 0.30f;
                            break;
                        }
                        case SurfacePattern.WornTarp:
                        {
                            float weaveX = Mathf.Sin(u * Mathf.PI * 64f) * 0.5f + 0.5f;
                            float weaveY = Mathf.Sin(v * Mathf.PI * 64f) * 0.5f + 0.5f;
                            float weave = (weaveX * 0.5f + weaveY * 0.5f);
                            float fold = PeriodicFbm(u * 2f, v * 3f, 4, 2, spec.Seed + 811);
                            col = Color.Lerp(col, spec.Accent, (1f - fold) * 0.32f);
                            col *= 0.92f + 0.14f * weave;
                            h = fold * 0.55f + weave * 0.25f + nFine * 0.20f;
                            break;
                        }
                        case SurfacePattern.AgedWood:
                        {
                            float plankCoord = (v * 6f) % 1f;
                            float plankSeam = (plankCoord < 0.04f || plankCoord > 0.96f) ? 1f : 0f;
                            int plankId = Mathf.FloorToInt(v * 6f);
                            float plankTone = Hash2(plankId, 17, spec.Seed + 907);
                            float grain = PeriodicFbm(u, v * 12f + plankTone * 3f, 8, 3, spec.Seed + 919);
                            col = Color.Lerp(spec.BaseB, spec.BaseA, Mathf.Clamp01(0.20f + plankTone * 0.35f + grain * 0.45f));
                            col = Color.Lerp(col, spec.Accent, plankSeam * 0.70f);
                            h = grain * 0.55f + nMicro * 0.15f - plankSeam * 0.38f;
                            break;
                        }
                        case SurfacePattern.HazardCurb:
                        {
                            float diag = ((u * 4f + v * 2f) % 1f);
                            bool isYellow = diag < 0.5f;
                            float chip = Mathf.InverseLerp(0.58f, 0.74f, nFine * 0.6f + nMicro * 0.4f);
                            Color stripeCol = isYellow ? spec.BaseA : spec.BaseB;
                            col = Color.Lerp(stripeCol, spec.Accent, chip * 0.72f);
                            col *= 0.84f + 0.24f * nCoarse;
                            h = nCoarse * 0.45f + nFine * 0.35f - chip * 0.22f;
                            break;
                        }
                    }

                    if (spec.Pattern != SurfacePattern.WastelandGround)
                    {
                        float grit = Hash2(x, y, spec.Seed) - .5f;
                        col *= 1f + grit * .15f + (nMicro - .5f) * .21f;
                        h += grit * .035f;
                    }
                    int idx = y * TexSize + x;
                    heights[idx] = Mathf.Clamp01(h);
                    albedoColors[idx] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(col.r * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(col.g * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(col.b * 255f), 0, 255),
                        255);

                    float metallic = Mathf.Lerp(spec.MetallicMin, spec.MetallicMax, Mathf.Clamp01(metalT));
                    float smooth = Mathf.Lerp(spec.SmoothMin, spec.SmoothMax, Mathf.Clamp01(smoothT));
                    byte mByte = (byte)Mathf.Clamp(Mathf.RoundToInt(metallic * 255f), 0, 255);
                    byte sByte = (byte)Mathf.Clamp(Mathf.RoundToInt(smooth * 255f), 0, 255);
                    maskColors[idx] = new Color32(mByte, mByte, mByte, sByte);
                }
            }

            // Build tangent-space normal map from seamless heightfield (Sobel filter)
            var normalColors = new Color32[TexSize * TexSize];
            const float strength = 3.2f;
            for (int y = 0; y < TexSize; y++)
            {
                int ym = (y - 1 + TexSize) % TexSize;
                int yp = (y + 1) % TexSize;
                for (int x = 0; x < TexSize; x++)
                {
                    int xm = (x - 1 + TexSize) % TexSize;
                    int xp = (x + 1) % TexSize;

                    float hL = heights[y * TexSize + xm];
                    float hR = heights[y * TexSize + xp];
                    float hD = heights[ym * TexSize + x];
                    float hU = heights[yp * TexSize + x];

                    Vector3 n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1.0f).normalized;
                    normalColors[y * TexSize + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f), 0, 255),
                        255);
                }
            }

            SavePng(albedoPath, albedoColors, linear: false);
            SavePng(normalPath, normalColors, linear: true);
            SavePng(maskPath, maskColors, linear: true);
        }

        private static void SavePng(string assetPath, Color32[] pixels, bool linear)
        {
            var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false, linear);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            string fullPath = Path.GetFullPath(assetPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllBytes(fullPath, png);
        }

        private static void ConfigureImporter(string assetPath, bool isNormal, bool sRgb)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            bool dirty = false;
            TextureImporterType targetType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != targetType) { importer.textureType = targetType; dirty = true; }
            if (importer.sRGBTexture != sRgb) { importer.sRGBTexture = sRgb; dirty = true; }
            if (importer.wrapMode != TextureWrapMode.Repeat) { importer.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; dirty = true; }
            if (importer.anisoLevel != 4) { importer.anisoLevel = 4; dirty = true; }
            if (importer.maxTextureSize != 512) { importer.maxTextureSize = 512; dirty = true; }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        private static Material CreateOrUpdatePbrMaterial(
            string assetPath,
            Color baseColor,
            Texture2D albedo,
            Texture2D normal,
            Texture2D mask,
            float bumpScale,
            float metallicFallback,
            float smoothnessFallback,
            Vector2 tiling,
            Color? emissive)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                throw new InvalidOperationException("Shader 'Universal Render Pipeline/Lit' not found.");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_MainTex", albedo);
            mat.SetTextureScale("_BaseMap", tiling);

            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }

            if (mask != null)
            {
                mat.SetTexture("_MetallicGlossMap", mask);
                mat.SetTextureScale("_MetallicGlossMap", tiling);
                mat.SetFloat("_Metallic", 1.0f);
                mat.SetFloat("_Smoothness", smoothnessFallback);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                mat.SetTexture("_MetallicGlossMap", null);
                mat.SetFloat("_Metallic", metallicFallback);
                mat.SetFloat("_Smoothness", smoothnessFallback);
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            }

            if (emissive.HasValue)
            {
                mat.SetColor("_EmissionColor", emissive.Value);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.SetColor("_EmissionColor", Color.black);
                mat.DisableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static float PeriodicFbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f;
            float amp = 0.5f;
            float norm = 0f;
            int period = basePeriod;

            for (int i = 0; i < octaves; i++)
            {
                sum += PeriodicValueNoise(u * period, v * period, period, seed + i * 53) * amp;
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }

            return norm > 0f ? sum / norm : 0f;
        }

        private static float PeriodicValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float tx = x - x0;
            float ty = y - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);

            int ix0 = Mod(x0, period);
            int iy0 = Mod(y0, period);
            int ix1 = (ix0 + 1) % period;
            int iy1 = (iy0 + 1) % period;

            float c00 = Hash2(ix0, iy0, seed);
            float c10 = Hash2(ix1, iy0, seed);
            float c01 = Hash2(ix0, iy1, seed);
            float c11 = Hash2(ix1, iy1, seed);

            float a = Mathf.Lerp(c00, c10, tx);
            float b = Mathf.Lerp(c01, c11, tx);
            return Mathf.Lerp(a, b, ty);
        }

        private static int Mod(int value, int period)
        {
            int r = value % period;
            return r < 0 ? r + period : r;
        }

        private static float Hash2(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath))
            {
                return;
            }

            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
