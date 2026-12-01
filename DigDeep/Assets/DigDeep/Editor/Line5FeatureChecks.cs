using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace DigDeep.Editor
{
    public static class Line5FeatureChecks
    {
        static int checks;
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static void Check(bool valid, string label) { checks++; if (!valid) throw new Exception("Line five verification: " + label); }
        static bool Near(float a, float b) => Mathf.Abs(a-b) < .0001f;
        static ProgressData Data(GameSettings s, string id = "WOOD")
        { var d = ProgressData.Initial(s); d.picks[0].id = id; d.tutorial = TutorialProgress.Completed(); return d; }
        static void Force(GameSettings s, Mineral kind, int first = 1, int last = 1)
        {
            s.computerPercent = 0;
            var line = new SpawnLine { firstRow = first, lastRow = last };
            if (kind == Mineral.Ruby) line.rubyPercent = 100;
            else if (kind == Mineral.Sapphire) line.sapphirePercent = 100;
            else if (kind == Mineral.Uranium) line.uraniumPercent = 100;
            else if (kind == Mineral.Oil) line.oilPercent = 100;
            else if (kind == Mineral.Computer) { s.computerPercent = 100; line.guaranteeOne = false; }
            s.spawnLines = new[] { line };
        }
        static void Refresh(GameManager g) { MiningFeatureChecks.Tick(g.View, "LateUpdate"); Canvas.ForceUpdateCanvases(); }
        static GameObject Spawn(GameSettings s, ProgressData d)
        {
            new ProgressStore().Reset(d);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DigDeep/Prefabs/DigDeepGame.prefab"));
            var g = root.GetComponent<GameManager>(); g.settings = s; MiningFeatureChecks.Tick(g, "Awake"); Refresh(g); return root;
        }
        static void Frame(GameManager g, float fraction)
        {
            float duration = (float)typeof(GameManager).GetField("swingDuration", Private).GetValue(g);
            typeof(GameManager).GetField("swingStarted", Private).SetValue(g, Time.unscaledTime - duration * fraction);
            MiningFeatureChecks.Tick(g, "Update"); Refresh(g);
        }
        public static void Run()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-digdeep-revision-test") < 0) throw new Exception("Isolated verification flag required.");
            EditorSceneManager.OpenScene(DigDeepSetup.ScenePath); checks = 0;
            var source = AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");
            var s = UnityEngine.Object.Instantiate(source);
            try { Configuration(source); Spawning(source); Saving(source); DropsAndBonus(s); Timers(s); Interface(source); }
            finally
            {
                UnityEngine.Object.DestroyImmediate(s);
                foreach (string key in new[] { "DigDeep.Progress.v1.Verification", "DigDeep.Progress.backup.v1.Verification", "DigDeep.Money.v1.Verification" }) PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
            Directory.CreateDirectory("Logs/MiningUpgrade"); File.WriteAllText("Logs/MiningUpgrade/line5-checks.txt", "Line five checks: " + checks + "\nEditor only; no player build or deployment.\n");
            Debug.Log("DIGDEEP_LINE5_CHECKS_PASSED " + checks);
        }
        static void Configuration(GameSettings s)
        {
            var l = s.LineAtRow(66);
            Check(s.spawnLines.Length == 5 && l.firstRow == 66 && l.lastRow == 90 && l.RowCount == 25 && s.LineAtRow(90) == l && s.LineAtRow(91) == null, "fifth band covers 66-90 inclusive, 25 rows");
            Check(l.coalPercent == 0 && l.ironPercent == 7 && l.goldPercent == 5 && l.diamondPercent == 1.5f && l.oilPercent == .5f && l.rubyPercent == 2 && l.sapphirePercent == 2 && l.uraniumPercent == .01f, "all fifth-band candidate probabilities");
            Check(s.spawnLines[0].RowCount == 9 && s.spawnLines[1].RowCount == 15 && s.spawnLines[2].RowCount == 20 && s.spawnLines[3].RowCount == 20, "older bands preserved");
            foreach (var k in new[] { Mineral.Ruby, Mineral.Sapphire })
                Check(s.OreHealth(k) == 25 && s.SellPrice(k) == 75 && s.ConversionRate(k) == 0 && !OreCatalog.HasMiningDelay(k), k + " stats, fixed price, no conversion or delay");
            Check(s.OreHealth(Mineral.Uranium) == 3 && s.SellPrice(Mineral.Uranium) == 100 && s.ConversionRate(Mineral.Uranium) == 100, "uranium stats and ten energy");
            Check(s.OreHealth(Mineral.Oil) == 2 && s.SellPrice(Mineral.Oil) == 60 && s.ConversionRate(Mineral.Oil) == 10, "oil revised health, existing price and energy");
            foreach (var k in new[] { Mineral.Computer, Mineral.Oil, Mineral.Uranium }) Check(s.MiningTimeMultiplier(k) == 5, k + " shares fivefold mining delay");
            Check(s.ComputerReward(66) == 55 && s.ComputerReward(90) == 55 && s.ComputerReward(91) == 0 && s.ComputerReward(2) == 12 && s.ComputerReward(46) == 41, "computer excludes fixed-price gems and uses the simple doubled mean");
            Check((int)Mineral.Computer == 6 && (int)Mineral.Oil == 5 && OreCatalog.All.Length == 8, "existing mineral identifiers preserved");
        }
        static void Spawning(GameSettings source)
        {
            var s = UnityEngine.Object.Instantiate(source);
            try
            {
                int ruby = 0, sapphire = 0, uranium = 0, coal = 0; bool guaranteed = true, stable = true;
                for (int seed = 1; seed <= 2000; seed++)
                {
                    var map = new OreSpawnManager(s, seed); int count = 0;
                    for (int y = 65; y < 90; y++) for (int x = 0; x < 5; x++)
                    {
                        var c = new Vector2Int(x,y); var k = map.Kind(c); stable &= k == map.Kind(c);
                        if (OreCatalog.Find(k) != null) count++;
                        if (k == Mineral.Ruby) ruby++; if (k == Mineral.Sapphire) sapphire++; if (k == Mineral.Uranium) uranium++; if (k == Mineral.Coal) coal++;
                    }
                    guaranteed &= count > 0;
                    stable &= map.Kind(new Vector2Int(2,90)) == Mineral.Stone;
                }
                Check(guaranteed && stable && coal == 0 && ruby > 3500 && sapphire > 3500 && uranium > 0 && uranium < 80, "stable production fifth bands, no coal, rare uranium and whole-band ore guarantee");
                s.computerPercent = 0; s.spawnLines = new[] { new SpawnLine { firstRow = 66, lastRow = 90, rubyPercent = float.Epsilon, sapphirePercent = float.Epsilon, uraniumPercent = float.Epsilon } };
                bool single = true;
                for (int seed = 1; seed <= 40; seed++)
                {
                    var map = new OreSpawnManager(s, seed); int found = 0;
                    for (int y = 65; y < 90; y++) for (int x = 0; x < 5; x++) if (OreCatalog.Find(map.Kind(new Vector2Int(x,y))) != null) found++;
                    single &= found == 1;
                }
                Check(single, "one of eligible new ores satisfies the guarantee, not one of each rare kind");
                int[] counts = new int[10]; var rng = new System.Random(23);
                for (int i = 0; i < 16000; i++) counts[(int)OreSpawnManager.Choose(true,true,true,true,true,true,true,true,rng)]++;
                Check(OreCatalog.All.All(e => counts[(int)e.Kind] > 1700 && counts[(int)e.Kind] < 2300) && counts[(int)Mineral.Computer] == 0, "eight collided candidates can each win uniformly");
            }
            finally { UnityEngine.Object.DestroyImmediate(s); }
        }
        static void Saving(GameSettings s)
        {
            for (int v = 1; v <= 7; v++)
            {
                var old = Data(s,"ALLOY"); old.version = v; old.money = 441; old.oil = 8; old.bestDepth = 71; old.completedAdRuns = 12; old.rewardedAdBlockedThrough = 18;
                Check(ProgressData.TryParse(JsonUtility.ToJson(old), out var d) && d.version == 9 && d.money == 441 && d.oil == 8 && d.bestDepth == 71 && d.picks[0].id == "ALLOY" && d.completedAdRuns == 12 && d.rewardedAdBlockedThrough == 18 && d.tutorial.controlsStep == 4 && d.ruby == 0 && d.uranium == 0, "growth/ad/tutorial migration from version " + v);
            }
            var data = Data(s); data.ruby = 4; data.sapphire = 5; data.uranium = 2;
            Check(ProgressData.TryParse(JsonUtility.ToJson(data), out var restored) && restored.discovered.Contains("Ruby") && restored.discovered.Contains("Sapphire") && restored.discovered.Contains("Uranium"), "new stock proves discovery");
            var run = new MiningSession(s,restored);
            Check(run.Convert(Mineral.Uranium,2) && run.EnergyTenths == 200 && run.Uranium == 0 && !run.Convert(Mineral.Ruby,1) && !run.Convert(Mineral.Sapphire,1), "uranium converts exactly; gems do not convert");
            Check(run.Sell(Mineral.Ruby,4) && run.Sell(Mineral.Sapphire,5) && run.Money == 675 && ProgressData.TryParse(JsonUtility.ToJson(run.Growth()), out restored) && restored.discovered.Contains("Uranium") && restored.discovered.Contains("Ruby") && restored.ruby == 0 && restored.sapphire == 0 && restored.uranium == 0, "sold or converted discoveries survive zero stock");
            foreach (string key in new[] { "ruby", "sapphire", "uranium" }) Check(!ProgressData.TryParse(JsonUtility.ToJson(data).Replace("\""+key+"\":"+(key=="ruby"?4:key=="sapphire"?5:2), "\""+key+"\":-1"), out _), "negative stock rejected: " + key);
        }
        static void DropsAndBonus(GameSettings s)
        {
            foreach (var kind in new[] { Mineral.Ruby, Mineral.Sapphire, Mineral.Oil, Mineral.Uranium })
            {
                Force(s,kind,1,100); s.crusherExtraDrops = 3;
                var run = new MiningSession(s,Data(s,"CRUSHER"),5); run.Start();
                while (run.CanMine) run.Strike();
                int stock = run.Stock(kind); bool delayed = OreCatalog.HasMiningDelay(kind);
                Check(stock > 0 && run.IsDiscovered(kind) && run.HasBonusEligibleRunMinerals == !delayed, kind + " discovery and bonus eligibility");
                Check(stock == (kind==Mineral.Ruby || kind==Mineral.Sapphire ? 40 : 20), kind + " crusher bonus applies only to ordinary ores");
                int money = run.Money;
                Check(run.GrantRunMineralBonus() == !delayed && run.Stock(kind) == (delayed?stock:stock+stock/2) && run.Money == money && !run.GrantRunMineralBonus(), kind + " ad excludes delayed ores and cannot grant twice");
            }
            s.crusherExtraDrops = 1; Force(s,Mineral.Uranium,1,10);
            var bomb = new MiningSession(s,Data(s,"DYNAMITE"),8); bomb.Start();
            Check(bomb.Blast(new Vector2Int(2,2)) && bomb.Uranium == 9 && bomb.Picks[0].Remaining == 4 && bomb.Deepest == 0 && bomb.Position.y == -1, "remote blast destroys nine delayed ores, one durability, no depth advance");
            // Mixed ordinary + delayed reward: only earned ordinary stock gets a bonus.
            s.spawnLines = new[] { new SpawnLine {firstRow=1,lastRow=1,rubyPercent=100}, new SpawnLine {firstRow=2,lastRow=2,oilPercent=100}, new SpawnLine {firstRow=3,lastRow=3,uraniumPercent=100} };
            s.rubyHealth = 1; s.woodDurability = 6;
            var mixed = new MiningSession(s,Data(s),4); mixed.Start(); while(mixed.CanMine) mixed.Strike();
            Check(mixed.Ruby == 1 && mixed.Oil == 1 && mixed.Uranium == 1 && mixed.GrantRunMineralBonus() && mixed.Ruby == 2 && mixed.Oil == 1 && mixed.Uranium == 1, "mixed ad rewards leave oil and uranium unchanged");
            s.rubyHealth=25; s.woodDurability=20;
        }
        static void Timers(GameSettings s)
        {
            GameObject root = null;
            try
            {
                foreach (var kind in new[] { Mineral.Oil, Mineral.Uranium })
                {
                    Force(s,kind,1,10); root=Spawn(s,Data(s)); var g=root.GetComponent<GameManager>();g.Play();g.Hold();Frame(g,.25f);
                    var meter = g.View.UiRoot.Find("Mining viewport/Scrolling terrain/Mining delay progress");
                    Check(g.IsMiningDelayedBlock && Near(g.CurrentStrikeInterval,s.StrikeInterval("WOOD")*5) && meter.gameObject.activeSelf && g.Session.Picks[0].Remaining==20, kind+" shares meter and delays real durability consumption");
                    g.ReleaseHold();Refresh(g);
                    Check(!g.IsSwinging && !meter.gameObject.activeSelf && g.Session.Health(new Vector2Int(2,0))==s.OreHealth(kind),kind+" cancellation clears pending hit");
                    g.Hold();Frame(g,.54f);g.StopMining();float hp=g.Session.Health(new Vector2Int(2,0));
                    g.Hold();Frame(g,.25f);g.ReleaseHold();
                    Check(hp==s.OreHealth(kind)-1 && g.Session.Health(new Vector2Int(2,0))==hp && g.Session.Picks[0].Remaining==19,kind+" prior damage persists when the next strike is cancelled");
                    g.Hold();Frame(g,.30f);g.View.ResetRunVisuals();Refresh(g);
                    if(kind==Mineral.Uranium)MiningFeatureChecks.Capture(g,"123-uranium-mining-delay");
                    UnityEngine.Object.DestroyImmediate(root);root=null;
                    root=Spawn(s,Data(s,"DYNAMITE"));g=root.GetComponent<GameManager>();g.Play();g.AimBlast(new Vector2Int(2,2));
                    Check(!g.IsMiningDelayedBlock && Near(g.CurrentStrikeInterval,s.StrikeInterval("DYNAMITE")),kind+" dynamite bypasses delay");Frame(g,.54f);
                    Check(g.Session.Stock(kind)==9 && g.Session.Deepest==0,kind+" blast awards normal base drops");
                    UnityEngine.Object.DestroyImmediate(root);root=null;
                }
            }
            finally { if(root!=null)UnityEngine.Object.DestroyImmediate(root); }
        }
        static void Interface(GameSettings source)
        {
            GameObject root=null;
            try
            {
                var d=Data(source);d.ruby=4;d.sapphire=5;d.uranium=2;d.oil=3;d.coal=4;d.iron=2;d.gold=1;d.diamond=2;d.bestDepth=90;
                root=Spawn(source,d);var g=root.GetComponent<GameManager>();
                foreach(var k in new[]{Mineral.Ruby,Mineral.Sapphire,Mineral.Uranium})
                {
                    var sprite=g.BlockSprite(k,65);Check(sprite!=null,k+" attached in actual prefab");
                    var importer=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(sprite));
                    Check(importer.maxTextureSize==128 && !importer.isReadable && !importer.mipmapEnabled && importer.filterMode==FilterMode.Point,k+" bounded point texture");
                }
                g.HandleAction("inventory");Refresh(g);g.View.MenuWheel(new Vector2(240,500),-1000);Refresh(g);
                Check(root.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("우라늄")),"inventory includes new ores in scrolling catalog");MiningFeatureChecks.Capture(g,"120-line5-inventory");
                g.HandleAction("close");g.HandleAction("shop");g.HandleAction("shop-sell");Refresh(g);g.View.MenuWheel(new Vector2(240,450),-1000);Refresh(g);MiningFeatureChecks.Capture(g,"121-line5-sale");
                g.HandleAction("close");g.HandleAction("upgrade");g.HandleAction("refinery-convert");Refresh(g);
                var list=g.View.UiRoot.Find("Trading and confirmation/Refinery content/Mineral conversion/Convertible mineral list/Scrollable content");
                Check(list.Find("Uranium")!=null && list.Find("Ruby")==null && list.Find("Sapphire")==null,"conversion list is data driven and excludes nonconvertible gems");
                var label=list.Find("Uranium/Ore information").GetComponent<Text>();Check(label.text.Contains("10.0"),"uranium energy value readable");
                g.View.MenuWheel(new Vector2(240,500),-1000); Refresh(g);
                var point=g.View.ScreenPoint(new Vector2(240,527));g.Controls.Down(point);g.Controls.Up(point);Refresh(g);
                Check(g.ConversionKind==Mineral.Uranium,"production uranium row reachable through shared scrolling input");
                MiningFeatureChecks.Capture(g,"122-uranium-conversion");g.HandleAction("convert");
                Check(g.Session.Uranium==1 && g.Session.EnergyTenths==100 && new ProgressStore().Load(source).energyTenths==100,"production uranium UI consumes one and saves exactly ten energy");
                g.HandleAction("close");g.Play();g.Session.Strike();Refresh(g);
                Check(root.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("최고 기록 90M")) && g.Session.ResultSummary().EndsWith("M"),"HUD and result use uppercase M without changing record");
                UnityEngine.Object.DestroyImmediate(root);root=null;
                var fresh=Data(source);root=Spawn(source,fresh);g=root.GetComponent<GameManager>();g.HandleAction("shop");g.HandleAction("shop-sell");Refresh(g);
                var sales=g.View.UiRoot.Find("Trading and confirmation/Shop content/Sale page/Discovered ore sale list/Scrollable content");
                Check(!sales.Find("Ruby").gameObject.activeSelf && !sales.Find("Sapphire").gameObject.activeSelf && !sales.Find("Uranium").gameObject.activeSelf,"undiscovered new ores stay hidden in sales");
                UnityEngine.Object.DestroyImmediate(root);root=null;
                int seed=1;
                for(;seed<1000;seed++)
                {
                    var map=new OreSpawnManager(source,seed);bool ruby=false,sapphire=false;
                    // Match the normal generation order when descending through earlier bands.
                    for(int band=0;band<4;band++)map.Kind(new Vector2Int(2,source.spawnLines[band].firstRow-1));
                    for(int y=65;y<67;y++)for(int x=0;x<5;x++){var k=map.Kind(new Vector2Int(x,y));ruby|=k==Mineral.Ruby;sapphire|=k==Mineral.Sapphire;}
                    if(ruby&&sapphire)break;
                }
                Check(seed<1000,"production seed with both gems in visible fifth band exists");
                root=Spawn(source,Data(source,"TUNGSTEN"));g=root.GetComponent<GameManager>();
                typeof(MiningSession).GetField("ores",Private).SetValue(g.Session,new OreSpawnManager(source,seed));
                g.Play();for(int hit=0;hit<230 && g.Session.Position.y<64;hit++)g.Session.Strike();
                Check(g.Session.Position.y==64 && g.Session.BestDepth==65,"reach fifth band with ordinary equipment and existing rows");
                g.View.ResetRunVisuals();
                // Direct session strikes above happen without rendered frames: settle the camera for the capture.
                typeof(GameView).GetField("scroll",Private).SetValue(g.View,Mathf.Max(0,298+(g.Session.Position.y+.5f)*88-530));
                Refresh(g);MiningFeatureChecks.Capture(g,"124-line5-gameplay");
            }
            finally { if(root!=null)UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
