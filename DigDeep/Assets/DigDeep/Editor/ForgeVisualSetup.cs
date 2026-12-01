using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using DigDeep.Forge;

namespace DigDeep.Editor
{
    public static class ForgeVisualSetup
    {
        static Sprite Load(string name) => AssetDatabase.LoadAllAssetsAtPath("Assets/DigDeep/Art/"+name+".png").OfType<Sprite>().FirstOrDefault();
        static Sprite Scroll(string name) => AssetDatabase.LoadAllAssetsAtPath("Assets/DigDeep/Art/ForgeScrolls.png").OfType<Sprite>().FirstOrDefault(s=>s.name==name);
        public static void Assign(ForgeScreen screen)
        {
            var game=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DigDeep/Prefabs/DigDeepGame.prefab").GetComponent<GameManager>();
            screen.forgeBackground=screen.page==ForgePage.Forge?Load("ForgeBackground"):null;
            screen.ironSword=screen.page==ForgePage.Forge?Load("ForgeIronSword"):null;
            screen.mapBackground=screen.page==ForgePage.Map?Load("HuntWorldMap"):null;
            screen.battleBackground=screen.page==ForgePage.Battle?Load("HuntMeadow"):null;
            screen.frameSkin=Load("ForgeFrame");screen.primarySkin=game.digSkin;screen.shopSkin=game.shopSkin;screen.inventorySkin=game.inventorySkin;
        }
        [MenuItem("DigDeep/Apply forge background and UI (no build)")]
        public static void ApplyAndVerify()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-digdeep-revision-test")<0)throw new Exception("Isolated verification flag required.");
            AssetDatabase.Refresh();
            RefiningContentSetup.Import("ForgeBackground",false,0,1024);
            RefiningContentSetup.Import("ForgeIronSword",true,0,256);
            ImportSlices("ForgeFrame",new[]{"ForgeFrame"},true);
            ImportSlices("ForgeScrolls",new[]{"ProtectionScroll","ChanceScroll","DoubleScroll"},false);
            var config=AssetDatabase.LoadAssetAtPath<ForgeSettings>("Assets/DigDeep/Forge/ForgeSettings.asset");
            config.Item("protection").icon=Scroll("ProtectionScroll");config.Item("chance").icon=Scroll("ChanceScroll");config.Item("double").icon=Scroll("DoubleScroll");EditorUtility.SetDirty(config);
            const string prefabPath="Assets/DigDeep/Prefabs/DigDeepGame.prefab";var prefab=PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var portal=prefab.GetComponentInChildren<ForgePortal>(true);if(portal==null)throw new Exception("Forge portal missing.");
                portal.skin=prefab.GetComponent<GameManager>().upgradeSkin;PrefabUtility.SaveAsPrefabAsset(prefab,prefabPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(prefab);}
            foreach(string name in ForgeNavigation.AdventureScenes)
            {
                var scene=EditorSceneManager.OpenScene(ForgeNavigation.ScenePath(name));var screen=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();Assign(screen);
                if(screen.frameSkin==null||screen.primarySkin==null||screen.shopSkin==null||screen.inventorySkin==null)throw new Exception("Incomplete UI skin references.");
                if(screen.page==ForgePage.Forge&&(screen.forgeBackground==null||screen.ironSword==null))throw new Exception("Incomplete forge art.");
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();ForgeFrameworkChecks.Run();
            EditorSceneManager.OpenScene(DigDeepSetup.ScenePath);Debug.Log("DIGDEEP_FORGE_VISUALS_VERIFIED_NO_BUILD");
        }
        static void ImportSlices(string name,string[] names,bool framed)
        {
            string path="Assets/DigDeep/Art/"+name+".png";var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;importer.npotScale=TextureImporterNPOTScale.None;
            importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.wrapMode=TextureWrapMode.Clamp;importer.alphaIsTransparency=true;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=4096;importer.isReadable=true;importer.SaveAndReimport();
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);var pixels=texture.GetPixels32();
            if(pixels[0].a>10)throw new Exception(name+" requires a transparent background.");
            var factory=new SpriteDataProviderFactories();factory.Init();var provider=factory.GetSpriteEditorDataProviderFromObject(importer);provider.InitSpriteEditorDataProvider();
            var previous=provider.GetSpriteRects();var rects=new SpriteRect[names.Length];
            for(int index=0;index<names.Length;index++)
            {
                int start=index*texture.width/names.Length,end=(index+1)*texture.width/names.Length,x0=end,x1=start,y0=texture.height,y1=0;
                for(int y=0;y<texture.height;y++)for(int x=start;x<end;x++)if(pixels[y*texture.width+x].a>165){x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);}
                if(x0>x1)throw new Exception("Empty UI sprite "+names[index]);float border=framed?(y1-y0+1)*.18f:0;
                rects[index]=new SpriteRect{name=names[index],rect=new Rect(x0,y0,x1-x0+1,y1-y0+1),border=new Vector4(border,border,border,border),alignment=SpriteAlignment.Center,pivot=new Vector2(.5f,.5f),spriteID=previous.FirstOrDefault(r=>r.name==names[index])?.spriteID??GUID.Generate()};
            }
            provider.SetSpriteRects(rects);provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)));
            provider.Apply();importer.maxTextureSize=512;importer.isReadable=false;importer.SaveAndReimport();
        }
    }
}
