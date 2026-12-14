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
            AssetDatabase.Refresh();ImportAtlas("Assets/DigDeep/Art/SeaEnemies.png",Names);RefiningContentSetup.Import("HuntSea",false,0,1024);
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
            s.monsters=Merge(s.monsters,added,m=>m.id);
            s.totems=Merge(s.totems,new[]{new ForgeTotemDefinition{id="sea-totem",title="바다의 토템",icon=Icon("SeaTotem"),successBonus=.05f}},t=>t.id);
            s.stages=Merge(s.stages,new[]{new HuntStageDefinition{id="sea",title="바다",requiredBoss="field-guardian",boss="sea-leviathan",monsters=added.Where(m=>m.rarity!=MonsterRarity.Boss).Select(m=>m.id).ToArray(),battleBackground=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/DigDeep/Art/HuntSea.png")}},t=>t.id);
        }
        internal static T[] Merge<T>(T[] current,T[] updates,Func<T,string> id)
        {
            var replacements=updates.ToDictionary(id);var existing=current.Select(id).ToHashSet();
            return current.Select(x=>replacements.TryGetValue(id(x),out var next)?next:x).Concat(updates.Where(x=>!existing.Contains(id(x)))).ToArray();
        }
        internal static void ImportAtlas(string path,string[] names)
        {
            var imp=(TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Multiple;imp.npotScale=TextureImporterNPOTScale.None;
            imp.filterMode=FilterMode.Point;imp.mipmapEnabled=false;imp.isReadable=true;imp.alphaIsTransparency=true;imp.wrapMode=TextureWrapMode.Clamp;imp.textureCompression=TextureImporterCompression.Uncompressed;imp.maxTextureSize=2048;imp.SaveAndReimport();
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);var pixels=tex.GetPixels32();
            var factory=new SpriteDataProviderFactories();factory.Init();var provider=factory.GetSpriteEditorDataProviderFromObject(imp);provider.InitSpriteEditorDataProvider();var old=provider.GetSpriteRects();
            // Generated sprites can extend slightly beyond their nominal cell. Split at the
            // nearest transparent row/column so wide wings, horns and tails stay intact.
            bool EmptyColumn(int x,int sy,int ey)
            { for(int y=sy;y<ey;y++)if(pixels[y*tex.width+x].a>165)return false;return true; }
            int Separator(int nominal,int sy,int ey)
            {
                for(int d=0;d<tex.width/8;d++)
                {
                    if(nominal-d>0&&EmptyColumn(nominal-d,sy,ey))return nominal-d;
                    if(nominal+d<tex.width&&EmptyColumn(nominal+d,sy,ey))return nominal+d;
                }
                throw new Exception("No transparent sprite gutter near "+nominal+" in "+path);
            }
            bool EmptyRow(int y)
            {for(int x=0;x<tex.width;x++)if(pixels[y*tex.width+x].a>165)return false;return true;}
            int RowSeparator(int nominal)
            {
                for(int d=0;d<tex.height/6;d++)
                {
                    if(nominal-d>0&&EmptyRow(nominal-d))return nominal-d;
                    if(nominal+d<tex.height&&EmptyRow(nominal+d))return nominal+d;
                }
                throw new Exception("No transparent row gutter near "+nominal+" in "+path);
            }
            var rows=new[]{0,RowSeparator(tex.height/3),RowSeparator(tex.height*2/3),tex.height};
            var edges=new int[3,5];
            for(int r=0;r<3;r++){edges[r,0]=0;edges[r,4]=tex.width;for(int c=1;c<4;c++)edges[r,c]=Separator(c*tex.width/4,rows[2-r],rows[3-r]);}
            var rects=new SpriteRect[names.Length];
            for(int i=0;i<names.Length;i++)
            {
                int sx=edges[i/4,i%4],ex=edges[i/4,i%4+1],sy=rows[2-i/4],ey=rows[3-i/4],x0=ex,y0=ey,x1=sx,y1=sy;
                for(int y=sy;y<ey;y++)for(int x=sx;x<ex;x++)if(pixels[y*tex.width+x].a>165){x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);}
                if(x0>x1)throw new Exception("Empty stage sprite "+i);
                rects[i]=new SpriteRect{name=names[i],rect=new Rect(x0,y0,x1-x0+1,y1-y0+1),alignment=SpriteAlignment.Center,pivot=new Vector2(.5f,.5f),spriteID=old.FirstOrDefault(r=>r.name==names[i])?.spriteID??GUID.Generate()};
            }
            provider.SetSpriteRects(rects);provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)));provider.Apply();
            imp.maxTextureSize=1024;imp.isReadable=false;imp.SaveAndReimport();
        }
    }
}
