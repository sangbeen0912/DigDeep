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
    public static class ComputerBlockChecks
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static int checks;
        static void Check(bool valid, string message)
        { checks++; if (!valid) throw new Exception("Computer block verification: " + message); }
        static bool Near(float a, float b) => Mathf.Abs(a - b) < .0001f;
        static ProgressData Data(GameSettings s, params string[] ids)
        {
            var d = ProgressData.Initial(s); d.tutorial = TutorialProgress.Completed();
            if (ids.Length > 0) { d.picks.Clear(); foreach (string id in ids) d.picks.Add(new PickProgress { id = id }); }
            return d;
        }
        static void Forced(GameSettings s)
        {
            s.computerPercent = 100; s.blockHealth = 1;
            s.spawnLines = new[] { new SpawnLine { firstRow = 2, lastRow = 10, coalPercent = 100, guaranteeOne = false } };
        }
        static GameObject Spawn(GameSettings s, ProgressData d)
        {
            new ProgressStore().Reset(d);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DigDeep/Prefabs/DigDeepGame.prefab"));
            var g = root.GetComponent<GameManager>(); g.settings = s;
            MiningFeatureChecks.Tick(g, "Awake"); Refresh(g); return root;
        }
        static void Refresh(GameManager g)
        { MiningFeatureChecks.Tick(g.View, "LateUpdate"); Canvas.ForceUpdateCanvases(); }
        static void Frame(GameManager g, float fraction)
        {
            float duration = (float)typeof(GameManager).GetField("swingDuration", Private).GetValue(g);
            typeof(GameManager).GetField("swingStarted", Private).SetValue(g, Time.unscaledTime - duration * fraction);
            MiningFeatureChecks.Tick(g, "Update"); Refresh(g);
        }
        public static void RunAll()
        {
            Run();
            MiningFeatureChecks.Rules(); EquipmentChecks.Run(); AdFeatureChecks.Run();
            Debug.Log("DIGDEEP_COMPUTER_REGRESSIONS_PASSED_NO_BUILD");
        }
        public static void Run()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-digdeep-revision-test") < 0)
                throw new Exception("Isolated verification flag required.");
            EditorSceneManager.OpenScene(DigDeepSetup.ScenePath); checks = 0;
            var s = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset"));
            try { Prices(s); Spawning(s); MoneyAndBlast(s); TimersAndUi(s); NaturalCapture(s); }
            finally
            {
                UnityEngine.Object.DestroyImmediate(s);
                foreach (string key in new[] { "DigDeep.Progress.v1.Verification", "DigDeep.Progress.backup.v1.Verification", "DigDeep.Money.v1.Verification" }) PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
            Directory.CreateDirectory("Logs/MiningUpgrade");
            File.WriteAllText("Logs/MiningUpgrade/computer-checks.txt", "Computer checks: " + checks + "\nEditor only. Isolated Verification saves.\n");
            Debug.Log("DIGDEEP_COMPUTER_CHECKS_PASSED " + checks);
        }
        static void Prices(GameSettings source)
        {
            Check(source.computerPercent == .5f && source.miningDelayMultiplier == 5, "configured probability and time multiplier");
            Check(source.OreHealth(Mineral.Computer) == 1 && source.SellPrice(Mineral.Computer) == 0 && OreCatalog.Find(Mineral.Computer) == null, "cash block has one HP and no inventory/sale entry");
            int[] first = { 2, 11, 26, 46 }, last = { 10, 25, 45, 65 }, prices = { 12, 24, 24, 41 };
            for (int i = 0; i < 4; i++) Check(source.ComputerReward(first[i]) == prices[i] && source.ComputerReward(last[i]) == prices[i], "doubled rounded line reward " + (i + 1));
            Check(source.ComputerReward(1) == 0 && source.ComputerReward(91) == 0, "surface and unconfigured depth have no computer reward");
            var s = UnityEngine.Object.Instantiate(source);
            try
            {
                s.goldSellPrice = 90000; s.oilSellPrice = 80000;
                s.spawnLines[3].coalPercent = .01f; s.spawnLines[3].ironPercent = 99; s.spawnLines[3].diamondPercent = .001f;
                Check(s.ComputerReward(46) == 41, "separate-price ores and candidate probability weights do not affect the simple mean");
                s.coalHealth = 10; Check(s.ComputerReward(2) == 24, "reward follows ordinary ore sell-price changes");
                s.spawnLines = new[] { new SpawnLine { firstRow = 2, lastRow = 5, goldPercent = 100, oilPercent = 100 } };
                Check(s.ComputerReward(2) == 0, "no eligible standard-price ores gives zero, without divide by zero");
                s.blockHealth = 80; Check(s.OreHealth(Mineral.Computer) == 1 && s.MiningTimeMultiplier(Mineral.Stone) == 1, "special HP/time never changes ordinary blocks");
            }
            finally { UnityEngine.Object.DestroyImmediate(s); }
        }
        static void Spawning(GameSettings source)
        {
            var s = UnityEngine.Object.Instantiate(source);
            try
            {
                bool stable = true, boundaries = true; int computers = 0, cells = 0; int[] perLine = new int[source.spawnLines.Length];
                for (int seed = 1; seed <= 200; seed++)
                {
                    var spawn = new OreSpawnManager(s, seed);
                    boundaries &= spawn.Kind(new Vector2Int(2, 0)) == Mineral.Stone && spawn.Kind(new Vector2Int(2, 90)) == Mineral.Stone;
                    for (int line = 0; line < s.spawnLines.Length; line++)
                        for (int row = s.spawnLines[line].firstRow; row <= s.spawnLines[line].lastRow; row++) for (int col = 0; col < 5; col++)
                        {
                            var cell = new Vector2Int(col, row - 1); var kind = spawn.Kind(cell);
                            stable &= kind == spawn.Kind(cell); cells++;
                            if (kind == Mineral.Computer) { computers++; perLine[line]++; }
                        }
                }
                Check(boundaries && stable, "row one/outside bands excluded and viewing never rerolls cells");
                Check(computers > cells * .0035 && computers < cells * .0065 && perLine.All(n => n > 0), "half-percent cash blocks appear in every configured line across fixed seeds");
                Forced(s); var forced = new OreSpawnManager(s, 29);
                Check(forced.Kind(new Vector2Int(2, 0)) == Mineral.Stone && forced.Kind(new Vector2Int(2, 1)) == Mineral.Computer, "computer roll takes priority over a 100-percent ore candidate");
                Check(forced.Kind(new Vector2Int(2, 10)) == Mineral.Stone, "unconfigured rows do not spawn computers even with a forced rate");
                s.spawnLines[0].coalPercent = float.Epsilon; s.spawnLines[0].guaranteeOne = true;
                forced = new OreSpawnManager(s, 29); int ore = 0, cash = 0;
                for (int row = 1; row < 10; row++) for (int col = 0; col < 5; col++)
                { var kind = forced.Kind(new Vector2Int(col, row)); if (kind == Mineral.Coal) ore++; if (kind == Mineral.Computer) cash++; }
                Check(ore == 1 && cash == 44, "computers cannot satisfy the existing minimum-one-ore guarantee");
                s.computerPercent = 0; s.spawnLines[0].coalPercent = 100;
                Check(new OreSpawnManager(s, 29).Kind(new Vector2Int(2, 1)) == Mineral.Coal, "turning off cash blocks leaves the original ore generator available");
            }
            finally { UnityEngine.Object.DestroyImmediate(s); }
        }
        static void MoneyAndBlast(GameSettings source)
        {
            var s = UnityEngine.Object.Instantiate(source);
            try
            {
                Forced(s);
                foreach (string id in new[] { "WOOD", "STONE", "IRON", "ALLOY", "DIAMOND", "SUPERALLOY", "DRILL", "TUNGSTEN", "CRUSHER" })
                {
                    var run = new MiningSession(s, Data(s, id), 3); run.Start(); run.Strike(); int hp = run.Picks[0].Remaining;
                    run.Strike();
                    Check(run.Position == new Vector2Int(2, 1) && run.Health(run.Position) == 0 && run.Money == 13 && run.LastRewardAmount == 12 && run.Picks[0].Remaining == hp - 1, id + " breaks one HP, spends one durability and gets the same cash once");
                    Check(run.Coal == 0 && run.RunCoal == 0 && !run.HasRunMinerals && !run.IsDiscovered(Mineral.Computer), id + " has no mineral or discovery side effects");
                }
                var d = Data(s); d.money = int.MaxValue - 3;
                var cap = new MiningSession(s, d, 3); cap.Start(); cap.Strike(); cap.Strike();
                Check(cap.Money == int.MaxValue && cap.LastRewardAmount == 2 && cap.RunIncome == 3, "money and floating amount cap safely at the existing balance limit");
                s.woodDurability = 2;
                var ended = new MiningSession(s, Data(s), 3); ended.Start(); ended.Strike(); ended.Strike();
                Check(ended.State == SessionState.GameOver && !ended.HasRunMinerals && !ended.GrantRunMineralBonus() && ended.Money == 13, "cash-only run never receives the mineral advertising bonus");
                var blast = new MiningSession(s, Data(s, "DYNAMITE"), 3); blast.Start(); var target = new Vector2Int(2, 2);
                int saved = 0; blast.GrowthChanged += () => saved++;
                Check(blast.Blast(target) && blast.Money == 108 && blast.RunIncome == 108 && blast.Picks[0].Remaining == 4 && saved == 1, "nine computer blocks pay nine fixed rewards with one explosion durability and one save");
                Check(blast.Position == new Vector2Int(2, -1) && blast.BestDepth == 0 && !blast.Blast(target) && blast.Money == 108, "remote computer blasts do not move, inflate depth or duplicate rewards");
                Check(ProgressData.TryParse(JsonUtility.ToJson(blast.Growth()), out var restored) && restored.money == 108 && restored.discovered.Count == 0, "cash saves with the unchanged version-seven growth schema");
                blast.Regroup(); Check(blast.Money == 108 && blast.Picks[0].Remaining == 5, "new round restores equipment and retains computer cash");
                s.coalHealth = 1; s.woodDurability = 4; s.computerPercent = 50;
                int mixedSeed = 1;
                while (mixedSeed < 10000)
                {
                    var map = new OreSpawnManager(s, mixedSeed);
                    if (map.Kind(new Vector2Int(2, 1)) == Mineral.Computer && map.Kind(new Vector2Int(2, 2)) == Mineral.Coal && map.Kind(new Vector2Int(2, 3)) == Mineral.Computer) break;
                    mixedSeed++;
                }
                Check(mixedSeed < 10000, "mixed cash/mineral test seed exists");
                var mixed = new MiningSession(s, Data(s), mixedSeed); mixed.Start();
                for (int hit = 0; hit < 4; hit++) mixed.Strike();
                Check(mixed.State == SessionState.GameOver && mixed.Coal == 1 && mixed.Money == 5 && mixed.HasRunMinerals, "mixed run separates ordinary stone, computer cash and mined minerals");
                Check(mixed.GrantRunMineralBonus() && mixed.Coal == 2 && mixed.Money == 5 && !mixed.GrantRunMineralBonus(), "advertising doubles no cash and cannot repeat its mineral-only bonus");
            }
            finally { UnityEngine.Object.DestroyImmediate(s); }
        }
        static void TimersAndUi(GameSettings source)
        {
            var s = UnityEngine.Object.Instantiate(source); GameObject root = null;
            try
            {
                Forced(s);
                foreach (string id in new[] { "WOOD", "IRON", "DRILL", "TUNGSTEN", "CRUSHER" })
                {
                    root = Spawn(s, Data(s, id)); var g = root.GetComponent<GameManager>();
                    g.Play(); float ordinary = s.StrikeInterval(id);
                    Check(Near(g.CurrentStrikeInterval, ordinary), id + " ordinary block keeps its normal speed");
                    g.Session.Strike(); g.Hold(); Frame(g, .25f);
                    Check(g.IsMiningDelayedBlock && Near(g.CurrentStrikeInterval, ordinary * 5) && g.MiningDelayProgress > .45f && g.MiningDelayProgress < .52f, id + " computer progress follows a five-times-longer swing");
                    var meter = g.View.UiRoot.Find("Mining viewport/Scrolling terrain/Mining delay progress");
                    Check(meter.gameObject.activeSelf && meter.Find("Progress fill").GetComponent<RectTransform>().rect.width > 30, id + " visible progress bar fills before damage");
                    int left = g.Session.Picks[0].Remaining; g.ReleaseHold(); Refresh(g);
                    Check(!g.IsSwinging && !meter.gameObject.activeSelf && g.Session.Money == 1 && g.Session.Health(new Vector2Int(2, 1)) == 1 && g.Session.Picks[0].Remaining == left, id + " release cancels progress without damage, cash or durability cost");
                    g.Hold(); Check(g.MiningDelayProgress < .1f, id + " starts from zero after cancellation");
                    Frame(g, .51f); Check(g.Session.Money == 1 && g.Session.Picks[0].Remaining == left, id + " cannot strike before the delayed impact");
                    int objects = root.GetComponentsInChildren<Transform>(true).Length; Frame(g, .54f);
                    Check(g.Session.Money == 13 && g.Session.Picks[0].Remaining == left - 1 && !meter.gameObject.activeSelf, id + " delayed hit pays exactly once and hides the progress bar");
                    Check(root.GetComponentsInChildren<Transform>(true).Length == objects && root.GetComponentsInChildren<Text>().Any(t => t.text == "+12원"), id + " cash reward reuses the bounded effects pool");
                    Check(g.Ads != null && !g.Ads.IsShowing && g.computerBlock != null && g.BlockSprite(Mineral.Computer, 1) == g.computerBlock, "new art and existing ads coexist in the prefab");
                    g.StopMining(); g.Hold(); Frame(g, .2f); g.Controls.Cancel(); Refresh(g);
                    Check(!g.IsSwinging && !meter.gameObject.activeSelf && g.Session.Money == 13, id + " pointer cancellation clears the long mining state");
                    UnityEngine.Object.DestroyImmediate(root); root = null;
                }
                root = Spawn(s, Data(s, "DRILL", "DYNAMITE")); var bomb = root.GetComponent<GameManager>();
                bomb.Play(); bomb.SelectPick(1); bomb.AimBlast(new Vector2Int(2, 1));
                Check(bomb.IsSwinging && !bomb.IsMiningDelayedBlock && Near(bomb.CurrentStrikeInterval, s.StrikeInterval("DYNAMITE")), "dynamite keeps its original attack duration against computer blocks");
                Frame(bomb, .54f); Check(bomb.Session.Health(new Vector2Int(2, 1)) == 0 && bomb.Session.Picks[1].Remaining == 4, "normal-speed explosion destroys computer targets");
                bomb.StopMining(); bomb.SelectPick(0); bomb.Hold();
                Check(bomb.SwingCell == new Vector2Int(2, 3) && Near(bomb.CurrentStrikeInterval, s.StrikeInterval("DRILL") * 5), "computer behind a blasted empty passage still gets the slow timer");
                bomb.StopMining();
                UnityEngine.Object.DestroyImmediate(root); root = null;
                root = Spawn(s, Data(s, "WOOD")); var dropped = root.GetComponent<GameManager>();
                dropped.Play(); dropped.Session.Strike(); dropped.Drop(new Vector2Int(2, 1));
                Check(dropped.IsMiningDelayedBlock && Near(dropped.CurrentStrikeInterval, s.StrikeInterval("WOOD") * 5), "drag-and-drop mining uses the same long computer timer");
                dropped.Controls.Cancel(); Check(dropped.Session.Health(new Vector2Int(2, 1)) == 1 && dropped.Session.Money == 1, "cancelled dragged computer does not pay out");
                var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/DigDeep/Art/ComputerBlock.png");
                Check(importer.maxTextureSize == 128 && !importer.mipmapEnabled && !importer.isReadable && importer.filterMode == FilterMode.Point, "computer texture is bounded, crisp and non-readable at runtime");
            }
            finally { if (root != null) UnityEngine.Object.DestroyImmediate(root); UnityEngine.Object.DestroyImmediate(s); }
        }
        static void NaturalCapture(GameSettings source)
        {
            GameObject root = null;
            try
            {
                int seed = 1;
                while (seed < 10000 && new OreSpawnManager(source, seed).Kind(new Vector2Int(2, 1)) != Mineral.Computer) seed++;
                Check(seed < 10000, "half-percent example seed exists");
                root = Spawn(source, Data(source, "WOOD")); var g = root.GetComponent<GameManager>();
                typeof(MiningSession).GetField("ores", Private).SetValue(g.Session, new OreSpawnManager(source, seed));
                g.Play(); g.Session.Strike(); g.View.ResetRunVisuals(); g.Hold(); Frame(g, .30f);
                MiningFeatureChecks.Capture(g, "110-computer-mining-progress");
                Frame(g, .54f); MiningFeatureChecks.Capture(g, "111-computer-cash-reward");
                Check(g.Session.Money == 13 && g.Session.RunCoal == 0, "natural spawn screenshot uses the approved twelve-money first-line reward");
            }
            finally { if (root != null) UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
