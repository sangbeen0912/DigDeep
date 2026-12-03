using System;
using UnityEditor;
using UnityEngine;

namespace DigDeep.Editor
{
    public static class PurchaseChecks
    {
        static int checks;
        public static void Run()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-digdeep-revision-test") < 0)
                throw new Exception("Isolated verification flag required.");
            checks = 0;
            var settings = ScriptableObject.CreateInstance<GameSettings>();
            try
            {
                Check(TestPurchases.Products.Length == 3, "three configured products");
                Check(TestPurchases.Products[0].Price == "99,000원" && TestPurchases.Products[0].Consumable, "repeatable resource package");
                Check(TestPurchases.Products[1].Price == "3,300원" && TestPurchases.Products[2].Price == "2,900원", "permanent product prices");
                var wallet = new PurchaseWallet();
                var receipt = new PurchaseReceipt { id = "test", product = "resource_pack" };
                wallet.receipts.Add(receipt);
                Check(wallet.Complete(receipt) && wallet.packages == 1, "a receipt increments its wallet once");
                Check(!wallet.Complete(receipt) && wallet.packages == 1, "duplicate completion pays nothing");
                wallet.Complete(new PurchaseReceipt { product = "no_interstitial" });
                wallet.Complete(new PurchaseReceipt { product = "reward_pass" });
                Check(wallet.Owns("no_interstitial") && wallet.Owns("reward_pass"), "both one-time products restored");
                var midnight = new DateTimeOffset(2026, 12, 3, 15, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
                long yesterday = TestPurchases.DayAt(midnight - 1), today = TestPurchases.DayAt(midnight);
                Check(today == yesterday + 1, "daily reset at exactly midnight Korea time");
                for (int i = 0; i < 5; i++) Check(wallet.UseSkip(i.ToString(), yesterday), "daily skip " + i);
                Check(!wallet.UseSkip("sixth", yesterday), "sixth skip blocked");
                Check(wallet.UseSkip("0", yesterday) && wallet.skipsUsed == 5, "retry of same reservation is idempotent");
                Check(wallet.UseSkip("next-day", today) && wallet.skipsUsed == 1, "next midnight resets allowance");
                var data = ProgressData.Initial(settings, 7);
                data.ruby = 3; data.moredigRedeemed = true; data.forge.swordLevel = 2;
                var run = new MiningSession(settings, data);
                ProgressData saved = null;
                Check(!run.RestorePurchasedPackages("account", 1, _ => false) && run.Money == 7, "save failure doesn't grant resources");
                Check(run.RestorePurchasedPackages("account", 1, value => { saved = value; return true; }), "successful package grant");
                Check(run.Money == 100007 && run.Coal == 500 && run.Iron == 500 && run.Gold == 100 && run.Diamond == 200 && run.Oil == 50 && run.EnergyTenths == 5000, "exact package contents");
                Check(run.Ruby == 3 && run.MoredigRedeemed && run.Growth().forge.swordLevel == 2, "existing growth preserved");
                Check(run.RestorePurchasedPackages("account", 1, _ => true) && run.Money == 100007, "repeat callback doesn't grant twice");
                var restored = new MiningSession(settings, saved);
                Check(restored.RestorePurchasedPackages("account", 1, _ => true) && restored.Money == 100007, "reconnect doesn't grant twice");
                Check(restored.RestorePurchasedPackages("account", 2, _ => true) && restored.Money == 200007, "second consumable purchase grants once");
                restored.Start(); restored.Strike(); int depth = restored.Deepest;
                restored.EndRun();
                Check(restored.State == SessionState.GameOver && restored.Deepest == depth && restored.Picks[0].Remaining == 0, "regroup keeps result and exhausts equipment");
                restored.CountCompletedAdRun(); restored.StartRewardedAdCooldown();
                Check(restored.RewardedAdBlockedThrough == restored.CompletedAdRuns + 5, "shared five-run cooldown");
                restored.Restart();
                Check(restored.State == SessionState.Ready && restored.Picks[0].Remaining == restored.Picks[0].Maximum, "restart restores equipment");
                data.money = int.MaxValue;
                var full = new MiningSession(settings, data);
                Check(!full.RestorePurchasedPackages("account", 1, _ => true), "capacity overflow blocked");
                VerifyUi(settings);
                Debug.Log("DIGDEEP_PURCHASE_CHECKS_PASSED " + checks);
                AdFeatureChecks.RunWithMiningRules();
                ForgeBalanceChecks.Run();
            }
            finally { UnityEngine.Object.DestroyImmediate(settings); }
        }

        static void Check(bool value, string label)
        {
            checks++;
            if (!value) throw new Exception("Purchase verification: " + label);
        }

        static void VerifyUi(GameSettings settings)
        {
            var initial = ProgressData.Initial(settings);
            initial.tutorial = TutorialProgress.Completed();
            new ProgressStore().Reset(initial);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DigDeep/Prefabs/DigDeepGame.prefab"));
            try
            {
                var game = root.GetComponent<GameManager>();
                MiningFeatureChecks.Tick(game, "Awake");
                typeof(TestPurchases).GetProperty("Ready").SetValue(game.Purchases, true);
                MiningFeatureChecks.Tick(game.View, "LateUpdate");
                Check(!game.View.PurchaseUi.Available, "packages hidden outside shop");
                game.HandleAction("shop"); game.HandleAction("shop-coupon");
                MiningFeatureChecks.Tick(game.View, "LateUpdate");
                Check(game.View.PurchaseUi.Available && root.GetComponentInChildren<CouponView>() == null, "package shop replaces coupon entry");
                Check(game.View.ActionAt(new Vector2(350, 390)) == "purchase-resource_pack", "resource package price hitbox");
                Check(game.View.ActionAt(new Vector2(350, 476)) == "purchase-no_interstitial", "interstitial product hitbox");
                Check(game.View.ActionAt(new Vector2(350, 562)) == "purchase-reward_pass", "reward pass hitbox");
                game.HandleAction("purchase-resource_pack");
                Check(game.Purchases.BlocksInput && game.View.ActionAt(new Vector2(40, 120)) == "blocked", "checkout blocks background input");
                game.HandleAction("purchase-cancel");
                Check(!game.Purchases.BlocksInput && game.Purchases.LastState == PurchaseState.Cancelled && game.Session.Money == 0, "cancel doesn't grant");
                game.HandleAction("purchase-resource_pack"); game.HandleAction("purchase-mode"); game.HandleAction("purchase-confirm");
                Check(game.Purchases.LastState == PurchaseState.Failed && game.Session.Money == 0 && game.Purchases.Wallet.packages == 0, "failed checkout doesn't grant");
                game.Purchases.Wallet.noInterstitial = true;
                game.HandleAction("purchase-no_interstitial");
                Check(!game.Purchases.HasDialog && game.Purchases.LastState == PurchaseState.AlreadyOwned, "permanent product can't be repurchased");
                game.HandleAction("close");
                Check(!game.View.PurchaseUi.Available, "closing shop hides products");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
