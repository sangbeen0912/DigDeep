using System;
using System.IO;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace DigDeep.Editor
{
    [InitializeOnLoad]
    public static class CloudFeatureChecks
    {
        const string Active = "DigDeep.CloudVerification.Active";
        static bool launched;
        static CloudFeatureChecks() { EditorApplication.update += Tick; }
        public static void Run()
        {
            if (FirebaseSession.LocalSuffix != ".Verification") throw new Exception("Isolated verification flag required.");
            UnityEditor.SessionState.SetBool(Active, true); launched = false;
            EditorSceneManager.OpenScene(TitleScreenSetup.ScenePath); EditorApplication.isPlaying = true;
        }
        static void Tick()
        {
            if (!UnityEditor.SessionState.GetBool(Active, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling || launched) return;
            launched = true; new GameObject("Isolated cloud scenario").AddComponent<CloudCheckRunner>();
        }
        public static void Finish(Exception error)
        {
            FirebaseHttp.TestTransport = null; UnityEditor.SessionState.SetBool(Active, false);
            if (error != null) Debug.LogException(error);
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () => EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
    public sealed class CloudCheckRunner : MonoBehaviour
    {
        int count, signups, refreshes, writes, score;
        bool failRefresh, failWrite;
        CloudSaveRecord server;
        string tag = "\"empty\"";
        FirebaseSession auth;
        CloudProgress cloud;
        GameSettings settings;
        void Start() { StartCoroutine(Guarded(Scenario())); }
        void Check(bool valid, string label) { count++; if (!valid) throw new Exception("Cloud verification: " + label); }
        IEnumerator Guarded(IEnumerator iterator)
        {
            var stack = new System.Collections.Generic.Stack<IEnumerator>(); stack.Push(iterator); Exception failure = null;
            while (stack.Count > 0)
            {
                object current = null; bool next = false;
                try { next = stack.Peek().MoveNext(); if (next) current = stack.Peek().Current; }
                catch (Exception ex) { failure = ex; break; }
                if (!next) { stack.Pop(); continue; }
                if (current is IEnumerator child) stack.Push(child); else yield return current;
            }
            if (auth != null) Destroy(auth.gameObject);
            foreach (var key in new[] { "DigDeep.Progress.v1.Verification", "DigDeep.Progress.backup.v1.Verification", "DigDeep.Money.v1.Verification", "DigDeep.CloudConflict.backup.v1.Verification", GuestKey, MetaKey }) if (key != null) PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            if (failure == null) { Directory.CreateDirectory("Logs/CloudGrowth"); File.WriteAllText("Logs/CloudGrowth/play-checks.txt", "PASS " + count + " cloud flow checks; isolated fake transport and Verification preferences only.\n"); Debug.Log("DIGDEEP_CLOUD_PLAY_CHECKS_PASSED " + count); }
            CloudFeatureChecks.Finish(failure);
        }
        string GuestKey, MetaKey;
        IEnumerator Scenario()
        {
            settings = AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");
            var config = JsonUtility.FromJson<Config>(File.ReadAllText("Tools/Cloudflare/firebase-config.json")); string host = new Uri(config.databaseURL).Host;
            GuestKey = "DigDeep.FirebaseGuest.v1." + host + ".Verification"; MetaKey = "DigDeep.CloudProgress.v1." + host + ".Verification";
            PlayerPrefs.DeleteKey(GuestKey); PlayerPrefs.DeleteKey(MetaKey);
            var data = ProgressData.Initial(settings, 1234); data.coal = 12; data.iron = 7; data.energyTenths = 345; data.bestDepth = 41; data.tutorial = TutorialProgress.Completed();
            data.forge.swordLevel = 5; data.forge.items.Add(new Forge.ForgeItemStock { id = "chance", count = 2 });
            var store = new ProgressStore(); Check(store.StorageKey.EndsWith(".Verification"), "normal growth untouched"); store.Reset(data);
            FirebaseHttp.TestTransport = Transport; auth = FirebaseSession.Ensure(); cloud = CloudProgress.Instance;
            yield return auth.Login(); Check(auth.SignedIn && signups == 1, "one explicit anonymous signup"); string uid = auth.UserId;
            yield return cloud.Load(settings); Check(cloud.Ready && server.payload == JsonUtility.ToJson(store.Load(settings)), "full local growth migrates once");
            Check(server.revision == 1 && writes == 1 && score == 41, "initial CAS and score saved");
            for (int i = 0; i < 10; i++) { data.money++; store.Save(data); }
            yield return Until(() => !cloud.Pending && writes >= 2); Check(writes == 2 && CloudData().money == 1244, "rapid changes coalesce without losing latest growth");
            failWrite = true; data.money = 2345; store.Save(data); yield return new WaitForSecondsRealtime(1.5f);
            Check(cloud.Pending && store.Load(settings).money == 2345 && CloudData().money == 1244, "network failure keeps pending local growth");
            failWrite = false; yield return cloud.Flush(7); Check(!cloud.Pending && CloudData().money == 2345, "retry sends pending growth");
            failRefresh = true; cloud.Disconnect(); yield return auth.Login();
            Check(!auth.SignedIn && PlayerPrefs.HasKey(GuestKey), "network refresh failure preserves existing guest credential");
            failRefresh = false; yield return auth.Login(); yield return cloud.Load(settings);
            Check(auth.UserId == uid && signups == 1 && refreshes >= 2 && cloud.Ready, "relogin keeps same uid and full growth");
            data = store.Load(settings); data.money = 555; store.Save(data); ReplaceServer(42);
            yield return Until(() => cloud.HasConflict); Check(CloudData().money == 42 && store.Load(settings).money == 555, "stale active tab cannot overwrite server growth");
            cloud.Disconnect(); yield return auth.Login(); yield return cloud.Load(settings); Check(cloud.HasConflict && !cloud.Ready, "pending conflict is detected after reload");
            var title = FindFirstObjectByType<TitleScreen>(); title.SampleIntro(2); title.ShowConflict(cloud.LocalChoice, cloud.RemoteChoice, _ => { }); Canvas.ForceUpdateCanvases();
            Check(Array.TrueForAll(title.Root.GetComponentsInChildren<Text>(), t => string.IsNullOrEmpty(t.text) || t.preferredHeight <= t.rectTransform.rect.height + 2), "conflict choice text fits");
            ReplaceServer(43); yield return cloud.Resolve(false); Check(cloud.Ready && store.Load(settings).money == 43 && PlayerPrefs.GetString("DigDeep.CloudConflict.backup.v1.Verification").Contains("555"), "server choice restores growth and backs up unsent local record");
            data = store.Load(settings); data.money = 777; store.Save(data); ReplaceServer(88); yield return Until(() => cloud.HasConflict);
            cloud.Disconnect(); yield return auth.Login(); yield return cloud.Load(settings); ReplaceServer(99); yield return cloud.Resolve(true);
            Check(cloud.HasConflict && cloud.RemoteChoice.money == 99, "choice-time race refreshes the remote record and ETag"); yield return cloud.Resolve(true);
            Check(cloud.Ready && CloudData().money == 777 && !cloud.Pending, "explicit local choice uses a fresh revision");
            store.Reset(ProgressData.Initial(settings)); yield return Until(() => !cloud.Pending && score == 0);
            Check(CloudData().money == 0 && CloudData().bestDepth == 0 && score == 0, "intentional reset syncs growth and score");
            cloud.Disconnect(); Check(!auth.SignedIn && PlayerPrefs.HasKey(GuestKey), "logout clears session but retains guest refresh");
            yield return auth.Login(); yield return cloud.Load(settings); Check(cloud.Ready && auth.UserId == uid && store.Load(settings).money == 0, "reset stays reset after relogin");
            var bad = JsonUtility.FromJson<CloudSaveRecord>(JsonUtility.ToJson(server)); bad.bestDepth++;
            Check(!bad.Valid && CloudSaveRecord.Parse("{}")==null, "mismatched or malformed cloud records rejected");
        }
        [Serializable] sealed class Config { public string databaseURL; }
        ProgressData CloudData() { ProgressData.TryParse(server.payload, out var d); return d; }
        void ReplaceServer(int money) { var d = CloudData(); d.money = money; server.payload = JsonUtility.ToJson(d); server.revision++; server.operation = Guid.NewGuid().ToString("N"); tag = "\"v" + server.revision + "\""; }
        IEnumerator Until(Func<bool> ready)
        {
            float until = Time.realtimeSinceStartup + 12;
            while (!ready()) { if (Time.realtimeSinceStartup > until) throw new Exception("Cloud scenario timeout: " + cloud.Status + " / " + cloud.Error); yield return null; }
        }
        IEnumerator Transport(string url, string method, string body, FirebaseReply reply, bool requestTag, string match)
        {
            yield return null; reply.Ok = true; reply.Code = 200;
            if (url.Contains("accounts:signUp")) { signups++; reply.Body = "{\"localId\":\"isolated-editor-guest\",\"idToken\":\"test-only-token\",\"refreshToken\":\"test-only-refresh\",\"expiresIn\":\"3600\"}"; }
            else if (url.Contains("securetoken.googleapis.com")) { refreshes++; if (failRefresh) { reply.Ok = false; reply.Code = 0; reply.Body = ""; } else reply.Body = "{\"user_id\":\"isolated-editor-guest\",\"id_token\":\"test-only-token\",\"refresh_token\":\"test-only-refresh\",\"expires_in\":\"3600\"}"; }
            else if (url.Contains("/players/"))
            {
                if (method == "PUT")
                {
                    if (failWrite) { reply.Ok = false; reply.Code = 0; reply.Body = ""; yield break; }
                    if (match != tag) { reply.Ok = false; reply.Code = 412; }
                    else { server = JsonUtility.FromJson<CloudSaveRecord>(body.Replace("{\".sv\":\"timestamp\"}", "1234567")); tag = "\"v" + server.revision + "\""; writes++; }
                }
                reply.Body = server == null ? "null" : JsonUtility.ToJson(server); reply.Etag = tag;
            }
            else if (url.Contains("/scores/")) { if (method == "PUT") score = JsonUtility.FromJson<Score>(body).score; reply.Body = "{}"; }
            else reply.Body = "null";
        }
        [Serializable] sealed class Score { public int score; }
    }
}
