using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace DigDeep.Editor
{
    public static class AdFeatureChecks
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        public static void Run()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-digdeep-revision-test") < 0)
                throw new Exception("Isolated verification flag required.");

            var settings = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset"));
            settings.computerPercent = 0;
            settings.woodDurability = 3;
            settings.coalHealth = 1;
            settings.spawnLines = new[] { new SpawnLine { firstRow = 1, lastRow = 3, coalPercent = 100 } };
            try
            {
                VerifyInterstitial(settings);
                VerifyReward(settings, true);
                VerifyReward(settings, false);
                VerifyNoFill(settings);
                VerifyOwnership(settings);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
                foreach (var key in new[] { "DigDeep.Progress.v1.Verification", "DigDeep.Progress.backup.v1.Verification", "DigDeep.Money.v1.Verification" })
                    PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
            Debug.Log("DIGDEEP_AD_FEATURE_CHECKS_PASSED");
        }

        public static void RunWithMiningRules()
        {
            Run();
            MiningFeatureChecks.Rules();
        }

        static GameManager Spawn(GameSettings settings, int completedRuns)
        {
            var initial = ProgressData.Initial(settings);
            initial.completedAdRuns = completedRuns;
            initial.tutorial = TutorialProgress.Completed();
            new ProgressStore().Reset(initial);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DigDeep/Prefabs/DigDeepGame.prefab");
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var game = root.GetComponent<GameManager>();
            game.settings = settings;
            MiningFeatureChecks.Tick(game, "Awake");
            typeof(TestPurchases).GetProperty("Ready").SetValue(game.Purchases, true);
            game.Ads.networks = new[] { new DummyAdNetwork { name = "Verification", eCPM = 5, fillRate = 1 } };
            Prime(game.Ads, false);
            Prime(game.Ads, true);
            return game;
        }

        static void Prime(DummyAds ads, bool rewarded)
        {
            var preload = (IEnumerator)typeof(DummyAds).GetMethod("Load", Private).Invoke(ads, new object[] { rewarded });
            preload.MoveNext();
            preload.MoveNext();
        }

        static void MineRun(GameManager game)
        {
            game.Play();
            for (int i = 0; i < 3; i++) game.Session.Strike();
            Check(game.Session.State == SessionState.GameOver, "run ends when every pick is exhausted");
        }

        static void VerifyInterstitial(GameSettings settings)
        {
            var game = Spawn(settings, 0);
            try
            {
                MineRun(game);
                game.Restart();
                Check(game.Session.CompletedAdRuns == 1 && !game.Ads.IsShowing, "first run goes straight to ready");
                game.Play();
                game.Regroup();
                Check(game.Session.CompletedAdRuns == 2 && game.Session.State == SessionState.GameOver, "regroup ends one run and retains its result");
                game.Restart();
                game.Play();
                game.Regroup();
                Check(!game.Ads.IsShowing && game.Session.State == SessionState.GameOver, "regroup offers reward before the next transition");
                game.Restart();
                Check(game.Ads.IsShowing && !game.Ads.IsRewarded && game.Session.CompletedAdRuns == 3, "third run shows the interstitial on regroup");
                Check(Time.timeScale == 0 && AudioListener.pause, "ad pauses gameplay and sound");
                Check(game.View.ActionAt(new Vector2(300, 140)) == "blocked", "game input is blocked behind ad");
                game.HandleAction("ad-close");
                Check(game.Ads.IsShowing, "interstitial can't close before its timer");
                EndCountdown(game.Ads);
                game.HandleAction("ad-close");
                Check(game.Session.State == SessionState.Ready && game.Session.CompletedAdRuns == 3 && game.Ads.Impressions == 1, "closing runs the transition once");
                Check(Time.timeScale == 1 && !AudioListener.pause, "ad restores gameplay and sound");
            }
            finally { UnityEngine.Object.DestroyImmediate(game.gameObject); }
        }

        static void VerifyReward(GameSettings settings, bool complete)
        {
            var game = Spawn(settings, 2);
            try
            {
                MineRun(game);
                Check(game.CanWatchReward && game.Session.Coal == 3, "result offers the prepared rewarded ad");
                game.HandleAction("watch-reward");
                Check(game.Ads.IsRewarded && game.Session.RewardedAdBlockedThrough == 8, "reward starts a five-run cooldown");
                if (complete) EndCountdown(game.Ads);
                game.HandleAction("ad-close");
                Check(game.Session.Coal == (complete ? 5 : 3), "only a completed ad adds the rounded mineral bonus");
                if (!complete)
                {
                    Check(game.Session.State == SessionState.GameOver, "early close returns to the result");
                    game.Restart();
                }
                Check(game.Ads.Impressions == 1 && game.Session.State == SessionState.Ready, "rewarded ad uses the interstitial slot");
                Check(!game.Session.GrantRunMineralBonus(), "a callback cannot pay again after the transition");

                var saved = new ProgressStore().Load(settings);
                Check(saved.completedAdRuns == 3 && saved.rewardedAdBlockedThrough == 8 && saved.coal == (complete ? 5 : 3), "progress, reward and cooldown survive saving");
                game.Ads.noFill = true;
                for (int i = 0; i < 4; i++) { game.Play(); game.Regroup(); game.Restart(); }
                MineRun(game);
                PrimeAfterNoFill(game.Ads);
                Check(!game.CanWatchReward, "eighth run is the fifth blocked run");
                game.Restart();
                MineRun(game);
                Check(game.CanWatchReward, "ninth run can offer a reward again");
            }
            finally { UnityEngine.Object.DestroyImmediate(game.gameObject); }
        }

        static void VerifyNoFill(GameSettings settings)
        {
            var game = Spawn(settings, 2);
            try
            {
                game.Ads.noFill = true;
                MineRun(game);
                Check(!game.CanWatchReward, "no fill hides the reward button");
                game.Restart();
                Check(game.Session.State == SessionState.Ready && game.Ads.Impressions == 0, "no fill doesn't block restart");
            }
            finally { UnityEngine.Object.DestroyImmediate(game.gameObject); }
        }

        static void PrimeAfterNoFill(DummyAds ads)
        {
            ads.noFill = false;
            Prime(ads, true);
            // Check the next offered reward without starting a separate interstitial in the test.
            typeof(DummyAds).GetField("interstitial", Private).SetValue(ads, null);
        }

        static void VerifyOwnership(GameSettings settings)
        {
            var game = Spawn(settings, 2);
            try
            {
                game.Purchases.Wallet.noInterstitial = true;
                MineRun(game);
                Check(game.CanWatchReward, "interstitial removal preserves rewarded ads");
                game.Restart();
                Check(!game.Ads.IsShowing && game.Ads.Impressions == 0 && game.Session.State == SessionState.Ready, "owned interstitial removal suppresses a due ad");
                game.Purchases.Wallet.rewardPass = true;
                game.Ads.noFill = true;
                MineRun(game);
                Check(game.CanWatchReward && game.UsesRewardSkip, "paid reward pass is available even without an ad fill");
            }
            finally { UnityEngine.Object.DestroyImmediate(game.gameObject); }
        }

        static void EndCountdown(DummyAds ads) => typeof(DummyAds).GetField("closesAt", Private).SetValue(ads, 0f);

        static void Check(bool expected, string description)
        {
            if (!expected) throw new Exception("Ad verification: " + description);
        }
    }
}
