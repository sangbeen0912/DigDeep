using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using DigDeep.Forge;
namespace DigDeep.Editor
{
    public static class FeedbackChecks
    {
        static int count;static GameSettings mine;static ForgeSettings forge;
        static void Check(bool ok,string name){count++;if(!ok)throw new Exception("Feedback: "+name);}
        static ProgressData Data(bool tutorial=false)
        {var d=ProgressData.Initial(mine,1000);d.energyTenths=100;d.coal=3;d.oil=2;d.uranium=1;d.tutorial=TutorialProgress.Completed();if(tutorial){d.tutorial.menuStep=0;}d.forge.swordLevel=1;d.forge.stages.Add(new HuntStageProgress{id="field",currentEnemy="field-leaf"});return d;}
        static void Fit(Transform root,string scene)
        {Canvas.ForceUpdateCanvases();foreach(var t in root.GetComponentsInChildren<Text>())if(t.gameObject.activeInHierarchy&&!string.IsNullOrEmpty(t.text)&&t.rectTransform.rect.width>1)Check(t.preferredHeight<=t.rectTransform.rect.height+2,"text fits "+scene+"/"+t.name);}
        static ForgeScreen Open(string scene,ProgressData d)
        {new ProgressStore().Reset(d);EditorSceneManager.OpenScene(ForgeNavigation.ScenePath(scene));var s=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();s.Awake();s.LateUpdate();return s;}
        static GameManager Mining(ProgressData d)
        {new ProgressStore().Reset(d);EditorSceneManager.OpenScene(DigDeepSetup.ScenePath);var g=UnityEngine.Object.FindFirstObjectByType<GameManager>();MiningFeatureChecks.Tick(g,"Awake");return g;}
        static void Shot(ForgeScreen s,string n){Fit(s.Root,n);ForgeFrameworkChecks.Capture(s,"feedback-"+n);}
        static void Shot(GameManager g,string n){MiningFeatureChecks.Tick(g.View,"LateUpdate");Fit(g.View.UiRoot,n);MiningFeatureChecks.Capture(g,"feedback-"+n);}
        public static void Run()
        {
            if(!Environment.GetCommandLineArgs().Contains("-digdeep-revision-test"))throw new Exception("Verification flag required");count=0;
            mine=AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");forge=AssetDatabase.LoadAssetAtPath<ForgeSettings>("Assets/DigDeep/Forge/ForgeSettings.asset");
            var g=Mining(Data());var root=g.View.UiRoot;
            Check(root.Find("가방/Label").GetComponent<Text>().text=="가방","mining bag button");Shot(g,"01-ready");g.HandleAction("inventory");MiningFeatureChecks.Tick(g.View,"LateUpdate");
            var panel=root.Find("Trading and confirmation");Check(panel.Find("Title").GetComponent<Text>().text=="가방","mining bag title");
            var help=panel.Find("Inventory content/Energy inventory card/Energy guidance").GetComponent<Text>().text;
            Check(help.Contains("석탄")&&help.Contains("석유")&&help.Contains("우라늄")&&help.Contains("검 강화")&&help.Contains("제련"),"energy source and uses in bag");Shot(g,"02-bag");
            var list=panel.Find("Inventory content/Discovered inventory list/Scrollable content");g.View.MenuWheel(new Vector2(240,500),-1000);Check(list.GetComponent<RectTransform>().anchoredPosition.y>0,"bag still scrolls");g.HandleAction("close");
            g.HandleAction("upgrade");Shot(g,"03-refinery");g.HandleAction("refinery-convert");Shot(g,"04-energy-conversion");int before=g.Session.EnergyTenths;g.HandleAction("convert");Check(g.Session.EnergyTenths==before+mine.ConversionRate(Mineral.Coal)&&g.Session.Coal==2,"conversion economics unchanged");
            g=Mining(Data(true));g.HandleAction("inventory");MiningFeatureChecks.Tick(g.View,"LateUpdate");Shot(g,"05-tutorial-bag");Check(g.Tutorial.Prompt==TutorialPrompt.Inventory,"existing menu tutorial retained");g.HandleAction("close");g.HandleAction("shop");g.HandleAction("close");g.HandleAction("upgrade");Shot(g,"06-tutorial-refinery");
            var s=Open(ForgeNavigation.Forge,Data());Check(s.Root.Find("items/Label").GetComponent<Text>().text=="가방","forge bag caption");Check(s.ActionAt(new Vector2(262,77))=="energy-help","energy help is touchable");
            int money=s.Session.Data.money,energy=s.Session.Data.energyTenths;var point=s.ScreenPoint(new Vector2(262,77));s.Input.Down(point);s.Input.Up(point);
            Check(s.Modal=="energy-help"&&s.ActionAt(new Vector2(240,760))=="close-panel"&&s.ActionAt(new Vector2(240,770))=="close-panel","modal close receives touch instead of enhancement");
            var recipes=s.Root.Find("Energy help panel/Energy recipe list/Content").GetComponentsInChildren<Text>();Check(recipes.Length==3&&recipes.Any(t=>t.text.Contains("0.1"))&&recipes.Any(t=>t.text.Contains("10.0")),"real energy recipes shown");Shot(s,"07-forge-energy-help");
            s.Handle("enhance");Check(s.Session.Data.money==money&&s.Session.Data.energyTenths==energy,"help cannot spend resources");s.Handle("close-panel");Check(s.Modal==null&&s.ActionAt(new Vector2(240,770))=="enhance","close restores enhancement input");
            s.Handle("items");Check(s.Root.Find("Items panel/Title").GetComponent<Text>().text=="가방","forge bag panel title");Shot(s,"08-forge-bag");
            s=Open(ForgeNavigation.Battle,Data());var warning=s.Root.Find("Sword consumption rule");Check(warning.gameObject.activeSelf&&s.ActionAt(new Vector2(240,750))=="attack","warning visible before attack without extra transaction");Shot(s,"09-before-attack");
            s.Handle("attack");Check(s.Session.Progress.swordLevel==0&&!warning.gameObject.activeSelf&&s.Busy,"attack actually consumes sword and replaces warning");var flags=BindingFlags.NonPublic|BindingFlags.Instance;typeof(ForgeScreen).GetField("attackStarted",flags).SetValue(s,Time.unscaledTime-2);typeof(ForgeScreen).GetField("busyUntil",flags).SetValue(s,0f);s.LateUpdate();
            Check(s.Root.Find("Attack result").GetComponent<Text>().text.Contains("0강 철검")&&s.ActionAt(new Vector2(240,750))=="result-return","result explains zero-level sword and keeps return flow");Shot(s,"10-attack-result");
            new ProgressStore().Reset(Data());EditorSceneManager.OpenScene(ForgeNavigation.ScenePath(ForgeNavigation.Forge));s=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();var clone=UnityEngine.Object.Instantiate(s.miningSettings);clone.conversionRecipes=new[]{new ConversionRecipe{mineral=Mineral.Coal,energyTenthsPerOre=7}};s.miningSettings=clone;s.Awake();s.Handle("energy-help");
            recipes=s.Root.Find("Energy help panel/Energy recipe list/Content").GetComponentsInChildren<Text>();Check(recipes.Length==1&&recipes[0].text.Contains("0.7"),"help follows recipe configuration");UnityEngine.Object.DestroyImmediate(clone);
            Directory.CreateDirectory("Logs/Feedback");File.WriteAllText("Logs/Feedback/checks.txt","PASS "+count+" feedback guidance checks; .Verification data only.\n");foreach(string key in new[]{"DigDeep.Progress.v1.Verification","DigDeep.Progress.backup.v1.Verification","DigDeep.Money.v1.Verification"})PlayerPrefs.DeleteKey(key);PlayerPrefs.Save();Debug.Log("DIGDEEP_FEEDBACK_CHECKS_PASSED "+count);
        }
        public static void Regression(){Run();JournalUiChecks.RunAll();DragonStageChecks.Run();AnalyticsChecks.Run();Debug.Log("DIGDEEP_FEEDBACK_REGRESSION_PASSED");}
    }
}
