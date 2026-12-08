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
    public static class ForgeEnhancementChecks
    {
        static int checks;
        static void Check(bool value,string name){checks++;if(!value)throw new Exception("Enhancement presentation: "+name);}
        public static void Run()
        {
            if(!Environment.GetCommandLineArgs().Contains("-digdeep-revision-test"))throw new Exception("Isolated verification flag required.");
            ForgePrototypeChecks.Run();
            var mine=AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");
            var data=ProgressData.Initial(mine,10000);data.energyTenths=10000;data.forge.swordLevel=5;
            data.forge.items.Add(new ForgeItemStock{id="double",count=5});data.forge.items.Add(new ForgeItemStock{id="protection",count=5});
            new ProgressStore().Reset(data);EditorSceneManager.OpenScene(ForgeNavigation.ScenePath(ForgeNavigation.Forge));
            var screen=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();
            var config=UnityEngine.Object.Instantiate(screen.settings);screen.settings=config;
            screen.Awake();screen.LateUpdate();
            var fx=screen.Root.GetComponentInChildren<ForgeEnhancementFx>(true);
            var sword=screen.Root.Find("Iron sword").GetComponent<Graphic>();var pose=sword.rectTransform;
            Vector2 position=pose.anchoredPosition;Quaternion rotation=pose.localRotation;Vector3 scale=pose.localScale;
            int objects=screen.Root.GetComponentsInChildren<Transform>(true).Length;
            string[] names={"success","maintain","damage","destroy","protected","double"};
            for(int i=0;i<names.Length;i++)
            {
                screen.Session.Progress.swordLevel=5;screen.Session.Progress.armedItems.Clear();
                if(i>=4)Check(screen.Session.Arm(i==4?"protection":"double"),"reserve scroll "+names[i]);
                var rates=new EnhancementRates{success=i==0||i==5?100:0,maintain=i==1?100:0,damage=i==2?100:0,destroy=i==3||i==4?100:0};
                var rule=config.enhancementRules.First(r=>r.level==5);rule.normal=rates;rule.withChanceScroll=rates;
                screen.Refresh();int money=screen.Session.Data.money,energy=screen.Session.Data.energyTenths;
                int moneyCost=screen.Session.EnhancementMoney,energyCost=screen.Session.EnhancementEnergy;
                screen.Handle("enhance");
                Check(screen.Busy&&fx.gameObject.activeSelf,"input locked during "+names[i]);
                Check(screen.Session.Data.money==money-moneyCost&&screen.Session.Data.energyTenths==energy-energyCost,"charge once "+names[i]);
                string saved=JsonUtility.ToJson(screen.Session.Data);screen.Handle("enhance");screen.Handle("items");
                Check(JsonUtility.ToJson(screen.Session.Data)==saved&&screen.Modal==null,"repeat input blocked "+names[i]);
                int expected=i==0?6:i==2?4:i==3?0:i==5?7:5;
                Check(screen.Session.Progress.swordLevel==expected,"correct outcome "+names[i]);
                for(int sample=0;sample<=23;sample++)
                {
                    fx.Render(sample*.05f);
                    Check(pose.anchoredPosition==position&&pose.localRotation==rotation&&pose.localScale==scale,"stationary sword "+names[i]+" frame "+sample);
                }
                Check(!fx.gameObject.activeSelf&&sword.color==Color.white,"clean idle reset "+names[i]);
                // Replay only presentation for deterministic visual QA, never another purchase/roll.
                var outcome=i==0||i==5?EnhancementOutcome.Success:i==2?EnhancementOutcome.Damage:i==3?EnhancementOutcome.Destroy:EnhancementOutcome.Maintain;
                fx.Play(new SwordEnhancementResult{before=5,after=expected,outcome=outcome,protectedResult=i==4});
                fx.Render(.30f);Canvas.ForceUpdateCanvases();
                var label=fx.transform.Find("Result title").GetComponent<Text>();
                Check(label.enabled&&label.text==(i==0?"강화 성공!":i==1?"강화 실패":i==2?"강화 손상!":i==3?"검 파괴!":i==4?"보호 성공!":"대성공!"),"distinct result title "+names[i]);
                Check(fx.canvasRenderer.GetMesh().vertexCount>200,"visible result geometry "+names[i]);
                ForgeFrameworkChecks.Capture(screen,"enhancement-"+names[i]);
                fx.Render(ForgeEnhancementFx.Duration);
                typeof(ForgeScreen).GetField("busyUntil",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(screen,0f);
                screen.LateUpdate();Check(screen.ActionAt(new Vector2(80,650))=="items","input restored "+names[i]);
                Check(screen.Root.GetComponentsInChildren<Transform>(true).Length==objects,"effect objects reused "+names[i]);
            }
            UnityEngine.Object.DestroyImmediate(config);
            foreach(string key in new[]{"DigDeep.Progress.v1.Verification","DigDeep.Progress.backup.v1.Verification","DigDeep.Money.v1.Verification"})PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();Directory.CreateDirectory("Logs/ForgeEnhancement");
            File.WriteAllText("Logs/ForgeEnhancement/checks.txt","PASS "+checks+" enhancement checks plus existing forge prototype/balance regression. No player build.\n");
            Debug.Log("DIGDEEP_ENHANCEMENT_CHECKS_PASSED "+checks);
        }
    }
}
