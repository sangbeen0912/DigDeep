using UnityEngine;
using UnityEngine.UI;

namespace DigDeep.Forge
{
    [DefaultExecutionOrder(10)]
    public sealed class ForgePortal : MonoBehaviour
    {
        public Sprite skin;
        const string ActionId = "open-forge";
        GameManager game;
        GameObject button;
        void Awake() => Attach();
        void OnEnable() => Attach();
        void Start() => Attach();
        public void Attach()
        {
            if (button != null) return;
            game = GetComponentInParent<GameManager>();
            if (game == null || game.View == null) return;
            var area = GameUILayout.ForgeEntrance;
            var rect = new GameObject("Forge entrance", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(game.View.UiRoot, false); rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0,1);
            rect.anchoredPosition = new Vector2(area.x,-area.y); rect.sizeDelta=area.size;
            JournalUi.Surface(rect, JournalKind.Button, Color.white); JournalUi.Icon(rect, "forge", new Rect(12, 12, 26, 26), JournalUi.Light);
            var text = new GameObject("Label",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            text.rectTransform.SetParent(rect,false);text.rectTransform.anchorMin=Vector2.zero;text.rectTransform.anchorMax=Vector2.one;
            text.rectTransform.offsetMin=new Vector2(43,0);text.rectTransform.offsetMax=new Vector2(-6,0);
            text.font=JournalUi.Heading(game.font);text.fontSize=18;text.fontStyle=FontStyle.Bold;text.text="대장간 이동";text.alignment=TextAnchor.MiddleCenter;text.color=JournalUi.Light;text.raycastTarget=false;
            button=rect.gameObject;game.View.RegisterOptionalButton(ActionId,rect,Available,Open);button.SetActive(Available());
        }
        bool Available() => isActiveAndEnabled && game != null && game.Session.State==SessionState.Ready && game.Modal==GameModal.None && (game.Ads==null || !game.Ads.IsShowing);
        void Open() { if (!Available()) return;game.StopMining();if(game.SaveBeforeSceneChange())ForgeNavigation.Go(ForgeNavigation.Forge); }
        void OnDisable()
        {
            if(game!=null && game.View!=null)game.View.UnregisterOptionalButton(ActionId);
            if(button!=null){button.SetActive(false);if(Application.isPlaying)Destroy(button);else DestroyImmediate(button);button=null;}
        }
    }
}
