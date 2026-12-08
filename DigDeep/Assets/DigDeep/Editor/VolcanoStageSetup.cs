using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using DigDeep.Forge;

namespace DigDeep.Editor
{
    public static class VolcanoStageSetup
    {
        public static readonly string[] Names={"LavaSlime","EmberBeetle","VolcanicSalamander","SootBat","BasaltRockling","ObsidianHedgehog","FlameScorpion","AshVulture","LavaTortoise","MagmaBoar","Behemoth","VolcanoTotem"};
        public static readonly string[] SourceIds={"sea-slime","sea-crab","sea-star","sea-hermit","sea-jelly","sea-puffer","sea-ray","sea-snake","sea-turtle","sea-shark","sea-leviathan"};
        public static readonly string[] VolcanoIds={"volcano-slime","volcano-beetle","volcano-salamander","volcano-bat","volcano-rockling","volcano-hedgehog","volcano-scorpion","volcano-vulture","volcano-turtle","volcano-boar","volcano-behemoth"};
        static readonly string[] Titles={"용암 슬라임","불씨 딱정벌레","화산 도롱뇽","그을음 박쥐","현무암 꼬마","흑요 고슴도치","불꽃 전갈","잿빛 독수리","용암 거북","마그마 멧돼지","베헤모스"};
        public static void ApplyAndVerify()
        {
            if(!Environment.GetCommandLineArgs().Contains("-digdeep-revision-test"))throw new Exception("Isolated verification flag required.");
            AssetDatabase.Refresh();SeaStageSetup.ImportAtlas("Assets/DigDeep/Art/VolcanoEnemies.png",Names);RefiningContentSetup.Import("HuntVolcano",false,0,1024);
            var s=AssetDatabase.LoadAssetAtPath<ForgeSettings>("Assets/DigDeep/Forge/ForgeSettings.asset");Apply(s);
            EditorUtility.SetDirty(s);AssetDatabase.SaveAssets();VolcanoStageChecks.Run();
            Debug.Log("DIGDEEP_VOLCANO_SETUP_PASSED");
        }
        public static void Apply(ForgeSettings s)
        {
            var sprites=AssetDatabase.LoadAllAssetsAtPath("Assets/DigDeep/Art/VolcanoEnemies.png").OfType<Sprite>().ToArray();
            Sprite Icon(string name)=>sprites.Single(x=>x.name==name);
            var added=Enumerable.Range(0,11).Select(i=>{
                var source=s.Monster(SourceIds[i]);int target=source.minimumSwordLevel+2;
                float t=(source.health-s.SwordDamage(source.minimumSwordLevel-1))/(s.SwordDamage(source.minimumSwordLevel)-s.SwordDamage(source.minimumSwordLevel-1));
                float hp=Mathf.Ceil(Mathf.Lerp(s.SwordDamage(target-1),s.SwordDamage(target),t));
                var reward=new ForgeReward{configured=true};
                if(source.rarity==MonsterRarity.Boss)reward.totemId="volcano-totem";
                else {reward.money=Enumerable.Range(0,target).Sum(s.MoneyCost)*3;reward.energyTenths=source.rarity==MonsterRarity.Common?0:Enumerable.Range(0,target).Sum(s.EnergyCost)*2;}
                return new HuntMonsterDefinition{id=VolcanoIds[i],title=Titles[i],image=Icon(Names[i]),health=hp,rarity=source.rarity,minimumSwordLevel=target,firstReward=reward};
            }).ToArray();
            s.monsters=SeaStageSetup.Merge(s.monsters,added,m=>m.id);
            s.totems=SeaStageSetup.Merge(s.totems,new[]{new ForgeTotemDefinition{id="volcano-totem",title="화산의 토템",icon=Icon("VolcanoTotem"),successBonus=.05f}},t=>t.id);
            s.stages=SeaStageSetup.Merge(s.stages,new[]{new HuntStageDefinition{id="volcano",title="화산",requiredBoss="sea-leviathan",boss="volcano-behemoth",monsters=added.Where(m=>m.rarity!=MonsterRarity.Boss).Select(m=>m.id).ToArray(),battleBackground=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/DigDeep/Art/HuntVolcano.png")}},t=>t.id);
        }
    }
}
