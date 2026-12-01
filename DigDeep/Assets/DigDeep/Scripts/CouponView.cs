using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace DigDeep
{
    // The shared pointer controller owns both focus and redeem actions.
    public sealed class CouponView : MonoBehaviour
    {
        GameManager game;
        RectTransform panel;
        InputField input;
        Text hint, useLabel;
        bool shownUsed;
        public InputField Input => input;
        public bool Available => game != null && game.Session.State == SessionState.Ready && game.Modal == GameModal.Shop && game.ShopTab == ShopPage.Coupon && (game.Ads == null || !game.Ads.IsShowing);
        public void Initialize(GameManager owner, RectTransform parent)
        {
            game = owner;
            var canvas = parent.GetComponentInParent<Canvas>();
            if (canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();
            if (EventSystem.current == null) { var events = new GameObject("Coupon event system", typeof(EventSystem), typeof(InputSystemUIInputModule)); events.transform.SetParent(transform, false); }
            panel = Node(parent, "Coupon entry", new Rect(55, 358, 370, 282));
            var background = panel.gameObject.AddComponent<Image>(); background.color = new Color32(19, 31, 39, 245); background.raycastTarget = false;
            var field = Node(panel, "Coupon input", new Rect(15, 70, 340, 56));
            var fieldImage = field.gameObject.AddComponent<Image>(); fieldImage.color = new Color32(36, 51, 60, 255);
            input = field.gameObject.AddComponent<InputField>(); input.targetGraphic = fieldImage;
            input.textComponent = Label(field, "Coupon value", new Rect(12, 0, 316, 56), "", 18, Color.white);
            var placeholder = Label(field, "Coupon placeholder", new Rect(12, 0, 316, 56), "쿠폰 코드 입력", 16, new Color32(175, 191, 200, 255));
            input.placeholder = placeholder; input.characterLimit = 32; input.lineType = InputField.LineType.SingleLine;
            input.contentType = InputField.ContentType.Alphanumeric; input.keyboardType = TouchScreenKeyboardType.ASCIICapable;
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            var use = Node(panel, "Redeem coupon", new Rect(15, 148, 340, 55));
            var useImage = use.gameObject.AddComponent<Image>(); useImage.color = new Color32(239, 189, 88, 255); useImage.raycastTarget = false;
            useLabel = Label(use, "Redeem label", new Rect(0, 0, 340, 55), "사용", 18, new Color32(19, 27, 34, 255));
            hint = Label(panel, "Coupon status", new Rect(10, 16, 350, 30), "쿠폰 · 저장당 1회", 13, new Color32(201, 217, 224, 255));
            game.View.RegisterOptionalButton("coupon-input", field, () => Available, () => { input.Select(); input.ActivateInputField(); });
            game.View.RegisterOptionalButton("coupon-redeem", use, () => Available, Submit);
            Refresh();
        }
        public void Refresh() => RefreshState();
        void RefreshState()
        {
            if (panel == null) return;
            panel.gameObject.SetActive(Available);
            bool used = game.Session.MoredigRedeemed;
            if (shownUsed == used && hint.text.Length > 0) return;
            shownUsed = used; hint.text = used ? "쿠폰 · 사용 완료" : "쿠폰 · 저장당 1회";
            useLabel.text = used ? "사용 완료" : "사용";
        }
        public void Submit()
        {
            if (!Available) return;
            input.DeactivateInputField();
            var result = game.RedeemCoupon(input.text);
            string message = result == CouponResult.Success ? "쿠폰 재화를 받았어요!" : result == CouponResult.AlreadyUsed ? "이미 사용한 쿠폰이에요." :
                result == CouponResult.Invalid ? "쿠폰 코드를 확인해 주세요." : result == CouponResult.Capacity ? "재화 보유 한도를 확인해 주세요." :
                result == CouponResult.SaveFailed ? "저장하지 못했어요. 다시 시도해 주세요." : "상점의 쿠폰 탭에서 사용할 수 있어요.";
            if (result == CouponResult.Success) input.text = "";
            game.View.ShowNotice(message, result != CouponResult.Success); Refresh();
        }
        void OnDestroy()
        {
            if (game?.View == null) return;
            game.View.UnregisterOptionalButton("coupon-input"); game.View.UnregisterOptionalButton("coupon-redeem");
        }
        static RectTransform Node(Transform parent, string name, Rect area)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(area.x, -area.y); r.sizeDelta = area.size; return r;
        }
        Text Label(Transform parent, string name, Rect area, string value, int size, Color color)
        {
            var t = Node(parent, name, area).gameObject.AddComponent<Text>(); t.font = game.font; t.fontSize = size; t.text = value;
            t.color = color; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false; return t;
        }
    }
}
