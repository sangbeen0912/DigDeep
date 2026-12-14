using System;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using DigDeep.Forge;
namespace DigDeep.Editor
{
    public static class ForgeBalanceSetup
    {
        public static readonly float[] Success={99,95,90,85,80,75,65,55,45,35,25,15,10,6,4,2,1,.5f,.25f,.1f};
        public static readonly int[] Money={10,15,20,30,40,60,90,140,220,350,550,900,1500,2500,4200,7000,12000,21000,37000,65000};
        public static readonly int[] Energy={1,2,3,4,5,7,10,15,22,32,45,65,90,125,175,240,330,450,620,850};
        public static readonly string[] SpriteNames={"FieldRabbit","FieldMouse","Grasshopper","WorkerBee","WildDog","StagBeetle","FieldStag","FieldTotem"};
        public static void ApplyAndVerify()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-digdeep-revision-test")<0)throw new Exception("Isolated verification flag required.");
            AssetDatabase.Refresh();ImportExpansion();var s=AssetDatabase.LoadAssetAtPath<ForgeSettings>("Assets/DigDeep/Forge/ForgeSettings.asset");
            s.maximumSwordLevel=20;s.enhancementMoney=10;s.enhancementEnergyTenths=1;s.enhancementMoneyByLevel=Money.ToArray();s.enhancementEnergyByLevel=Energy.ToArray();
            s.enhancementRules=Enumerable.Range(0,20).Select(i=>new EnhancementRule{level=i,normal=Rates(i,false),withChanceScroll=Rates(i,true)}).ToArray();
            double attack=10;s.swordDamageByLevel=new float[21];s.swordDamageByLevel[0]=10;
            for(int target=1;target<=20;target++){double growth=target<=5?.1:target==6?.2:target==7?.3:target==8?.4:target==9?.5:target==10?.65:target==11?.8:1;attack*=1+growth;s.swordDamageByLevel[target]=(float)Math.Round(attack,MidpointRounding.AwayFromZero);}
            foreach(var item in s.items)item.moneyPrice=100;
            s.Item("chance").description="성공 확률 +10%p";s.Item("double").description="성공 시 +2강 (최대 20강)";
            s.totems=new[]{new ForgeTotemDefinition{id="field-totem",title="들판의 토템",icon=Icon("FieldTotem"),successBonus=.05f}};
            s.monsters=new[]{
                Enemy(s,"field-leaf","풀잎 슬라임","LeafSlime",11,MonsterRarity.Common),
                Enemy(s,"field-snail","돌껍질 달팽이","StoneSnail",12,MonsterRarity.Rare),
                Enemy(s,"field-boar","덤불 멧돼지","BrambleBoar",14,MonsterRarity.Epic),
                Enemy(s,"field-rabbit","풀밭 토끼","FieldRabbit",11,MonsterRarity.Common),
                Enemy(s,"field-mouse","들쥐","FieldMouse",11,MonsterRarity.Common),
                Enemy(s,"field-grasshopper","메뚜기","Grasshopper",11,MonsterRarity.Common),
                Enemy(s,"field-bee","일벌","WorkerBee",11,MonsterRarity.Common),
                Enemy(s,"field-dog","야생 들개","WildDog",13,MonsterRarity.Rare),
                Enemy(s,"field-beetle","거대 풍뎅이","StagBeetle",13,MonsterRarity.Rare),
                Enemy(s,"field-stag","큰뿔 숫사슴","FieldStag",15,MonsterRarity.Epic),
                Enemy(s,"field-guardian","들판의 수호골렘","MeadowGuardian",16,MonsterRarity.Boss)};
            s.stages=new[]{new HuntStageDefinition{id="field",title="들판",monsters=s.monsters.Where(m=>m.rarity!=MonsterRarity.Boss).Select(m=>m.id).ToArray(),boss="field-guardian"}};
            SeaStageSetup.Apply(s);VolcanoStageSetup.Apply(s);DragonStageSetup.Apply(s);EditorUtility.SetDirty(s);AssetDatabase.SaveAssets();ForgeFrameworkChecks.Run();ForgePrototypeChecks.Run();RuleChecks.Run();EquipmentChecks.Run();ComputerBlockChecks.Run();Line5FeatureChecks.Run();AdFeatureChecks.Run();
            Debug.Log("DIGDEEP_FORGE_BALANCE_ALL_CHECKS_PASSED");
        }
        public static EnhancementRates Rates(int i,bool boosted)
        {
            float failure=i<11?.5f:.55f+.05f*(i-11),destruction=failure;
            float success=Mathf.Min(100,Success[i]+(boosted?10:0)),remainder=100-success;
            return new EnhancementRates{success=success,maintain=remainder*(1-failure),damage=remainder*failure*(1-destruction),destroy=remainder*failure*destruction};
        }
        static Sprite Icon(string name)=>AssetDatabase.LoadAllAssetsAtPath("Assets/DigDeep/Art/"+(Array.IndexOf(SpriteNames,name)>=0?"FieldExpansion":"FieldEnemies")+".png").OfType<Sprite>().Single(x=>x.name==name);
        static HuntMonsterDefinition Enemy(ForgeSettings s,string id,string title,string icon,int hp,MonsterRarity rarity)
        {
            int required=Enumerable.Range(0,21).First(l=>s.SwordDamage(l)>=hp);
            var reward=new ForgeReward{configured=true};
            if(rarity==MonsterRarity.Boss)reward.totemId="field-totem";
            else{reward.money=Money.Take(required).Sum()*3;reward.energyTenths=rarity==MonsterRarity.Common?0:Energy.Take(required).Sum()*2;}
            return new HuntMonsterDefinition{id=id,title=title,image=Icon(icon),health=hp,rarity=rarity,minimumSwordLevel=required,firstReward=reward};
        }
        static void ImportExpansion()
        {
            string path="Assets/DigDeep/Art/FieldExpansion.png";var imp=(TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Multiple;imp.npotScale=TextureImporterNPOTScale.None;imp.filterMode=FilterMode.Point;imp.mipmapEnabled=false;imp.isReadable=true;imp.alphaIsTransparency=true;imp.wrapMode=TextureWrapMode.Clamp;imp.textureCompression=TextureImporterCompression.Uncompressed;imp.maxTextureSize=2048;imp.SaveAndReimport();
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);var pixels=tex.GetPixels32();var factory=new SpriteDataProviderFactories();factory.Init();var provider=factory.GetSpriteEditorDataProviderFromObject(imp);provider.InitSpriteEditorDataProvider();var old=provider.GetSpriteRects();
            var rects=new SpriteRect[8];
            for(int i=0;i<8;i++){int sx=i%2*tex.width/2,sy=(3-i/2)*tex.height/4,ex=sx+tex.width/2,ey=sy+tex.height/4,x0=ex,y0=ey,x1=sx,y1=sy;
                for(int y=sy;y<ey;y++)for(int x=sx;x<ex;x++)if(pixels[y*tex.width+x].a>165){x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);}
                if(x0>x1)throw new Exception("Empty sprite "+i);
                rects[i]=new SpriteRect{name=SpriteNames[i],rect=new Rect(x0,y0,x1-x0+1,y1-y0+1),alignment=SpriteAlignment.Center,pivot=new Vector2(.5f,.5f),spriteID=old.FirstOrDefault(r=>r.name==SpriteNames[i])?.spriteID??GUID.Generate()};}
            provider.SetSpriteRects(rects);provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)));provider.Apply();imp.maxTextureSize=1024;imp.isReadable=false;imp.SaveAndReimport();
        }
    }
}
