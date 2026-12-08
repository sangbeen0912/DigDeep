using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DigDeep
{
    public sealed class PurchaseView : MonoBehaviour
    {
        GameManager game;
        RectTransform panel, dialog;
        Text status, dialogText, mode, confirm;
        readonly List<Text> captions = new List<Text>();
        readonly List<Text> prices = new List<Text>();
        readonly Dictionary<string, RectTransform> controls = new Dictionary<string, RectTransform>();
        readonly Color dark = JournalUi.Ink, gold = JournalUi.Ochre;
        public bool Available => game.Session.State == SessionState.Ready && game.Modal == GameModal.Shop
            && game.ShopTab == ShopPage.Coupon && (game.Ads == null || !game.Ads.IsShowing);

        public void Initialize(GameManager owner, RectTransform parent)
        {
            game = owner;
            panel = Node(parent, "Test purchase products", new Rect(55, 350, 370, 326));
            for (int i = 0; i < TestPurchases.Products.Length; i++)
            {
                var product = TestPurchases.Products[i];
                float y = i * 86;
                Box(panel, "Product background", new Rect(0, y, 370, 80), new Color32(36, 51, 60, 255));
                captions.Add(Label(panel, product.Title, new Rect(10, y + 3, 222, 25), product.Title, 17, gold));
                Label(panel, "Product contents", new Rect(10, y + 28, 222, 48), i == 0 ? "돈 · 광물 · 에너지 지원" : product.Description, 14, Color.white);
                var button = Button(panel, "purchase-" + product.Id, new Rect(240, y + 14, 120, 52), product.Price);
                button.fontSize = 16;
                prices.Add(button);
            }
            status = Label(panel, "Purchase state", new Rect(0, 260, 370, 63), "", 13, Color.white);
            status.alignment = TextAnchor.UpperCenter;

            dialog = Box(parent, "Test payment dialog", new Rect(0, 0, 480, 854), new Color32(9, 18, 27, 252)).rectTransform;
            Label(dialog, "Test payment title", new Rect(35, 214, 410, 48), "시험 결제", 28, gold).alignment = TextAnchor.MiddleCenter;
            Label(dialog, "No charge", new Rect(35, 265, 410, 38), "실제 요금은 청구되지 않아요.", 17, Color.white).alignment = TextAnchor.MiddleCenter;
            dialogText = Label(dialog, "Selected product", new Rect(40, 312, 400, 140), "", 18, Color.white);
            dialogText.alignment = TextAnchor.MiddleCenter;
            mode = Button(dialog, "purchase-mode", new Rect(65, 464, 350, 43), "");
            confirm = Button(dialog, "purchase-confirm", new Rect(65, 526, 350, 54), "시험 결제하기");
            Button(dialog, "purchase-cancel", new Rect(65, 597, 350, 45), "취소");
            dialog.gameObject.SetActive(false);
        }

        public void Refresh()
        {
            var service = game.Purchases;
            panel.gameObject.SetActive(Available);
            if (Available)
            {
                for (int i = 0; i < captions.Count; i++)
                {
                    var product = TestPurchases.Products[i];
                    captions[i].text = product.Title;
                    prices[i].text = service.Owns(product.Id) ? "구매 완료" : service.HasPending(product.Id) ? "결제 대기" : product.Price;
                }
                status.text = service.Status;
            }
            bool show = service.BlocksInput;
            dialog.gameObject.SetActive(show);
            if (!show) return;
            dialog.SetAsLastSibling();
            var selected = service.Selected;
            dialogText.text = selected != null ? selected.Title + "\n" + selected.Price + "\n\n" + selected.Description : "서버에 처리 결과를 저장하고 있어요.";
            mode.text = "시험 방식 · " + (service.testMode == PurchaseTestMode.Normal ? "정상" : service.testMode == PurchaseTestMode.AlwaysFail ? "실패" : "대기");
            controls["purchase-mode"].gameObject.SetActive(!service.Busy && selected != null);
            controls["purchase-confirm"].gameObject.SetActive(!service.Busy && selected != null);
            controls["purchase-cancel"].gameObject.SetActive(!service.Busy && selected != null);
        }

        public string ActionAt(Vector2 point)
        {
            var service = game.Purchases;
            if (service.BlocksInput)
            {
                foreach (var id in new[] { "purchase-confirm", "purchase-cancel", "purchase-mode" })
                    if (!service.Busy && controls[id].gameObject.activeInHierarchy && game.View.RootBounds(controls[id]).Contains(point)) return id;
                return "blocked";
            }
            if (!Available) return null;
            foreach (var product in TestPurchases.Products)
                if (game.View.RootBounds(controls["purchase-" + product.Id]).Contains(point)) return "purchase-" + product.Id;
            return null;
        }

        public void HandleAction(string action)
        {
            var service = game.Purchases;
            if (action == "purchase-confirm") service.Confirm();
            else if (action == "purchase-cancel") service.Cancel();
            else if (action == "purchase-mode") service.CycleMode();
            else if (Available && action != null && action.StartsWith("purchase-")) service.Open(action.Substring(9));
            Refresh();
        }

        Text Button(Transform parent, string id, Rect rect, string text)
        {
            var image = JournalUi.Surface(Node(parent, id, rect), id == "purchase-cancel" || id == "purchase-mode" ? JournalKind.PaperButton : JournalKind.Primary, Color.white);
            controls[id] = image.rectTransform;
            var label = Label(image.transform, id + " caption", new Rect(4, 0, rect.width - 8, rect.height), text, 18, dark);
            label.alignment = TextAnchor.MiddleCenter;
            return label;
        }
        static RectTransform Node(Transform parent, string name, Rect rect)
        {
            var node = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            node.SetParent(parent, false); node.anchorMin = node.anchorMax = node.pivot = new Vector2(0, 1);
            node.anchoredPosition = new Vector2(rect.x, -rect.y); node.sizeDelta = rect.size;
            return node;
        }
        static Image Box(Transform parent, string name, Rect rect, Color color)
        {
            return JournalUi.Surface(Node(parent, name, rect), name == "Test payment dialog" ? JournalKind.Book : JournalKind.Slot, Color.white);
        }
        Text Label(Transform parent, string name, Rect rect, string value, int size, Color color)
        {
            var label = Node(parent, name, rect).gameObject.AddComponent<Text>();
            label.font = size >= 17 ? JournalUi.Heading(game.font) : game.font; label.fontSize = size; label.fontStyle = label.font == game.font ? FontStyle.Bold : FontStyle.Normal; label.color = JournalUi.PaperText(color); label.text = value;
            label.raycastTarget = false; label.alignment = TextAnchor.MiddleLeft;
            return label;
        }
    }
}
