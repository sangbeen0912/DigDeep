using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace DigDeep
{
    // Trading UI shares the game's single pointer dispatcher; no second input module.
    public sealed class GameMenus : MonoBehaviour
    {
        GameManager game; RectTransform layer;
        int displayedRevision = -1; GameModal displayedModal; MiningSession displayedSession;
        Text title, body, wallet, buyLabel, saleInfo, quantity, confirmLabel, ownership;
        Image buyButton, saleButton, confirmButton;
        RectTransform shop, purchase, sale, saleFooter, inventory, upgrades, confirmation;
        Image[] pickCards = new Image[4], pickIcons = new Image[4];
        Text[] pickLabels = new Text[4];
        Image buyTab, sellTab, couponTab;
        RectTransform refinery, conversion, requirementTable, equipmentSelection;
        readonly Image[] equipmentCards = new Image[4];
        readonly Text[] equipmentLabels = new Text[4], equipmentStates = new Text[4];
        readonly Image[] equipmentSurfaces = new Image[4], equipmentIcons = new Image[4];
        Image upgradeTab, convertTab, conversionButton, converterImage;
        Text upgradeSpeed;
        Text energy, conversionInfo, conversionAmount, conversionGain, upgradeSummary, requirementStatus;
        sealed class RequirementRow { public Image Background, Icon; public Text Name, Needed, Owned; }
        readonly RequirementRow[] requirementRows = new RequirementRow[4];
        Text saleEmpty, inventoryEmpty;
        sealed class OreRow { public OreEntry Entry; public Image Card; public Text Label, Amount, Meta; }
        sealed class OreList
        {
            public Rect Area; public RectTransform Content; public OreRow[] Rows;
            public readonly List<OreRow> Visible = new List<OreRow>();
            public float Offset, RowHeight, Maximum;
            public int Columns = 1;
        }
        OreList saleList, inventoryList, conversionList, scrolling;
        Mineral shownConversion = Mineral.Stone;
        float scrollOrigin;
        readonly Dictionary<string, Rect> actions = new Dictionary<string, Rect>();
        Color dark = JournalUi.Ink, gold = JournalUi.Amber, muted = JournalUi.PaperShade;
        readonly Dictionary<string, Image> surfaces = new Dictionary<string, Image>();
        public Image ActionSurface(string id) => id != null && surfaces.TryGetValue(id, out var image) ? image : null;
        Font font;
        public void Initialize(GameManager owner, RectTransform parent)
        {
            game = owner; font = game.font != null ? game.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            layer = Node(parent, "Trading and confirmation", new Rect(0, 0, 480, 854));
            Box(layer, "Backdrop", new Rect(0, 0, 480, 854), new Color(0, 0, 0, .78f));
            Box(layer, "Panel", new Rect(25, 202, 430, 530), dark);
            Label(layer, "Journal chapter", new Rect(65, 207, 350, 16), "광부의 장부", 12, JournalUi.MutedInk);
            title = Label(layer, "Title", new Rect(65, 225, 350, 35), "", 27, gold);
            wallet = Label(layer, "Wallet", new Rect(65, 265, 350, 25), "", 15, Color.white);
            shop = Node(layer, "Shop content", new Rect(0, 0, 480, 854));
            buyTab = Action(shop, "shop-buy", new Rect(55, 298, 116, 44), "구매", muted, Color.white);
            sellTab = Action(shop, "shop-sell", new Rect(182, 298, 116, 44), "판매", muted, Color.white);
            couponTab = Action(shop, "shop-coupon", new Rect(309, 298, 116, 44), "패키지", muted, Color.white);
            purchase = Node(shop, "Purchase page", new Rect(0, 0, 480, 854));
            Label(purchase, "Purchase item title", new Rect(55, 344, 370, 30), "나무 곡괭이", 20, dark);
            GameView.TiltPickIcon(Box(purchase, "Wood pickaxe", new Rect(187, 376, 106, 90), Color.white, game.wood));
            buyButton = Action(purchase, "buy", new Rect(55, 470, 370, 55), "", gold, dark);
            buyLabel = buyButton.GetComponentInChildren<Text>();
            ownership = Label(purchase, "Ownership", new Rect(55, 544, 370, 52), "추가 구매는 나무 곡괭이\n최대 4개까지 보유할 수 있어요", 15, Color.white);
            sale = Node(shop, "Sale page", new Rect(0, 0, 480, 854));
            saleList = CreateList(sale, "Discovered ore sale list", new Rect(55, 356, 370, 176), 76);
            saleEmpty = Label(sale, "No discovered ores", new Rect(55, 392, 370, 92), "아직 확인한 광물이 없어요.\n광물을 채굴하면 판매 목록에 나타나요.", 16, Color.white);
            saleFooter = Node(sale, "Fixed sale controls", new Rect(0, 0, 480, 854));
            saleInfo = Label(saleFooter, "Sale description", new Rect(55, 540, 370, 38), "", 13, Color.white);
            Action(saleFooter, "sale-less", new Rect(55, 583, 64, 40), "-", muted, Color.white, 24);
            quantity = Label(saleFooter, "Sale amount", new Rect(128, 583, 130, 40), "", 21, Color.white);
            Action(saleFooter, "sale-more", new Rect(265, 583, 64, 40), "+", muted, Color.white, 24);
            Action(saleFooter, "sale-all", new Rect(340, 583, 85, 40), "전부", muted, Color.white);
            saleButton = Action(saleFooter, "sell", new Rect(55, 635, 370, 40), "판매", gold, dark);
            inventory = Node(layer, "Inventory content", new Rect(0, 0, 480, 854));
            var energyCard = Box(inventory, "Energy inventory card", new Rect(55, 299, 370, 94), muted);
            Box(energyCard.transform, "Energy accent", new Rect(0, 0, 4, 94), new Color32(63, 216, 231, 255));
            var energyIcon = Box(energyCard.transform, "Energy icon", new Rect(14, 6, 30, 30), game.energyIcon != null ? Color.white : new Color32(63, 216, 231, 255), game.energyIcon); energyIcon.preserveAspect = true;
            var energyName = Label(energyCard.transform, "Energy name", new Rect(54, 0, 90, 36), "에너지", 18, Color.white); energyName.alignment = TextAnchor.MiddleLeft;
            energy = Label(energyCard.transform, "Energy amount", new Rect(147, 0, 205, 36), "", 24, new Color32(101, 233, 242, 255)); energy.alignment = TextAnchor.MiddleRight;
            var sources = string.Join("·", OreCatalog.All.Where(e => game.settings.ConversionRate(e.Kind) > 0).Select(e => e.Name));
            Label(energyCard.transform, "Energy guidance", new Rect(12, 41, 346, 44), sources + " → 제련 > 변환\n장비 제작 · 검 강화에 사용해요.", 13, JournalUi.Ink);
            inventoryList = CreateList(inventory, "Discovered inventory list", new Rect(55, 404, 370, 260), 148, columns: 2);
            inventoryEmpty = Label(inventory, "Empty inventory", new Rect(55, 428, 370, 80), "아직 확인한 광물이 없어요.\n채굴한 광물이 여기에 보관됩니다.", 16, Color.white);
            refinery = Node(layer, "Refinery content", new Rect(0, 0, 480, 854));
            upgradeTab = Action(refinery, "refinery-upgrade", new Rect(55, 298, 178, 36), "강화", muted, Color.white);
            convertTab = Action(refinery, "refinery-convert", new Rect(247, 298, 178, 36), "에너지 변환", muted, Color.white);
            upgrades = Node(refinery, "Upgrade selection", new Rect(0, 0, 480, 854));
            for (int i = 0; i < 4; i++)
            {
                var rect = new Rect(55 + i % 2 * 192, 346 + i / 2 * 126, 178, 119);
                pickCards[i] = Action(upgrades, "upgrade-pick" + i, rect, "", muted, Color.white);
                pickCards[i].GetComponentInChildren<Text>().gameObject.SetActive(false);
                pickIcons[i] = Box(pickCards[i].transform, "Icon", new Rect(62, 7, 54, 54), Color.white);
                GameView.TiltPickIcon(pickIcons[i]);
                pickLabels[i] = Label(pickCards[i].transform, "Stats", new Rect(5, 64, 168, 47), "", 13, Color.white);
            }
            Label(upgrades, "Upgrade hint", new Rect(45, 606, 390, 30), "강화할 장비를 선택하세요", 15, gold);
            Label(upgrades, "Energy conversion hint", new Rect(55, 640, 370, 32), "에너지는 변환 탭에서 광물로 만들어요.", 14, JournalUi.Ink);
            CreateConversion();
            confirmation = Node(layer, "Confirmation content", new Rect(0, 0, 480, 854));
            body = Label(confirmation, "Requirements", new Rect(48, 315, 384, 210), "", 18, Color.white);
            CreateRequirements(); CreateEquipmentChoices();
            confirmButton = Action(confirmation, "confirm", new Rect(55, 565, 370, 55), "", gold, dark);
            confirmLabel = confirmButton.GetComponentInChildren<Text>();
            Action(layer, "close", new Rect(55, 682, 370, 44), "뒤로가기", muted, Color.white);
            layer.gameObject.SetActive(false);
        }
        public void Refresh()
        {
            var modal = game.Modal; var session = game.Session;
            layer.gameObject.SetActive(modal != GameModal.None);
            if (modal == GameModal.None) { displayedRevision = -1; return; }
            if (displayedRevision == game.MenuRevision && displayedModal == modal && displayedSession == session && Time.unscaledTime - game.LastConversionTime > .35f) return;
            displayedRevision = game.MenuRevision; displayedModal = modal; displayedSession = session;
            equipmentSelection.gameObject.SetActive(modal == GameModal.EquipmentChoice);
            shop.gameObject.SetActive(modal == GameModal.Shop); inventory.gameObject.SetActive(modal == GameModal.Inventory);
            refinery.gameObject.SetActive(modal == GameModal.Upgrade);
            upgrades.gameObject.SetActive(game.RefineryTab == RefineryPage.Upgrade);
            conversion.gameObject.SetActive(game.RefineryTab == RefineryPage.Conversion);
            confirmation.gameObject.SetActive(modal == GameModal.UpgradeConfirm || modal == GameModal.ResetWarning || modal == GameModal.ResetConfirm);
            bool upgrading = modal == GameModal.UpgradeConfirm;
            requirementTable.gameObject.SetActive(upgrading); body.gameObject.SetActive(!upgrading);
            wallet.text = "보유 금액  " + session.Money.ToString("N0") + "원";
            if (modal == GameModal.Shop)
            {
                title.text = "상점";
                bool selling = game.ShopTab == ShopPage.Sell;
                purchase.gameObject.SetActive(game.ShopTab == ShopPage.Buy); sale.gameObject.SetActive(selling);
                couponTab.color = game.ShopTab == ShopPage.Coupon ? new Color32(68, 108, 112, 255) : muted;
                buyTab.color = game.ShopTab == ShopPage.Buy ? new Color32(68, 108, 112, 255) : muted;
                sellTab.color = selling ? new Color32(68, 108, 112, 255) : muted;
                ownership.text = "<size=19>보유 곡괭이 " + session.Picks.Length + " / 4</size>\n추가 구매는 나무 곡괭이 · 최대 4개";
                buyLabel.text = session.PurchasePrice < 0 ? "보유 곡괭이 4개 · 구매 완료" : "나무 곡괭이 구매  " + session.PurchasePrice.ToString("N0") + "원";
                buyButton.color = session.CanBuy ? gold : JournalUi.DisabledMask;
                buyLabel.color = session.CanBuy ? dark : JournalUi.MutedInk;
                UpdateList(saleList, true); saleEmpty.gameObject.SetActive(saleList.Visible.Count == 0);
                var selected = OreCatalog.Find(game.SaleKind);
                saleFooter.gameObject.SetActive(selected != null && session.IsDiscovered(game.SaleKind));
                saleInfo.text = selected == null ? "" : selected.Name + " · 개당 " + game.settings.SellPrice(game.SaleKind) + "원";
                quantity.text = game.SaleQuantity.ToString();
                long total = (long)game.SaleQuantity * game.settings.SellPrice(game.SaleKind);
                saleButton.GetComponentInChildren<Text>().text = "판매  ·  " + total.ToString("N0") + "원";
                bool canSell = session.CanSell(game.SaleKind, game.SaleQuantity);
                saleButton.color = canSell ? gold : JournalUi.DisabledMask;
                saleButton.GetComponentInChildren<Text>().color = canSell ? dark : JournalUi.MutedInk;
            }
            else if (modal == GameModal.Inventory)
            {
                title.text = "가방";
                energy.text = GameSettings.FormatEnergy(session.EnergyTenths);
                UpdateList(inventoryList, false); inventoryEmpty.gameObject.SetActive(inventoryList.Visible.Count == 0);
            }
            else if (modal == GameModal.Upgrade)
            {
                title.text = "제련";
                upgradeTab.color = game.RefineryTab == RefineryPage.Upgrade ? new Color32(68, 108, 112, 255) : muted;
                convertTab.color = game.RefineryTab == RefineryPage.Conversion ? new Color32(68, 108, 112, 255) : muted;
                if (game.RefineryTab == RefineryPage.Conversion) RefreshConversion();
                for (int i = 0; i < 4; i++)
                {
                    pickCards[i].gameObject.SetActive(i < session.Picks.Length); if (i >= session.Picks.Length) continue;
                    var pick = session.Picks[i]; pickIcons[i].sprite = game.PickSprite(pick.Name);
                    pickLabels[i].text = (i + 1) + "번 " + PickName(pick.Name) + "\n피해 " + pick.Power + " · 내구도 " + pick.Maximum;
                }
            }
            else if (modal == GameModal.EquipmentChoice)
            {
                title.text = "장비 루트 선택";
                for (int i = 0; i < GameSettings.EquipmentChoices.Length; i++)
                {
                    string id = GameSettings.EquipmentChoices[i]; bool owned = session.HasEquipment(id);
                    Color accent = EquipmentAccent(id);
                    equipmentCards[i].color = owned ? new Color32(64, 73, 79, 255) : accent;
                    equipmentSurfaces[i].color = owned ? new Color32(30, 38, 44, 255) : new Color32(37, 50, 60, 255);
                    equipmentIcons[i].color = owned ? new Color32(130, 140, 147, 255) : Color.white;
                    equipmentLabels[i].text = EquipmentTrait(id);
                    equipmentLabels[i].color = owned ? new Color32(135, 145, 150, 255) : new Color32(221, 230, 234, 255);
                    equipmentStates[i].text = owned ? "보유 중" : "선택하기 ›";
                    equipmentStates[i].color = owned ? new Color32(135, 145, 150, 255) : accent;
                }
            }
            else if (modal == GameModal.UpgradeConfirm)
            {
                title.text = "강화 확인"; int i = game.UpgradeIndex;
                int cost = session.UpgradeCost(i, game.UpgradeTarget); RefreshRequirements(i);
                confirmButton.gameObject.SetActive(cost >= 0);
                confirmButton.color = session.CanUpgrade(i, game.UpgradeTarget) ? gold : JournalUi.DisabledMask; confirmLabel.text = "강화";
                confirmLabel.color = session.CanUpgrade(i, game.UpgradeTarget) ? dark : JournalUi.MutedInk;
            }
            else
            {
                bool second = modal == GameModal.ResetConfirm;
                title.text = second ? "정말 초기화할까요?" : "데이터 초기화";
                body.text = second ? "삭제한 데이터는 복구할 수 없습니다.\n재화 · 곡괭이 · 검 · 아이템과\n도감 · 사냥 진행 · 기록 · 튜토리얼을\n모두 지웁니다.\n나무 곡괭이와 0강 철검으로 시작합니다." : "돈 · 광물 · 에너지 · 곡괭이와\n검 · 아이템 · 도감 · 사냥 진행,\n최고 기록 · 튜토리얼이 초기화됩니다.\n계속하시겠습니까?";
                confirmButton.gameObject.SetActive(true); confirmButton.color = new Color32(175, 61, 50, 255);
                confirmLabel.text = second ? "데이터 초기화" : "계속";
                confirmLabel.color = Color.white;
            }
        }
        public string ActionAt(Vector2 point)
        {
            var modal = game.Modal; var s = game.Session;
            if (actions["close"].Contains(point)) return "close";
            if (modal == GameModal.Shop)
            {
                if (actions["shop-buy"].Contains(point)) return "shop-buy";
                if (actions["shop-sell"].Contains(point)) return "shop-sell";
                if (actions["shop-coupon"].Contains(point)) return "shop-coupon";
                if (game.ShopTab == ShopPage.Coupon) return "blocked";
                if (game.ShopTab == ShopPage.Buy) return actions["buy"].Contains(point) && s.CanBuy ? "buy" : "blocked";
                UpdateList(saleList, true);
                if (saleList.Area.Contains(point))
                {
                    int index = Mathf.FloorToInt((point.y - saleList.Area.y + saleList.Offset) / saleList.RowHeight);
                    return index >= 0 && index < saleList.Visible.Count ? saleList.Visible[index].Entry.Action : "blocked";
                }
                if (!s.IsDiscovered(game.SaleKind)) return "blocked";
                foreach (var action in new[] { "sale-less", "sale-more", "sale-all" })
                    if (actions[action].Contains(point)) return action;
                if (actions["sell"].Contains(point)) return s.CanSell(game.SaleKind, game.SaleQuantity) ? "sell" : "blocked";
            }
            else if (modal == GameModal.EquipmentChoice)
            {
                for (int i = 0; i < GameSettings.EquipmentChoices.Length; i++)
                    if (actions["equipment-" + i].Contains(point)) return s.HasEquipment(GameSettings.EquipmentChoices[i]) ? "blocked" : "equipment-" + i;
            }
            else if (modal == GameModal.Upgrade)
            {
                if (actions["refinery-upgrade"].Contains(point)) return "refinery-upgrade";
                if (actions["refinery-convert"].Contains(point)) return "refinery-convert";
                if (game.RefineryTab == RefineryPage.Conversion)
                {
                    UpdateList(conversionList, true);
                    if (conversionList.Area.Contains(point))
                    {
                        int index = Mathf.FloorToInt((point.y - conversionList.Area.y + conversionList.Offset) / conversionList.RowHeight);
                        return index >= 0 && index < conversionList.Visible.Count ? "convert-ore-" + conversionList.Visible[index].Entry.Id : "blocked";
                    }
                    foreach (var action in new[] { "convert-less", "convert-more", "convert-all" }) if (actions[action].Contains(point)) return action;
                    if (actions["convert"].Contains(point) && s.CanConvert(game.ConversionKind, game.ConversionQuantity)) return "convert";
                    return "blocked";
                }
                for (int i = 0; i < s.Picks.Length; i++) if (actions["upgrade-pick" + i].Contains(point)) return "upgrade-pick" + i;
            }
            else if (actions["confirm"].Contains(point))
            {
                if (modal == GameModal.ResetWarning) return "reset-next";
                if (modal == GameModal.ResetConfirm) return "reset-confirm";
                if (modal == GameModal.UpgradeConfirm && s.CanUpgrade(game.UpgradeIndex, game.UpgradeTarget)) return "upgrade-confirm";
            }
            return "blocked";
        }
        OreList CreateList(Transform parent, string name, Rect area, float height, OreEntry[] entries = null, int columns = 1)
        {
            entries = entries ?? OreCatalog.All;
            var viewport = Node(parent, name, area); viewport.gameObject.AddComponent<RectMask2D>();
            var list = new OreList { Area = area, RowHeight = height, Columns = columns,
                Content = Node(viewport, "Scrollable content", new Rect(0, 0, area.width, 0)), Rows = new OreRow[entries.Length] };
            float width = (area.width - 12 * (columns - 1)) / columns;
            for (int i = 0; i < list.Rows.Length; i++)
            {
                var entry = entries[i];
                var card = Box(list.Content, entry.Id, new Rect(0, 0, width, height - 6), muted);
                float iconSize = columns == 2 ? 64 : Mathf.Min(52, height - 20);
                var image = Box(card.transform, "Icon", columns == 2 ? new Rect((width - 64) / 2, 35, 64, 64) : new Rect(10, 8, iconSize, iconSize), entry.Kind == Mineral.Oil ? Color.black : Color.white, game.BlockSprite(entry.Kind, -1)); image.preserveAspect = true;
                float textLeft = iconSize + 24;
                var label = Label(card.transform, "Ore information", columns == 2 ? new Rect(8, 6, width - 16, 26) : new Rect(textLeft, 5, width - textLeft - 102, 26), "", columns == 2 ? 18 : 17, dark);
                if (columns == 1) label.alignment = TextAnchor.MiddleLeft;
                var amount = Label(card.transform, "Ore amount", columns == 2 ? new Rect(8, 105, width - 16, 28) : new Rect(width - 100, 5, 90, 29), "", 21, dark); amount.font = JournalUi.Heading(font);
                if (columns == 1) amount.alignment = TextAnchor.MiddleRight;
                var meta = Label(card.transform, "Ore detail", new Rect(textLeft, height - 32, width - textLeft - 10, 23), "", 14, JournalUi.MutedInk); meta.alignment = TextAnchor.MiddleLeft; meta.gameObject.SetActive(columns == 1);
                list.Rows[i] = new OreRow { Entry = entry, Card = card, Label = label, Amount = amount, Meta = meta };
            }
            return list;
        }
        void UpdateList(OreList list, bool selectable)
        {
            list.Visible.Clear();
            foreach (var row in list.Rows)
            {
                bool converting = list == conversionList;
                bool known = converting || game.Session.IsDiscovered(row.Entry.Kind); row.Card.gameObject.SetActive(known);
                if (!known) continue;
                int index = list.Visible.Count;
                row.Card.rectTransform.anchoredPosition = new Vector2(index % list.Columns * ((list.Area.width + 12) / list.Columns), -(index / list.Columns) * list.RowHeight);
                row.Card.color = selectable && row.Entry.Kind == (converting ? game.ConversionKind : game.SaleKind) ? JournalUi.Selected : muted;
                row.Label.text = row.Entry.Name;
                row.Amount.text = game.Session.Stock(row.Entry.Kind).ToString("N0") + "개";
                row.Amount.fontSize = row.Amount.text.Length > 9 ? 16 : 21;
                row.Meta.text = converting ? "1개 → 에너지 " + GameSettings.FormatEnergy(game.settings.ConversionRate(row.Entry.Kind)) : "개당 " + game.settings.SellPrice(row.Entry.Kind) + "원";
                list.Visible.Add(row);
            }
            list.Content.sizeDelta = new Vector2(list.Area.width, Mathf.CeilToInt(list.Visible.Count / (float)list.Columns) * list.RowHeight);
            list.Maximum = Mathf.Max(0, list.Content.sizeDelta.y - list.Area.height);
            list.Offset = Mathf.Clamp(list.Offset, 0, list.Maximum); list.Content.anchoredPosition = new Vector2(0, list.Offset);
        }
        void CreateConversion()
        {
            conversion = Node(refinery, "Mineral conversion", new Rect(0, 0, 480, 854));
            converterImage = Box(conversion, "Energy converter", new Rect(65, 346, 92, 60), Color.white, game.energyConverter); converterImage.preserveAspect = true;
            conversionInfo = Label(conversion, "Conversion balance", new Rect(174, 346, 251, 60), "", 20, new Color32(101, 233, 242, 255));
            Label(conversion, "Choose conversion mineral", new Rect(55, 412, 370, 38), "광물을 선택해 에너지로 바꿔요.\n사용처: 장비 제작 · 검 강화", 13, JournalUi.Ink);
            conversionList = CreateList(conversion, "Convertible mineral list", new Rect(55, 450, 370, 104), 64,
                OreCatalog.All.Where(e => game.settings.ConversionRate(e.Kind) > 0).ToArray());
            Action(conversion, "convert-less", new Rect(55, 565, 64, 36), "-", muted, Color.white, 24);
            conversionAmount = Label(conversion, "Conversion quantity", new Rect(128, 565, 130, 36), "", 21, Color.white);
            Action(conversion, "convert-more", new Rect(265, 565, 64, 36), "+", muted, Color.white, 24);
            Action(conversion, "convert-all", new Rect(340, 565, 85, 36), "전부", muted, Color.white);
            conversionGain = Label(conversion, "Conversion output", new Rect(55, 606, 370, 28), "", 16, Color.white);
            conversionButton = Action(conversion, "convert", new Rect(55, 640, 370, 36), "에너지로 변환", gold, dark);
        }
        void RefreshConversion()
        {
            UpdateList(conversionList, true);
            if (shownConversion != game.ConversionKind)
            {
                int index = conversionList.Visible.FindIndex(row => row.Entry.Kind == game.ConversionKind);
                if (index >= 0)
                {
                    float top = index * conversionList.RowHeight;
                    float offset = conversionList.Offset;
                    if (top < offset) offset = top;
                    else if (top + conversionList.RowHeight > offset + conversionList.Area.height)
                        offset = top + conversionList.RowHeight - conversionList.Area.height;
                    conversionList.Offset = Mathf.Clamp(offset, 0, conversionList.Maximum);
                    conversionList.Content.anchoredPosition = new Vector2(0, conversionList.Offset);
                }
                shownConversion = game.ConversionKind;
            }
            conversionInfo.text = "보유 에너지\n" + GameSettings.FormatEnergy(game.Session.EnergyTenths);
            conversionAmount.text = game.ConversionQuantity.ToString("N0");
            int rate = game.settings.ConversionRate(game.ConversionKind);
            long gain = (long)rate * game.ConversionQuantity;
            var entry = OreCatalog.Find(game.ConversionKind);
            conversionGain.text = entry == null || rate <= 0 ? "변환 가능한 광물이 없어요." : entry.Name + " " + game.ConversionQuantity.ToString("N0") + "개 → 에너지 " + GameSettings.FormatEnergy((int)System.Math.Min(int.MaxValue, gain));
            bool enabled = game.Session.CanConvert(game.ConversionKind, game.ConversionQuantity);
            conversionButton.color = enabled ? gold : JournalUi.DisabledMask;
            conversionButton.GetComponentInChildren<Text>().color = enabled ? dark : JournalUi.MutedInk;
            float age = Time.unscaledTime - game.LastConversionTime;
            converterImage.rectTransform.localScale = Vector3.one * (age >= 0 && age < .35f ? 1 + .05f * Mathf.Sin(age / .35f * Mathf.PI) : 1);
        }
        static string EquipmentTrait(string id) => id == "DRILL" ? "빠르게 파고드는 채굴" : id == "TUNGSTEN" ? "튼튼하고 든든한 곡괭이" : id == "CRUSHER" ? "광물을 부수면 추가 드롭" : "원거리에서 주변까지 폭파";
        static Color EquipmentAccent(string id) => id == "DRILL" ? new Color32(237, 190, 86, 255) : id == "TUNGSTEN" ? new Color32(172, 207, 224, 255) : id == "CRUSHER" ? new Color32(238, 153, 102, 255) : new Color32(246, 118, 111, 255);
        void CreateEquipmentChoices()
        {
            equipmentSelection = Node(layer, "Equipment branch selection", new Rect(0, 0, 480, 854));
            for (int i = 0; i < GameSettings.EquipmentChoices.Length; i++)
            {
                string id = GameSettings.EquipmentChoices[i]; Color accent = EquipmentAccent(id);
                var rect = new Rect(55 + i % 2 * 192, 302 + i / 2 * 170, 178, 162);
                var card = equipmentCards[i] = Action(equipmentSelection, "equipment-" + i, rect, "", accent, Color.white);
                card.GetComponentInChildren<Text>().gameObject.SetActive(false);
                equipmentSurfaces[i] = Box(card.transform, "Card surface", new Rect(2, 2, 174, 158), muted); equipmentSurfaces[i].enabled = false;
                Box(card.transform, "Top highlight", new Rect(2, 2, 174, 2), accent);
                var well = Box(card.transform, "Icon backing", new Rect(54, 10, 70, 66), new Color32(22, 32, 41, 255));
                var icon = equipmentIcons[i] = Box(well.transform, "Equipment icon", new Rect(0, 0, 60, 60), Color.white, game.PickSprite(id));
                // Anchor the sprite to the actual centre, independent of its aspect ratio.
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = icon.rectTransform.pivot = new Vector2(.5f, .5f);
                icon.rectTransform.anchoredPosition = Vector2.zero; icon.preserveAspect = true;
                Label(card.transform, "Equipment name", new Rect(8, 76, 162, 32), PickName(id), 17, Color.white);
                equipmentLabels[i] = Label(card.transform, "Equipment description", new Rect(10, 108, 158, 32), EquipmentTrait(id), 14, Color.white);
                Box(card.transform, "Choice divider", new Rect(12, 140, 154, 1), new Color32(72, 88, 99, 255));
                equipmentStates[i] = Label(card.transform, "Equipment availability", new Rect(10, 142, 158, 17), "", 12, accent);
            }
            var costs = Box(equipmentSelection, "Shared equipment cost", new Rect(55, 641, 370, 35), new Color32(29, 40, 49, 255));
            var money = Box(costs.transform, "Money icon", new Rect(14, 7, 21, 21), Color.white, game.moneyIcon); money.preserveAspect = true;
            Label(costs.transform, "Equipment money cost", new Rect(40, 0, 125, 35), game.settings.equipmentCost.ToString("N0") + "원", 15, gold);
            Box(costs.transform, "Cost divider", new Rect(184, 8, 1, 19), muted);
            var power = Box(costs.transform, "Energy icon", new Rect(199, 7, 21, 21), Color.white, game.energyIcon); power.preserveAspect = true;
            Label(costs.transform, "Equipment energy cost", new Rect(225, 0, 136, 35), "에너지 " + GameSettings.FormatEnergy(game.settings.equipmentEnergyTenths), 15, new Color32(101, 233, 242, 255));
        }
        void CreateRequirements()
        {
            requirementTable = Node(confirmation, "Readable requirements", new Rect(0, 0, 480, 854));
            upgradeSpeed = Label(requirementTable, "Upgrade speed", new Rect(55, 631, 370, 28), "", 16, gold);
            upgradeSummary = Label(requirementTable, "Upgrade summary", new Rect(55, 298, 370, 52), "", 16, Color.white);
            Label(requirementTable, "Material heading", new Rect(60, 355, 140, 26), "재료", 14, new Color32(168, 185, 194, 255));
            Label(requirementTable, "Required heading", new Rect(212, 355, 103, 26), "필요", 14, new Color32(168, 185, 194, 255));
            Label(requirementTable, "Owned heading", new Rect(322, 355, 103, 26), "보유", 14, new Color32(168, 185, 194, 255));
            for (int i = 0; i < requirementRows.Length; i++)
            {
                var background = Box(requirementTable, "Requirement row " + i, new Rect(55, 386 + i * 38, 370, 35), muted);
                var icon = Box(background.transform, "Icon", new Rect(6, 6, 23, 23), Color.white); icon.preserveAspect = true;
                var name = Label(background.transform, "Material", new Rect(36, 0, 113, 35), "", 15, Color.white); name.alignment = TextAnchor.MiddleLeft;
                requirementRows[i] = new RequirementRow { Background = background, Icon = icon, Name = name,
                    Needed = Label(background.transform, "Required amount", new Rect(157, 0, 103, 35), "", 18, Color.white),
                    Owned = Label(background.transform, "Owned amount", new Rect(267, 0, 103, 35), "", 18, Color.white) };
            }
            requirementStatus = Label(requirementTable, "Upgrade availability", new Rect(55, 540, 370, 22), "", 14, Color.white);
        }
        void RefreshRequirements(int index)
        {
            var s = game.Session; var pick = s.Picks[index]; var next = game.UpgradeTarget ?? GameSettings.NextPick(pick.Name);
            foreach (var row in requirementRows) row.Background.gameObject.SetActive(false);
            if (next == null)
            {
                upgradeSummary.text = (index + 1) + "번 " + PickName(pick.Name) + "\n현재 마지막 강화 단계입니다.";
                upgradeSpeed.text = "채굴 속도 " + game.settings.SpeedMultiplier(pick.Name).ToString("0.#") + "배";
                requirementStatus.text = "완성된 곡괭이입니다."; requirementStatus.color = Color.white; return;
            }
            upgradeSummary.text = PickName(pick.Name) + " → " + PickName(next) + "\n내구도 " + pick.Maximum + " → " + game.settings.Durability(next) + "  ·  피해 " + pick.Power + " → " + game.settings.Power(next);
            upgradeSpeed.text = "채굴 속도 " + game.settings.SpeedMultiplier(pick.Name).ToString("0.#") + "배 → " + game.settings.SpeedMultiplier(next).ToString("0.#") + "배";
            if (next == "DYNAMITE") upgradeSpeed.text = "블록을 선택해 폭파 · 회당 내구도 1";
            int slot = 0;
            void Row(string name, int needed, int owned, Sprite icon, Color tint, bool energyValue = false, bool moneyValue = false)
            {
                if (needed <= 0) return;
                var row = requirementRows[slot++]; row.Background.gameObject.SetActive(true);
                row.Background.color = owned >= needed ? muted : new Color32(77, 45, 45, 255);
                row.Icon.sprite = icon; row.Icon.color = tint;
                row.Name.text = name;
                string suffix = moneyValue ? "원" : energyValue ? "" : "개";
                row.Needed.text = (energyValue ? GameSettings.FormatEnergy(needed) : needed.ToString("N0")) + suffix;
                row.Owned.text = (energyValue ? GameSettings.FormatEnergy(owned) : owned.ToString("N0")) + suffix;
                row.Owned.fontSize = row.Owned.text.Length > 9 ? 12 : 18;
                row.Owned.color = owned >= needed ? JournalUi.Success : JournalUi.Danger;
            }
            Row("돈", s.UpgradeCost(index, game.UpgradeTarget), s.Money, game.moneyIcon, game.moneyIcon != null ? Color.white : gold, moneyValue: true);
            Row("석탄", s.UpgradeCoal(index, game.UpgradeTarget), s.Coal, game.coalOre, Color.white);
            Row("철광석", s.UpgradeOre(index, game.UpgradeTarget), s.Iron, game.ironOre, Color.white);
            Row("금광석", s.UpgradeGold(index, game.UpgradeTarget), s.Gold, game.goldOre, Color.white);
            Row("다이아몬드", s.UpgradeDiamond(index, game.UpgradeTarget), s.Diamond, game.diamondOre, Color.white);
            Row("에너지", s.UpgradeEnergy(index, game.UpgradeTarget), s.EnergyTenths, game.energyIcon, game.energyIcon != null ? Color.white : new Color32(63, 216, 231, 255), energyValue: true);
            bool can = s.CanUpgrade(index, game.UpgradeTarget);
            requirementStatus.text = can ? "강화할 수 있어요." : "붉게 표시된 재료가 부족해요.";
            requirementStatus.color = can ? JournalUi.Success : JournalUi.Danger;
        }
        OreList ListAt(Vector2 point)
        {
            if (game.Modal == GameModal.Shop && game.ShopTab == ShopPage.Sell && saleList.Area.Contains(point)) return saleList;
            if (game.Modal == GameModal.Inventory && inventoryList.Area.Contains(point)) return inventoryList;
            if (game.Modal == GameModal.Upgrade && game.RefineryTab == RefineryPage.Conversion && conversionList.Area.Contains(point)) return conversionList;
            return null;
        }
        public bool BeginScroll(Vector2 point)
        { scrolling = ListAt(point); if (scrolling == null) return false; UpdateList(scrolling, scrolling == saleList); scrollOrigin = scrolling.Offset; return true; }
        public void DragScroll(float distance)
        { if (scrolling == null) return; scrolling.Offset = Mathf.Clamp(scrollOrigin - distance, 0, scrolling.Maximum); scrolling.Content.anchoredPosition = new Vector2(0, scrolling.Offset); }
        public void EndScroll() { scrolling = null; }
        public void Wheel(Vector2 point, float distance)
        { if (Mathf.Approximately(distance, 0)) return; var list = ListAt(point); if (list == null) return; UpdateList(list, list == saleList); list.Offset = Mathf.Clamp(list.Offset - distance, 0, list.Maximum); list.Content.anchoredPosition = new Vector2(0, list.Offset); }
        public static string PickName(string id) => id == "DRILL" ? "드릴" : id == "TUNGSTEN" ? "텅스텐 곡괭이" : id == "CRUSHER" ? "분쇄기" : id == "DYNAMITE" ? "다이너마이트" : id == "SUPERALLOY" ? "초합금 곡괭이" : id == "DIAMOND" ? "다이아 곡괭이" : id == "ALLOY" ? "합금 곡괭이" : id == "IRON" ? "철 곡괭이" : id == "STONE" ? "돌 곡괭이" : "나무 곡괭이";
        Image Action(Transform parent, string id, Rect rect, string caption, Color color, Color textColor, int size = 17)
        {
            actions[id] = rect;
            var kind = id.StartsWith("shop-") || id.StartsWith("refinery-") ? JournalKind.Tab : id.StartsWith("upgrade-pick") || id.StartsWith("equipment-") ? JournalKind.Slot : color == gold ? JournalKind.Primary : JournalKind.PaperButton;
            var image = JournalUi.Surface(Node(parent, id, rect), kind, color); surfaces[id] = image;
            var label = Label(image.transform, "Label", new Rect(6, 0, rect.width - 12, rect.height - 3), caption, size, textColor);
            label.font = JournalUi.Heading(font); return image;
        }
        static RectTransform Node(Transform parent, string name, Rect rect)
        { var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false); r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(rect.x, -rect.y); r.sizeDelta = rect.size; return r; }
        static Image Box(Transform parent, string name, Rect rect, Color color, Sprite sprite = null)
        {
            var node = Node(parent, name, rect);
            if (sprite == null && ((rect.width > 130 && rect.height >= 30 && color.a > .5f && name != "Backdrop") || name == "Icon backing"))
                return JournalUi.Surface(node, name == "Panel" ? JournalKind.Book : JournalKind.Slot, color);
            return JournalUi.Picture(node, color, sprite);
        }
        Text Label(Transform parent, string name, Rect rect, string value, int size, Color color)
        { var text = Node(parent, name, rect).gameObject.AddComponent<Text>(); text.font = size >= 22 || name.Contains("Title") || name.Contains("amount") ? JournalUi.Heading(font) : font; text.fontSize = size; text.fontStyle = text.font == font ? FontStyle.Bold : FontStyle.Normal; text.text = value; text.color = JournalUi.PaperText(color); text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false; return text; }
    }
}
