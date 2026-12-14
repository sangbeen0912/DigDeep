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
    public static class DragonStageChecks
    {
        static int count;static ForgeSettings settings;static GameSettings mine;
        static void Check(bool value,string name){count++;if(!value)throw new Exception("Dragon Canyon stage: "+name);}
        static ProgressData Data(bool unlocked=true,int level=12)
        {
            var d=ProgressData.Initial(mine,1000);d.energyTenths=1000;d.tutorial=TutorialProgress.Completed();d.forge.swordLevel=level;
            foreach(string id in unlocked?new[]{"field","sea","volcano"}:new[]{"field","sea"})
            {var s=settings.Stage(id);d.forge.discovered.Add(s.boss);d.forge.stages.Add(new HuntStageProgress{id=id,defeated=s.monsters.Concat(new[]{s.boss}).ToList()});}
            return d;
        }
        public static void Run()
        {
            if(!Environment.GetCommandLineArgs().Contains("-digdeep-revision-test"))throw new Exception("Isolated verification flag required.");
            count=0;settings=AssetDatabase.LoadAssetAtPath<ForgeSettings>("Assets/DigDeep/Forge/ForgeSettings.asset");mine=AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");var volcano=settings.Stage("dragon");
            Check(settings.stages.Select(x=>x.id).SequenceEqual(new[]{"field","sea","volcano","dragon"})&&settings.monsters.Length==44&&volcano.requiredBoss=="volcano-behemoth"&&volcano.boss=="dragon-ancient"&&volcano.monsters.Length==10,"fourth stage registered with volcano boss gate");
            Check(volcano.monsters.Select(settings.Monster).Count(m=>m.rarity==MonsterRarity.Common)==5&&volcano.monsters.Select(settings.Monster).Count(m=>m.rarity==MonsterRarity.Rare)==3&&volcano.monsters.Select(settings.Monster).Count(m=>m.rarity==MonsterRarity.Epic)==2,"five common, three rare, two epic");
            var copy=UnityEngine.Object.Instantiate(settings);string before=JsonUtility.ToJson(copy);SeaStageSetup.Apply(copy);VolcanoStageSetup.Apply(copy);DragonStageSetup.Apply(copy);DragonStageSetup.Apply(copy);Check(before==JsonUtility.ToJson(copy),"reapplying content preserves field, sea, volcano and codex order");UnityEngine.Object.DestroyImmediate(copy);
            var run=new ForgeSession(settings,Data(false),_=>true,37);Check(run.StageUnlocked("volcano")&&!run.StageUnlocked("dragon")&&!run.ChooseStage("dragon")&&run.Progress.stages.Count==2,"sea completion alone cannot bypass volcano gate");
            var icons=new System.Collections.Generic.HashSet<Sprite>();
            for(int i=0;i<11;i++)
            {
                var source=settings.Monster(DragonStageSetup.SourceIds[i]);var m=settings.Monster(DragonStageSetup.DragonIds[i]);
                Check(m.minimumSwordLevel==source.minimumSwordLevel+3&&m.rarity==source.rarity,"volcano difficulty plus three "+m.id);
                Check(m.image!=null&&icons.Add(m.image)&&m.image.texture==settings.Monster(volcano.boss).image.texture,"unique sprite on shared atlas "+m.id);
                Check(settings.SwordDamage(m.minimumSwordLevel)>=m.health&&settings.SwordDamage(m.minimumSwordLevel-1)<m.health,"exact minimum threshold "+m.id);
                if(m.rarity!=MonsterRarity.Boss)Check(m.firstReward.money==Enumerable.Range(0,m.minimumSwordLevel).Sum(settings.MoneyCost)*3&&m.firstReward.energyTenths==(m.rarity==MonsterRarity.Common?0:Enumerable.Range(0,m.minimumSwordLevel).Sum(settings.EnergyCost)*2),"existing reward formula "+m.id);
                foreach(bool enough in new[]{false,true})
                {
                    var d=Data(true,m.minimumSwordLevel-(enough?0:1));d.forge.selectedStage="dragon";d.forge.stages.Add(new HuntStageProgress{id="dragon",currentEnemy=m.id});run=new ForgeSession(settings,d,_=>true,3);
                    Check(run.Attack(out var hit)&&hit.killed==enough&&run.Progress.swordLevel==0,"real sword threshold "+m.id+" "+enough);
                    if(!enough)Check(ProgressData.TryParse(JsonUtility.ToJson(run.Data),out var saved)&&new ForgeSession(settings,saved,_=>true).CurrentMonster.health==m.health,"failed target survives reload fully healed "+m.id);
                }
            }
            run=new ForgeSession(settings,Data(),_=>true,93);Check(run.StageUnlocked("dragon")&&run.ChooseStage("dragon"),"volcano boss unlocks dragon canyon before reward claim");var seen=new System.Collections.Generic.HashSet<string>();
            for(int i=0;i<10;i++)
            {string id=run.CurrentMonster.id;Check(volcano.monsters.Contains(id)&&seen.Add(id),"no repeat draw "+i);run.Progress.swordLevel=12;Check(run.Attack(out var hit)&&hit.killed&&run.Claim(id)&&!run.Claim(id),"kill and first reward once "+i);Check(run.ChooseStage("dragon"),"next encounter saved "+i);}
            Check(run.CurrentMonster.id==volcano.boss&&run.CurrentMonster.health==313,"elder dragon guaranteed after ten normals, HP313");run.Progress.swordLevel=11;
            Check(run.Attack(out var failed)&&!failed.killed&&failed.remainingHealth==156,"+11 leaves156 boss HP");Check(ProgressData.TryParse(JsonUtility.ToJson(run.Data),out var restored),"existing version nine stores volcano progress");
            run=new ForgeSession(settings,restored,_=>true,1);Check(run.ChooseStage("dragon")&&run.CurrentMonster.id==volcano.boss&&run.CurrentMonster.health==313,"rejoin preserves elder dragon with full health");run.Progress.swordLevel=12;
            Check(run.Attack(out var boss)&&boss.killed&&run.StageCleared("dragon"),"+12 clears dragon canyon");int money=run.Data.money,energy=run.Data.energyTenths;
            var reward=settings.Monster(volcano.boss).firstReward;Check(reward.totemId=="dragon-totem"&&reward.money==0&&reward.energyTenths==0&&reward.items.Length==0,"boss only awards volcano totem");
            Check(run.Claim(volcano.boss)&&!run.Claim(volcano.boss)&&run.Data.money==money&&run.Data.energyTenths==energy&&Mathf.Approximately(run.TotemMultiplier,1.05f),"volcano totem permanent and once only");
            Check(run.Claim("field-guardian")&&run.Claim("sea-leviathan")&&run.Claim("volcano-behemoth")&&Mathf.Abs(run.TotemMultiplier-1.21550625f)<.00001f,"all four totems multiply");run.Progress.swordLevel=4;
            Check(Mathf.Abs(run.CurrentRates.success-97.2405f)<.001f,"base eighty times four totems");run.Progress.items.Add(new ForgeItemStock{id="chance",count=1});Check(run.Arm("chance")&&run.CurrentRates.success==100,"chance scroll last and cap100");
            Check(ProgressData.TryParse(JsonUtility.ToJson(run.Data),out restored)&&new ForgeSession(settings,restored,_=>true).OwnsTotem("dragon-totem"),"totem ownership round-trips");Check(run.ChooseStage("dragon")&&run.CurrentMonster==null,"no respawn after clearing");
            foreach(string path in new[]{"DragonEnemies","HuntDragonCanyon"}){var imp=(TextureImporter)AssetImporter.GetAtPath("Assets/DigDeep/Art/"+path+".png");Check(!imp.isReadable&&!imp.mipmapEnabled&&imp.maxTextureSize<=1024,"bounded texture memory "+path);}
            Screens();foreach(string key in new[]{"DigDeep.Progress.v1.Verification","DigDeep.Progress.backup.v1.Verification","DigDeep.Money.v1.Verification"})PlayerPrefs.DeleteKey(key);PlayerPrefs.Save();
            Directory.CreateDirectory("Logs/DragonStage");File.WriteAllText("Logs/DragonStage/checks.txt","PASS "+count+" dragon canyon checks. Isolated verification data only.\n");Debug.Log("DIGDEEP_DRAGON_STAGE_CHECKS_PASSED "+count);
        }
        public static void Regression()
        {
            VolcanoStageChecks.Run();SeaStageChecks.Run();JournalUiChecks.RunAll();AnalyticsChecks.Run();
            Debug.Log("DIGDEEP_DRAGON_REGRESSION_PASSED");
        }
        static ForgeScreen Open(string scene,ProgressData data)
        {new ProgressStore().Reset(data);EditorSceneManager.OpenScene(ForgeNavigation.ScenePath(scene));var screen=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();screen.Awake();screen.LateUpdate();return screen;}
        static void Capture(ForgeScreen screen,string name)
        {Canvas.ForceUpdateCanvases();foreach(var t in screen.Root.GetComponentsInChildren<Text>())if(t.gameObject.activeInHierarchy&&!string.IsNullOrEmpty(t.text)&&t.rectTransform.rect.width>1)Check(t.preferredHeight<=t.rectTransform.rect.height+2,"text fits "+name+"/"+t.name);ForgeFrameworkChecks.Capture(screen,"dragon-"+name);}
        static void Screens()
        {
            var screen=Open(ForgeNavigation.Map,Data(false));Check(screen.ActionAt(ForgeMapGraphic.Points[3])==null,"locked map target");Capture(screen,"01-locked");screen=Open(ForgeNavigation.Map,Data());
            Check(screen.ActionAt(ForgeMapGraphic.Points[3])=="stage:dragon"&&screen.Root.Find("Map destination").GetComponent<Text>().text=="용의 협곡","third node and destination");Capture(screen,"02-unlocked");
            var d=Data();d.forge.selectedStage="dragon";d.forge.stages.Add(new HuntStageProgress{id="dragon",currentEnemy="dragon-ancient",defeated=settings.Stage("dragon").monsters.ToList()});screen=Open(ForgeNavigation.Battle,d);
            Check(screen.Root.Find("Background").GetComponent<Image>().sprite==settings.Stage("dragon").battleBackground,"volcano-specific battle background");Capture(screen,"03-elder-dragon");
            foreach(var id in settings.Stage("dragon").monsters){d.forge.stages[3].currentEnemy=id;d.forge.stages[3].defeated.Clear();screen=Open(ForgeNavigation.Battle,d);Check(screen.Session.CurrentMonster?.id==id,"real preview "+id);Capture(screen,"enemy-"+id);}
            d=Data();d.forge.discovered=settings.monsters.Select(m=>m.id).ToList();d.forge.claimedRewards.AddRange(new[]{"field-guardian","sea-leviathan","volcano-behemoth","dragon-ancient"});screen=Open(ForgeNavigation.Forge,d);
            var status=screen.Root.Find("Permanent totems").GetComponent<Text>();Check(status.text.Contains("용의 협곡")&&status.text.Contains("1.2155")&&status.preferredWidth<=status.rectTransform.rect.width,"four totems fit compact status");Capture(screen,"04-totems");
            screen=Open(ForgeNavigation.Codex,d);screen.Wheel(new Vector2(240,500),-10000);Capture(screen,"05-codex-bottom");screen.Handle("monster:volcano-behemoth");Capture(screen,"06-totem-detail");
            foreach(string id in new[]{"field","sea"}){d=Data();d.forge.selectedStage=id;screen=Open(ForgeNavigation.Battle,d);Check(screen.Root.Find("Background").GetComponent<Image>().sprite==(id=="sea"?settings.Stage(id).battleBackground:screen.battleBackground),"previous background preserved "+id);}
        }
    }
}
