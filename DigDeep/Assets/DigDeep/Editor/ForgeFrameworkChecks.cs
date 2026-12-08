using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using DigDeep.Forge;

namespace DigDeep.Editor
{
    public static class ForgeFrameworkChecks
    {
        static int checks;
        static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        static void Check(bool value,string title){checks++;if(!value)throw new Exception("Forge framework: "+title);}
        static ProgressData Data(GameSettings mining,int level=3)
        {
            var d=ProgressData.Initial(mining,1000);d.energyTenths=1000;d.tutorial=TutorialProgress.Completed();d.forge.swordLevel=level;
            foreach(string id in new[]{"protection","chance","double"})d.forge.items.Add(new ForgeItemStock{id=id,count=3});return d;
        }
        static ForgeSettings Fixture(ForgeSettings source)
        {
            var s=UnityEngine.Object.Instantiate(source);s.hideFlags=HideFlags.DontUnloadUnusedAsset;s.enhancementMoneyByLevel=Array.Empty<int>();s.enhancementEnergyByLevel=Array.Empty<int>();s.enhancementMoney=20;s.enhancementEnergyTenths=10;s.swordDamageByLevel=new float[]{50,50,50,50,50,50};
            s.monsters=new[]{new HuntMonsterDefinition{id="fixture-a",title="검증용 A",health=10,firstReward=new ForgeReward{configured=true,money=10,energyTenths=5,items=new[]{new ForgeItemStock{id="protection",count=1}}}},new HuntMonsterDefinition{id="fixture-b",title="검증용 B",health=20},new HuntMonsterDefinition{id="fixture-boss",title="검증용 보스",health=30}};
            s.stages=new[]{new HuntStageDefinition{id="field",title="들판",monsters=new[]{"fixture-a","fixture-b"},boss="fixture-boss"},new HuntStageDefinition{id="fixture-next",title="검증용 다음 구역",requiredBoss="fixture-boss"}};return s;
        }
        public static void Run()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-digdeep-revision-test")<0)throw new Exception("Isolated verification flag required.");checks=0;
            var mining=AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");
            var source=AssetDatabase.LoadAssetAtPath<ForgeSettings>("Assets/DigDeep/Forge/ForgeSettings.asset");var s=Fixture(source);
            try{Unconfigured(source,mining);Enhancement(s,mining);Encounters(s,mining);Saving(s,mining);Screens(source,mining);FixtureScreens(s,mining);PortalAndReset(mining);}
            finally
            {
                UnityEngine.Object.DestroyImmediate(s);EditorSceneManager.OpenScene(DigDeepSetup.ScenePath);
                foreach(string key in new[]{"DigDeep.Progress.v1.Verification","DigDeep.Progress.backup.v1.Verification","DigDeep.Money.v1.Verification"})PlayerPrefs.DeleteKey(key);PlayerPrefs.Save();
            }
            Directory.CreateDirectory("Logs/ForgeFramework");File.WriteAllText("Logs/ForgeFramework/checks.txt","PASS "+checks+"\nPrototype balance and first field are configured. Test fixtures are isolated. No player build.\n");Debug.Log("DIGDEEP_FORGE_FRAMEWORK_CHECKS_PASSED "+checks);
        }
        static void Unconfigured(ForgeSettings s,GameSettings mining)
        {
            Check(s.enhancementMoney==10&&s.enhancementEnergyTenths==1&&s.maximumSwordLevel==20&&s.enhancementRules.Length==20&&s.swordDamageByLevel.Length==21,"authorized prototype costs, twenty levels and sword damage are configured");
            Check(s.monsters.Length==33&&s.stages.Length==3&&s.stages[0].id=="field"&&s.stages[0].monsters.Length==10&&!string.IsNullOrEmpty(s.stages[0].boss),"field and sea registered with ten field monsters and a boss");
            Check(s.items.Length==3&&s.items.All(i=>i.moneyPrice>0),"three scrolls have prototype shop prices");
            var missing=ScriptableObject.CreateInstance<ForgeSettings>();missing.monsters=s.monsters;
            var run=new ForgeSession(missing,Data(mining),_=>true,1);string before=JsonUtility.ToJson(run.Data);
            Check(!run.CanEnhance&&!run.Enhance(out _)&&!run.CanAttack&&!run.Attack(out _)&&!run.Buy("protection")&&before==JsonUtility.ToJson(run.Data),"unconfigured actions never spend resources");
            UnityEngine.Object.DestroyImmediate(missing);
            var paths=EditorBuildSettings.scenes.Where(x=>x.enabled).Select(x=>x.path).ToArray();
            Check(paths[0]==TitleScreenSetup.ScenePath&&paths.Contains(DigDeepSetup.ScenePath)&&ForgeNavigation.AdventureScenes.All(n=>paths.Contains(ForgeNavigation.ScenePath(n))),"title, mining and four adventure scenes registered");
        }
        static void Enhancement(ForgeSettings s,GameSettings mining)
        {
            foreach(var outcome in new[]{EnhancementOutcome.Success,EnhancementOutcome.Maintain,EnhancementOutcome.Damage,EnhancementOutcome.Destroy})
            {
                var rates=new EnhancementRates{success=outcome==EnhancementOutcome.Success?100:0,maintain=outcome==EnhancementOutcome.Maintain?100:0,damage=outcome==EnhancementOutcome.Damage?100:0,destroy=outcome==EnhancementOutcome.Destroy?100:0};
                s.enhancementRules=new[]{new EnhancementRule{level=3,normal=rates,withChanceScroll=rates}};
                var run=new ForgeSession(s,Data(mining),_=>true,1);
                Check(run.Arm("double")&&!run.Arm("double")&&run.Arm("chance")&&!run.Arm("protection"),outcome+" two distinct scroll limit");
                Check(run.Stock("double")==3&&run.Stock("chance")==3,"selection is reversible reservation, not spending");
                Check(run.Enhance(out var result)&&result.after==(outcome==EnhancementOutcome.Success?5:outcome==EnhancementOutcome.Maintain?3:outcome==EnhancementOutcome.Damage?2:0),outcome+" confirmed enhancement rule");
                Check(run.Data.money==980&&run.Data.energyTenths==990&&run.Stock("double")==2&&run.Stock("chance")==2&&run.Progress.armedItems.Count==0,outcome+" pays once and consumes scrolls regardless of outcome");
                if(outcome==EnhancementOutcome.Damage||outcome==EnhancementOutcome.Destroy)
                {
                    run=new ForgeSession(s,Data(mining),_=>true,1);run.Arm("protection");run.Enhance(out result);
                    Check(result.outcome==EnhancementOutcome.Maintain&&result.protectedResult&&run.Progress.swordLevel==3&&run.Stock("protection")==2,"protection converts "+outcome+" to maintain");
                }
            }
            s.enhancementRules=new[]{new EnhancementRule{level=3,normal=new EnhancementRates{maintain=100},withChanceScroll=new EnhancementRates{success=100}}};
            var boosted=new ForgeSession(s,Data(mining),_=>true);boosted.Arm("chance");boosted.Enhance(out var boostedResult);
            Check(boostedResult.outcome==EnhancementOutcome.Success&&boosted.Progress.swordLevel==4,"chance scroll uses separately configured increased-success rates");
            var failed=new ForgeSession(s,Data(mining),_=>false);string snapshot=JsonUtility.ToJson(failed.Data);
            Check(!failed.Enhance(out _)&&!failed.Arm("double")&&snapshot==JsonUtility.ToJson(failed.Data),"failed saving cannot consume currency, level or inventory");
            var empty=Data(mining);empty.money=0;empty.energyTenths=0;var poor=new ForgeSession(s,empty,_=>true);
            Check(!poor.Enhance(out _)&&poor.Data.money==0&&poor.Progress.swordLevel==3,"insufficient resources do not apply random outcomes");
        }
        static void Encounters(ForgeSettings s,GameSettings mining)
        {
            var run=new ForgeSession(s,Data(mining),_=>true,23);
            Check(!run.StageUnlocked("fixture-next")&&run.ChooseStage("field"),"only starting stage initially accessible");
            string first=run.CurrentMonster.id;run.ChooseStage("field");Check(run.CurrentMonster.id==first,"leaving and re-entering cannot reroll enemy");
            var restored=new ForgeSession(s,run.Data,_=>true,99);restored.ChooseStage("field");Check(restored.CurrentMonster.id==first,"reconnect retains unresolved enemy despite new seed");
            Check(run.Attack(out var hit)&&hit.killed&&run.Progress.swordLevel==0&&!run.Attack(out _),"one strike destroys sword, commits kill and blocks second hit");
            run.ChooseStage("field");Check(run.CurrentMonster.id!=first&&run.CurrentMonster.id!="fixture-boss","normal opponents do not repeat and boss waits");
            run.Attack(out _);run.ChooseStage("field");Check(run.CurrentMonster.id=="fixture-boss","boss appears exactly after all normals defeated");
            run.Attack(out _);Check(run.StageUnlocked("fixture-next")&&run.Progress.discovered.Count==3,"boss defeat unlocks next stage and saves collection");
            run.ChooseStage("field");Check(run.CurrentMonster==null,"no unplanned repeat cycle added after clearing stage");
            int money=run.Data.money,energy=run.Data.energyTenths,stock=run.Stock("protection");
            Check(run.Claim("fixture-a")&&run.Data.money==money+10&&run.Data.energyTenths==energy+5&&run.Stock("protection")==stock+1,"first rewards are paid through codex claim only");
            Check(!run.Claim("fixture-a")&&new ForgeSession(s,run.Data,_=>true).Progress.claimedRewards.Contains("fixture-a"),"claim flag persists and forbids double reward");
            s.swordDamageByLevel=new float[]{1,2,3,4};run=new ForgeSession(s,Data(mining),_=>true,4);run.ChooseStage("field");string pending=run.CurrentMonster.id;float maximum=run.CurrentMonster.health;
            Check(run.Attack(out hit)&&!hit.killed&&hit.remainingHealth==maximum-4&&run.Progress.swordLevel==0&&run.CurrentMonster.id==pending,"failure preserves target and result damage, destroys sword");
            restored=new ForgeSession(s,run.Data,_=>true,33);restored.ChooseStage("field");
            Check(restored.CurrentMonster.id==pending&&restored.CurrentMonster.health==maximum&&!restored.Progress.discovered.Contains(pending),"failed enemy returns full HP and stays required after reconnect");
            var overflow=run.Data;overflow.money=int.MaxValue;overflow.forge.discovered.Add("fixture-a");var capped=new ForgeSession(s,overflow,_=>true);
            Check(!capped.Claim("fixture-a"),"reward capacity failure cannot discard rewards");
        }
        static void Saving(ForgeSettings s,GameSettings mining)
        {
            for(int v=1;v<=8;v++)
            {
                var old=Data(mining);old.version=v;old.bestDepth=83;old.completedAdRuns=17;old.ruby=7;
                string json=JsonUtility.ToJson(old);Check(ProgressData.TryParse(json,out var parsed)&&parsed.version==9&&parsed.bestDepth==83&&parsed.completedAdRuns==17&&parsed.ruby==7&&parsed.picks[0].id=="WOOD","legacy growth migration "+v);
            }
            const string legacy="{\"version\":8,\"money\":123,\"picks\":[{\"id\":\"IRON\"}]}";
            Check(ProgressData.TryParse(legacy,out var migrated)&&migrated.money==123&&migrated.forge.Valid&&migrated.forge.swordLevel==0,"saves without adventure data begin with zero iron sword");
            var d=Data(mining);d.forge.armedItems.Add("double");d.forge.stages.Add(new HuntStageProgress{id="field",currentEnemy="fixture-b",defeated=new System.Collections.Generic.List<string>{"fixture-a"}});
            var miningSession=new MiningSession(mining,d);miningSession.Start();miningSession.Strike();
            Check(JsonUtility.ToJson(miningSession.Growth().forge)==JsonUtility.ToJson(d.forge),"mining rewards preserve forge, scroll choices and enemy progress");
            d.forge.swordLevel=-1;Check(!ProgressData.TryParse(JsonUtility.ToJson(d),out _),"negative sword level rejected");d.forge.swordLevel=0;
            d.forge.armedItems.Add("double");Check(!ProgressData.TryParse(JsonUtility.ToJson(d),out _),"duplicate armed scroll rejected");d.forge.armedItems.Clear();
            d.forge.claimedRewards.Add("never-defeated");Check(!ProgressData.TryParse(JsonUtility.ToJson(d),out _),"claim without defeat rejected");
        }
        static ForgeScreen Open(string name,ProgressData data,ForgeSettings overrideSettings=null)
        {
            new ProgressStore().Reset(data);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorSceneManager.OpenScene(ForgeNavigation.ScenePath(name));var screen=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();
            // Editor scene unloading can destroy a transient ScriptableObject while its managed fixture data survives.
            // Recreate the native configuration after opening the scene; never alter the production asset.
            if(!ReferenceEquals(overrideSettings,null))
            {
                var copy=ScriptableObject.CreateInstance<ForgeSettings>();copy.maximumSwordLevel=overrideSettings.maximumSwordLevel;copy.enhancementMoney=overrideSettings.enhancementMoney;copy.enhancementEnergyTenths=overrideSettings.enhancementEnergyTenths;
                copy.enhancementRules=overrideSettings.enhancementRules;copy.swordDamageByLevel=overrideSettings.swordDamageByLevel;copy.items=overrideSettings.items;copy.stages=overrideSettings.stages;copy.monsters=overrideSettings.monsters;screen.settings=copy;
            }
            screen.Awake();screen.LateUpdate();Canvas.ForceUpdateCanvases();return screen;
        }
        static void Tap(ForgeScreen s,float x,float y)
        {var p=s.ScreenPoint(new Vector2(x,y));s.Input.Down(p);s.Input.Up(p);s.LateUpdate();Canvas.ForceUpdateCanvases();}
        static void Screens(ForgeSettings source,GameSettings mining)
        {
            var fresh=ProgressData.Initial(mining);var screen=Open(ForgeNavigation.Forge,fresh);
            Check(screen.ActionAt(new Vector2(240,770))==null&&screen.Root.Find("Sword level").GetComponent<Text>().text=="철검 +0","live framework starts at zero iron sword; unconfigured enhance disabled");
            var sword=screen.Root.Find("Iron sword").GetComponent<RectTransform>();
            Check(sword.pivot==new Vector2(.5f,.5f)&&sword.anchoredPosition==new Vector2(240,-427),"aspect-fitted visible sword is centered in portrait safe area");
            Check(screen.Root.Find("Items panel")==null&&screen.Root.Find("Codex detail")==null,"unused modal hierarchies are not created on startup");
            Check(screen.ActionAt(new Vector2(80,650))=="items"&&screen.ActionAt(new Vector2(400,650))=="hunt","symmetric item and hunt buttons above enhancement");Capture(screen,"01-forge-frame");
            var first=screen.ScreenPoint(new Vector2(80,650));screen.Input.Down(first);screen.Input.Down(screen.ScreenPoint(new Vector2(400,650)));screen.Input.Up(first);screen.LateUpdate();
            Check(screen.Modal=="items","second pointer cannot trigger hunt while first touch owns item action");Capture(screen,"02-items-two-columns");
            Tap(screen,120,320);Check(screen.Modal=="confirm"&&screen.ActionAt(new Vector2(140,530))==null,"scroll opens confirmation with unavailable use disabled");Capture(screen,"03-item-confirmation-empty");
            screen.Handle("hunt");Check(screen.Modal=="confirm","confirmation blocks underlying navigation");Tap(screen,330,530);screen.Handle("close-panel");
            Tap(screen,400,120);Check(screen.Modal=="shop","forge shop opens independently");Capture(screen,"04-shop-frame");screen.Handle("close-panel");
            int cachedObjects=screen.Root.GetComponentsInChildren<Transform>(true).Length;
            for(int i=0;i<3;i++){screen.Handle("items");screen.Handle("close-panel");screen.Handle("shop");screen.Handle("close-panel");}
            Check(screen.Root.GetComponentsInChildren<Transform>(true).Length==cachedObjects,"reopening modal panels reuses existing objects");
            Tap(screen,100,130);Check(ForgeNavigation.LastRequestedScene==ForgeNavigation.Mining,"forge back routes to mining");
            screen=Open(ForgeNavigation.Map,fresh);Check(screen.ActionAt(ForgeMapGraphic.Points[0])=="stage:field"&&screen.ActionAt(ForgeMapGraphic.Points[1])==null,"only field selectable; future silhouettes locked");Capture(screen,"05-map-frame");Tap(screen,ForgeMapGraphic.Points[0].x,ForgeMapGraphic.Points[0].y);
            Check(ForgeNavigation.LastRequestedScene==ForgeNavigation.Battle,"field selection requests real battle scene");
            screen=Open(ForgeNavigation.Battle,new ProgressStore().Load(mining));Check(screen.ActionAt(new Vector2(240,750))=="attack"&&screen.Session.CurrentMonster.image!=null,"prototype encounter shows a real enemy and enables one attack");Capture(screen,"06-battle-frame");Tap(screen,90,40);Check(ForgeNavigation.LastRequestedScene==ForgeNavigation.Map,"encounter back returns to map");
            screen=Open(ForgeNavigation.Codex,fresh);Capture(screen,"07-codex-frame");Check(screen.Root.GetComponentsInChildren<Text>(true).Count(t=>t.name.StartsWith("Monster name ")&&t.text=="???")==11,"undefeated prototype monsters remain silhouettes in the codex");
        }
        static void FixtureScreens(ForgeSettings fixture,GameSettings mining)
        {
            var d=Data(mining);var screen=Open(ForgeNavigation.Forge,d,fixture);screen.Handle("items");Tap(screen,120,320);Tap(screen,140,530);
            Check(screen.Session.IsArmed("protection")&&screen.Session.Stock("protection")==3&&new ProgressStore().Load(mining).forge.armedItems.Contains("protection"),"confirmed item reserves one effect, saves selection, consumes no stock yet");
            screen.Handle("close-panel");
            // Data-driven two-column grid with enough entries to require scrolling, isolated from production assets.
            var extra=Enumerable.Range(0,8).Select(i=>new ForgeItemDefinition{id="fixture-item-"+i,title="검증 아이템 "+i,description="검증용 항목"});
            var previous=fixture.items;fixture.items=fixture.items.Concat(extra).ToArray();screen=Open(ForgeNavigation.Forge,d,fixture);screen.Handle("items");screen.Wheel(new Vector2(240,490),-1000);screen.LateUpdate();
            Canvas.ForceUpdateCanvases();Capture(screen,"fixture-item-scroll");
            Check(screen.ActionAt(new Vector2(125,310))!=null&&screen.Root.Find("Items panel/Item grid/Content").GetComponent<RectTransform>().anchoredPosition.y>0,"extended item grid scrolls and retains two columns");fixture.items=previous;
            var failed=new ForgeSession(fixture,d,_=>true,4);failed.ChooseStage("field");screen=Open(ForgeNavigation.Battle,failed.Data,fixture);Tap(screen,240,750);
            Check(screen.Busy&&screen.Session.Progress.swordLevel==0,"one attack immediately saves sword destruction");
            typeof(ForgeScreen).GetField("attackStarted",Private).SetValue(screen,Time.unscaledTime-1.5f);typeof(ForgeScreen).GetField("busyUntil",Private).SetValue(screen,0f);screen.LateUpdate();
            var bar=screen.Root.Find("Health fill").GetComponent<RectTransform>();Check(bar.sizeDelta.x>0&&bar.sizeDelta.x<366&&screen.ActionAt(new Vector2(240,750))=="result-return","failed attack shows actual HP loss and direct return action");Capture(screen,"fixture-battle-result");Tap(screen,240,750);Check(ForgeNavigation.LastRequestedScene==ForgeNavigation.Forge,"result returns directly to forge");
        }
        static void PortalAndReset(GameSettings mining)
        {
            var d=Data(mining);EditorSceneManager.OpenScene(DigDeepSetup.ScenePath);new ProgressStore().Reset(d);
            var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DigDeep/Prefabs/DigDeepGame.prefab"));
            try
            {
                var g=root.GetComponent<GameManager>();MiningFeatureChecks.Tick(g,"Awake");var portal=root.GetComponentInChildren<ForgePortal>();portal.Attach();MiningFeatureChecks.Tick(g.View,"LateUpdate");
                Check(root.GetComponentsInChildren<ForgePortal>(true).Length==1&&g.View.ActionAt(GameUILayout.ForgeEntrance.center)=="open-forge","old test grant replaced by forge portal in the same location");
                var before=JsonUtility.ToJson(g.Session.Growth());g.HandleAction("open-forge");Check(ForgeNavigation.LastRequestedScene==ForgeNavigation.Forge&&before==JsonUtility.ToJson(g.Session.Growth()),"portal changes scenes without granting resources");
                g.Play();MiningFeatureChecks.Tick(g.View,"LateUpdate");Check(g.View.ActionAt(GameUILayout.ForgeEntrance.center)!="open-forge"&&!g.View.UiRoot.Find("Forge entrance").gameObject.activeSelf,"portal hidden and unavailable while mining");
                g.Regroup();g.HandleAction("reset");g.HandleAction("reset-next");g.HandleAction("reset-confirm");var reset=new ProgressStore().Load(mining);
                Check(reset.forge.swordLevel==0&&reset.forge.items.Count==0&&reset.forge.stages.Count==0&&reset.forge.claimedRewards.Count==0&&reset.picks.Count==1,"existing two-confirm reset clears adventure and mining together");
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        public static void Capture(ForgeScreen screen,string name)
        {
            screen.LateUpdate();var savedScale=screen.Root.localScale;var savedPosition=screen.Root.anchoredPosition;var canvas=screen.GetComponentInChildren<Canvas>();var camera=Camera.main;var target=new RenderTexture(480,854,24);target.Create();
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;camera.targetTexture=target;
            Canvas.ForceUpdateCanvases();screen.Root.localScale=Vector3.one;screen.Root.anchoredPosition=Vector2.zero;Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});var old=RenderTexture.active;RenderTexture.active=target;
            var image=new Texture2D(480,854,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,480,854),0,0);image.Apply();Directory.CreateDirectory("Logs/ForgeFramework");File.WriteAllBytes("Logs/ForgeFramework/"+name+".png",image.EncodeToPNG());
            RenderTexture.active=old;camera.targetTexture=null;canvas.renderMode=RenderMode.ScreenSpaceOverlay;screen.Root.localScale=savedScale;screen.Root.anchoredPosition=savedPosition;Canvas.ForceUpdateCanvases();UnityEngine.Object.DestroyImmediate(image);target.Release();UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
