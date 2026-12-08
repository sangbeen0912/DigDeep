using System;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using DigDeep.Forge;

namespace DigDeep.Editor
{
    public static class SeaStageSetup
    {
        public static readonly string[] Names={"SeaSlime","SandCrab","Starfish","HermitCrab","Jellyfish","Pufferfish","MantaRay","SeaSnake","CoralTurtle","ReefShark","Leviathan","SeaTotem"};
        public static readonly string[] FieldIds={"field-leaf","field-rabbit","field-mouse","field-grasshopper","field-bee","field-snail","field-dog","field-beetle","field-boar","field-stag","field-guardian"};
        public static readonly string[] SeaIds={"sea-slime","sea-crab","sea-star","sea-hermit","sea-jelly","sea-puffer","sea-ray","sea-snake","sea-turtle","sea-shark","sea-leviathan"};
        static readonly string[] Titles={"물방울 슬라임","모래게","불가사리","소라게","해파리","가시복어","푸른 가오리","바다뱀","산호 거북","난폭 상어","레비아탄"};
        public static void ApplyAndVerify()
        {
            if(!Environment.GetCommandLineArgs().Contains("-digdeep-revision-test"))throw new Exception("Isolated verification flag required.");
            AssetDatabase.Refresh();ImportAtlas();RefiningContentSetup.Import("HuntSea",false,0,1024);
            var s=AssetDatabase.LoadAssetAtPath<ForgeSettings>("Assets/DigDeep/Forge/ForgeSettings.asset");Apply(s);
            EditorUtility.SetDirty(s);AssetDatabase.SaveAssets();SeaStageChecks.Run();
            Debug.Log("DIGDEEP_SEA_SETUP_PASSED");
        }
        public static void Apply(ForgeSettings s)
        {
            var sprites=AssetDatabase.LoadAllAssetsAtPath("Assets/DigDeep/Art/SeaEnemies.png").OfType<Sprite>().ToArray();
            Sprite Icon(string name)=>sprites.Single(x=>x.name==name);
            var added=Enumerable.Range(0,11).Select(i=>{
                var source=s.Monster(FieldIds[i]);int target=source.minimumSwordLevel+2;
                float t=(source.health-s.SwordDamage(source.minimumSwordLevel-1))/(s.SwordDamage(source.minimumSwordLevel)-s.SwordDamage(source.minimumSwordLevel-1));
                float hp=Mathf.Ceil(Mathf.Lerp(s.SwordDamage(target-1),s.SwordDamage(target),t));
                var reward=new ForgeReward{configured=true};
                if(source.rarity==MonsterRarity.Boss)reward.totemId="sea-totem";
                else {reward.money=Enumerable.Range(0,target).Sum(s.MoneyCost)*3;reward.energyTenths=source.rarity==MonsterRarity.Common?0:Enumerable.Range(0,target).Sum(s.EnergyCost)*2;}
                return new HuntMonsterDefinition{id=SeaIds[i],title=Titles[i],image=Icon(Names[i]),health=hp,rarity=source.rarity,minimumSwordLevel=target,firstReward=reward};
            }).ToArray();
            s.monsters=s.monsters.Where(m=>!SeaIds.Contains(m.id)).Concat(added).ToArray();
            s.totems=s.totems.Where(t=>t.id!="sea-totem").Concat(new[]{new ForgeTotemDefinition{id="sea-totem",title="바다의 토템",icon=Icon("SeaTotem"),successBonus=.05f}}).ToArray();
            s.stages=s.stages.Where(t=>t.id!="sea").Concat(new[]{new HuntStageDefinition{id="sea",title="바다",requiredBoss="field-guardian",boss="sea-leviathan",monsters=added.Where(m=>m.rarity!=MonsterRarity.Boss).Select(m=>m.id).ToArray(),battleBackground=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/DigDeep/Art/HuntSea.png")}}).ToArray();
        }
        static void ImportAtlas()
        {
            const string path="Assets/DigDeep/Art/SeaEnemies.png";
            var imp=(TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Multiple;imp.npotScale=TextureImporterNPOTScale.None;
            imp.filterMode=FilterMode.Point;imp.mipmapEnabled=false;imp.isReadable=true;imp.alphaIsTransparency=true;imp.wrapMode=TextureWrapMode.Clamp;imp.textureCompression=TextureImporterCompression.Uncompressed;imp.maxTextureSize=2048;imp.SaveAndReimport();
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);var pixels=tex.GetPixels32();
            var factory=new SpriteDataProviderFactories();factory.Init();var provider=factory.GetSpriteEditorDataProviderFromObject(imp);provider.InitSpriteEditorDataProvider();var old=provider.GetSpriteRects();
            var rects=new SpriteRect[12];
            for(int i=0;i<12;i++)
            {
                int sx=i%4*tex.width/4,ex=(i%4+1)*tex.width/4,sy=(2-i/4)*tex.height/3,ey=(3-i/4)*tex.height/3,x0=ex,y0=ey,x1=sx,y1=sy;
                for(int y=sy;y<ey;y++)for(int x=sx;x<ex;x++)if(pixels[y*tex.width+x].a>165){x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);}
                if(x0>x1)throw new Exception("Empty sea sprite "+i);
                rects[i]=new SpriteRect{name=Names[i],rect=new Rect(x0,y0,x1-x0+1,y1-y0+1),alignment=SpriteAlignment.Center,pivot=new Vector2(.5f,.5f),spriteID=old.FirstOrDefault(r=>r.name==Names[i])?.spriteID??GUID.Generate()};
            }
            provider.SetSpriteRects(rects);provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)));provider.Apply();
            imp.maxTextureSize=1024;imp.isReadable=false;imp.SaveAndReimport();
        }
    }
}
