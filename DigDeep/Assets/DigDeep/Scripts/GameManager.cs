using UnityEngine;

namespace DigDeep
{
    public enum GameModal { None, Shop, Inventory, Upgrade, UpgradeConfirm, ResetWarning, ResetConfirm, EquipmentChoice }
    public enum ShopPage { Buy, Sell, Coupon }
    public enum RefineryPage { Upgrade, Conversion }
    public sealed class GameManager : MonoBehaviour
    {
        public GameSettings settings;
        public Sprite stone, grass, wood, stonePick, iron, alloy, coalOre, ironOre, goldOre;
        public Sprite shopSkin, inventorySkin, upgradeSkin, digSkin;
        public Sprite diamondPick, diamondOre, energyConverter;
        public Sprite moneyIcon, energyIcon, superalloyPick, drill, tungsten, crusher, dynamite, computerBlock;
        public Sprite rubyOre, sapphireOre, uraniumOre;
        public Font font;
        public MiningSession Session { get; private set; }
        public GameView View { get; private set; }
        public PointerController Controls { get; private set; }
        public TutorialFlow Tutorial { get; private set; }
        public GameModal Modal { get; private set; }
        public int MenuRevision { get; private set; }
        public DummyAds Ads { get; private set; }
        public TestPurchases Purchases { get; private set; }
        AdStats adStats;
        bool resultCounted, rewardedShownOnResult;
        bool rewardOffered;
        string analyticsRun, endReason = "exhausted";
        string AnalyticsRun => analyticsRun ?? "";
        bool InterstitialDue => Session.CompletedAdRuns > 0 && Session.CompletedAdRuns % 3 == 0;
        public bool CanWatchReward => Modal == GameModal.None && Session.State == SessionState.GameOver
            && Session.Tutorial.controlsStep == 4 && Session.HasBonusEligibleRunMinerals
            && Session.CompletedAdRuns > Session.RewardedAdBlockedThrough
            && ((Purchases != null && Purchases.SkipsRemaining > 0) || (Ads != null && Ads.IsRewardedReady()));
        public bool UsesRewardSkip => Purchases != null && Purchases.SkipsRemaining > 0;
        public string RewardButtonLabel => UsesRewardSkip ? "광고 없이 광물 1.5배 · " + Purchases.SkipsRemaining + "/5" : "광고 보고 획득 광물 1.5배";
        public string PurchaseUserId => adStats?.UserId;
        public int UpgradeIndex { get; private set; }
        public string UpgradeTarget { get; private set; }
        public ShopPage ShopTab { get; private set; } = ShopPage.Buy;
        public Mineral SaleKind { get; private set; } = Mineral.Stone;
        public int SaleQuantity { get; private set; }
        public RefineryPage RefineryTab { get; private set; } = RefineryPage.Upgrade;
        public Mineral ConversionKind { get; private set; } = Mineral.Coal;
        public int ConversionQuantity { get; private set; }
        public float LastConversionTime { get; private set; } = -10;
        public string SaveWarning => store.Warning;
        readonly ProgressStore store = new ProgressStore();
        public bool IsSwinging { get; private set; }
        public Vector2Int SwingOrigin { get; private set; }
        public Vector2Int SwingCell { get; private set; }
        public const float StrikeImpactProgress = .52f;
        public float CurrentStrikeInterval => IsSwinging ? swingDuration : settings.StrikeInterval(Session.Picks[Session.Selected].Name)
            * (Session.IsDynamite ? 1 : settings.MiningTimeMultiplier(Session.Kind(Session.NextStrikeCell)));
        public bool IsMiningDelayedBlock => IsSwinging && !Session.IsDynamite && Session.Health(SwingCell) > 0 && OreCatalog.HasMiningDelay(Session.Kind(SwingCell));
        public float MiningDelayProgress => IsMiningDelayedBlock ? Mathf.Clamp01(SwingProgress / StrikeImpactProgress) : 0;
        public float SwingProgress => IsSwinging ? Mathf.Clamp01((Time.unscaledTime - swingStarted) / swingDuration) : 0;
        bool continuous, dropMining, impactDone;
        float swingStarted, swingDuration = .34f;

