using System;
using UnityEngine;

namespace DigDeep.Forge
{
    public enum ForgeItemEffect { None, Protection, ChanceUp, DoubleSuccess }
    public enum EnhancementOutcome { Success, Maintain, Damage, Destroy }
    [Serializable] public sealed class ForgeItemDefinition
    {
        public string id, title, description;
        public ForgeItemEffect effect;
        public Sprite icon;
        public bool purchasable = true;
        public int moneyPrice = -1;
    }
    [Serializable] public sealed class EnhancementRates
    {
        public float success, maintain, damage, destroy;
        public bool Valid => success >= 0 && maintain >= 0 && damage >= 0 && destroy >= 0 &&
            Mathf.Abs(success + maintain + damage + destroy - 100) < .001f;
        public EnhancementOutcome Roll(double unit)
        {
            double p = unit * 100;
            if (p < success) return EnhancementOutcome.Success;
            if (p < success + maintain) return EnhancementOutcome.Maintain;
            return p < success + maintain + damage ? EnhancementOutcome.Damage : EnhancementOutcome.Destroy;
        }
    }
    [Serializable] public sealed class EnhancementRule
    {
        public int level;
        public EnhancementRates normal, withChanceScroll;
    }
    [Serializable] public sealed class ForgeReward
    {
        public bool configured;
        public int money, energyTenths;
        public ForgeItemStock[] items = Array.Empty<ForgeItemStock>();
    }
    [Serializable] public sealed class HuntMonsterDefinition
    {
        public string id, title;
        public Sprite image;
        public float health;
        public ForgeReward firstReward = new ForgeReward();
    }
    [Serializable] public sealed class HuntStageDefinition
    {
        public string id, title, requiredBoss, boss;
        public string[] monsters = Array.Empty<string>();
    }
    [CreateAssetMenu(menuName = "DigDeep/Forge Settings")]
    public sealed class ForgeSettings : ScriptableObject
    {
        // Negative costs or missing rules remain an explicit unconfigured state for optional future content.
        [Min(1)] public int maximumSwordLevel=20;
        public int enhancementMoney = -1, enhancementEnergyTenths = -1;
        public EnhancementRule[] enhancementRules = Array.Empty<EnhancementRule>();
        public float[] swordDamageByLevel = Array.Empty<float>();
        public ForgeItemDefinition[] items = {
            new ForgeItemDefinition { id = "protection", title = "파괴방지 스크롤", description = "파괴·손상을 유지로 바꿔요", effect = ForgeItemEffect.Protection },
            new ForgeItemDefinition { id = "chance", title = "확률업 스크롤", description = "강화 성공 확률을 높여요", effect = ForgeItemEffect.ChanceUp },
            new ForgeItemDefinition { id = "double", title = "대성공 스크롤", description = "강화 성공 시 2강이 올라요", effect = ForgeItemEffect.DoubleSuccess }
        };
        public HuntStageDefinition[] stages = { new HuntStageDefinition { id = "field", title = "들판" } };
        public HuntMonsterDefinition[] monsters = Array.Empty<HuntMonsterDefinition>();
        public ForgeItemDefinition Item(string id)
        {
            foreach(var entry in items??Array.Empty<ForgeItemDefinition>())if(entry!=null&&entry.id==id)return entry;
            return null;
        }
        public HuntMonsterDefinition Monster(string id)
        {
            foreach(var entry in monsters??Array.Empty<HuntMonsterDefinition>())if(entry!=null&&entry.id==id)return entry;
            return null;
        }
        public HuntStageDefinition Stage(string id)
        {
            foreach(var entry in stages??Array.Empty<HuntStageDefinition>())if(entry!=null&&entry.id==id)return entry;
            return null;
        }
        public float SwordDamage(int level) => level >= 0 && level < (swordDamageByLevel?.Length ?? 0) ? swordDamageByLevel[level] : 0;
        public EnhancementRates Rates(int level, bool boosted)
        {
            EnhancementRule rule=null;
            foreach(var entry in enhancementRules??Array.Empty<EnhancementRule>())if(entry!=null&&entry.level==level){rule=entry;break;}
            if (rule == null || rule.normal == null || !rule.normal.Valid) return null;
            var rates = boosted ? rule.withChanceScroll : rule.normal;
            return rates != null && rates.Valid && (!boosted || rates.success >= rule.normal.success) ? rates : null;
        }
    }
}
