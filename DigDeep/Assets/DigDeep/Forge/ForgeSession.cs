using System;
using System.Collections.Generic;
using UnityEngine;

namespace DigDeep.Forge
{
    public sealed class SwordEnhancementResult
    { public EnhancementOutcome outcome; public int before, after; public bool protectedResult; }
    public sealed class HuntAttackResult
    { public HuntMonsterDefinition monster; public float remainingHealth; public bool killed; }
    public sealed class ForgeSession
    {
        public ProgressData Data { get; private set; }
        public ForgeProgress Progress => Data.forge;
        public readonly ForgeSettings Settings;
        readonly Func<ProgressData, bool> persist;
        readonly System.Random random;
        public int Revision { get; private set; }
        bool attackTaken;
        public ForgeSession(ForgeSettings settings, ProgressData data, Func<ProgressData, bool> persist, int? seed = null)
        { Settings = settings; Data = Clone(data); this.persist = persist; random = seed.HasValue ? new System.Random(seed.Value) : new System.Random(); }
        static ProgressData Clone(ProgressData d) => JsonUtility.FromJson<ProgressData>(JsonUtility.ToJson(d));
        bool Commit(ProgressData next)
        {
            if (!ProgressData.TryParse(JsonUtility.ToJson(next), out var valid) || !persist(valid)) return false;
            Data = valid; Revision++; return true;
        }
        public int Stock(string id) => Progress.items.Find(i => i.id == id)?.count ?? 0;
        static void StockDelta(ForgeProgress p, string id, int amount)
        {
            var stock = p.items.Find(i => i.id == id);
            if (stock == null) { stock = new ForgeItemStock { id = id }; p.items.Add(stock); }
            stock.count += amount;
        }
        public bool IsArmed(string id) => Progress.armedItems.Contains(id);
        public bool HasEffect(ForgeItemEffect effect)
        { foreach (string id in Progress.armedItems) if (Settings.Item(id)?.effect == effect) return true; return false; }
        public bool CanArm(string id) => Settings.Item(id) != null && Settings.Item(id).effect != ForgeItemEffect.None && Stock(id) > 0 && !IsArmed(id) && Progress.armedItems.Count < 2;
        public bool Arm(string id)
        { if (!CanArm(id)) return false; var next = Clone(Data); next.forge.armedItems.Add(id); return Commit(next); }
        public bool Unarm(string id)
        { if (!IsArmed(id)) return false; var next = Clone(Data); next.forge.armedItems.Remove(id); return Commit(next); }
        public bool CanBuy(string id)
        { var item = Settings.Item(id); return item != null && item.purchasable && item.moneyPrice >= 0 && Data.money >= item.moneyPrice && Stock(id) < int.MaxValue; }
        public bool Buy(string id)
        {
            if (!CanBuy(id)) return false;
            int cost = Settings.Item(id).moneyPrice;
            var next = Clone(Data); next.money -= cost; StockDelta(next.forge, id, 1);
            if (!Commit(next)) return false;
            DummyAnalytics.LogEvent("coin_spend", "amount", cost, "where", "scroll_purchase", "item", id); return true;
        }
        public int EnhancementMoney => Settings.MoneyCost(Progress.swordLevel);
        public int EnhancementEnergy => Settings.EnergyCost(Progress.swordLevel);
        public bool OwnsTotem(string id) => !string.IsNullOrEmpty(id)&&Progress.claimedRewards.Exists(m=>Settings.Monster(m)?.firstReward?.totemId==id);
        public float TotemMultiplier { get { float value=1;foreach(var t in Settings.totems??Array.Empty<ForgeTotemDefinition>())if(t!=null&&OwnsTotem(t.id))value*=1+t.successBonus;return value; } }
        public EnhancementRates CurrentRates => Settings.Rates(Progress.swordLevel,HasEffect(ForgeItemEffect.ChanceUp),TotemMultiplier);
        public bool EnhancementConfigured => EnhancementMoney >= 0 && EnhancementEnergy >= 0 && Progress.swordLevel < Settings.maximumSwordLevel && Progress.swordLevel <= int.MaxValue - 2 && CurrentRates != null;
        public bool CanEnhance => EnhancementConfigured && Data.money >= EnhancementMoney && Data.energyTenths >= EnhancementEnergy;
        public bool Enhance(out SwordEnhancementResult result)
        {
            result = null; if (!CanEnhance) return false;
            var outcome = CurrentRates.Roll(random.NextDouble());
            bool prevented = HasEffect(ForgeItemEffect.Protection) && (outcome == EnhancementOutcome.Damage || outcome == EnhancementOutcome.Destroy);
            if (prevented) outcome = EnhancementOutcome.Maintain;
            int level = Progress.swordLevel;
            int after = outcome == EnhancementOutcome.Success ? Math.Min(Settings.maximumSwordLevel,level + (HasEffect(ForgeItemEffect.DoubleSuccess) ? 2 : 1)) : outcome == EnhancementOutcome.Damage ? Math.Max(0, level - 1) : outcome == EnhancementOutcome.Destroy ? 0 : level;
            int cost = EnhancementMoney, energy = EnhancementEnergy;
            var next = Clone(Data); next.money -= cost; next.energyTenths -= energy;
            foreach (string id in next.forge.armedItems) StockDelta(next.forge, id, -1);
            next.forge.armedItems.Clear(); next.forge.swordLevel = after;
            if (!Commit(next)) return false;
            DummyAnalytics.Log("coin_spend", "amount", cost, "where", "sword_enhance");
            DummyAnalytics.LogEvent("forge_enhance", "before", level, "after", after, "outcome", outcome.ToString().ToLowerInvariant(), "energy_tenths", energy, "protected", prevented);
            result = new SwordEnhancementResult { outcome = outcome, before = level, after = after, protectedResult = prevented }; return true;
        }
        public bool StageCleared(string id)
        { var stage=Settings.Stage(id);return stage!=null&&!string.IsNullOrEmpty(stage.boss)&&(StageProgress(id)?.defeated.Contains(stage.boss)??false)&&Array.TrueForAll(stage.monsters??Array.Empty<string>(),m=>StageProgress(id).defeated.Contains(m)); }
        public bool StageUnlocked(string id)
        { var stage = Settings.Stage(id); return stage != null && (string.IsNullOrEmpty(stage.requiredBoss) || Progress.discovered.Contains(stage.requiredBoss)); }
        public HuntStageProgress StageProgress(string id) => Progress.stages.Find(s => s.id == id);
        public HuntMonsterDefinition CurrentMonster => Settings.Monster(StageProgress(Progress.selectedStage)?.currentEnemy);
        public bool ChooseStage(string id)
        {
            if (!StageUnlocked(id)) return false;
            var next = Clone(Data); next.forge.selectedStage = id;
            var p = next.forge.stages.Find(s => s.id == id);
            if (p == null) { p = new HuntStageProgress { id = id }; next.forge.stages.Add(p); }
            // Never replace an existing unresolved encounter, even if its catalog entry was removed.
            if (string.IsNullOrEmpty(p.currentEnemy))
            {
                var stage = Settings.Stage(id); var choices = new List<string>();
                foreach (string monster in stage.monsters ?? Array.Empty<string>())
                    if (!p.defeated.Contains(monster) && Settings.Monster(monster) != null && !choices.Contains(monster)) choices.Add(monster);
                if (choices.Count > 0) p.currentEnemy = choices[random.Next(choices.Count)];
                else if (Array.TrueForAll(stage.monsters ?? Array.Empty<string>(), p.defeated.Contains) && !string.IsNullOrEmpty(stage.boss) && !p.defeated.Contains(stage.boss) && Settings.Monster(stage.boss) != null) p.currentEnemy = stage.boss;
            }
            bool saved = Commit(next);
            if (saved) { attackTaken = false; DummyAnalytics.Log("hunt_enter", "stage", id); }
            return saved;
        }
        public bool CanAttack => !attackTaken && CurrentMonster != null && CurrentMonster.health > 0 && !float.IsInfinity(CurrentMonster.health) && Settings.SwordDamage(Progress.swordLevel) > 0 && !float.IsInfinity(Settings.SwordDamage(Progress.swordLevel));
        public bool Attack(out HuntAttackResult result)
        {
            result = null; if (!CanAttack) return false;
            int sword = Progress.swordLevel;
            var monster = CurrentMonster; float hp = Mathf.Max(0, monster.health - Settings.SwordDamage(sword));
            var next = Clone(Data); next.forge.swordLevel = 0;
            if (hp == 0)
            {
                var stage = next.forge.stages.Find(s => s.id == next.forge.selectedStage);
                stage.defeated.Add(monster.id); stage.currentEnemy = null;
                if (!next.forge.discovered.Contains(monster.id)) next.forge.discovered.Add(monster.id);
            }
            // Failure keeps the encounter, not its damaged HP. The next attempt starts at full health.
            if (!Commit(next)) return false;
            bool boss = Settings.Stage(Progress.selectedStage)?.boss == monster.id;
            DummyAnalytics.LogEvent("hunt_result", "stage", Progress.selectedStage, "monster", monster.id, "success", hp == 0, "sword_level", sword, "boss", boss);
            if (boss && hp == 0) DummyAnalytics.Log("boss_kill", "stage", Progress.selectedStage, "monster", monster.id);
            attackTaken = true; result = new HuntAttackResult { monster = monster, remainingHealth = hp, killed = hp == 0 }; return true;
        }
        public bool CanClaim(string id)
        {
            var reward = Settings.Monster(id)?.firstReward;
            if (!Progress.discovered.Contains(id) || Progress.claimedRewards.Contains(id) || reward == null || !reward.configured || reward.money < 0 || reward.energyTenths < 0 ||
                (long)Data.money + reward.money > int.MaxValue || (long)Data.energyTenths + reward.energyTenths > int.MaxValue) return false;
            if(!string.IsNullOrEmpty(reward.totemId)&&Settings.Totem(reward.totemId)==null)return false;
            var totals = new Dictionary<string, long>();
            foreach (var item in reward.items ?? Array.Empty<ForgeItemStock>())
            {
                if (item == null || item.count < 0 || Settings.Item(item.id) == null) return false;
                totals.TryGetValue(item.id, out long total); total += item.count;
                if (total + Stock(item.id) > int.MaxValue) return false; totals[item.id] = total;
            }
            return true;
        }
        public bool Claim(string id)
        {
            if (!CanClaim(id)) return false;
            var next = Clone(Data); var reward = Settings.Monster(id).firstReward;
            next.money += reward.money; next.energyTenths += reward.energyTenths;
            foreach (var item in reward.items ?? Array.Empty<ForgeItemStock>()) StockDelta(next.forge, item.id, item.count);
            next.forge.claimedRewards.Add(id);
            if (!Commit(next)) return false;
            if (!string.IsNullOrEmpty(reward.totemId)) DummyAnalytics.Log("totem_claim", "totem", reward.totemId, "monster", id);
            return true;
        }
    }
}
