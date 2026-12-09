using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using DigDeep;

// Based on the supplied lesson-14 DummyAnalytics module. Its Init/Log API and
// events/{uid} export shape are preserved; delivery is durable and idempotent.
public sealed class DummyAnalytics : MonoBehaviour
{
    public string dbUrl;
    public bool logToConsole = true;
    public static bool IsReady { get; private set; }
    public static string SessionId { get; private set; }
    public static string EnvironmentName => Application.isEditor || Debug.isDebugBuild ? "development" : "production";
    public static DummyAnalytics Instance { get; private set; }
    public int PendingCount => pending.items.Count;
    [Serializable] public sealed class Entry { public string id, json; }
    [Serializable] sealed class Outbox { public List<Entry> items = new List<Entry>(); public List<string> once = new List<string>(); }
    [Serializable] sealed class TextValue { public string value; }
    [Serializable] sealed class Identity { public string event_id, session, name; public int seq; }
    Outbox pending = new Outbox();
    string userId, storageKey;
    int sequence;
    bool sending;
#if UNITY_EDITOR
    public static Action<string> Recorded;
#endif

    public static DummyAnalytics Ensure()
    {
        if (Instance == null) new GameObject("DummyAnalytics").AddComponent<DummyAnalytics>();
        return Instance;
    }
    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (Application.isPlaying) { DontDestroyOnLoad(gameObject); StartCoroutine(Deliver()); }
    }
    void OnDestroy() { if (Instance == this) { Instance = null; IsReady = false; SessionId = null; } }
    public static void Init(string uid, string idToken)
    {
        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(idToken)) return;
        var instance = Ensure();
        var auth = FirebaseSession.Instance;
        if (auth == null || !auth.SignedIn || auth.UserId != uid) return;
        instance.dbUrl = auth.DatabaseUrl;
        if (!Uri.TryCreate(instance.dbUrl, UriKind.Absolute, out var database)) return;
        if (IsReady && instance.userId == uid) return;
        instance.userId = uid;
        instance.storageKey = "DigDeep.Analytics.v1." + database.Host + "." + uid + "." + EnvironmentName + FirebaseSession.LocalSuffix;
        try { instance.pending = JsonUtility.FromJson<Outbox>(PlayerPrefs.GetString(instance.storageKey, "")) ?? new Outbox(); }
        catch { instance.pending = new Outbox(); }
        instance.pending.items ??= new List<Entry>();
        instance.pending.once ??= new List<string>();
        instance.pending.items.RemoveAll(e => e == null || string.IsNullOrEmpty(e.id) || string.IsNullOrEmpty(e.json));
        SessionId = "S" + Guid.NewGuid().ToString("N"); instance.sequence = 0; IsReady = true;
        string firstKey = instance.storageKey + ".visited";
        bool first = !PlayerPrefs.HasKey(firstKey);
        if (instance.Enqueue("session_start", new object[] { "first", first }))
        { try { PlayerPrefs.SetInt(firstKey, 1); PlayerPrefs.Save(); } catch { } }
    }
    public static void EndSession() { IsReady = false; SessionId = null; }
    public static void Log(string name) => LogEvent(name);
    public static void Log(string name, string key, object value) => LogEvent(name, key, value);
    public static void Log(string name, string key1, object value1, string key2, object value2) => LogEvent(name, key1, value1, key2, value2);
    public static void LogEvent(string name, params object[] pairs)
    {
        if (IsReady && Instance != null) Instance.Enqueue(name, pairs);
    }
    public static void LogOnce(string name, string identity, params object[] pairs)
    {
        if (IsReady && Instance != null) Instance.Enqueue(name, pairs, name + ":" + identity);
    }
    static readonly HashSet<string> Reserved = new HashSet<string> { "name", "session", "time", "environment", "event_id", "seq", "version" };
    public static bool ValidName(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 48) return false;
        foreach (char c in value) if (!(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '_') return false;
        return true;
    }
    static string Quote(string text)
    {
        string json = JsonUtility.ToJson(new TextValue { value = text });
        return json.Substring(9, json.Length - 10);
    }
    public static string Encode(string name, string session, string id, int seq, string environment, params object[] pairs)
    {
        if (!ValidName(name) || pairs == null || pairs.Length % 2 != 0 || pairs.Length > 24) return null;
        var json = new StringBuilder("{\"name\":").Append(Quote(name)).Append(",\"session\":").Append(Quote(session))
            .Append(",\"event_id\":").Append(Quote(id)).Append(",\"seq\":").Append(seq)
            .Append(",\"environment\":").Append(Quote(environment)).Append(",\"version\":").Append(Quote(Application.version))
            .Append(",\"time\":{\".sv\":\"timestamp\"}");
        var keys = new HashSet<string>();
        for (int i = 0; i < pairs.Length; i += 2)
        {
            string key = pairs[i] as string;
            if (!ValidName(key) || Reserved.Contains(key) || !keys.Add(key)) return null;
            object value = pairs[i + 1]; string encoded;
            if (value is bool flag) encoded = flag ? "true" : "false";
            else if (value is int || value is long || value is float || value is double)
            {
                double number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                if (double.IsNaN(number) || double.IsInfinity(number)) return null;
                encoded = number.ToString("0.###", CultureInfo.InvariantCulture);
            }
            else if (value == null || value is string)
            {
                string text = value as string ?? "";
                if (text.Length > 128) return null;
                encoded = Quote(text);
            }
            else return null;
            json.Append(',').Append(Quote(key)).Append(':').Append(encoded);
        }
        return json.Append('}').ToString();
    }
    bool Enqueue(string name, object[] pairs, string once = null)
    {
        if (once != null && pending.once.Contains(once)) return false;
        if (pending.items.Count >= 512) { Debug.LogWarning("Analytics outbox is full; new event was not recorded."); return false; }
        var item = new Entry { id = Guid.NewGuid().ToString("N") };
        item.json = Encode(name, SessionId, item.id, sequence + 1, EnvironmentName, pairs);
        if (item.json == null) return false;
        pending.items.Add(item);
        if (once != null) pending.once.Add(once);
        if (!Persist()) { pending.items.Remove(item); if (once != null) pending.once.Remove(once); return false; }
        sequence++;
#if UNITY_EDITOR
        Recorded?.Invoke(item.json);
#endif
        return true;
    }
    bool Persist()
    {
        try { PlayerPrefs.SetString(storageKey, JsonUtility.ToJson(pending)); PlayerPrefs.Save(); return true; }
        catch { Debug.LogWarning("Analytics outbox could not be saved."); return false; }
    }
    // A fixed event ID survives retries and browser restarts. If a response is
    // lost, read that ID before retrying: append-only rules reject overwrites.
    public IEnumerator SendNext()
    {
        var auth = FirebaseSession.Instance;
        if (sending || !IsReady || PendingCount == 0 || auth == null || !auth.SignedIn || auth.UserId != userId) yield break;
        sending = true;
        var item = pending.items[0]; string key = storageKey, uid = userId;
        var outbox = pending;
        var reply = new FirebaseReply();
        string path = "events/" + uid + "/" + item.id;
        try
        {
            yield return auth.Request(path, "PUT", item.json, reply);
            bool accepted = reply.Ok;
            if (!accepted && auth.SignedIn && auth.UserId == uid)
            {
                var found = new FirebaseReply(); yield return auth.Request(path, "GET", null, found);
                if (found.Ok)
                {
                    Identity existing = null, original = JsonUtility.FromJson<Identity>(item.json);
                    try { existing = JsonUtility.FromJson<Identity>(found.Body); } catch { }
                    accepted = existing != null && existing.event_id == item.id && existing.session == original.session && existing.name == original.name && existing.seq == original.seq;
                }
            }
            if (accepted)
            {
                var target = storageKey == key ? pending : outbox;
                target.items.RemoveAll(e => e.id == item.id);
                try { PlayerPrefs.SetString(key, JsonUtility.ToJson(target)); PlayerPrefs.Save(); }
                catch { target.items.Insert(0, item); }
                if (logToConsole) Debug.Log("DummyAnalytics: event delivered.");
            }
        }
        finally { sending = false; }
    }
    IEnumerator Deliver()
    {
        while (true)
        {
            int before = PendingCount;
            if (IsReady && before > 0) yield return SendNext();
            yield return new WaitForSecondsRealtime(PendingCount < before ? .2f : PendingCount > 0 ? 5 : 1);
        }
    }
}
