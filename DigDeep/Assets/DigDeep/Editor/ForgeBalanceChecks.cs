using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using DigDeep.Forge;
namespace DigDeep.Editor
{
    public static class ForgeBalanceChecks
    {
        static int count;static void Check(bool value,string name){count++;if(!value)throw new Exception("Forge balance: "+name);}
        public static void Run()
        {
            var s=AssetDatabase.LoadAssetAtPath<ForgeSettings>("Assets/DigDeep/Forge/ForgeSettings.asset");var mine=AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");count=0;
            Check(s.items.All(x=>x.moneyPrice==100),"all scrolls cost 100");
            Check(s.monsters.Count(x=>x.id.StartsWith("field-"))==11&&s.monsters.Count(x=>x.id.StartsWith("field-")&&x.rarity==MonsterRarity.Common)==5&&s.monsters.Count(x=>x.id.StartsWith("field-")&&x.rarity==MonsterRarity.Rare)==3&&s.monsters.Count(x=>x.id.StartsWith("field-")&&x.rarity==MonsterRarity.Epic)==2,"five common, three rare, two epic and boss");
            for(int i=0;i<20;i++)
            {
                foreach(float multiplier in new[]{1f,1.05f})foreach(bool boosted in new[]{false,true}){var r=s.Rates(i,boosted,multiplier);Check(r!=null&&r.Valid&&Mathf.Approximately(r.success,Mathf.Min(100,ForgeBalanceSetup.Success[i]*multiplier+(boosted?10:0))),"totem before additive scroll at level "+i);}
                Check(s.MoneyCost(i)>0&&s.EnergyCost(i)>0&&(i==0||s.MoneyCost(i)>s.MoneyCost(i-1)&&s.EnergyCost(i)>s.EnergyCost(i-1)),"increasing costs "+i);
                var d=ProgressData.Initial(mine,1000000);d.energyTenths=100000;d.forge.swordLevel=i;var run=new ForgeSession(s,d,_=>true,1);Check(run.Enhance(out _)&&run.Data.money==1000000-s.MoneyCost(i)&&run.Data.energyTenths==100000-s.EnergyCost(i),"current target cost charged once "+i);
            }
            foreach(var m in s.monsters)
            {
                Check(s.SwordDamage(m.minimumSwordLevel)>=m.health&&(m.minimumSwordLevel==0||s.SwordDamage(m.minimumSwordLevel-1)<m.health),"minimum sword threshold "+m.id);
                if(m.rarity==MonsterRarity.Boss)Check(m.firstReward.money==0&&m.firstReward.energyTenths==0&&m.firstReward.items.Length==0&&s.Totem(m.firstReward.totemId)!=null,"boss only grants totem");
                else Check(m.firstReward.money==ForgeBalanceSetup.Money.Take(m.minimumSwordLevel).Sum()*3&&m.firstReward.energyTenths==(m.rarity==MonsterRarity.Common?0:ForgeBalanceSetup.Energy.Take(m.minimumSwordLevel).Sum()*2)&&m.firstReward.items.Length==0,"new first reward replaces old scroll reward "+m.id);
            }
            var data=ProgressData.Initial(mine,1000);data.energyTenths=1000;data.forge.swordLevel=3;data.forge.discovered.Add("field-guardian");var claim=new ForgeSession(s,data,_=>true);
            Check(claim.TotemMultiplier==1&&claim.Claim("field-guardian")&&!claim.Claim("field-guardian"),"totem granted through one-time claim");
            Check(claim.Data.money==1000&&claim.Data.energyTenths==1000&&Mathf.Approximately(claim.TotemMultiplier,1.05f),"totem pays no money, energy or scrolls");
            Check(Mathf.Approximately(claim.CurrentRates.success,89.25f),"base85 times1.05");
            Check(ProgressData.TryParse(JsonUtility.ToJson(claim.Data),out var restored)&&new ForgeSession(s,restored,_=>true).OwnsTotem("field-totem"),"totem persists from claim without new save keys");
            var old=claim.Data;old.forge.stages.Add(new HuntStageProgress{id="field",defeated=new System.Collections.Generic.List<string>{"field-leaf","field-snail","field-boar","field-guardian"}});var migrated=new ForgeSession(s,old,_=>true,1);
            Check(!migrated.StageCleared("field")&&migrated.ChooseStage("field")&&migrated.CurrentMonster.id!="field-guardian","old clears retain totem and can encounter new monsters");
            Debug.Log("DIGDEEP_FORGE_BALANCE_CHECKS_PASSED "+count);
        }
    }
}
