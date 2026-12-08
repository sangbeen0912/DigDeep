using System;
using System.Collections;
using UnityEngine;

namespace DigDeep
{
    [Serializable] public sealed class CloudSaveRecord
    {
        public int schema = 1, bestDepth;
        public long revision, updatedAt;
        public string operation, payload;
        public bool Valid => schema == 1 && revision >= 1 && !string.IsNullOrEmpty(operation) && operation.Length == 32 && payload != null && payload.Length <= 131072 && ProgressData.TryParse(payload, out var data) && data.bestDepth == bestDepth;
        public static CloudSaveRecord Parse(string json) { try { var r = JsonUtility.FromJson<CloudSaveRecord>(json); return r != null && r.Valid ? r : null; } catch { return null; } }
    }
    [Serializable] public sealed class CloudSaveMeta
    {
        public string uid, operation;
        public long revision;
        public bool pending;
    }
    public sealed class CloudProgress : MonoBehaviour
    {
        public static CloudProgress Instance { get; private set; }
        public bool Ready { get; private set; }
        public bool HasConflict { get; private set; }
        public bool Saving { get; private set; }
        public bool Pending => meta != null && meta.pending;
        public string Error { get; private set; }
        public string Status => HasConflict ? "저장 충돌 · 재접속 필요" : !Ready ? "서버 연결 중" : Saving ? "서버에 저장 중" : Pending ? "서버 전송 대기" : scorePending ? "최고 기록 전송 대기" : "서버 저장 완료";
        FirebaseSession auth;
        CloudSaveMeta meta;
        CloudSaveRecord remote;
        string metaKey, etag, latest, storageKey;
        bool applying, scorePending;
        int generation, lastScore = -1;
        float nextAttempt, dirtySince, retryAfter;
        Coroutine pump;
        string Path => "players/" + auth.UserId + "/progress";
        public ProgressData LocalChoice { get { ProgressData.TryParse(latest, out var d); return d; } }
        public ProgressData RemoteChoice { get { ProgressData.TryParse(remote?.payload, out var d); return d; } }
        void Awake()
        {
            Instance = this; auth = GetComponent<FirebaseSession>(); storageKey = new ProgressStore().StorageKey; ProgressStore.Saved += Changed;
            pump = StartCoroutine(Pump());
        }
        void OnDestroy() { ProgressStore.Saved -= Changed; if (Instance == this) Instance = null; }
        bool SaveMeta()
        {
            try { PlayerPrefs.SetString(metaKey, JsonUtility.ToJson(meta)); PlayerPrefs.Save(); return true; }
            catch { Error = "이 기기 저장 공간을 확인해 주세요."; return false; }
        }
        void Changed(string source, ProgressData data, bool reset)
        {
            if (source != storageKey || applying || !Ready || !auth.SignedIn) return;
            string json = JsonUtility.ToJson(data); if (json == latest) return;
            float now = Time.realtimeSinceStartup;
            if (!meta.pending) dirtySince = now;
            latest = json; generation++; meta.pending = true; SaveMeta();
            nextAttempt = Mathf.Max(retryAfter, reset ? now : Mathf.Min(dirtySince + 2, now + .9f));
        }
        public IEnumerator Load(GameSettings settings)
        {
            Ready = HasConflict = false; Error = ""; lastScore = -1; scorePending = true; retryAfter = 0; dirtySince = Time.realtimeSinceStartup;
            metaKey = "DigDeep.CloudProgress.v1." + new Uri(auth.DatabaseUrl).Host + FirebaseSession.LocalSuffix;
            try { meta = JsonUtility.FromJson<CloudSaveMeta>(PlayerPrefs.GetString(metaKey, "")); } catch { meta = null; }
            meta ??= new CloudSaveMeta();
            var store = new ProgressStore(); var local = store.Load(settings);
            if (!string.IsNullOrEmpty(store.Warning)) { Error = store.Warning; yield break; }
            latest = JsonUtility.ToJson(local);
            var reply = new FirebaseReply(); yield return auth.Request(Path, "GET", null, reply, true);
            if (!reply.Ok || string.IsNullOrEmpty(reply.Etag)) { Error = "성장 기록을 확인하지 못했어요. 연결을 확인하고 다시 시도해 주세요."; yield break; }
            etag = reply.Etag;
            remote = reply.Body.Trim() == "null" ? null : CloudSaveRecord.Parse(reply.Body);
            if (reply.Body.Trim() != "null" && remote == null) { Error = "서버 기록 형식을 읽지 못했어요. 기존 기록은 보존 중입니다."; yield break; }
            bool same = meta.uid == auth.UserId;
            if (remote != null)
            {
                bool receipt = same && meta.pending && remote.revision == meta.revision + 1 && remote.operation == meta.operation;
                bool samePayload = remote.payload == latest;
                bool collision = same && meta.pending && remote.revision != meta.revision && !receipt && !samePayload;
                if (collision || (!same && store.Exists && !samePayload)) { HasConflict = true; yield break; }
                if (same && meta.pending && !samePayload)
                { meta.revision = remote.revision; meta.uid = auth.UserId; yield return WriteOnce(); if (Pending) yield break; }
                else { if (!Import(remote.payload)) yield break; meta = new CloudSaveMeta { uid = auth.UserId, revision = remote.revision }; SaveMeta(); }
            }
            else
            {
                meta = new CloudSaveMeta { uid = auth.UserId, pending = true }; SaveMeta();
                yield return WriteOnce(); if (Pending) yield break;
            }
            Ready = true; yield return SaveScore();
        }
        bool Import(string json)
        {
            if (!ProgressData.TryParse(json, out var data)) { Error = "성장 기록을 읽지 못했어요."; return false; }
            applying = true;
            try { if (!new ProgressStore().Reset(data, false)) { Error = "성장 기록을 이 기기에 저장하지 못했어요."; return false; } latest = json; return true; }
            finally { applying = false; }
        }
        public IEnumerator Resolve(bool useLocal)
        {
            if (!HasConflict || remote == null) yield break;
            HasConflict = false; Error = ""; meta = new CloudSaveMeta { uid = auth.UserId, revision = remote.revision };
            if (useLocal) { meta.pending = true; SaveMeta(); yield return WriteOnce(); if (Pending) yield break; }
            else
            {
                var fresh = new FirebaseReply(); yield return auth.Request(Path, "GET", null, fresh, true);
                var current = fresh.Ok ? CloudSaveRecord.Parse(fresh.Body) : null;
                if (current == null || string.IsNullOrEmpty(fresh.Etag)) { Error = "최신 서버 기록을 확인하지 못했어요. 다시 접속해 주세요."; yield break; }
                remote = current; etag = fresh.Etag; meta.revision = current.revision;
                try { PlayerPrefs.SetString("DigDeep.CloudConflict.backup.v1" + FirebaseSession.LocalSuffix, latest); PlayerPrefs.Save(); }
                catch { Error = "이 기기 기록의 백업을 보존하지 못했어요."; yield break; }
                if (!Import(remote.payload)) yield break; SaveMeta();
            }
            Ready = true; scorePending = true; yield return SaveScore();
        }
        IEnumerator Pump()
        {
            while (true)
            {
                if (Ready && auth.SignedIn && !HasConflict && Time.realtimeSinceStartup >= nextAttempt)
                {
                    if (Pending) yield return WriteOnce();
                    if (!Pending && scorePending) yield return SaveScore();
                }
                yield return new WaitForSecondsRealtime(.3f);
            }
        }
        IEnumerator WriteOnce()
        {
            if (Saving || !auth.SignedIn) yield break;
            Saving = true; int started = generation; string snapshot = latest;
            var record = new CloudSaveRecord { revision = meta.revision + 1, operation = Guid.NewGuid().ToString("N"), payload = snapshot };
            if (!ProgressData.TryParse(snapshot, out var data)) { Saving = false; Error = "성장 기록을 확인하지 못했어요."; yield break; }
            record.bestDepth = data.bestDepth; meta.operation = record.operation;
            if (!SaveMeta()) { Saving = false; Error = "저장 공간을 확인해 주세요."; yield break; }
            string body = JsonUtility.ToJson(record); body = body.Replace("\"updatedAt\":0", "\"updatedAt\":{\".sv\":\"timestamp\"}");
            var reply = new FirebaseReply(); yield return auth.Request(Path, "PUT", body, reply, true, etag);
            if (!reply.Ok && (reply.Code == 412 || reply.Code == 0 || reply.Code >= 500))
            {
                var current = new FirebaseReply(); yield return auth.Request(Path, "GET", null, current, true);
                var accepted = current.Ok ? CloudSaveRecord.Parse(current.Body) : null;
                if (accepted != null && accepted.operation == record.operation && accepted.payload == snapshot)
                { reply.Ok = true; reply.Etag = current.Etag; }
                else if (reply.Code == 412 && accepted != null && !string.IsNullOrEmpty(current.Etag))
                { remote = accepted; etag = current.Etag; HasConflict = true; Error = "다른 창에서 기록이 변경됐어요. 타이틀에서 다시 접속해 주세요."; }
            }
            if (reply.Ok)
            {
                meta.revision = record.revision; meta.pending = started != generation;
                etag = reply.Etag;
                if (string.IsNullOrEmpty(etag))
                {
                    var fresh = new FirebaseReply(); yield return auth.Request(Path, "GET", null, fresh, true);
                    var stored = fresh.Ok ? CloudSaveRecord.Parse(fresh.Body) : null;
                    if (stored == null || stored.operation != record.operation) { HasConflict = true; Error = "다른 창의 기록을 확인해야 해요. 다시 접속해 주세요."; }
                    else etag = fresh.Etag;
                }
                scorePending |= lastScore != record.bestDepth; SaveMeta(); if (!HasConflict) Error = "";
                dirtySince = Time.realtimeSinceStartup; retryAfter = 0; nextAttempt = dirtySince + .9f;
            }
            else { if (!HasConflict) Error = "서버 전송을 기다리고 있어요. 이 기기 기록은 보존됩니다."; retryAfter = Time.realtimeSinceStartup + 5; nextAttempt = retryAfter; }
            Saving = false;
        }
        [Serializable] sealed class Score { public string name; public int score; }
        IEnumerator SaveScore()
        {
            if (!ProgressData.TryParse(latest, out var data)) yield break;
            int value = data.bestDepth; var reply = new FirebaseReply();
            yield return auth.Request("scores/" + auth.UserId, "PUT", JsonUtility.ToJson(new Score { name = auth.GuestName, score = value }), reply);
            if (reply.Ok) { lastScore = value; scorePending = false; }
            else nextAttempt = Time.realtimeSinceStartup + 5;
        }
        public IEnumerator Flush(float seconds = 8)
        {
            nextAttempt = 0; float end = Time.realtimeSinceStartup + seconds;
            while ((Pending || Saving || scorePending) && !HasConflict && Time.realtimeSinceStartup < end) yield return null;
        }
        public void Disconnect()
        {
            Ready = false; if (pump != null) StopCoroutine(pump); Saving = false;
            pump = StartCoroutine(Pump()); auth.EndSession();
        }
        void OnApplicationPause(bool paused) { if (paused) nextAttempt = 0; }
        void OnApplicationFocus(bool focused) { if (!focused) nextAttempt = 0; }
    }
}
