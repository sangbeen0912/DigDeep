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
    public static class SeaStageChecks
    {
        static int count;
        static void Check(bool value,string name){count++;if(!value)throw new Exception("Sea stage: "+name);}
        static ForgeSettings settings;static GameSettings mine;
        static ProgressData Data(bool unlocked=true,int level=7)
        {
            var d=ProgressData.Initial(mine,1000);d.energyTenths=1000;d.tutorial=TutorialProgress.Completed();d.forge.swordLevel=level;
            if(unlocked){d.forge.discovered.Add("field-guardian");d.forge.stages.Add(new HuntStageProgress{id="field",defeated=settings.Stage("field").monsters.Concat(new[]{"field-guardian"}).ToList()});}
            return d;
        }
        public static void Run()
        {
            if(!Environment.GetCommandLineArgs().Contains("-digdeep-revision-test"))throw new Exception("Isolated verification flag required.");
            count=0;settings=AssetDatabase.LoadAssetAtPath<ForgeSettings>("Assets/DigDeep/Forge/ForgeSettings.asset");mine=AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");
            var sea=settings.Stage("sea");Check(settings.stages.Length>=2&&settings.monsters.Count(m=>m.id.StartsWith("sea-"))==11&&sea.requiredBoss=="field-guardian"&&sea.boss=="sea-leviathan"&&sea.monsters.Length==10,"sea registered after field with boss gate");
            var run=new ForgeSession(settings,Data(false),_=>true,37);
            Check(!run.StageUnlocked("sea")&&!run.ChooseStage("sea")&&run.Progress.stages.Count==0,"new save cannot select locked sea");
            var icons=new System.Collections.Generic.HashSet<Sprite>();
            for(int i=0;i<11;i++)
            {
                var source=settings.Monster(SeaStageSetup.FieldIds[i]);var m=settings.Monster(SeaStageSetup.SeaIds[i]);
                Check(m.minimumSwordLevel==source.minimumSwordLevel+2&&m.rarity==source.rarity,"matching field difficulty plus two "+m.id);
                Check(m.image!=null&&icons.Add(m.image)&&m.image.texture==settings.Monster("sea-leviathan").image.texture,"distinct sprite on shared atlas "+m.id);
                Check(settings.SwordDamage(m.minimumSwordLevel)>=m.health&&settings.SwordDamage(m.minimumSwordLevel-1)<m.health,"exact minimum threshold "+m.id);
                foreach(bool enough in new[]{false,true})
                {
                    var d=Data(true,m.minimumSwordLevel-(enough?0:1));d.forge.selectedStage="sea";d.forge.stages.Add(new HuntStageProgress{id="sea",currentEnemy=m.id});
                    run=new ForgeSession(settings,d,_=>true,3);Check(run.Attack(out var hit)&&hit.killed==enough&&run.Progress.swordLevel==0,"real attack consumes sword with threshold "+m.id+" "+enough);
                    if(!enough){Check(ProgressData.TryParse(JsonUtility.ToJson(run.Data),out var saved)&&new ForgeSession(settings,saved,_=>true).CurrentMonster.health==m.health,"failed target survives reload at full HP "+m.id);}
                }
            }
            run=new ForgeSession(settings,Data(),_=>true,93);Check(run.StageUnlocked("sea")&&run.ChooseStage("sea"),"field boss unlocks sea before claiming reward");
            var seen=new System.Collections.Generic.HashSet<string>();
            for(int i=0;i<10;i++)
            {
                string id=run.CurrentMonster.id;Check(sea.monsters.Contains(id)&&seen.Add(id),"no-repeat normal draw "+i);run.Progress.swordLevel=7;
                Check(run.Attack(out var hit)&&hit.killed&&run.Claim(id)&&!run.Claim(id),"normal kill and once-only codex reward "+i);Check(run.ChooseStage("sea"),"next encounter saved "+i);
            }
            Check(run.CurrentMonster.id==sea.boss&&run.CurrentMonster.health==25,"leviathan guaranteed after ten normals, HP25");
            run.Progress.swordLevel=6;Check(run.Attack(out var failed)&&!failed.killed&&failed.remainingHealth==6,"+6 leaves six boss HP");
            Check(ProgressData.TryParse(JsonUtility.ToJson(run.Data),out var restored),"sea progress round-trips in existing version nine");
            run=new ForgeSession(settings,restored,_=>true,1);Check(run.ChooseStage("sea")&&run.CurrentMonster.id==sea.boss&&run.CurrentMonster.health==25,"rejoin preserves unresolved leviathan");run.Progress.swordLevel=7;
            Check(run.Attack(out var boss)&&boss.killed&&run.StageCleared("sea"),"+7 kills and clears sea");
            int money=run.Data.money,energy=run.Data.energyTenths;
            Check(run.Claim(sea.boss)&&!run.Claim(sea.boss)&&run.Data.money==money&&run.Data.energyTenths==energy&&Mathf.Approximately(run.TotemMultiplier,1.05f),"sea boss only grants permanent sea totem once");
            Check(run.Claim("field-guardian")&&Mathf.Approximately(run.TotemMultiplier,1.1025f),"both totems multiply independently");
            run.Progress.swordLevel=2;Check(Mathf.Abs(run.CurrentRates.success-99.225f)<.001f,"ninety percent times both totems");
            run.Progress.items.Add(new ForgeItemStock{id="chance",count=1});Check(run.Arm("chance")&&run.CurrentRates.success==100,"additive chance scroll is applied last and capped");
            Check(ProgressData.TryParse(JsonUtility.ToJson(run.Data),out restored)&&new ForgeSession(settings,restored,_=>true).OwnsTotem("sea-totem"),"claimed sea totem persists");
            Check(run.ChooseStage("sea")&&run.CurrentMonster==null,"cleared sea never respawns enemies");
            var imp=(TextureImporter)AssetImporter.GetAtPath("Assets/DigDeep/Art/SeaEnemies.png");Check(!imp.isReadable&&!imp.mipmapEnabled&&imp.maxTextureSize==1024,"atlas bounded memory");
            imp=(TextureImporter)AssetImporter.GetAtPath("Assets/DigDeep/Art/HuntSea.png");Check(!imp.isReadable&&!imp.mipmapEnabled&&imp.maxTextureSize<=1024&&sea.battleBackground!=null,"sea background configured and bounded");
            Screens();
            foreach(string key in new[]{"DigDeep.Progress.v1.Verification","DigDeep.Progress.backup.v1.Verification","DigDeep.Money.v1.Verification"})PlayerPrefs.DeleteKey(key);PlayerPrefs.Save();
            Directory.CreateDirectory("Logs/SeaStage");File.WriteAllText("Logs/SeaStage/checks.txt","PASS "+count+" sea-stage checks. Isolated verification data only.\n");Debug.Log("DIGDEEP_SEA_STAGE_CHECKS_PASSED "+count);
        }
        static ForgeScreen Open(string scene,ProgressData data)
        {new ProgressStore().Reset(data);EditorSceneManager.OpenScene(ForgeNavigation.ScenePath(scene));var screen=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();screen.Awake();screen.LateUpdate();return screen;}
        static void Capture(ForgeScreen screen,string name)
        {
            Canvas.ForceUpdateCanvases();foreach(var t in screen.Root.GetComponentsInChildren<Text>())if(t.gameObject.activeInHierarchy&&!string.IsNullOrEmpty(t.text)&&t.rectTransform.rect.width>1)Check(t.preferredHeight<=t.rectTransform.rect.height+2,"text fits "+name+"/"+t.name);
            ForgeFrameworkChecks.Capture(screen,"sea-"+name);
        }
        static void Screens()
        {
            var screen=Open(ForgeNavigation.Map,Data(false));Check(screen.ActionAt(ForgeMapGraphic.Points[1])==null,"map locked hit target");Capture(screen,"01-locked");
            screen=Open(ForgeNavigation.Map,Data());Check(screen.ActionAt(ForgeMapGraphic.Points[1])=="stage:sea"&&screen.Root.Find("Map destination").GetComponent<Text>().text=="바다","unlocked sea node and destination");Capture(screen,"02-unlocked");
            var d=Data();d.forge.selectedStage="sea";d.forge.stages.Add(new HuntStageProgress{id="sea",currentEnemy="sea-leviathan",defeated=settings.Stage("sea").monsters.ToList()});
            screen=Open(ForgeNavigation.Battle,d);Check(screen.Root.Find("Background").GetComponent<Image>().sprite==settings.Stage("sea").battleBackground,"battle selects sea-specific background");Capture(screen,"03-leviathan");
            foreach(var id in settings.Stage("sea").monsters){d.forge.stages[1].currentEnemy=id;d.forge.stages[1].defeated.Clear();screen=Open(ForgeNavigation.Battle,d);Check(screen.Session.CurrentMonster?.id==id,"preview uses real target "+id);Capture(screen,"enemy-"+id);}
            d=Data();d.forge.discovered=settings.monsters.Select(m=>m.id).ToList();d.forge.claimedRewards.Add("field-guardian");d.forge.claimedRewards.Add("sea-leviathan");
            screen=Open(ForgeNavigation.Forge,d);Check(screen.Root.Find("Permanent totems").GetComponent<Text>().text.Contains("바다"),"forge status shows both totems");Capture(screen,"04-totems");
            screen=Open(ForgeNavigation.Codex,d);screen.Wheel(new Vector2(240,500),-10000);Capture(screen,"05-codex-bottom");screen.Handle("monster:sea-leviathan");Capture(screen,"06-totem-detail");
            screen=Open(ForgeNavigation.Battle,Data());Check(screen.Root.Find("Background").GetComponent<Image>().sprite==screen.battleBackground,"legacy field background preserved");
        }
    }
}
