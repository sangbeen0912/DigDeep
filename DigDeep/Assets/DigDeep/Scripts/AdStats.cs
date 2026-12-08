using System;
using System.Collections;
using UnityEngine;

namespace DigDeep
{
    // Compatibility facade: ads and trial purchases share the title's authenticated session.
    public sealed class AdStats : MonoBehaviour
    {
        const string CountsKey = "DigDeep.AdStats.v1";
        [Serializable] sealed class Counts { public int interstitial, rewarded; }
        Counts counts;
        public string UserId => FirebaseSession.Instance?.UserId;
        public string IdToken => FirebaseSession.Instance?.IdToken;
        public string DatabaseUrl => FirebaseSession.Instance?.DatabaseUrl;
        void Awake()
        {
            try { counts = JsonUtility.FromJson<Counts>(PlayerPrefs.GetString(CountsKey, "")); } catch { }
            counts ??= new Counts();
        }
        public void Count(bool rewarded)
        {
            if (rewarded) counts.rewarded = counts.rewarded == int.MaxValue ? int.MaxValue : counts.rewarded + 1;
            else counts.interstitial = counts.interstitial == int.MaxValue ? int.MaxValue : counts.interstitial + 1;
            try { PlayerPrefs.SetString(CountsKey, JsonUtility.ToJson(counts)); PlayerPrefs.Save(); }
            catch (PlayerPrefsException) { Debug.LogWarning("Could not save the local ad counts."); }
        }
        IEnumerator Start()
        {
            string synced = null;
            while (true)
            {
                var auth = FirebaseSession.Instance;
                string current = JsonUtility.ToJson(counts);
                if (auth != null && auth.SignedIn && current != synced && (counts.interstitial > 0 || counts.rewarded > 0))
                {
                    var reply = new FirebaseReply(); yield return auth.Request("adstats/" + auth.UserId, "PUT", current, reply);
                    if (reply.Ok) synced = current;
                }
                yield return new WaitForSecondsRealtime(3);
            }
        }
        public void RefreshLogin() { if (FirebaseSession.Instance != null) FirebaseSession.Instance.StartCoroutine(FirebaseSession.Instance.RefreshAccess()); }
    }
}