        void Awake()
        {
            if (settings == null) settings = ScriptableObject.CreateInstance<GameSettings>();
            Session = new MiningSession(settings, store.Load(settings));
            Tutorial = new TutorialFlow(this);
            Ads = GetComponentInChildren<DummyAds>(true);
            Purchases = gameObject.AddComponent<TestPurchases>();
            Purchases.Changed += RestorePurchaseBenefits;
            Session.GrowthChanged += SaveGrowth;
            Session.Impact += Tutorial.OnImpact; Session.Changed += Tutorial.StateChanged; Session.Changed += OnSessionChanged;
            View = gameObject.AddComponent<GameView>();
            View.Initialize(this);
            Controls = gameObject.AddComponent<PointerController>();
            Controls.Initialize(this);
        }

        void Start()
        {
            #if !UNITY_EDITOR
            if (CloudProgress.Instance == null || !CloudProgress.Instance.Ready) { UnityEngine.SceneManagement.SceneManager.LoadScene("Title"); return; }
#endif
            adStats = gameObject.AddComponent<AdStats>();
            gameObject.AddComponent<AccountHud>().Initialize(this);
            Purchases.Initialize(adStats);
            if (Ads != null) Ads.Displayed += CountAdImpression;
        }

        void OnDestroy()
        {
            if (Ads != null) Ads.Displayed -= CountAdImpression;
            if (Purchases != null) Purchases.Changed -= RestorePurchaseBenefits;
        }

        void RestorePurchaseBenefits()
        {
            if (Purchases.Ready && adStats != null && Session.State == SessionState.Ready)
                Session.RestorePurchasedPackages(adStats.UserId, Purchases.Wallet.packages, store.Save);
        }

        void CountAdImpression(bool rewarded)
        {
            if (!rewarded) adStats.Count(false);
            DummyAnalytics.LogEvent("ad_show", "kind", rewarded ? "rewarded" : "interstitial", "run", AnalyticsRun);
        }

        void OnSessionChanged()
        {
            MenuRevision++;
            if (Session.State != SessionState.GameOver)
            {
                resultCounted = rewardedShownOnResult = rewardOffered = false;
                return;
            }
            if (resultCounted) return;
            resultCounted = true;
            Session.CountCompletedAdRun();
            DummyAnalytics.LogEvent("game_over", "score", Session.Deepest, "reason", endReason, "run", AnalyticsRun);
        }

        void Update()
        {
            if (!rewardOffered && CanWatchReward)
            {
                rewardOffered = true;
                DummyAnalytics.LogEvent("reward_offer", "run", AnalyticsRun, "source", UsesRewardSkip ? "pass" : "ad");
            }
            if (!IsSwinging || Modal != GameModal.None || (Ads != null && Ads.IsShowing) || Purchases.BlocksInput) return;
            float progress = SwingProgress;
            if (!impactDone && progress >= StrikeImpactProgress)
            {
                impactDone = true;
                if (Session.IsDynamite) Session.Blast(SwingCell); else Session.Strike();
                if (!Session.CanMine) { continuous = false; dropMining = false; }
                if (dropMining && !Session.Target.HasValue) { dropMining = false; continuous = false; }
            }
            if (progress >= 1f)
            {
                IsSwinging = false;
                if (continuous && Session.CanMine) BeginSwing();
            }
        }

