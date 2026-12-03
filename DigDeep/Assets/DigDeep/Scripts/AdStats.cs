using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace DigDeep
{
    public sealed class AdStats : MonoBehaviour
    {
        const string CountsKey = "DigDeep.AdStats.v1";
        Counts counts;
        public string UserId { get; private set; }
        public string IdToken { get; private set; }
        public string DatabaseUrl { get; private set; }

        [Serializable] sealed class Counts { public int interstitial, rewarded; }
        [Serializable] sealed class FirebaseConfig { public string apiKey, databaseURL; }
        [Serializable] sealed class Guest { public string localId, refreshToken; }
        [Serializable] sealed class Signup { public string localId, refreshToken, idToken; }
        [Serializable] sealed class Refresh { public string user_id, refresh_token, id_token; }

        void Awake()
        {
            counts = Parse<Counts>(PlayerPrefs.GetString(CountsKey, "")) ?? new Counts();
        }

        public void Count(bool rewarded)
        {
            if (rewarded) counts.rewarded = Increment(counts.rewarded);
            else counts.interstitial = Increment(counts.interstitial);
            try
            {
                PlayerPrefs.SetString(CountsKey, JsonUtility.ToJson(counts));
                PlayerPrefs.Save();
            }
            catch (PlayerPrefsException)
            {
                Debug.LogWarning("Could not save the local ad counts.");
            }
        }

        static int Increment(int value) => value == int.MaxValue ? value : value + 1;

        IEnumerator Start()
        {
            // The Cloudflare deployment provides the public Firebase configuration beside index.html.
            if (!Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out var page)
                || (page.Scheme != "https" && page.Scheme != "http")) yield break;

            FirebaseConfig config;
            using (var request = UnityWebRequest.Get(new Uri(page, "firebase-config.json").AbsoluteUri))
            {
                request.timeout = 10;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) yield break;
                config = Parse<FirebaseConfig>(request.downloadHandler.text);
            }
            if (config == null || string.IsNullOrEmpty(config.apiKey)
                || !Uri.TryCreate(config.databaseURL, UriKind.Absolute, out var database) || database.Scheme != "https"
                || (!database.Host.EndsWith(".firebaseio.com", StringComparison.Ordinal) && !database.Host.EndsWith(".firebasedatabase.app", StringComparison.Ordinal))) yield break;
            DatabaseUrl = database.GetLeftPart(UriPartial.Authority);

            string guestKey = "DigDeep.FirebaseGuest.v1." + database.Host;
            var guest = Parse<Guest>(PlayerPrefs.GetString(guestKey, ""));
            string idToken = null;
            string lastSynced = null;
            while (true)
            {
                if (UserId != null && IdToken == null) idToken = null;
                if (string.IsNullOrEmpty(idToken))
                {
                    string key = Uri.EscapeDataString(config.apiKey);
                    if (!string.IsNullOrEmpty(guest?.refreshToken))
                    {
                        string body = "grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(guest.refreshToken);
                        using var request = Send("https://securetoken.googleapis.com/v1/token?key=" + key, "POST", body, "application/x-www-form-urlencoded");
                        yield return request.SendWebRequest();
                        if (request.result == UnityWebRequest.Result.Success)
                        {
                            var response = Parse<Refresh>(request.downloadHandler.text);
                            if (!string.IsNullOrEmpty(response?.user_id) && !string.IsNullOrEmpty(response.id_token))
                            {
                                idToken = response.id_token;
                                guest = new Guest { localId = response.user_id, refreshToken = response.refresh_token };
                            }
                        }
                        else if (request.responseCode == 400 || request.responseCode == 401)
                        {
                            guest = null;
                            PlayerPrefs.DeleteKey(guestKey);
                            PlayerPrefs.Save();
                        }
                    }
                    else
                    {
                        using var request = Send("https://identitytoolkit.googleapis.com/v1/accounts:signUp?key=" + key, "POST", "{\"returnSecureToken\":true}");
                        yield return request.SendWebRequest();
                        if (request.result == UnityWebRequest.Result.Success)
                        {
                            var response = Parse<Signup>(request.downloadHandler.text);
                            if (!string.IsNullOrEmpty(response?.localId) && !string.IsNullOrEmpty(response.idToken))
                            {
                                idToken = response.idToken;
                                guest = new Guest { localId = response.localId, refreshToken = response.refreshToken };
                            }
                        }
                        else Debug.LogWarning($"Firebase guest login failed (HTTP {request.responseCode}).");
                    }

                    if (string.IsNullOrEmpty(idToken))
                    {
                        yield return new WaitForSecondsRealtime(10);
                        continue;
                    }
                    PlayerPrefs.SetString(guestKey, JsonUtility.ToJson(guest));
                    UserId = guest.localId;
                    IdToken = idToken;
                    PlayerPrefs.Save();
                    lastSynced = null;
                }

                string snapshot = JsonUtility.ToJson(counts);
                bool failed = false;
                if ((counts.interstitial > 0 || counts.rewarded > 0) && snapshot != lastSynced)
                {
                    string path = "/adstats/" + Uri.EscapeDataString(guest.localId) + ".json?auth=" + Uri.EscapeDataString(idToken);
                    using var request = Send(database.GetLeftPart(UriPartial.Authority) + path, "PUT", snapshot);
                    yield return request.SendWebRequest();
                    failed = request.result != UnityWebRequest.Result.Success;
                    if (!failed)
                    {
                        lastSynced = snapshot;
                        Debug.Log("Firebase adstats synced.");
                    }
                    else
                    {
                        if (request.responseCode == 401) { idToken = null; IdToken = null; }
                        Debug.LogWarning($"Firebase adstats sync failed (HTTP {request.responseCode}).");
                    }
                }
                yield return new WaitForSecondsRealtime(failed ? 10 : 1);
            }
        }

        public void RefreshLogin() { IdToken = null; }

        static T Parse<T>(string json) where T : class
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<T>(json); }
            catch (ArgumentException) { return null; }
        }

        static UnityWebRequest Send(string url, string method, string body, string contentType = "application/json")
        {
            var request = new UnityWebRequest(url, method);
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", contentType);
            request.timeout = 10;
            return request;
        }
    }
}
