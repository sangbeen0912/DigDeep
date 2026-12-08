using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using DigDeep.Forge;
namespace DigDeep.Editor
{
    public static class JournalUiChecks
    {
        static int checks;
        static readonly List<string> fit=new List<string>();
        static void Require(bool value,string name){checks++;if(!value)throw new Exception("Journal UI: "+name);}
        static ProgressData Data(GameSettings settings)
        {
            var d=ProgressData.Initial(settings,100000);d.energyTenths=5000;d.tutorial=TutorialProgress.Completed();
            d.coal=d.iron=d.gold=d.diamond=d.oil=d.ruby=d.sapphire=d.uranium=25;
            d.picks=new List<PickProgress>{new PickProgress{id="SUPERALLOY"},new PickProgress{id="IRON"},new PickProgress{id="WOOD"},new PickProgress{id="STONE"}};
            d.forge.swordLevel=3;d.forge.selectedStage="field";d.forge.stages.Add(new HuntStageProgress{id="field",currentEnemy="field-leaf"});
            d.forge.items.Add(new ForgeItemStock{id="chance",count=3});d.forge.items.Add(new ForgeItemStock{id="protection",count=3});
            foreach(var m in AssetDatabase.LoadAssetAtPath<ForgeSettings>("Assets/DigDeep/Forge/ForgeSettings.asset").monsters)d.forge.discovered.Add(m.id);
            return d;
        }
        static void TextFit(Transform root,string name)
        {
            Canvas.ForceUpdateCanvases();
            foreach(var t in root.GetComponentsInChildren<Text>())
                if(t.gameObject.activeInHierarchy&&!string.IsNullOrEmpty(t.text)&&t.rectTransform.rect.width>1&&t.preferredHeight>t.rectTransform.rect.height+2)
                    fit.Add(name+" / "+t.name+" h="+t.preferredHeight+" box="+t.rectTransform.rect.height+" text="+t.text.Replace("\n"," | "));
        }
        static void MineShot(GameManager g,string name){MiningFeatureChecks.Capture(g,"journal-"+name);TextFit(g.View.UiRoot,name);}
        static void ForgeShot(ForgeScreen s,string name){ForgeFrameworkChecks.Capture(s,"journal-"+name);TextFit(s.Root,name);}
        static ForgeScreen Open(ForgePage page,string scene,ProgressData data)
        {new ProgressStore().Reset(data);EditorSceneManager.OpenScene(ForgeNavigation.ScenePath(scene));var s=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();s.Awake();s.LateUpdate();return s;}
        public static void RunAll()
        {
            RuleChecks.Run();EquipmentChecks.Run();ComputerBlockChecks.Run();RunUiAndForgeChecks();
        }
        public static void RunUiAndForgeChecks()
        {
            Line5FeatureChecks.Run();
            ForgeEnhancementChecks.Run();PurchaseChecks.Run();AdFeatureChecks.Run();UiRecordFeatureChecks.Run();Run();
            Debug.Log("DIGDEEP_JOURNAL_REGRESSION_PASSED");
        }
        public static void Run()
        {
            if(!Environment.GetCommandLineArgs().Contains("-digdeep-revision-test"))throw new Exception("Isolated verification flag required.");
            checks=0;fit.Clear();AssetDatabase.Refresh();var settings=AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");
            Require(Resources.Load<Font>("DigDeep/JournalTitle")!=null,"licensed pixel heading font included");
            var data=Data(settings);new ProgressStore().Reset(data);EditorSceneManager.OpenScene(DigDeepSetup.ScenePath);
            var game=UnityEngine.Object.FindFirstObjectByType<GameManager>();MiningFeatureChecks.Tick(game,"Awake");
            game.GetComponentInChildren<ForgePortal>().Attach();MiningFeatureChecks.Tick(game.View,"LateUpdate");
            Require(game.View.UiRoot.GetComponentsInChildren<JournalImage>(true).Length>20,"shared surfaces cover mining and menus");
            Require(game.View.ActionAt(GameUILayout.Dig.center)=="play"&&game.View.ActionAt(GameUILayout.Shop.center)=="shop","main touch targets unchanged");MineShot(game,"01-ready");
            game.HandleAction("shop");MineShot(game,"02-shop-buy");game.HandleAction("shop-sell");MineShot(game,"03-shop-sale");
            var less=game.View.UiRoot.Find("Trading and confirmation/Shop content/Sale page/Fixed sale controls/sale-less/Label").GetComponent<Text>();
            Require(less.text=="-"&&less.font.HasCharacter('-'),"quantity decrement has a visible font glyph");
            game.View.MenuWheel(new Vector2(240,440),-1000);MineShot(game,"04-sale-scroll");
            game.HandleAction("shop-coupon");MineShot(game,"05-packages");game.HandleAction("close");
            game.HandleAction("inventory");MineShot(game,"06-inventory");
            var content=game.View.UiRoot.Find("Trading and confirmation/Inventory content/Discovered inventory list/Scrollable content");
            var visible=content.GetComponentsInChildren<JournalImage>().Where(i=>i.gameObject.activeSelf).ToArray();
            Require(visible.Length>=4&&visible[0].rectTransform.anchoredPosition.y==visible[1].rectTransform.anchoredPosition.y&&visible[1].rectTransform.anchoredPosition.x>visible[0].rectTransform.anchoredPosition.x,"inventory has two readable columns");
            game.View.MenuWheel(new Vector2(240,500),-1000);MineShot(game,"07-inventory-scroll");Require(content.GetComponent<RectTransform>().anchoredPosition.y>0,"inventory reaches lower rows");game.HandleAction("close");
            game.HandleAction("upgrade");MineShot(game,"08-refinery");game.HandleAction("refinery-convert");MineShot(game,"09-conversion");game.HandleAction("refinery-upgrade");game.HandleAction("upgrade-pick0");MineShot(game,"10-equipment-routes");game.HandleAction("equipment-0");MineShot(game,"11-requirements");game.HandleAction("close");game.HandleAction("close");game.HandleAction("close");
            game.HandleAction("reset");MineShot(game,"12-reset-first");game.HandleAction("reset-next");MineShot(game,"13-reset-second");game.HandleAction("close");
            var fs=Open(ForgePage.Forge,ForgeNavigation.Forge,data);ForgeShot(fs,"14-forge");Require(fs.Root.Find("Enhance money icon")!=null&&fs.Root.Find("Enhance energy icon")!=null,"separate visible enhancement costs");
            fs.Handle("items");ForgeShot(fs,"15-items");fs.Handle("item:chance");ForgeShot(fs,"16-item-confirm");fs.Handle("cancel-item");fs.Handle("close-panel");fs.Handle("shop");ForgeShot(fs,"17-forge-shop");
            fs=Open(ForgePage.Map,ForgeNavigation.Map,data);ForgeShot(fs,"18-map");Require(fs.Root.Find("Map progress")==null,"no monster counter revealed");
            fs=Open(ForgePage.Battle,ForgeNavigation.Battle,data);ForgeShot(fs,"19-battle");
            fs=Open(ForgePage.Codex,ForgeNavigation.Codex,data);ForgeShot(fs,"20-codex");fs.Handle("monster:field-leaf");ForgeShot(fs,"21-codex-reward");
            var fresh=ProgressData.Initial(settings);game=null;new ProgressStore().Reset(fresh);EditorSceneManager.OpenScene(DigDeepSetup.ScenePath);game=UnityEngine.Object.FindFirstObjectByType<GameManager>();MiningFeatureChecks.Tick(game,"Awake");MineShot(game,"22-tutorial");
            Directory.CreateDirectory("Logs/JournalUI");File.WriteAllText("Logs/JournalUI/fit.txt",string.Join("\n",fit));
            Require(fit.Count==0,"all captured text fits its allocated height");
            File.WriteAllText("Logs/JournalUI/checks.txt","PASS "+checks+" journal UI checks; text-fit observations: "+fit.Count+"\n");
            foreach(string key in new[]{"DigDeep.Progress.v1.Verification","DigDeep.Progress.backup.v1.Verification","DigDeep.Money.v1.Verification"})PlayerPrefs.DeleteKey(key);PlayerPrefs.Save();
            Debug.Log("DIGDEEP_JOURNAL_UI_CHECKS_PASSED "+checks+" FIT_OBSERVATIONS "+fit.Count);
        }
    }
}