        public void Tap() { if (Session.IsDynamite) return; if (Modal == GameModal.None && Tutorial.AllowsTap && Session.CanMine && !IsSwinging) { Tutorial.BeginTap(); BeginSwing(); } }
        public void Hold() { if (Session.IsDynamite) return; if (Modal != GameModal.None || !Tutorial.AllowsHold || !Session.CanMine) return; Tutorial.BeginHold(); continuous = true; if (!IsSwinging) BeginSwing(); }
        public void AimBlast(Vector2Int cell)
        {
            if (Modal != GameModal.None || !Session.IsDynamite || !Tutorial.AllowsTap || IsSwinging) return;
            if (!View.VisibleCell(cell) || !Session.CanBlast(cell)) { View.ShowNotice("화면에 보이는 블록을 선택하세요."); return; }
            SwingOrigin = Session.Position; SwingCell = cell; swingDuration = CurrentStrikeInterval;
            continuous = dropMining = false; IsSwinging = true; impactDone = false; swingStarted = Time.unscaledTime;
        }
        void BeginSwing()
        {
            SwingOrigin = Session.Position;
            SwingCell = Session.NextStrikeCell;
            swingDuration = CurrentStrikeInterval;
            IsSwinging = true; impactDone = false; swingStarted = Time.unscaledTime;
        }
        public void StopMining() { continuous = false; dropMining = false; IsSwinging = false; Tutorial?.CancelGesture(); }
        public void ReleaseHold() { bool complete = Tutorial.CanFinishHold; StopMining(); if (complete) Tutorial.FinishHold(); }
        public void Drop(Vector2Int cell)
        {
            if (Session.IsDynamite) { AimBlast(cell); return; }
            StopMining();
            if (Modal != GameModal.None || !Tutorial.AllowsDrag) return;
            if (!Session.Drop(cell))
            {
                if (Session.LastDropFailure == DropFailure.Blocked) View.ShowNotice("길이 막혀 있어요.");
                else if (Session.LastDropFailure == DropFailure.OutOfRange || Session.LastDropFailure == DropFailure.OutOfBounds) View.ShowNotice("이동 범위를 벗어났어요.");
                return;
            }
            Tutorial.DropAccepted(cell);
            if (Session.Target.HasValue) { dropMining = true; continuous = true; BeginSwing(); }
        }
        public void DropOutsideField() { StopMining(); View.ShowNotice("이동 범위를 벗어났어요."); }
        public void SelectPick(int index) { if (Modal != GameModal.None || !Tutorial.AllowsAction("pick" + index)) return; bool switching = Tutorial.Prompt == TutorialPrompt.Switch; StopMining(); if (Session.Select(index)) Tutorial.PickSelected(switching); }
        public void Play()
        {
            if (Modal != GameModal.None || Session.State != SessionState.Ready || !Tutorial.AllowsAction("play")) return;
            StopMining(); analyticsRun = System.Guid.NewGuid().ToString("N"); endReason = "exhausted";
            Session.Start(); DummyAnalytics.LogEvent("game_start", "run", AnalyticsRun); Tutorial.PlayStarted();
        }
        public void Restart()
        {
            if (Modal != GameModal.None || Session.State != SessionState.GameOver || !Tutorial.AllowsAction("restart") || (Ads != null && Ads.IsShowing)) return;
            CancelInput();
            ReturnToReadyWithAd(!rewardedShownOnResult);
        }

        public void Regroup()
        {
            if (Modal != GameModal.None || Session.State != SessionState.Playing || !Tutorial.AllowsAction("regroup") || (Ads != null && Ads.IsShowing)) return;
            CancelInput();
            endReason = "regroup";
            Session.EndRun();
        }

        void ReturnToReadyWithAd(bool allowInterstitial)
        {
            if (allowInterstitial && !Purchases.NoInterstitial && InterstitialDue && Ads != null && Ads.ShowInterstitial(ReturnToReady)) return;
            ReturnToReady();
        }

        void ReturnToReady()
        {
            if (Session.State == SessionState.GameOver) Session.Restart(); else Session.Regroup();
            View.ResetRunVisuals();
            RestorePurchaseBenefits();
            SaveGrowth();
        }

