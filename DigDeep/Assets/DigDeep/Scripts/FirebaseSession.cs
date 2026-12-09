using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace DigDeep
{
    public sealed class FirebaseReply
    {
        public bool Ok;
        public long Code;
        public string Body, Etag;
    }
    public static class FirebaseHttp
    {
#if UNITY_EDITOR
        public static Func<string, string, string, FirebaseReply, bool, string, IEnumerator> TestTransport;
#endif
        public static IEnumerator Send(string url, string method, string body, FirebaseReply reply, bool tag = false, string match = null, string contentType = "application/json")
        {
            #if UNITY_EDITOR
            if (TestTransport != null) { yield return TestTransport(url, method, body, reply, tag, match); yield break; }
#endif
            using var request = new UnityWebRequest(url, method);
            if (body != null) { request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)); request.SetRequestHeader("Content-Type", contentType); }
            request.downloadHandler = new DownloadHandlerBuffer(); request.timeout = 12;
            if (tag) request.SetRequestHeader("X-Firebase-ETag", "true");
            if (match != null) request.SetRequestHeader("if-match", match);
            yield return request.SendWebRequest();
            reply.Ok = request.result == UnityWebRequest.Result.Success; reply.Code = request.responseCode;
            reply.Body = request.downloadHandler.text; reply.Etag = request.GetResponseHeader("ETag");
        }
    }

    public sealed class FirebaseSession : MonoBehaviour
    {
        public static FirebaseSession Instance { get; private set; }
        public static string LocalSuffix
        {
            get
            {
#if UNITY_EDITOR
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-digdeep-revision-test") >= 0) return ".Verification";
#endif
                return "";
            }
        }
        public string UserId { get; private set; }
        public string IdToken { get; private set; }
        public string DatabaseUrl { get; private set; }
        public string Error { get; private set; }
        public bool SignedIn => !string.IsNullOrEmpty(UserId) && !string.IsNullOrEmpty(IdToken);
        public string GuestName => string.IsNullOrEmpty(UserId) ? "" : "손님 " + UserId.Substring(0, Math.Min(6, UserId.Length));
        [Serializable] sealed class Config { public string apiKey, databaseURL; }
        [Serializable] sealed class Guest { public string localId, refreshToken; }
        [Serializable] sealed class Auth { public string localId, idToken, refreshToken, user_id, id_token, refresh_token, expiresIn, expires_in; }
        Config config;
        Guest guest;
        string guestKey;
        bool refreshing, loggingIn;
        float expiresAt;
        public static FirebaseSession Ensure()
        {
            if (Instance == null) new GameObject("Firebase guest and cloud growth").AddComponent<FirebaseSession>();
            return Instance;
        }
        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this; DontDestroyOnLoad(gameObject); gameObject.AddComponent<CloudProgress>();
        }
        void OnDestroy() { if (Instance == this) Instance = null; }
        static T Parse<T>(string json) where T : class { try { return JsonUtility.FromJson<T>(json); } catch { return null; } }
        public IEnumerator Login()
        {
            if (loggingIn) yield break;
            loggingIn = true; Error = "";
            try
            {
                if (config == null)
                {
                    string json = null;
#if UNITY_EDITOR
                    var path = System.IO.Path.Combine(Application.dataPath, "../Tools/Cloudflare/firebase-config.json");
                    if (System.IO.File.Exists(path)) json = System.IO.File.ReadAllText(path);
#else
                    if (Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out var page))
                    {
                        var loaded = new FirebaseReply(); yield return FirebaseHttp.Send(new Uri(page, "firebase-config.json").AbsoluteUri, "GET", null, loaded);
                        if (loaded.Ok) json = loaded.Body;
                    }
#endif
                    var parsed = Parse<Config>(json);
                    if (parsed == null || string.IsNullOrEmpty(parsed.apiKey) || !Uri.TryCreate(parsed.databaseURL, UriKind.Absolute, out var db) || db.Scheme != "https" || !(db.Host.EndsWith(".firebaseio.com") || db.Host.EndsWith(".firebasedatabase.app")))
                    { Error = "접속 설정을 불러오지 못했어요. 잠시 후 다시 시도해 주세요."; yield break; }
                    config = parsed; DatabaseUrl = db.GetLeftPart(UriPartial.Authority);
                    guestKey = "DigDeep.FirebaseGuest.v1." + db.Host + LocalSuffix;
                }
                guest = Parse<Guest>(PlayerPrefs.GetString(guestKey, ""));
                if (!string.IsNullOrEmpty(guest?.refreshToken)) { yield return RefreshAccess(); yield break; }
                var response = new FirebaseReply();
                yield return FirebaseHttp.Send("https://identitytoolkit.googleapis.com/v1/accounts:signUp?key=" + Uri.EscapeDataString(config.apiKey), "POST", "{\"returnSecureToken\":true}", response);
                if (!response.Ok || !Accept(Parse<Auth>(response.Body), false)) Error = "손님 계정에 접속하지 못했어요. 인터넷 연결을 확인해 주세요.";
            }
            finally { loggingIn = false; }
        }
        bool Accept(Auth value, bool refresh)
        {
            string uid = refresh ? value?.user_id : value?.localId, token = refresh ? value?.id_token : value?.idToken;
            string renewal = refresh ? value?.refresh_token : value?.refreshToken;
            if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(token) || string.IsNullOrEmpty(renewal) || (refresh && !string.IsNullOrEmpty(guest?.localId) && guest.localId != uid)) return false;
            var saved = new Guest { localId = uid, refreshToken = renewal };
            try { PlayerPrefs.SetString(guestKey, JsonUtility.ToJson(saved)); PlayerPrefs.Save(); }
            catch { Error = "로그인 정보를 이 기기에 저장하지 못했어요. 저장 공간을 확인해 주세요."; return false; }
            guest = saved; UserId = uid; IdToken = token;
            float lifetime; if (!float.TryParse(refresh ? value.expires_in : value.expiresIn, out lifetime)) lifetime = 3600;
            expiresAt = Time.realtimeSinceStartup + Mathf.Max(60, lifetime - 120); Error = ""; return true;
        }
        public IEnumerator RefreshAccess()
        {
            if (refreshing) { while (refreshing) yield return null; yield break; }
            if (config == null || string.IsNullOrEmpty(guest?.refreshToken)) yield break;
            refreshing = true;
            try
            {
                var reply = new FirebaseReply();
                yield return FirebaseHttp.Send("https://securetoken.googleapis.com/v1/token?key=" + Uri.EscapeDataString(config.apiKey), "POST", "grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(guest.refreshToken), reply, contentType: "application/x-www-form-urlencoded");
                if (!reply.Ok || !Accept(Parse<Auth>(reply.Body), true))
                {
                    Error = "로그인을 갱신하지 못했어요. 인터넷 연결을 확인하고 다시 시도해 주세요.";
                    // Temporary errors must never erase a player's existing identity or purchase ownership.
                    if ((reply.Code == 400 || reply.Code == 401) && (reply.Body.Contains("INVALID_REFRESH_TOKEN") || reply.Body.Contains("USER_NOT_FOUND") || reply.Body.Contains("USER_DISABLED") || reply.Body.Contains("TOKEN_EXPIRED")))
                    { PlayerPrefs.DeleteKey(guestKey); PlayerPrefs.Save(); guest = null; UserId = IdToken = null; Error = "계정을 사용할 수 없어요. 다시 누르면 새 손님으로 접속해요."; }
                }
            }
            finally { refreshing = false; }
        }
        public IEnumerator Request(string path, string method, string body, FirebaseReply reply, bool tag = false, string match = null)
        {
            if (!SignedIn) { reply.Ok = false; yield break; }
            if (Time.realtimeSinceStartup >= expiresAt) yield return RefreshAccess();
            if (!SignedIn) yield break;
            string uid = UserId;
            yield return FirebaseHttp.Send(DatabaseUrl + "/" + path + ".json?auth=" + Uri.EscapeDataString(IdToken), method, body, reply, tag, match);
            if (reply.Code == 401)
            {
                yield return RefreshAccess();
                if (SignedIn && uid == UserId) yield return FirebaseHttp.Send(DatabaseUrl + "/" + path + ".json?auth=" + Uri.EscapeDataString(IdToken), method, body, reply, tag, match);
            }
        }
        public void EndSession() { DummyAnalytics.EndSession(); UserId = IdToken = null; }
    }
}
