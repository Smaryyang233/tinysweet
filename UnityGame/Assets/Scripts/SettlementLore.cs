using System;
using System.IO;
using System.Linq;
using TinySweet.Sim;
using UnityEngine;

namespace TinySweet.UnityGame
{
    [Serializable]
    public sealed class SettlementLore
    {
        [Serializable]
        public sealed class District
        {
            public string name;
            public string description;
        }

        [Serializable]
        private sealed class Catalog
        {
            public SettlementLore[] settlements = Array.Empty<SettlementLore>();
        }

        public int id;
        public string name, geography;
        public string[] industries, specialties, rumorTemplates, marketAnnouncements;
        public District[] districts;

        public static SettlementLore[] Load()
        {
            var path = Path.Combine(Application.streamingAssetsPath, "lore", "settlements-12.json");
            return Parse(File.ReadAllText(path));
        }

        public static SettlementLore[] Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException("聚落资料为空");
            var entries = JsonUtility.FromJson<Catalog>(json)?.settlements;
            if (entries == null || entries.Any(s => s == null)) throw new InvalidDataException("聚落资料缺失");
            var records = entries.OrderBy(s => s.id).ToArray();
            if (records.Length != World.SettlementNames.Count)
                throw new InvalidDataException("聚落数量不匹配");

            bool Complete(string[] values) => values != null && values.Length > 0 && !values.Any(string.IsNullOrWhiteSpace);
            for (int i = 0; i < records.Length; i++)
            {
                var s = records[i];
                if (s.id != i || s.name != World.SettlementNames[i] || string.IsNullOrWhiteSpace(s.geography)
                    || !Complete(s.industries) || !Complete(s.specialties) || !Complete(s.rumorTemplates)
                    || !Complete(s.marketAnnouncements) || s.districts == null || s.districts.Length != 3
                    || s.districts.Any(d => d == null || string.IsNullOrWhiteSpace(d.name) || string.IsNullOrWhiteSpace(d.description)))
                    throw new InvalidDataException($"聚落 {i} 的资料不完整");
            }
            return records;
        }
    }
}
