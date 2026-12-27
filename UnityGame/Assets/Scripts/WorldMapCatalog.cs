using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinySweet.UnityGame
{
    [Serializable]
    public readonly struct SettlementLocation
    {
        public readonly int Index;
        public readonly string Id;
        public readonly string Name;
        public readonly string RegionTag;
        public readonly Vector3 WorldPosition;
        public readonly string SceneAssetPath;
        public readonly float LoadRadius;
        public readonly float UnloadRadius;
        public readonly Color BeaconTint;

        public bool HasSceneAsset => !string.IsNullOrWhiteSpace(SceneAssetPath);

        public SettlementLocation(
            int index,
            string id,
            string name,
            string regionTag,
            Vector3 worldPosition,
            string sceneAssetPath,
            float loadRadius,
            float unloadRadius,
            Color beaconTint)
        {
            Index = index;
            Id = id;
            Name = name;
            RegionTag = regionTag;
            WorldPosition = worldPosition;
            SceneAssetPath = sceneAssetPath ?? string.Empty;
            LoadRadius = loadRadius;
            UnloadRadius = unloadRadius;
            BeaconTint = beaconTint;
        }
    }

    /// <summary>
    /// Authoritative open-world layout catalog for all 12 settlements (00..11).
    /// Settlement 00 (第七避难所) sits at world origin (0, 0, 0) and streams in additively.
    /// Settlements 01..11 hold large-map wasteland coordinates and null-safe future sub-scene slots.
    /// </summary>
    public static class WorldMapCatalog
    {
        public const string MasterScenePath = "Assets/Scenes/WorldMap_Master.unity";
        public const string Shelter07ScenePath = "Assets/Scenes/Settlements/Settlement_00_Shelter07.unity";

        private static readonly SettlementLocation[] Entries =
        {
            new SettlementLocation(
                0, "settlement_00", "第七避难所", "地下加固掩体",
                new Vector3(0f, 0f, 0f),
                Shelter07ScenePath,
                loadRadius: 140f, unloadRadius: 185f,
                new Color(0.68f, 0.46f, 0.24f, 1f)),
            new SettlementLocation(
                1, "settlement_01", "白桦港", "东北废港码区",
                new Vector3(260f, 0f, 210f),
                string.Empty,
                loadRadius: 140f, unloadRadius: 185f,
                new Color(0.36f, 0.48f, 0.54f, 1f)),
            new SettlementLocation(
                2, "settlement_02", "锈铁镇", "西北工业焦炉区",
                new Vector3(-310f, 0f, 240f),
                string.Empty,
                loadRadius: 140f, unloadRadius: 185f,
                new Color(0.56f, 0.34f, 0.22f, 1f)),
            new SettlementLocation(
                3, "settlement_03", "河谷农场", "东南干涸灌渠",
                new Vector3(220f, 0f, -310f),
                string.Empty,
                loadRadius: 140f, unloadRadius: 185f,
                new Color(0.42f, 0.48f, 0.34f, 1f)),
            new SettlementLocation(
                4, "settlement_04", "冻土站", "北境废弃铁路枢纽",
                new Vector3(-110f, 0f, 540f),
                string.Empty,
                loadRadius: 140f, unloadRadius: 185f,
                new Color(0.48f, 0.56f, 0.60f, 1f)),
            new SettlementLocation(
                5, "settlement_05", "风车坡", "东麓残损风电脊",
                new Vector3(470f, 0f, -90f),
                string.Empty,
                loadRadius: 140f, unloadRadius: 185f,
                new Color(0.58f, 0.52f, 0.36f, 1f)),
            new SettlementLocation(
                6, "settlement_06", "红砂驿", "西南红土公路站",
                new Vector3(-460f, 0f, -260f),
                string.Empty,
                loadRadius: 140f, unloadRadius: 185f,
                new Color(0.60f, 0.36f, 0.26f, 1f)),
            new SettlementLocation(
                7, "settlement_07", "海盐岬", "远东盐碱礁岸",
                new Vector3(640f, 0f, 340f),
                string.Empty,
                loadRadius: 140f, unloadRadius: 185f,
                new Color(0.38f, 0.50f, 0.50f, 1f)),
            new SettlementLocation(
                8, "settlement_08", "星漠绿洲", "东南裂谷蓄水池",
                new Vector3(510f, 0f, -540f),
                string.Empty,
                loadRadius: 140f, unloadRadius: 185f,
                new Color(0.62f, 0.54f, 0.34f, 1f)),
            new SettlementLocation(
                9, "settlement_09", "青铜市", "南向旧冶炼集镇",
                new Vector3(-230f, 0f, -610f),
                string.Empty,
                loadRadius: 140f, unloadRadius: 185f,
                new Color(0.54f, 0.42f, 0.28f, 1f)),
            new SettlementLocation(
                10, "settlement_10", "松岭堡", "西境高地哨堡",
                new Vector3(-660f, 0f, 120f),
                string.Empty,
                loadRadius: 140f, unloadRadius: 185f,
                new Color(0.38f, 0.46f, 0.38f, 1f)),
            new SettlementLocation(
                11, "settlement_11", "金合欢营", "远南荒原帐篷营",
                new Vector3(80f, 0f, -740f),
                string.Empty,
                loadRadius: 140f, unloadRadius: 185f,
                new Color(0.58f, 0.46f, 0.28f, 1f))
        };

        public static IReadOnlyList<SettlementLocation> Settlements => Entries;

        public static SettlementLocation GetSettlement(int index)
        {
            if (index < 0 || index >= Entries.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index), $"Settlement index {index} out of range 0..{Entries.Length - 1}");
            }

            return Entries[index];
        }

        public static int FindNearest(Vector3 worldPos, out float planarDistance)
        {
            int bestIndex = 0;
            float bestSq = float.PositiveInfinity;
            for (int i = 0; i < Entries.Length; i++)
            {
                Vector3 delta = Entries[i].WorldPosition - worldPos;
                delta.y = 0f;
                float sq = delta.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    bestIndex = i;
                }
            }

            planarDistance = Mathf.Sqrt(bestSq);
            return bestIndex;
        }
    }
}
