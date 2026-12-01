using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using DigDeep.Forge;

namespace DigDeep.Editor
{
    [InitializeOnLoad]
    public static class ForgePlayModeChecks
    {
        const string Prefix="DigDeep.ForgePlayVerification.";
        static ForgePlayModeChecks(){EditorApplication.update+=Update;}
        public static void Run()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-digdeep-revision-test")<0)throw new Exception("Isolated verification flag required.");
            var settings=AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");var d=ProgressData.Initial(settings,321);d.energyTenths=17;d.tutorial=TutorialProgress.Completed();
            d.forge.items.Add(new ForgeItemStock{id="chance",count=3});d.forge.stages.Add(new HuntStageProgress{id="field",currentEnemy="field-leaf"});new ProgressStore().Reset(d);
            EditorSceneManager.OpenScene(DigDeepSetup.ScenePath);UnityEditor.SessionState.SetBool(Prefix+"active",true);UnityEditor.SessionState.SetInt(Prefix+"step",0);
            UnityEditor.SessionState.SetString(Prefix+"error","");UnityEditor.SessionState.SetFloat(Prefix+"deadline",(float)EditorApplication.timeSinceStartup+180);EditorApplication.isPlaying=true;
        }
        static void Require(bool value,string name){if(!value)throw new Exception("Forge play-mode verification: "+name);}
        static void Click(ForgeScreen screen,float x,float y){var p=screen.ScreenPoint(new Vector2(x,y));screen.Input.Down(p);screen.Input.Up(p);}
        static void Update()
        {
            if(!UnityEditor.SessionState.GetBool(Prefix+"active",false))return;int step=UnityEditor.SessionState.GetInt(Prefix+"step",0);
            if(step==10&&!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                string error=UnityEditor.SessionState.GetString(Prefix+"error","");UnityEditor.SessionState.SetBool(Prefix+"active",false);
                foreach(string key in new[]{"DigDeep.Progress.v1.Verification","DigDeep.Progress.backup.v1.Verification","DigDeep.Money.v1.Verification"})PlayerPrefs.DeleteKey(key);PlayerPrefs.Save();
                Directory.CreateDirectory("Logs/ForgeFramework");File.WriteAllText("Logs/ForgeFramework/play-mode-checks.txt",error.Length==0?"PASS actual scene transitions, shop purchase, scroll confirmation, enhancement, world-map touch, attack, codex reward and shared wallet. No build.\n":error);
                if(error.Length==0)Debug.Log("DIGDEEP_FORGE_REAL_SCENE_TRANSITIONS_PASSED_NO_BUILD");else Debug.LogError(error);EditorApplication.Exit(error.Length==0?0:1);return;
            }
            try
            {
                if(EditorApplication.timeSinceStartup>UnityEditor.SessionState.GetFloat(Prefix+"deadline",0))throw new Exception("Play check timed out at step "+step);
                if(!EditorApplication.isPlaying||EditorApplication.isCompiling||EditorApplication.timeSinceStartup<UnityEditor.SessionState.GetFloat(Prefix+"next",0))return;
                string scene=SceneManager.GetActiveScene().name;var screen=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();
                if(step==0&&scene==ForgeNavigation.Mining)
                {
                    var game=UnityEngine.Object.FindFirstObjectByType<GameManager>();if(game?.View==null)return;if(game.View.ActionAt(GameUILayout.ForgeEntrance.center)!="open-forge")return;
                    var p=game.View.ScreenPoint(GameUILayout.ForgeEntrance.center);game.Controls.Down(p);game.Controls.Up(p);Advance(1);
                }
                else if(screen?.Root!=null)
                {
                    if(step==1&&scene==ForgeNavigation.Forge)
                    {
                        Require(screen.Session.Data.money==321&&screen.Session.Data.energyTenths==17,"shared wallet entering forge");
                        Click(screen,400,120);Require(screen.Modal=="shop","shop popup");Click(screen,350,330);Require(screen.Session.Data.money==221&&screen.Session.Stock("chance")==4,"purchase one chance scroll");screen.Handle("close-panel");
                        Click(screen,80,650);Click(screen,350,330);Require(screen.Modal=="confirm","item confirmation");Click(screen,140,530);Require(screen.Session.IsArmed("chance"),"confirmed scroll reservation");screen.Handle("close-panel");
                        Click(screen,240,770);Require(screen.Busy&&screen.Session.Data.money==211&&screen.Session.Data.energyTenths==16&&screen.Session.Stock("chance")==3,"enhancement pays and consumes exactly once");Advance(2,1);
                    }
                    else if(step==2&&scene==ForgeNavigation.Forge&&!screen.Busy){Click(screen,400,650);Advance(3);}
                    else if(step==3&&scene==ForgeNavigation.Map){Click(screen,ForgeMapGraphic.Points[0].x,ForgeMapGraphic.Points[0].y);Advance(4);}
                    else if(step==4&&scene==ForgeNavigation.Battle)
                    {
                        Require(screen.Session.CurrentMonster.id=="field-leaf"&&screen.Session.CanAttack,"persisted encounter is playable");Click(screen,240,750);
                        Require(screen.Busy&&screen.Session.Progress.swordLevel==0&&screen.Session.Progress.discovered.Contains("field-leaf"),"attack destroys sword and records kill");Advance(5,1.4f);
                    }
                    else if(step==5&&scene==ForgeNavigation.Battle&&!screen.Busy){Click(screen,240,750);Advance(6);}
                    else if(step==6&&scene==ForgeNavigation.Forge){Click(screen,400,45);Advance(7);}
                    else if(step==7&&scene==ForgeNavigation.Codex)
                    {
                        Click(screen,95,230);Require(screen.Modal=="codex","defeated enemy opens codex reward");Click(screen,240,678);
                        Require(screen.Session.Progress.claimedRewards.Contains("field-leaf")&&screen.Session.Data.money==241&&screen.Session.Data.energyTenths==16,"one-time codex claim restores expected wallet");
                        screen.Handle("close-panel");Click(screen,90,40);Advance(8);
                    }
                    else if(step==8&&scene==ForgeNavigation.Forge){Click(screen,100,130);Advance(9);}
                }
                if(step==9&&scene==ForgeNavigation.Mining)
                {
                    var game=UnityEngine.Object.FindFirstObjectByType<GameManager>();if(game?.Session==null)return;
                    Require(game.Session.Money==241&&game.Session.EnergyTenths==16,"wallet survives roundtrip");game.SaveGrowth();var data=new ProgressStore().Load(game.settings);
                    Require(data.version==9&&data.forge.claimedRewards.Contains("field-leaf")&&data.forge.stages.Exists(s=>s.id=="field"&&s.defeated.Contains("field-leaf")),"mining save preserves new adventure progress");
                    UnityEditor.SessionState.SetInt(Prefix+"step",10);EditorApplication.isPlaying=false;
                }
            }
            catch(Exception error){UnityEditor.SessionState.SetString(Prefix+"error",error.ToString());UnityEditor.SessionState.SetInt(Prefix+"step",10);EditorApplication.isPlaying=false;}
        }
        static void Advance(int step,float delay=.5f){UnityEditor.SessionState.SetInt(Prefix+"step",step);UnityEditor.SessionState.SetFloat(Prefix+"next",(float)EditorApplication.timeSinceStartup+delay);}
    }
}