        void WatchReward()
        {
            if (!CanWatchReward) return;
            if (!rewardOffered)
            {
                rewardOffered = true;
                DummyAnalytics.LogEvent("reward_offer", "run", AnalyticsRun, "source", UsesRewardSkip ? "pass" : "ad");
            }
            DummyAnalytics.LogEvent("reward_select", "run", AnalyticsRun, "source", UsesRewardSkip ? "pass" : "ad");
            CancelInput();
            if (UsesRewardSkip)
            {
                Purchases.UseRewardSkip(ok =>
                {
                    if (!ok) { View.ShowNotice("보상 사용을 확인하지 못했어요. 잠시 후 다시 시도해 주세요."); return; }
                    rewardedShownOnResult = true;
                    Session.StartRewardedAdCooldown();
                    if (Session.GrantRunMineralBonus())
                    { DummyAnalytics.LogEvent("reward_claim", "source", "pass", "run", AnalyticsRun); ReturnToReady(); }
                });
                return;
            }
            if (!Ads.ShowRewarded(OnRewardClosed)) return;
            rewardedShownOnResult = true;
            Session.StartRewardedAdCooldown();
        }

        void OnRewardClosed(bool earned)
        {
            if (!earned || !Session.GrantRunMineralBonus()) return;
            adStats?.Count(true);
            DummyAnalytics.LogEvent("ad_reward", "reward", "minerals_1_5", "run", AnalyticsRun);
            DummyAnalytics.LogEvent("reward_claim", "source", "ad", "run", AnalyticsRun);
            ReturnToReady();
            View.ShowNotice("이번 판 광물 보너스를 받았어요.", false);
        }

