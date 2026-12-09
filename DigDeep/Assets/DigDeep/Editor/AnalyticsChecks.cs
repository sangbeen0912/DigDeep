using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace DigDeep.Editor
{
    public static class AnalyticsChecks
    {
        static int count;
        static void Check(bool value, string label) { count++; if (!value) throw new Exception("Analytics verification: " + label); }
        static void Set(object target, string name, object value) => target.GetType().GetProperty(name).SetValue(target, value);
        static void Drain(IEnumerator iterator)
        { while (iterator.MoveNext()) if (iterator.Current is IEnumerator nested) Drain(nested); }
        [Serializable] sealed class Event { public string name, reason, kind, source, product, state, run; public int score; }
        public static void Run()
        {
            if (FirebaseSession.LocalSuffix != ".Verification") throw new Exception("Isolated verification flag required.");
            count = 0;
            FirebaseSession auth = null; DummyAnalytics analytics = null; GameManager game = null;
            var recorded = new List<string>();
            string key = "DigDeep.Analytics.v1.analytics-check.firebaseio.com.analytics-check.development.Verification";
            try
            {
                PlayerPrefs.DeleteKey(key); PlayerPrefs.DeleteKey(key + ".visited");
                auth = new GameObject("Analytics fake auth").AddComponent<FirebaseSession>();
                typeof(FirebaseSession).GetProperty("Instance").SetValue(null, auth);
                Set(auth, "UserId", "analytics-check"); Set(auth, "IdToken", "fake-verification-token"); Set(auth, "DatabaseUrl", "https://analytics-check.firebaseio.com");
                typeof(FirebaseSession).GetField("expiresAt", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(auth, float.MaxValue);
                analytics = new GameObject("Analytics checks").AddComponent<DummyAnalytics>(); MiningFeatureChecks.Tick(analytics, "Awake");
                analytics.logToConsole = false; DummyAnalytics.Recorded = recorded.Add;
                DummyAnalytics.Init(auth.UserId, auth.IdToken);
                string session = DummyAnalytics.SessionId;
                Check(recorded.Count == 1 && recorded[0].Contains("session_start") && recorded[0].Contains("\"first\":true"), "one first visit");
                DummyAnalytics.Init(auth.UserId, "renewed-token");
                Check(recorded.Count == 1 && DummyAnalytics.SessionId == session, "scene changes and refreshed token keep session");
                Check(DummyAnalytics.Encode("invalid name", session, "id", 1, "development") == null, "invalid names rejected");
                Check(DummyAnalytics.Encode("ok", session, "id", 1, "development", "time", 3) == null, "reserved keys rejected");
                Check(DummyAnalytics.Encode("ok", session, "id", 1, "development", "value", double.NaN) == null, "non-finite numbers rejected");
                string escaped = DummyAnalytics.Encode("ok", session, "id", 1, "development", "label", "a\r\n\t\"\\");
                Check(escaped != null && escaped.Contains("\\r") && escaped.Contains("\\t"), "strings are valid JSON escapes");
                DummyAnalytics.LogOnce("purchase", "receipt:Success", "state", "Success");
                DummyAnalytics.LogOnce("purchase", "receipt:Success", "state", "Success");
                Check(recorded.Count == 2 && analytics.PendingCount == 2, "purchase callback deduplicates before delivery");
                var server = new Dictionary<string, string>(); int puts = 0; bool loseReply = true, fail = false;
                FirebaseHttp.TestTransport = (url, method, body, reply, tag, match) => Reply(url, method, body, reply);
                IEnumerator Reply(string url, string method, string body, FirebaseReply reply)
                {
                    string path = new Uri(url).AbsolutePath;
                    if (fail) { reply.Ok = false; reply.Code = 503; reply.Body = "null"; yield break; }
                    if (method == "PUT")
                    {
                        puts++;
                        if (!server.ContainsKey(path)) server[path] = body;
                        reply.Ok = !loseReply; reply.Code = loseReply ? 503 : 200; loseReply = false;
                    }
                    else { reply.Ok = true; reply.Code = 200; }
                    reply.Body = server.TryGetValue(path, out var value) ? value : "null";
                    yield break;
                }
                Drain(analytics.SendNext());
                Check(server.Count == 1 && analytics.PendingCount == 1 && puts == 1, "lost acknowledgement is confirmed by event ID");
                fail = true; Drain(analytics.SendNext());
                Check(analytics.PendingCount == 1, "network failure keeps durable outbox");
                DummyAnalytics.EndSession();
                Drain(analytics.SendNext()); Check(analytics.PendingCount == 1, "logout never sends with stale identity");
                DummyAnalytics.Init(auth.UserId, auth.IdToken);
                Check(DummyAnalytics.SessionId != session && analytics.PendingCount == 2, "relogin restores pending events and starts a new session");
                int before = analytics.PendingCount; DummyAnalytics.LogOnce("purchase", "receipt:Success", "state", "Success");
                Check(analytics.PendingCount == before, "purchase deduplication survives relogin");
                fail = false; while (analytics.PendingCount > 0) Drain(analytics.SendNext());
                Check(server.Count == 3, "each accepted event stored once");
                recorded.Clear();
                var settings = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset"));
                settings.computerPercent = 0; settings.woodDurability = 3; settings.coalHealth = 1;
                settings.spawnLines = new[] { new SpawnLine { firstRow = 1, lastRow = 3, coalPercent = 100 } };
                var initial = ProgressData.Initial(settings, 1000); initial.tutorial = TutorialProgress.Completed(); new ProgressStore().Reset(initial);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DigDeep/Prefabs/DigDeepGame.prefab");
                game = ((GameObject)PrefabUtility.InstantiatePrefab(prefab)).GetComponent<GameManager>(); game.settings = settings;
                MiningFeatureChecks.Tick(game, "Awake"); Set(game.Purchases, "Ready", true);
                game.Play(); game.Play();
                Check(Count(recorded, "game_start") == 1, "repeated play can't log a second start");
                game.Session.Strike(); game.Regroup();
                MiningFeatureChecks.Tick(game, "OnSessionChanged"); MiningFeatureChecks.Tick(game, "Update");
                Check(Count(recorded, "game_over") == 1 && recorded.Exists(s => s.Contains("\"reason\":\"regroup\"")), "regroup logs one result with correct reason");
                Check(Count(recorded, "ad_show") == 0, "no shown ad means no impression event");
                game.Restart(); game.Play(); for (int i = 0; i < 3; i++) game.Session.Strike();
                Check(Count(recorded, "game_over") == 2 && recorded.Exists(s => s.Contains("\"reason\":\"exhausted\"")), "natural exhaustion logs once");
                game.Restart(); game.HandleAction("shop"); game.HandleAction("shop-coupon");
                game.HandleAction("purchase-resource_pack"); game.HandleAction("purchase-cancel");
                game.HandleAction("purchase-resource_pack"); game.HandleAction("purchase-mode"); game.HandleAction("purchase-confirm");
                Check(recorded.Exists(s => s.Contains("\"state\":\"Cancelled\"")) && recorded.Exists(s => s.Contains("\"state\":\"Failed\"")), "cancel and failure include product identity");
                Check(Count(recorded, "purchase") == 2, "periodic wallet changes are not purchase outcomes");
                recorded.Clear();
                var forgeSettings = AssetDatabase.LoadAssetAtPath<Forge.ForgeSettings>("Assets/DigDeep/Forge/ForgeSettings.asset");
                var growth = ProgressData.Initial(settings, 100000); growth.energyTenths = 100000;
                var blockedForge = new Forge.ForgeSession(forgeSettings, growth, _ => false);
                Check(!blockedForge.Buy("chance") && !blockedForge.Enhance(out _) && recorded.Count == 0, "failed persistence never logs spending or enhancement");
                var forge = new Forge.ForgeSession(forgeSettings, growth, _ => true);
                Check(forge.Buy("chance") && forge.Enhance(out _), "successful forge transactions");
                Check(Count(recorded, "coin_spend") == 2 && Count(recorded, "forge_enhance") == 1, "actual forge costs and one enhancement outcome");
                growth.forge.swordLevel = 20;
                var stage = forgeSettings.Stage("field");
                growth.forge.selectedStage = "field";
                growth.forge.stages.Add(new Forge.HuntStageProgress { id = "field", currentEnemy = stage.boss });
                forge = new Forge.ForgeSession(forgeSettings, growth, _ => true);
                Check(forge.Attack(out var hit) && hit.killed && !forge.Attack(out _), "one attack per encounter");
                Check(Count(recorded, "hunt_result") == 1 && Count(recorded, "boss_kill") == 1, "one successful boss outcome");
                Check(forge.Claim(stage.boss) && !forge.Claim(stage.boss) && Count(recorded, "totem_claim") == 1, "totem acquisition logged once after persistence");
                UnityEngine.Object.DestroyImmediate(settings);
                Debug.Log("DIGDEEP_ANALYTICS_CHECKS_PASSED " + count);
            }
            finally
            {
                DummyAnalytics.Recorded = null; FirebaseHttp.TestTransport = null;
                if (game != null) UnityEngine.Object.DestroyImmediate(game.gameObject);
                if (analytics != null) UnityEngine.Object.DestroyImmediate(analytics.gameObject);
                if (auth != null) UnityEngine.Object.DestroyImmediate(auth.gameObject);
                PlayerPrefs.DeleteKey(key); PlayerPrefs.DeleteKey(key + ".visited");
                foreach (var name in new[] { "DigDeep.Progress.v1.Verification", "DigDeep.Progress.backup.v1.Verification", "DigDeep.Money.v1.Verification" }) PlayerPrefs.DeleteKey(name);
                PlayerPrefs.Save();
            }
            PurchaseChecks.Run(); VolcanoStageChecks.Run();
        }
        static int Count(List<string> rows, string name) => rows.FindAll(r => JsonUtility.FromJson<Event>(r).name == name).Count;
    }
}
