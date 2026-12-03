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
                // The legacy coupon backend remains compatible; its UI is now covered by PurchaseChecks.
                PurchaseChecks.Run();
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
