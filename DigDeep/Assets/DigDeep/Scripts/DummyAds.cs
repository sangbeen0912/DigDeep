using System;
using System.Collections;
using UnityEngine;

namespace DigDeep
{
    [Serializable]
    public sealed class DummyAdNetwork
    {
        public string name;
        public float eCPM;
        [Range(0f, 1f)] public float fillRate;
    }

    // Adapted from the lecture SDK. DigDeep renders the ad with its own canvas and input dispatcher.
    public sealed class DummyAds : MonoBehaviour
    {
        public DummyAdNetwork[] networks = {
            new DummyAdNetwork { name = "Network A", eCPM = 10f, fillRate = .5f },
            new DummyAdNetwork { name = "Network B", eCPM = 9f, fillRate = .6f },
            new DummyAdNetwork { name = "Network C", eCPM = 7f, fillRate = .8f }
        };
        public bool useBidding = true;
        public bool noFill;
        [Min(0)] public float askSeconds = .5f, interstitialSeconds = 3f, rewardedSeconds = 5f;

        readonly System.Random random = new System.Random();
        Offer interstitial, rewarded, active;
        Action<bool> onClosed;
        bool activeRewarded, previousAudioPause;
        float closesAt, previousTimeScale;
        public event Action<bool> Displayed;
        public bool IsShowing => active != null;
        public bool IsRewarded => activeRewarded;
        public bool CanClose => IsShowing && (activeRewarded || RemainingSeconds == 0);
        public int RemainingSeconds => IsShowing ? Mathf.Max(0, Mathf.CeilToInt(closesAt - Time.realtimeSinceStartup)) : 0;
        public string NetworkName => active?.Network.name ?? "";
        public int Impressions { get; private set; }
        public float Revenue { get; private set; }

        sealed class Offer
        {
            public DummyAdNetwork Network;
            public float Price;
        }

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            StartCoroutine(Load(false));
            StartCoroutine(Load(true));
        }

        void OnDisable()
        {
            StopAllCoroutines();
            interstitial = rewarded = null;
            if (IsShowing) Finish(false);
        }

        public bool IsInterstitialReady() => isActiveAndEnabled && !noFill && !IsShowing && interstitial != null;
        public bool IsRewardedReady() => isActiveAndEnabled && !noFill && !IsShowing && rewarded != null;

        IEnumerator Load(bool isRewarded)
        {
            string kind = isRewarded ? "Rewarded" : "Interstitial";
            while (true)
            {
                Debug.Log(kind + (useBidding ? " load (bidding)" : " load (waterfall)"));
                var offer = Pick(true, out int asked);
                yield return new WaitForSecondsRealtime(askSeconds * (useBidding ? 1 : asked));
                if (noFill) offer = null;
                if (isRewarded) rewarded = offer; else interstitial = offer;
                Debug.Log(kind + (offer != null ? " loaded: " + offer.Network.name : " load failed (no fill)"));
                if (offer != null) yield break;
                yield return new WaitForSecondsRealtime(2f);
            }
        }

        Offer Pick(bool log, out int asked)
        {
            asked = 0;
            Offer winner = null;
            foreach (var network in networks)
            {
                if (network == null) continue;
                asked++;
                bool filled = !noFill && random.NextDouble() < network.fillRate;
                float price = network.eCPM * (.5f + (float)random.NextDouble());
                if (log) Debug.Log(network.name + (filled ? " : $" + price.ToString("F1") : " : no fill"));
                if (!filled) continue;
                if (winner == null || price > winner.Price) winner = new Offer { Network = network, Price = price };
                if (!useBidding) break;
            }
            return winner;
        }

        public bool ShowInterstitial(Action closed)
        {
            if (!IsInterstitialReady()) return false;
            var offer = interstitial;
            interstitial = null;
            Show(offer, interstitialSeconds, false, _ => closed());
            return true;
        }

        public bool ShowRewarded(Action<bool> closed)
        {
            if (!IsRewardedReady()) return false;
            var offer = rewarded;
            rewarded = null;
            Show(offer, rewardedSeconds, true, closed);
            return true;
        }

        void Show(Offer offer, float seconds, bool isRewarded, Action<bool> closed)
        {
            active = offer;
            activeRewarded = isRewarded;
            onClosed = closed;
            closesAt = Time.realtimeSinceStartup + seconds;
            previousTimeScale = Time.timeScale;
            previousAudioPause = AudioListener.pause;
            Time.timeScale = 0;
            AudioListener.pause = true;
            Impressions++;
            Revenue += offer.Price / 1000f;
            Debug.Log($"Ad impression {Impressions} ({offer.Network.name}), estimated revenue ${Revenue:F4}");
            Displayed?.Invoke(isRewarded);
        }

        public void Close()
        {
            if (CanClose) Finish(activeRewarded && RemainingSeconds == 0);
        }

        void Finish(bool earned)
        {
            var callback = onClosed;
            active = null;
            onClosed = null;
            Time.timeScale = previousTimeScale;
            AudioListener.pause = previousAudioPause;
            if (isActiveAndEnabled && Application.isPlaying) StartCoroutine(Load(activeRewarded));
            callback?.Invoke(earned);
        }

        [ContextMenu("100회 시뮬레이션")]
        void Simulate()
        {
            int fills = 0, queries = 0;
            float total = 0;
            for (int i = 0; i < 100; i++)
            {
                var offer = Pick(false, out int asked);
                queries += useBidding ? 1 : asked;
                if (offer == null) continue;
                fills++;
                total += offer.Price;
            }
            Debug.Log($"{(useBidding ? "비딩" : "워터폴")} 100회: 채움 {fills}%, 평균 eCPM ${(fills > 0 ? total / fills : 0):F1}, 예상 수익 ${total / 1000:F3}, 평균 대기 {queries * askSeconds / 100:F2}초");
        }
    }
}
