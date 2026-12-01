using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using DigDeep.Forge;

namespace DigDeep.Editor
{
    public static class ForgePrototypeChecks
    {
        static int checks;
        static void Check(bool value,string name){checks++;if(!value)throw new Exception("Forge prototype: "+name);}
        public static void Run()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-digdeep-revision-test")<0)throw new Exception("Isolated verification flag required.");
            checks=0;var source=AssetDatabase.LoadAssetAtPath<ForgeSettings>("Assets/DigDeep/Forge/ForgeSettings.asset");var mining=AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");
            for(int i=0;i<20;i++)
            {
                var normal=source.Rates(i,false);var boosted=source.Rates(i,true);
                Check(normal!=null&&boosted!=null&&normal.Valid&&boosted.Valid&&normal.success==ForgePrototypeSetup.Success[i]&&Mathf.Approximately(boosted.success,Mathf.Min(100,normal.success+10)),"valid tier rates and +10 percentage points at level "+i);
                Check(boosted.damage<=normal.damage&&boosted.destroy<=normal.destroy,"chance scroll distributes remaining probability at level "+i);
            }
            Check(source.Rates(14,false).success==4&&source.Rates(19,false).success==.1f,"fifteen is four percent and twenty is one tenth percent");
            Check(source.Rates(1,false).destroy>0&&source.Rates(2,false).damage>0,"early levels can really break or fall");
            Check(source.SwordDamage(4)==15&&source.SwordDamage(5)==16,"boss fails at +4 and is one-shot at +5");
            foreach(var enemy in source.monsters)Check(enemy.image!=null&&enemy.firstReward.configured,"enemy has sprite and first reward "+enemy.id);
            var data=ProgressData.Initial(mining,5000);data.energyTenths=500;data.tutorial=TutorialProgress.Completed();
            foreach(var id in new[]{"chance","double","protection"})data.forge.items.Add(new ForgeItemStock{id=id,count=10});
            var temp=UnityEngine.Object.Instantiate(source);temp.enhancementMoneyByLevel=Array.Empty<int>();temp.enhancementEnergyByLevel=Array.Empty<int>();temp.enhancementMoney=0;temp.enhancementEnergyTenths=0;temp.enhancementRules[19].normal=new EnhancementRates{success=100};temp.enhancementRules[19].withChanceScroll=new EnhancementRates{success=100};
            data.forge.swordLevel=19;var cap=new ForgeSession(temp,data,_=>true,1);cap.Arm("double");cap.Enhance(out var capped);
            Check(capped.after==20&&cap.Settings.SwordDamage(20)>0&&!cap.CanEnhance,"double success stops at playable maximum twenty");UnityEngine.Object.DestroyImmediate(temp);
            var run=new ForgeSession(source,data,_=>true,17);run.ChooseStage("field");
            for(int i=0;i<10;i++)
            {
                string id=run.CurrentMonster.id;Check(id!="field-guardian","normal appears before boss");run.Progress.swordLevel=5;Check(run.Attack(out var hit)&&hit.killed&&run.Progress.swordLevel==0,"one hit consumes sword and records normal");
                Check(run.Claim(id)&&!run.Claim(id),"codex reward can only be claimed once");run.ChooseStage("field");
            }
            Check(run.CurrentMonster.id=="field-guardian","boss guaranteed after ten different field monsters");run.Progress.swordLevel=4;
            Check(run.Attack(out var failed)&&!failed.killed&&failed.remainingHealth==1&&run.Progress.swordLevel==0,"+4 leaves one boss HP and consumes sword");
            var rejoin=new ForgeSession(source,run.Data,_=>true,99);rejoin.ChooseStage("field");Check(rejoin.CurrentMonster.id=="field-guardian"&&rejoin.CurrentMonster.health==16,"failed boss stays and heals on rejoin");
            rejoin.Progress.swordLevel=5;Check(rejoin.Attack(out var boss)&&boss.killed&&rejoin.StageCleared("field"),"+5 defeats boss and marks world node clear");
            Check(rejoin.Claim("field-guardian")&&!rejoin.Claim("field-guardian"),"boss first reward is one-time");
            foreach(string path in new[]{"HuntWorldMap","HuntMeadow","FieldEnemies"})
            {
                var imp=(TextureImporter)AssetImporter.GetAtPath("Assets/DigDeep/Art/"+path+".png");Check(!imp.isReadable&&!imp.mipmapEnabled&&imp.maxTextureSize<=(path=="FieldEnemies"?512:1024),"bounded texture memory "+path);
            }
            ForgeBalanceChecks.Run();Screens(source,mining);
            Directory.CreateDirectory("Logs/ForgePrototype");File.WriteAllText("Logs/ForgePrototype/checks.txt","PASS "+checks+"; prototype tier rates, cap, full field, failure/rejoin, first rewards, map and mobile layout. No build.\n");
            Debug.Log("DIGDEEP_FORGE_PROTOTYPE_CHECKS_PASSED "+checks);
            foreach(string key in new[]{"DigDeep.Progress.v1.Verification","DigDeep.Progress.backup.v1.Verification","DigDeep.Money.v1.Verification"})PlayerPrefs.DeleteKey(key);PlayerPrefs.Save();
        }
        static void Screens(ForgeSettings source,GameSettings mining)
        {
            var data=ProgressData.Initial(mining,1000);data.energyTenths=100;data.forge.items.Add(new ForgeItemStock{id="chance",count=2});data.forge.items.Add(new ForgeItemStock{id="protection",count=2});
            new ProgressStore().Reset(data);EditorSceneManager.OpenScene(ForgeNavigation.ScenePath(ForgeNavigation.Forge));var screen=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();screen.Awake();screen.LateUpdate();
            screen.Session.Arm("chance");screen.Session.Arm("protection");screen.Refresh();
            var preview=screen.Root.Find("Chance card 0/Chance value 0").GetComponent<Text>();var destruction=screen.Root.Find("Chance card 3/Chance value 3").GetComponent<Text>();Check(preview.text=="100%"&&destruction.text=="0%"&&Enumerable.Range(0,4).All(i=>screen.Root.Find("Chance card "+i)!=null),"four separate chance cards reflect equipped scroll effects");
            Check(screen.ActionAt(new Vector2(240,770))=="enhance","funded prototype enables enhancement");
            ForgeFrameworkChecks.Capture(screen,"08-equipped-chances");
            // Production map works at a portrait phone safe-area scale, not just desktop coordinates.
            new ProgressStore().Reset(data);EditorSceneManager.OpenScene(ForgeNavigation.ScenePath(ForgeNavigation.Map));screen=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();screen.Awake();screen.LateUpdate();
            var route=screen.Root.Find("World route").GetComponent<ForgeMapGraphic>();Canvas.ForceUpdateCanvases();
            Check(route!=null&&screen.mapBackground!=null&&screen.Root.Find("Map progress")==null&&!screen.Root.GetComponentsInChildren<Text>(true).Any(t=>t.text.Contains("0 / 10")||t.text.Contains("0/10")),"world map hides monster counts and keeps the route mesh");
            var routeMesh=route.canvasRenderer.GetMesh();Check(routeMesh!=null&&routeMesh.vertexCount>300,"route and node discs generate a visible UI mesh");
            Check(screen.ActionAt(ForgeMapGraphic.Points[0])=="stage:field"&&screen.ActionAt(ForgeMapGraphic.Points[1])==null,"field node is selectable and future nodes are locked");
            screen.Root.localScale=Vector3.one*.6f;var point=screen.ScreenPoint(ForgeMapGraphic.Points[0]);screen.Input.Down(point);screen.Input.Up(point);
            Check(ForgeNavigation.LastRequestedScene==ForgeNavigation.Battle,"scaled phone touch selects the world-map stage");
            data.forge.swordLevel=5;data.forge.stages.Add(new HuntStageProgress{id="field",currentEnemy="field-guardian",defeated=source.Stage("field").monsters.ToList()});
            new ProgressStore().Reset(data);EditorSceneManager.OpenScene(ForgeNavigation.ScenePath(ForgeNavigation.Battle));screen=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();screen.Awake();screen.LateUpdate();ForgeFrameworkChecks.Capture(screen,"09-meadow-boss");
            screen.Handle("attack");var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            typeof(ForgeScreen).GetField("attackStarted",flags).SetValue(screen,Time.unscaledTime-2);typeof(ForgeScreen).GetField("busyUntil",flags).SetValue(screen,0f);screen.LateUpdate();
            Check(screen.Session.StageCleared("field")&&screen.ActionAt(new Vector2(240,750))=="result-return","real boss screen completes and exposes return action");ForgeFrameworkChecks.Capture(screen,"10-boss-victory");
            EditorSceneManager.OpenScene(ForgeNavigation.ScenePath(ForgeNavigation.Map));screen=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();screen.Awake();screen.LateUpdate();ForgeFrameworkChecks.Capture(screen,"11-map-cleared");
            screen.Handle("stage:field");Check(ForgeNavigation.LastRequestedScene==ForgeNavigation.Codex,"cleared node directs to first rewards without respawning enemies");
            EditorSceneManager.OpenScene(ForgeNavigation.ScenePath(ForgeNavigation.Codex));screen=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();screen.Awake();screen.LateUpdate();screen.Handle("monster:field-guardian");ForgeFrameworkChecks.Capture(screen,"12-boss-reward");
        }
    }
}
