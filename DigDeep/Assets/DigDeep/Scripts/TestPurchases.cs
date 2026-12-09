using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace DigDeep
{
    public enum PurchaseTestMode { Normal, AlwaysFail, Pending }
    public enum PurchaseState { Success, Cancelled, Failed, AlreadyOwned, Pending }

    public sealed class TestProduct
    {
        public readonly string Id, Title, Description, Price;
        public readonly bool Consumable;
        public readonly int Amount;
        public TestProduct(string id, string title, string description, int price, bool consumable = false)
        {
            Id = id; Title = title; Description = description; Amount = price;
            Price = price.ToString("N0", CultureInfo.InvariantCulture) + "원";
            Consumable = consumable;
        }
    }

    [Serializable] public sealed class PurchaseReceipt
    {
        public string id, product;
        public long readyAt;
        public bool completed;
    }

    [Serializable] public sealed class PurchaseWallet
    {
        public bool noInterstitial, rewardPass;
        public int packages, skipsUsed;
        public long rewardDay;
        public List<PurchaseReceipt> receipts = new List<PurchaseReceipt>();
        public List<string> skipIds = new List<string>();

        public bool Owns(string id) => id == "no_interstitial" ? noInterstitial : id == "reward_pass" && rewardPass;
        public bool Complete(PurchaseReceipt receipt)
        {
            if (receipt.completed) return false;
            receipt.completed = true;
            if (receipt.product == "resource_pack") packages++;
            if (receipt.product == "no_interstitial") noInterstitial = true;
            if (receipt.product == "reward_pass") rewardPass = true;
            return true;
        }

        public bool UseSkip(string id, long day)
        {
            if (!rewardPass) return false;
            if (rewardDay != day) { rewardDay = day; skipsUsed = 0; skipIds.Clear(); }
            if (skipIds.Contains(id)) return true;
            if (skipsUsed >= 5) return false;
            skipIds.Add(id); skipsUsed++;
            return true;
        }
    }

    // Lecture-style dummy checkout. No payment SDK, card data or charge is involved.
    public sealed class TestPurchases : MonoBehaviour
    {
        public static readonly TestProduct[] Products = {
            new TestProduct("resource_pack", "재화 패키지", "돈 100,000 · 석탄/철 각 500\n금 100 · 다이아 200 · 석유 50 · 에너지 500.0", 99000, true),
            new TestProduct("no_interstitial", "전면 광고 제거", "한 번 구매하면 전면 광고 영구 제거", 3300),
            new TestProduct("reward_pass", "보상 광고 제거", "하루 5회 시청 생략 · 매일 00:00 갱신\n5플롯 쿨타임 적용 · 한국 시간", 2900)
        };
        public PurchaseTestMode testMode;
        public bool Ready { get; private set; }
        public bool Busy { get; private set; }
        public string Status { get; private set; } = "결제 서비스를 연결하고 있어요.";
        public PurchaseState LastState { get; private set; }
        public TestProduct Selected { get; private set; }
        public bool HasDialog => Selected != null;
        public bool BlocksInput => HasDialog || transactionActive;
        public PurchaseWallet Wallet { get; private set; } = new PurchaseWallet();
        public bool NoInterstitial => !Ready || Wallet.noInterstitial;
        public int SkipsRemaining => !Ready || !Wallet.rewardPass ? 0 : Wallet.rewardDay == Today ? Math.Max(0, 5 - Wallet.skipsUsed) : 5;
        public long Today => DayAt(ServerNow);
        public long ServerNow => clock + (long)((Time.realtimeSinceStartup - clockAt) * 1000);
        public static long DayAt(long utcMilliseconds) => (utcMilliseconds + 9L * 60 * 60 * 1000) / 86400000;
        public event Action Changed;
        AdStats auth;
        long clock;
        float clockAt;
        string etag;
        bool requestOk;
        string requestBody;
        long requestCode;
        bool transactionActive;
        string checkoutId;
        readonly HashSet<string> audited = new HashSet<string>();
        readonly Queue<PurchaseReceipt> audit = new Queue<PurchaseReceipt>();

        public void Initialize(AdStats identity) { auth = identity; StartCoroutine(Connect()); }
        public bool Owns(string id) => Ready && Wallet.Owns(id);
        public bool HasPending(string id) => Wallet.receipts.Exists(r => r.product == id && !r.completed);
        public void Open(string id)
        {
            if (!Ready || BlocksInput) return;
            Selected = Array.Find(Products, p => p.Id == id);
            if (Selected == null) return;
            checkoutId = Guid.NewGuid().ToString("N");
            Status = "시험 결제입니다. 실제 요금은 청구되지 않아요.";
            if (Owns(id)) { Selected = null; ReportPurchase(id, PurchaseState.AlreadyOwned, checkoutId); SetState(PurchaseState.AlreadyOwned, "이미 구매한 상품이에요."); }
            else if (HasPending(id)) { Selected = null; SetState(PurchaseState.Pending, "결제 대기 중이에요. 완료되면 자동 반영됩니다."); }
            Changed?.Invoke();
        }
        public void Cancel()
        {
            if (Busy || !HasDialog) return;
            ReportPurchase(Selected.Id, PurchaseState.Cancelled, checkoutId);
            Selected = null;
            SetState(PurchaseState.Cancelled, "결제를 취소했어요.");
        }
        public void CycleMode()
        {
            if (!Busy) { testMode = (PurchaseTestMode)(((int)testMode + 1) % 3); Changed?.Invoke(); }
        }
        public void Confirm()
        {
            if (!Ready || Busy || Selected == null) return;
            var product = Selected;
            Selected = null;
            if (testMode == PurchaseTestMode.AlwaysFail) { ReportPurchase(product.Id, PurchaseState.Failed, checkoutId); SetState(PurchaseState.Failed, "시험 결제가 실패했어요. 재화를 지급하지 않았습니다."); return; }
            StartCoroutine(Buy(product, testMode == PurchaseTestMode.Pending));
        }

        void SetState(PurchaseState state, string message) { LastState = state; Status = message; Changed?.Invoke(); }

        void ReportPurchase(string productId, PurchaseState state, string transaction, bool once = false)
        {
            var product = Array.Find(Products, p => p.Id == productId);
            if (product == null) return;
            object[] fields = { "product", productId, "state", state.ToString(), "transaction", transaction,
                "amount", product.Amount, "currency", "KRW", "is_test_purchase", true };
            if (once) DummyAnalytics.LogOnce("purchase", transaction + ":" + state, fields);
            else DummyAnalytics.LogEvent("purchase", fields);
        }

        IEnumerator Connect()
        {
            while (auth != null)
            {
                if (!Busy && !HasDialog && !string.IsNullOrEmpty(auth.IdToken))
                {
                    Busy = true;
                    yield return SyncClock();
                    if (requestOk) yield return ReadWallet();
                    if (requestOk)
                    {
                        Ready = true;
                        if (Status == "결제 서비스를 연결하고 있어요.") Status = "시험 상품을 선택하세요. 실제 결제는 발생하지 않아요.";
                        foreach (var receipt in Wallet.receipts)
                            if (receipt.completed && audited.Add(receipt.id)) audit.Enqueue(receipt);
                    }
                    Busy = false;
                    Changed?.Invoke();
                    var pending = Wallet.receipts.Find(r => !r.completed && r.readyAt <= ServerNow);
                    if (Ready && pending != null) yield return FinishPending(pending.id);
                    if (audit.Count > 0)
                    {
                        Busy = true;
                        var receipt = audit.Peek();
                        yield return Request("purchases/" + auth.UserId + "/" + receipt.id, "PUT", JsonUtility.ToJson(receipt));
                        if (requestOk) audit.Dequeue();
                        Busy = false;
                    }
                }
                yield return new WaitForSecondsRealtime(3);
            }
        }

        IEnumerator Buy(TestProduct product, bool pending)
        {
            Busy = true;
            transactionActive = true;
            var id = checkoutId ?? Guid.NewGuid().ToString("N");
            bool saved = false;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                yield return SyncClock();
                if (!requestOk) break;
                yield return ReadWallet();
                if (!requestOk) break;
                if (!product.Consumable && Wallet.Owns(product.Id))
                { Busy = transactionActive = false; ReportPurchase(product.Id, PurchaseState.AlreadyOwned, id); SetState(PurchaseState.AlreadyOwned, "이미 구매한 상품이에요."); yield break; }
                if (Wallet.receipts.Exists(r => r.id != id && r.product == product.Id && !r.completed))
                { Busy = transactionActive = false; SetState(PurchaseState.Pending, "결제 대기 중이에요. 완료되면 자동 반영됩니다."); yield break; }
                var receipt = Wallet.receipts.Find(r => r.id == id);
                if (receipt == null)
                {
                    if (Wallet.receipts.Count >= 1000 || (product.Consumable && Wallet.packages >= 1000)) break;
                    receipt = new PurchaseReceipt { id = id, product = product.Id, readyAt = ServerNow + (pending ? 8000 : 0) };
                    Wallet.receipts.Add(receipt);
                    if (!pending) Wallet.Complete(receipt);
                }
                yield return WriteWallet();
                if (requestOk) { saved = true; if (receipt.completed && audited.Add(receipt.id)) audit.Enqueue(receipt); break; }
                if (requestCode != 412) break;
            }
            // Re-read after a lost response before allowing another purchase.
            if (!saved)
            {
                yield return ReadWallet();
                saved = requestOk && Wallet.receipts.Exists(r => r.id == id);
                if (!requestOk) Ready = false;
            }
            Busy = false;
            transactionActive = false;
            ReportPurchase(product.Id, saved ? (pending ? PurchaseState.Pending : PurchaseState.Success) : PurchaseState.Failed, id, saved);
            SetState(saved ? (pending ? PurchaseState.Pending : PurchaseState.Success) : PurchaseState.Failed,
                saved ? (pending ? "결제 대기 중이에요. 승인되면 자동 지급됩니다." : "구매 완료! 상품을 반영했습니다.") : "서버에서 구매를 확인하지 못했어요. 연결 후 다시 확인합니다.");
        }

        IEnumerator FinishPending(string id)
        {
            Busy = true;
            transactionActive = true;
            bool saved = false;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                yield return ReadWallet();
                if (!requestOk) break;
                var receipt = Wallet.receipts.Find(r => r.id == id);
                if (receipt == null) break;
                if (receipt.completed) { saved = true; break; }
                Wallet.Complete(receipt);
                yield return WriteWallet();
                if (requestOk) { saved = true; if (audited.Add(receipt.id)) audit.Enqueue(receipt); break; }
                if (requestCode != 412) break;
            }
            Busy = false;
            transactionActive = false;
            if (!saved) Ready = false;
            if (saved)
            {
                var receipt = Wallet.receipts.Find(r => r.id == id);
                if (receipt != null) ReportPurchase(receipt.product, PurchaseState.Success, id, true);
                SetState(PurchaseState.Success, "대기 중이던 결제가 완료됐어요.");
            }
        }

        public void UseRewardSkip(Action<bool> completed)
        {
            if (!Ready || Busy || SkipsRemaining <= 0) { completed(false); return; }
            StartCoroutine(ReserveSkip(Guid.NewGuid().ToString("N"), completed));
        }
        IEnumerator ReserveSkip(string id, Action<bool> completed)
        {
            Busy = true;
            transactionActive = true;
            bool saved = false;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                yield return SyncClock();
                if (!requestOk) break;
                yield return ReadWallet();
                if (!requestOk || !Wallet.UseSkip(id, Today)) break;
                yield return WriteWallet();
                if (requestOk) { saved = true; break; }
                if (requestCode != 412) break;
            }
            if (!saved)
            {
                yield return ReadWallet();
                saved = requestOk && Wallet.skipIds.Contains(id);
            }
            Busy = false;
            transactionActive = false;
            Changed?.Invoke();
            completed(saved);
        }

        IEnumerator SyncClock()
        {
            yield return Request("clocks/" + auth.UserId, "PUT", "{\".sv\":\"timestamp\"}");
            if (requestOk && long.TryParse(requestBody, out long timestamp)) { clock = timestamp; clockAt = Time.realtimeSinceStartup; }
            else requestOk = false;
        }
        IEnumerator ReadWallet()
        {
            yield return Request("wallets/" + auth.UserId, "GET", null, true);
            if (!requestOk) yield break;
            try
            {
                Wallet = requestBody == "null" ? new PurchaseWallet() : JsonUtility.FromJson<PurchaseWallet>(requestBody);
                Wallet.receipts ??= new List<PurchaseReceipt>();
                Wallet.skipIds ??= new List<string>();
            }
            catch { requestOk = false; Ready = false; }
        }
        IEnumerator WriteWallet()
        {
            if (string.IsNullOrEmpty(etag)) { requestOk = false; yield break; }
            yield return Request("wallets/" + auth.UserId, "PUT", JsonUtility.ToJson(Wallet), false, etag);
        }

        IEnumerator Request(string path, string method, string body, bool getTag = false, string match = null)
        {
            requestOk = false;
            string url = auth.DatabaseUrl + "/" + path + ".json?auth=" + Uri.EscapeDataString(auth.IdToken ?? "");
            using var request = new UnityWebRequest(url, method);
            if (body != null) { request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)); request.SetRequestHeader("Content-Type", "application/json"); }
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = 12;
            if (getTag) request.SetRequestHeader("X-Firebase-ETag", "true");
            if (match != null) request.SetRequestHeader("if-match", match);
            yield return request.SendWebRequest();
            requestCode = request.responseCode;
            requestOk = request.result == UnityWebRequest.Result.Success;
            requestBody = request.downloadHandler.text;
            if (getTag) etag = request.GetResponseHeader("ETag");
            if (requestCode == 401) { Ready = false; auth.RefreshLogin(); }
        }
    }
}
