using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using DigDeep.Forge;

namespace DigDeep.Editor
{
    public static class DragonStageSetup
    {
        public static readonly string[] Names={"CanyonSlime","ScaleLizard","HornBat","RockHatchling","SpineHatchling","CrystalBeetle","BlueWyvern","JadeSerpent","BronzeDrake","TwinDragon","AncientDragon","DragonTotem"};
        public static readonly string[] SourceIds={"volcano-slime","volcano-beetle","volcano-salamander","volcano-bat","volcano-rockling","volcano-hedgehog","volcano-scorpion","volcano-vulture","volcano-turtle","volcano-boar","volcano-behemoth"};
        public static readonly string[] DragonIds={"dragon-slime","dragon-lizard","dragon-bat","dragon-rockling","dragon-hatchling","dragon-beetle","dragon-wyvern","dragon-serpent","dragon-drake","dragon-twin","dragon-ancient"};
        static readonly string[] Titles={"협곡 슬라임","비늘 도마뱀","뿔 박쥐","바위 새끼용","가시 꼬마용","수정 딱정벌레","푸른 비룡","청옥 용뱀","청동 지룡","은빛 쌍두룡","협곡의 고룡"};
        public static void ApplyAndVerify()
        {
            if(!Environment.GetCommandLineArgs().Contains("-digdeep-revision-test"))throw new Exception("Isolated verification flag required.");
            AssetDatabase.Refresh();SeaStageSetup.ImportAtlas("Assets/DigDeep/Art/DragonEnemies.png",Names);RefiningContentSetup.Import("HuntDragonCanyon",false,0,1024);
            var s=AssetDatabase.LoadAssetAtPath<ForgeSettings>("Assets/DigDeep/Forge/ForgeSettings.asset");Apply(s);
            EditorUtility.SetDirty(s);AssetDatabase.SaveAssets();DragonStageChecks.Run();
            Debug.Log("DIGDEEP_DRAGON_SETUP_PASSED");
        }
        public static void Apply(ForgeSettings s)
        {
            var sprites=AssetDatabase.LoadAllAssetsAtPath("Assets/DigDeep/Art/DragonEnemies.png").OfType<Sprite>().ToArray();
            Sprite Icon(string name)=>sprites.Single(x=>x.name==name);
            var added=Enumerable.Range(0,11).Select(i=>{
                var source=s.Monster(SourceIds[i]);int target=source.minimumSwordLevel+3;
                float t=(source.health-s.SwordDamage(source.minimumSwordLevel-1))/(s.SwordDamage(source.minimumSwordLevel)-s.SwordDamage(source.minimumSwordLevel-1));
                float hp=Mathf.Ceil(Mathf.Lerp(s.SwordDamage(target-1),s.SwordDamage(target),t));
                var reward=new ForgeReward{configured=true};
                if(source.rarity==MonsterRarity.Boss)reward.totemId="dragon-totem";
                else {reward.money=Enumerable.Range(0,target).Sum(s.MoneyCost)*3;reward.energyTenths=source.rarity==MonsterRarity.Common?0:Enumerable.Range(0,target).Sum(s.EnergyCost)*2;}
                return new HuntMonsterDefinition{id=DragonIds[i],title=Titles[i],image=Icon(Names[i]),health=hp,rarity=source.rarity,minimumSwordLevel=target,firstReward=reward};
            }).ToArray();
            s.monsters=SeaStageSetup.Merge(s.monsters,added,m=>m.id);
            s.totems=SeaStageSetup.Merge(s.totems,new[]{new ForgeTotemDefinition{id="dragon-totem",title="용의 협곡의 토템",icon=Icon("DragonTotem"),successBonus=.05f}},t=>t.id);
            s.stages=SeaStageSetup.Merge(s.stages,new[]{new HuntStageDefinition{id="dragon",title="용의 협곡",requiredBoss="volcano-behemoth",boss="dragon-ancient",monsters=added.Where(m=>m.rarity!=MonsterRarity.Boss).Select(m=>m.id).ToArray(),battleBackground=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/DigDeep/Art/HuntDragonCanyon.png")}},t=>t.id);
        }
    }
}