        public void HandleAction(string action)
        {
            if (Purchases.BlocksInput)
            {
                View.PurchaseUi.HandleAction(action);
                return;
            }
            if (action != null && action.StartsWith("purchase-")) { View.PurchaseUi.HandleAction(action); return; }
            if (Ads != null && Ads.IsShowing)
            {
                if (action == "ad-close") Ads.Close();
                return;
            }
            if (action == "watch-reward") { WatchReward(); return; }
            MenuRevision++;
            if (string.IsNullOrEmpty(action)) return;
            if (View.TryOptionalAction(action)) return;
            if (!Tutorial.AllowsAction(action)) return;
            if (action == "close") { var previous = Modal; CancelInput(); Modal = Modal == GameModal.UpgradeConfirm ? (UpgradeTarget == null ? GameModal.Upgrade : GameModal.EquipmentChoice) : Modal == GameModal.EquipmentChoice ? GameModal.Upgrade : GameModal.None; if (Modal != GameModal.UpgradeConfirm) UpgradeTarget = null; Tutorial.ActionCompleted(action, previous); return; }
            if (action == "reset-next" && Modal == GameModal.ResetWarning && Session.State != SessionState.Playing)
            { CancelInput(); Modal = GameModal.ResetConfirm; return; }
            if (action == "reset-confirm" && Modal == GameModal.ResetConfirm && Session.State != SessionState.Playing)
            {
                CancelInput();
                var initial = ProgressData.Initial(settings);
                initial.purchaseAccountId = adStats?.UserId ?? Session.Growth().purchaseAccountId;
                initial.purchasedPackages = Purchases.Ready ? Purchases.Wallet.packages : Session.Growth().purchasedPackages;
                if (!store.Reset(initial)) return;
                Session.GrowthChanged -= SaveGrowth; Session.Impact -= View.OnImpact; Session.RecordBroken -= View.OnRecordBroken; Session.Exploded -= View.OnExplosion; Session.Impact -= Tutorial.OnImpact; Session.Changed -= Tutorial.StateChanged; Session.Changed -= OnSessionChanged;
                Session = new MiningSession(settings, initial);
                Tutorial = new TutorialFlow(this);
                resultCounted = rewardedShownOnResult = false;
                Session.GrowthChanged += SaveGrowth; Session.Impact += View.OnImpact; Session.RecordBroken += View.OnRecordBroken; Session.Exploded += View.OnExplosion;
                Session.Impact += Tutorial.OnImpact; Session.Changed += Tutorial.StateChanged; Session.Changed += OnSessionChanged;
                Modal = GameModal.None; View.ResetRunVisuals(); return;
            }
            if (Modal == GameModal.Shop)
            {
                if (Session.State == SessionState.Playing) return;
                if (action == "shop-buy") { ShopTab = ShopPage.Buy; return; }
                if (action == "shop-sell") { ShopTab = ShopPage.Sell; EnsureSaleSelection(); return; }
                if (action == "shop-coupon") { ShopTab = ShopPage.Coupon; return; }
                if (ShopTab == ShopPage.Coupon) return;
                if (ShopTab == ShopPage.Buy)
                {
                    int before = Session.Money;
                    if (action == "buy" && Session.Buy() && string.IsNullOrEmpty(store.Warning))
                        DummyAnalytics.Log("coin_spend", "amount", before - Session.Money, "where", "pickaxe_purchase");
                    return;
                }
                var entry = OreCatalog.FromAction(action);
                if (entry != null && Session.IsDiscovered(entry.Kind)) { SaleKind = entry.Kind; SaleQuantity = Session.Stock(SaleKind) > 0 ? 1 : 0; }
                else if (entry != null) return;
                else if (action == "sale-less") SaleQuantity = Mathf.Max(Session.Stock(SaleKind) > 0 ? 1 : 0, SaleQuantity - 1);
                else if (action == "sale-more" && SaleQuantity < Session.Stock(SaleKind)) SaleQuantity++;
                else if (action == "sale-all") SaleQuantity = Session.Stock(SaleKind);
                else if (action == "sell") Session.Sell(SaleKind, SaleQuantity);
                SaleQuantity = Mathf.Min(SaleQuantity, Session.Stock(SaleKind));
                return;
            }
            if (Modal == GameModal.Upgrade)
            {
                if (Session.State == SessionState.Playing) return;
                if (action == "refinery-upgrade") { RefineryTab = RefineryPage.Upgrade; return; }
                if (action == "refinery-convert") { RefineryTab = RefineryPage.Conversion; EnsureConversionSelection(); return; }
                if (RefineryTab == RefineryPage.Conversion)
                {
                    if (action.StartsWith("convert-ore-"))
                    {
                        var entry = OreCatalog.FromId(action.Substring(12));
                        if (entry != null && settings.ConversionRate(entry.Kind) > 0) { ConversionKind = entry.Kind; ConversionQuantity = Session.MaximumConvertible(entry.Kind) > 0 ? 1 : 0; }
                    }
                    else if (action == "convert-less") ConversionQuantity = Mathf.Max(Session.MaximumConvertible(ConversionKind) > 0 ? 1 : 0, ConversionQuantity - 1);
                    else if (action == "convert-more" && ConversionQuantity < Session.MaximumConvertible(ConversionKind)) ConversionQuantity++;
                    else if (action == "convert-all") ConversionQuantity = Session.MaximumConvertible(ConversionKind);
                    else if (action == "convert")
                    {
                        int previous = Session.EnergyTenths;
                        if (Session.Convert(ConversionKind, ConversionQuantity)) { LastConversionTime = Time.unscaledTime; View.ShowNotice("에너지 +" + GameSettings.FormatEnergy(Session.EnergyTenths - previous), false); }
                    }
                    ConversionQuantity = Mathf.Min(ConversionQuantity, Session.MaximumConvertible(ConversionKind)); return;
                }
            }
            if (Modal == GameModal.EquipmentChoice && action.StartsWith("equipment-") && int.TryParse(action.Substring(10), out int branch))
            {
                if (branch >= 0 && branch < GameSettings.EquipmentChoices.Length && !Session.HasEquipment(GameSettings.EquipmentChoices[branch]))
                { UpgradeTarget = GameSettings.EquipmentChoices[branch]; Open(GameModal.UpgradeConfirm); }
                return;
            }
            if (Modal == GameModal.Upgrade && action.StartsWith("upgrade-pick") && int.TryParse(action.Substring(12), out int upgradeIndex))
            { if (upgradeIndex >= 0 && upgradeIndex < Session.Picks.Length) { UpgradeIndex = upgradeIndex; UpgradeTarget = null; Open(Session.Picks[upgradeIndex].Name == "SUPERALLOY" ? GameModal.EquipmentChoice : GameModal.UpgradeConfirm); } return; }
            if (Modal == GameModal.UpgradeConfirm && action == "upgrade-confirm")
            {
                int before = Session.Money;
                if (Session.UpgradePick(UpgradeIndex, UpgradeTarget))
                {
                    if (string.IsNullOrEmpty(store.Warning)) DummyAnalytics.Log("coin_spend", "amount", before - Session.Money, "where", "pickaxe_upgrade");
                    Modal = GameModal.Upgrade; UpgradeTarget = null; Tutorial.ActionCompleted(action, GameModal.UpgradeConfirm);
                }
                return;
            }
            if (Modal != GameModal.None) return;
            if (action == "play") Play();
            else if (action == "restart") Restart();
            else if (action == "regroup") Regroup();
            else if (action.StartsWith("pick") && int.TryParse(action.Substring(4), out int index)) SelectPick(index);
            else if (Session.State != SessionState.Playing)
            {
                if (action == "shop") Open(GameModal.Shop);
                else if (action == "inventory") Open(GameModal.Inventory);
                else if (action == "upgrade") Open(GameModal.Upgrade);
                else if (action == "reset") Open(GameModal.ResetWarning);
            }
        }
        void Open(GameModal modal)
        {
            CancelInput(); Modal = modal;
            if (modal == GameModal.Shop) { ShopTab = ShopPage.Buy; EnsureSaleSelection(); }
            if (modal == GameModal.Upgrade) RefineryTab = RefineryPage.Upgrade;
        }
        void EnsureConversionSelection()
        {
            if (settings.ConversionRate(ConversionKind) <= 0)
            {
                ConversionKind = Mineral.Stone;
                foreach (var entry in OreCatalog.All) if (settings.ConversionRate(entry.Kind) > 0) { ConversionKind = entry.Kind; break; }
            }
            ConversionQuantity = Session.MaximumConvertible(ConversionKind) > 0 ? 1 : 0;
        }
        void EnsureSaleSelection()
        {
            if (!Session.IsDiscovered(SaleKind))
            {
                SaleKind = Mineral.Stone;
                foreach (var entry in OreCatalog.All) if (Session.IsDiscovered(entry.Kind)) { SaleKind = entry.Kind; break; }
            }
            SaleQuantity = Session.Stock(SaleKind) > 0 ? 1 : 0;
        }
        public Sprite PickSprite(string id) => id == "DRILL" ? drill : id == "TUNGSTEN" ? tungsten : id == "CRUSHER" ? crusher : id == "DYNAMITE" ? dynamite : id == "SUPERALLOY" ? superalloyPick : id == "DIAMOND" ? diamondPick : id == "ALLOY" ? alloy : id == "IRON" ? iron : id == "STONE" ? stonePick : wood;
        public Sprite BlockSprite(Mineral kind, int row) => kind == Mineral.Ruby ? rubyOre : kind == Mineral.Sapphire ? sapphireOre : kind == Mineral.Uranium ? uraniumOre : kind == Mineral.Computer ? computerBlock : kind == Mineral.Oil ? null : kind == Mineral.Diamond ? diamondOre : kind == Mineral.Coal ? coalOre : kind == Mineral.Iron ? ironOre : kind == Mineral.Gold ? goldOre : row == 0 ? grass : stone;
        public CouponResult RedeemCoupon(string code)
        {
            if (Modal != GameModal.Shop || ShopTab != ShopPage.Coupon || (Ads != null && Ads.IsShowing)) return CouponResult.Unavailable;
            return Session.RedeemCoupon(code, store.Save);
        }
        public bool SaveBeforeSceneChange() => Session != null && store.Save(Session.Growth());
        public void SaveGrowth() { if (Session != null) store.Save(Session.Growth()); }
        void OnApplicationPause(bool paused) { if (paused) { CancelInput(); SaveGrowth(); } }
        void OnApplicationFocus(bool focused) { if (!focused) { CancelInput(); SaveGrowth(); } }
        void OnApplicationQuit() => SaveGrowth();
        void CancelInput() { StopMining(); if (Controls != null) Controls.Cancel(); }
    }
}
