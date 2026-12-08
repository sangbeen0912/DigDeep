using System;
using UnityEngine;

namespace DigDeep.Forge
{
    public enum MonsterRarity { Common, Rare, Epic, Boss }
    [Serializable] public sealed class ForgeTotemDefinition
    { public string id, title; public Sprite icon; [Min(0)] public float successBonus = .05f; }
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
        public string totemId;
        public int money, energyTenths;
        public ForgeItemStock[] items = Array.Empty<ForgeItemStock>();
    }
    [Serializable] public sealed class HuntMonsterDefinition
    {
        public string id, title;
        public Sprite image;
        public float health;
        public MonsterRarity rarity;
        public int minimumSwordLevel;
        public string RarityTitle => rarity==MonsterRarity.Boss?"보스":rarity==MonsterRarity.Epic?"에픽":rarity==MonsterRarity.Rare?"희귀":"일반";
        public ForgeReward firstReward = new ForgeReward();
    }
    [Serializable] public sealed class HuntStageDefinition
    {
        public string id, title, requiredBoss, boss;
        public Sprite battleBackground;
        public string[] monsters = Array.Empty<string>();
    }
    [CreateAssetMenu(menuName = "DigDeep/Forge Settings")]
    public sealed class ForgeSettings : ScriptableObject
    {
        // Negative costs or missing rules remain an explicit unconfigured state for optional future content.
        [Min(1)] public int maximumSwordLevel=20;
        public int enhancementMoney = -1, enhancementEnergyTenths = -1;
        public int[] enhancementMoneyByLevel = Array.Empty<int>(), enhancementEnergyByLevel = Array.Empty<int>();
        public ForgeTotemDefinition[] totems = Array.Empty<ForgeTotemDefinition>();
        public int MoneyCost(int level) => Cost(enhancementMoneyByLevel,level,enhancementMoney);
        public int EnergyCost(int level) => Cost(enhancementEnergyByLevel,level,enhancementEnergyTenths);
        static int Cost(int[] costs,int level,int fallback) => level<0?-1:costs!=null&&costs.Length>0?(level<costs.Length?costs[level]:-1):fallback;
        public ForgeTotemDefinition Totem(string id) => Array.Find(totems??Array.Empty<ForgeTotemDefinition>(),t=>t!=null&&t.id==id);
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
        public EnhancementRates Rates(int level, bool boosted, float multiplier = 1f)
        {
            EnhancementRule rule=null;
            foreach(var entry in enhancementRules??Array.Empty<EnhancementRule>())if(entry!=null&&entry.level==level){rule=entry;break;}
            if (rule == null || rule.normal == null || !rule.normal.Valid) return null;
            var rates = boosted ? rule.withChanceScroll : rule.normal;
            if(rates==null||!rates.Valid||(boosted&&rates.success<rule.normal.success)||float.IsNaN(multiplier)||float.IsInfinity(multiplier)||multiplier<1)return null;
            if(multiplier==1f)return rates;
            float success=Mathf.Clamp(rule.normal.success*multiplier+(boosted?rule.withChanceScroll.success-rule.normal.success:0),0,100);
            float remainder=100-rule.normal.success,scale=remainder>0?(100-success)/remainder:0;
            return new EnhancementRates{success=success,maintain=rule.normal.maintain*scale,damage=rule.normal.damage*scale,destroy=rule.normal.destroy*scale};
        }
    }
}
