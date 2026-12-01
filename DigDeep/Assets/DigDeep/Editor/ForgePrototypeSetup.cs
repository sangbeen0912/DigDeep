using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using DigDeep.Forge;

namespace DigDeep.Editor
{
    public static class ForgePrototypeSetup
    {
        public static readonly float[] Success={50,50,50,50,50,20,20,20,20,20,8,8,8,4,4,4,2,2,2,1};
        public static void VerifyOnly()
        {
            ForgeFrameworkChecks.Run();ForgePrototypeChecks.Run();RuleChecks.Run();
            EditorSceneManager.OpenScene(DigDeepSetup.ScenePath);Debug.Log("DIGDEEP_FORGE_PROTOTYPE_VERIFIED_NO_BUILD");
        }
        [MenuItem("DigDeep/Apply first-field prototype and verify (no build)")]
        public static void ApplyAndVerify()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-digdeep-revision-test")<0)throw new Exception("Isolated verification flag required.");
            AssetDatabase.Refresh();RefiningContentSetup.Import("HuntWorldMap",false,0,1024);RefiningContentSetup.Import("HuntMeadow",false,0,1024);ImportEnemies();
            var config=AssetDatabase.LoadAssetAtPath<ForgeSettings>("Assets/DigDeep/Forge/ForgeSettings.asset");
            config.maximumSwordLevel=20;config.enhancementMoney=10;config.enhancementEnergyTenths=1;
            config.enhancementRules=Success.Select((s,lv)=>new EnhancementRule{level=lv,
                normal=new EnhancementRates{success=s,maintain=lv==0?100-s:85-s,damage=lv==0?0:10,destroy=lv==0?0:5},
                withChanceScroll=new EnhancementRates{success=s+20,maintain=lv==0?80-s:65-s,damage=lv==0?0:10,destroy=lv==0?0:5}}).ToArray();
            config.swordDamageByLevel=Enumerable.Range(0,21).Select(lv=>(float)Math.Round(10*Math.Pow(1.6,lv),MidpointRounding.AwayFromZero)).ToArray();
            config.Item("chance").moneyPrice=10;config.Item("chance").description="성공 확률 +20%p";
            config.Item("protection").moneyPrice=80;config.Item("double").moneyPrice=180;config.Item("double").description="성공 시 +2강 (최대 20강)";
            config.monsters=new[]{Enemy("field-leaf","풀잎 슬라임","LeafSlime",8,10,1,1),Enemy("field-snail","돌껍질 달팽이","StoneSnail",14,15,1,1),Enemy("field-boar","덤불 멧돼지","BrambleBoar",23,20,1,2),Enemy("field-guardian","들판의 수호골렘","MeadowGuardian",30,50,3,0)};
            config.monsters[3].firstReward.items=new[]{new ForgeItemStock{id="protection",count=1},new ForgeItemStock{id="double",count=1}};
            config.stages=new[]{new HuntStageDefinition{id="field",title="들판",monsters=new[]{"field-leaf","field-snail","field-boar"},boss="field-guardian"}};
            EditorUtility.SetDirty(config);AssetDatabase.SaveAssets();
            foreach(string name in ForgeNavigation.AdventureScenes)
            {
                var scene=EditorSceneManager.OpenScene(ForgeNavigation.ScenePath(name));var screen=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();ForgeVisualSetup.Assign(screen);
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            }
            ForgeFrameworkChecks.Run();ForgePrototypeChecks.Run();RuleChecks.Run();
            EditorSceneManager.OpenScene(DigDeepSetup.ScenePath);Debug.Log("DIGDEEP_FORGE_PROTOTYPE_APPLIED_NO_BUILD");
        }
        static HuntMonsterDefinition Enemy(string id,string title,string sprite,float health,int money,int energy,int chance)
        {
            var icon=AssetDatabase.LoadAllAssetsAtPath("Assets/DigDeep/Art/FieldEnemies.png").OfType<Sprite>().Single(s=>s.name==sprite);
            return new HuntMonsterDefinition{id=id,title=title,image=icon,health=health,firstReward=new ForgeReward{configured=true,money=money,energyTenths=energy,items=chance>0?new[]{new ForgeItemStock{id="chance",count=chance}}:Array.Empty<ForgeItemStock>()}};
        }
        static void ImportEnemies()
        {
            string path="Assets/DigDeep/Art/FieldEnemies.png";var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;importer.npotScale=TextureImporterNPOTScale.None;
            importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.wrapMode=TextureWrapMode.Clamp;importer.alphaIsTransparency=true;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=4096;importer.isReadable=true;importer.SaveAndReimport();
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);var pixels=texture.GetPixels32();if(pixels[0].a>10)throw new Exception("Enemy atlas background must be transparent.");
            var factory=new SpriteDataProviderFactories();factory.Init();var provider=factory.GetSpriteEditorDataProviderFromObject(importer);provider.InitSpriteEditorDataProvider();var old=provider.GetSpriteRects();
            string[] names={"LeafSlime","StoneSnail","BrambleBoar","MeadowGuardian"};var rects=new SpriteRect[4];
            for(int i=0;i<4;i++)
            {
                int startX=i%2*texture.width/2,endX=(i%2+1)*texture.width/2,startY=i<2?texture.height/2:0,endY=i<2?texture.height:texture.height/2;
                int x0=endX,x1=startX,y0=endY,y1=startY;
                for(int y=startY;y<endY;y++)for(int x=startX;x<endX;x++)if(pixels[y*texture.width+x].a>165){x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);}
                if(x0>x1)throw new Exception("Empty enemy quadrant "+names[i]);
                rects[i]=new SpriteRect{name=names[i],rect=new Rect(x0,y0,x1-x0+1,y1-y0+1),alignment=SpriteAlignment.Center,pivot=new Vector2(.5f,.5f),spriteID=old.FirstOrDefault(r=>r.name==names[i])?.spriteID??GUID.Generate()};
            }
            provider.SetSpriteRects(rects);provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)));provider.Apply();
            importer.maxTextureSize=512;importer.isReadable=false;importer.SaveAndReimport();
        }
    }
}
