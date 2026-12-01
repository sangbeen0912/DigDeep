using System;
using System.Collections.Generic;
using UnityEngine;

namespace DigDeep.Forge
{
    [Serializable] public sealed class ForgeItemStock { public string id; public int count; }
    [Serializable] public sealed class HuntStageProgress
    {
        public string id, currentEnemy;
        public List<string> defeated = new List<string>();
    }
    [Serializable] public sealed class ForgeProgress
    {
        public int swordLevel;
        public string selectedStage = "field";
        public List<ForgeItemStock> items = new List<ForgeItemStock>();
        public List<string> armedItems = new List<string>();
        public List<HuntStageProgress> stages = new List<HuntStageProgress>();
        public List<string> discovered = new List<string>(), claimedRewards = new List<string>();
        public ForgeProgress Copy() => JsonUtility.FromJson<ForgeProgress>(JsonUtility.ToJson(this));
        static bool UniqueIds(List<string> ids)
        {
            if (ids == null) return false;
            var seen = new HashSet<string>();
            foreach (var id in ids) if (string.IsNullOrEmpty(id) || id.Length > 128 || !seen.Add(id)) return false;
            return true;
        }
        public bool Valid
        {
            get
            {
                if (swordLevel < 0 || string.IsNullOrEmpty(selectedStage) || items == null || stages == null ||
                    !UniqueIds(armedItems) || armedItems.Count > 2 || !UniqueIds(discovered) || !UniqueIds(claimedRewards)) return false;
                var itemIds = new HashSet<string>();
                foreach (var item in items)
                    if (item == null || string.IsNullOrEmpty(item.id) || item.count < 0 || !itemIds.Add(item.id)) return false;
                foreach (var id in armedItems) if (items.Find(i => i.id == id)?.count < 1 || !itemIds.Contains(id)) return false;
                var stageIds = new HashSet<string>();
                foreach (var stage in stages)
                    if (stage == null || string.IsNullOrEmpty(stage.id) || !stageIds.Add(stage.id) || !UniqueIds(stage.defeated)
                        || (!string.IsNullOrEmpty(stage.currentEnemy) && stage.defeated.Contains(stage.currentEnemy))) return false;
                foreach (var id in claimedRewards) if (!discovered.Contains(id)) return false;
                return true;
            }
        }
    }
}
