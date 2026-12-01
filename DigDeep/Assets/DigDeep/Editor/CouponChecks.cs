using System;
using UnityEditor;
using UnityEngine.UI;
using UnityEngine;
using DigDeep.Forge;
namespace DigDeep.Editor
{
    public static class CouponChecks
    {
        static int count;
        static void Check(bool condition, string name) { count++; if (!condition) throw new Exception("Coupon check: " + name); }
        public static void Run()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-digdeep-revision-test") < 0) throw new Exception("Isolated verification flag required.");
            var settings = AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");
            var store = new ProgressStore(".CouponVerification");
            try
            {
                var initial = ProgressData.Initial(settings, 7); initial.energyTenths = 9; initial.bestDepth = 42;
                initial.tutorial = TutorialProgress.Completed(); initial.ruby = 3; initial.forge.swordLevel = 2;
                Check(store.Reset(initial), "isolated save");
                var session = new MiningSession(settings, store.Load(settings));
                string before = JsonUtility.ToJson(session.Growth());
                Check(session.RedeemCoupon("wrong", store.Save) == CouponResult.Invalid, "invalid code");
                Check(session.RedeemCoupon("", store.Save) == CouponResult.Invalid, "empty code");
                Check(session.RedeemCoupon(null, store.Save) == CouponResult.Invalid, "null code");
                Check(session.RedeemCoupon("moredig", _ => false) == CouponResult.SaveFailed, "failed persistence");
                Check(JsonUtility.ToJson(session.Growth()) == before, "failed save changes nothing");
                Check(session.RedeemCoupon(" MoreDig ", store.Save) == CouponResult.Success, "case and space normalization");
                Check(session.Money == 100007 && session.EnergyTenths == 5009, "money and energy amount");
                Check(session.Coal == 500 && session.Iron == 500 && session.Gold == 100 && session.Diamond == 200 && session.Oil == 50, "mineral amounts");
                Check(session.Ruby == 3 && session.Sapphire == 0 && session.Uranium == 0, "other ore preserved");
                Check(session.Picks.Length == 1 && session.Picks[0].Name == "WOOD", "resources only");
                Check(session.BestDepth == 42 && session.Tutorial.controlsStep == 4 && session.Growth().forge.swordLevel == 2, "records tutorial and forge preserved");
                Check(session.IsDiscovered(Mineral.Coal) && session.IsDiscovered(Mineral.Oil), "granted minerals visible");
                Check(session.RunIncome == 0 && !session.HasRunMinerals, "not a mining run reward");
                string redeemed = JsonUtility.ToJson(session.Growth());
                Check(session.RedeemCoupon("moredig", store.Save) == CouponResult.AlreadyUsed, "duplicate blocked");
                Check(JsonUtility.ToJson(session.Growth()) == redeemed, "duplicate unchanged");
                var restored = new MiningSession(settings, store.Load(settings));
                Check(restored.MoredigRedeemed && restored.RedeemCoupon("moredig", store.Save) == CouponResult.AlreadyUsed, "reconnect blocked");
                var forge = new ForgeSession(AssetDatabase.LoadAssetAtPath<ForgeSettings>("Assets/DigDeep/Forge/ForgeSettings.asset"), restored.Growth(), store.Save, 17);
                Check(forge.Buy("chance"), "forge shared wallet purchase");
                restored = new MiningSession(settings, store.Load(settings));
                Check(restored.MoredigRedeemed && restored.Money == 99907, "forge return preserves coupon");
                restored.Start(); Check(restored.RedeemCoupon("moredig", store.Save) == CouponResult.Unavailable, "playing rejected");
                restored.Regroup(); Check(restored.MoredigRedeemed, "regroup keeps redeemed flag");
                string legacy = JsonUtility.ToJson(initial).Replace("\"moredigRedeemed\":false,", "");
                Check(ProgressData.TryParse(legacy, out var migrated) && !migrated.moredigRedeemed && migrated.money == 7, "existing v9 save compatibility");
                foreach (string field in new[] { "money", "coal", "iron", "gold", "diamond", "oil", "energyTenths" })
                {
                    var full = ProgressData.Initial(settings); typeof(ProgressData).GetField(field).SetValue(full, int.MaxValue);
                    var limited = new MiningSession(settings, full); bool called = false;
                    Check(limited.RedeemCoupon("moredig", _ => { called = true; return true; }) == CouponResult.Capacity && !called && !limited.MoredigRedeemed, "overflow " + field);
                }
                Check(store.Reset(ProgressData.Initial(settings)), "full data reset");
                var reset = new MiningSession(settings, store.Load(settings));
                Check(!reset.MoredigRedeemed && reset.RedeemCoupon("moredig", store.Save) == CouponResult.Success, "new save can redeem again");
                GameObject root = null;
                try
                {
                    new ProgressStore().Reset(initial);
                    root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DigDeep/Prefabs/DigDeepGame.prefab"));
                    var game = root.GetComponent<GameManager>(); MiningFeatureChecks.Tick(game, "Awake");
                    MiningFeatureChecks.Tick(game.View, "LateUpdate");
                    var coupon = root.GetComponentInChildren<CouponView>();
                    Check(!coupon.Available && !game.View.UiRoot.Find("Coupon entry").gameObject.activeSelf, "coupon hidden on ready screen");
                    Check(game.RedeemCoupon("moredig") == CouponResult.Unavailable, "manager rejects ready-screen redemption");
                    game.HandleAction("shop"); MiningFeatureChecks.Tick(game.View, "LateUpdate");
                    Check(game.View.ActionAt(new Vector2(367, 320)) == "shop-coupon", "shop coupon tab hitbox");
                    var point = game.View.ScreenPoint(new Vector2(367, 320)); game.Controls.Down(point); game.Controls.Up(point); MiningFeatureChecks.Tick(game.View, "LateUpdate");
                    Check(game.ShopTab == ShopPage.Coupon && coupon.Available, "shared pointer opens coupon tab");
                    Check(game.View.ActionAt(new Vector2(240, 455)) == "coupon-input" && game.View.ActionAt(new Vector2(240, 530)) == "coupon-redeem", "coupon input and redeem hitboxes in shop");
                    coupon.Input.text = "moredig"; point = game.View.ScreenPoint(new Vector2(240, 530)); game.Controls.Down(point); game.Controls.Up(point); MiningFeatureChecks.Tick(game.View, "LateUpdate");
                    Check(game.Session.MoredigRedeemed && game.Session.Money == 100007, "shop coupon pays once through pointer");

                    game.HandleAction("shop-sell"); MiningFeatureChecks.Tick(game.View, "LateUpdate"); Check(!coupon.Available && !coupon.Input.gameObject.activeInHierarchy, "coupon hidden on sale tab");
                    game.HandleAction("close"); MiningFeatureChecks.Tick(game.View, "LateUpdate"); Check(!coupon.Available, "coupon hidden when shop closes");
                }
                finally { if (root != null) UnityEngine.Object.DestroyImmediate(root); }
                Debug.Log("DIGDEEP_COUPON_CHECKS_PASSED " + count);
                ForgeFrameworkChecks.Run(); ForgePrototypeChecks.Run(); RuleChecks.Run(); EquipmentChecks.Run(); ComputerBlockChecks.Run(); Line5FeatureChecks.Run(); AdFeatureChecks.Run();
                Debug.Log("DIGDEEP_COUPON_AND_REGRESSION_PASSED");
            }
            finally
            {
                PlayerPrefs.DeleteKey("DigDeep.Progress.v1.CouponVerification"); PlayerPrefs.DeleteKey("DigDeep.Progress.backup.v1.CouponVerification"); PlayerPrefs.DeleteKey("DigDeep.Money.v1.CouponVerification"); PlayerPrefs.Save();
            }
        }
    }
}
