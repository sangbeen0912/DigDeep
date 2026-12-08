using System;
using UnityEngine;
using UnityEngine.UI;

namespace DigDeep
{
    public enum TitleLoginState { Preview, Ready, SigningIn, LoadingProgress, Error, Conflict }

    // Presentation stays separate from the authentication and cloud-save controller.
    public sealed class TitleScreen : MonoBehaviour
    {
        public const float IntroDuration = 1.2f;
        public Font font;
        public Sprite background;
        public RectTransform Root { get; private set; }
        public Button GuestButton { get; private set; }
        public TitleLoginState State { get; private set; } = TitleLoginState.Preview;
        public bool IntroComplete { get; private set; }
        public event Action GuestLoginRequested;

        RectTransform brand;
        CanvasGroup pictureFade, brandFade, controlsFade;
        JournalImage buttonSurface;
        Text buttonLabel, status;
        GameObject conflictPanel;
        float introStarted;
        Rect previousSafeArea;
        Vector2 previousScreen;
        readonly Vector2 brandPosition = new Vector2(240, -196);

        public void Awake()
        {
            if (Root != null) return;
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = new GameObject("Title canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            Root = JournalUi.Node(canvas.transform, "Portrait 480x854", new Rect(0, 0, 480, 854));
            Root.anchorMin = Root.anchorMax = Root.pivot = new Vector2(.5f, .5f);

            var picture = JournalUi.Node(Root, "Mine illustration", new Rect(0, 0, 480, 854));
            JournalUi.Picture(picture, Color.white, background);
            pictureFade = picture.gameObject.AddComponent<CanvasGroup>();

            brand = JournalUi.Node(Root, "Animated DIGDEEP logo", new Rect(24, 112, 432, 168));
            brand.pivot = new Vector2(.5f, .5f);
            brand.anchoredPosition = brandPosition;
            brandFade = brand.gameObject.AddComponent<CanvasGroup>();
            Label(brand, "Kicker", new Rect(0, 0, 432, 26), "DIG  /  UPGRADE  /  DISCOVER", 13, new Color32(167, 183, 164, 255));
            Label(brand, "Logo depth", new Rect(3, 37, 432, 105), "DIGDEEP", 82, new Color32(110, 65, 26, 255), true);
            Label(brand, "Logo shadow", new Rect(0, 33, 432, 105), "DIGDEEP", 82, JournalUi.Amber, true);
            Label(brand, "Game title", new Rect(0, 27, 432, 105), "DIGDEEP", 82, JournalUi.Light, true);
            Label(brand, "Tagline", new Rect(30, 137, 372, 29), "더 깊이, 더 단단하게", 20, JournalUi.Light, true);

            var controls = JournalUi.Node(Root, "Login controls", new Rect(42, 670, 396, 144));
            controlsFade = controls.gameObject.AddComponent<CanvasGroup>();
            buttonSurface = (JournalImage)JournalUi.Surface(JournalUi.Node(controls, "Guest login", new Rect(0, 0, 396, 64)), JournalKind.Primary, JournalUi.Amber);
            buttonSurface.raycastTarget = true;
            JournalUi.Icon(buttonSurface.transform, "pick", new Rect(22, 15, 32, 32), JournalUi.Ink);
            buttonLabel = Label(buttonSurface.transform, "Guest login caption", new Rect(62, 0, 316, 60), "게스트 로그인", 28, JournalUi.Ink, true);
            GuestButton = buttonSurface.gameObject.AddComponent<Button>();
            GuestButton.targetGraphic = buttonSurface;
            GuestButton.transition = Selectable.Transition.None;
            GuestButton.navigation = new Navigation { mode = Navigation.Mode.None };
            GuestButton.onClick.AddListener(RequestLogin);
            Label(controls, "Guest explanation", new Rect(0, 74, 396, 25), "회원가입 없이 시작하는 나만의 모험", 15, JournalUi.Light);
            status = Label(controls, "Connection status", new Rect(-10, 100, 416, 44), "", 14, JournalUi.Light);
            Label(Root, "Version", new Rect(24, 820, 432, 20), "DIGDEEP  /  v" + Application.version, 11, new Color32(132, 160, 150, 255));
            RestartIntro();
            SetLoginState(TitleLoginState.Preview);
            Layout(Screen.safeArea, new Vector2(Screen.width, Screen.height));
        }

        void OnEnable() { if (Root != null) RestartIntro(); }
        void Update() { if (!IntroComplete) SampleIntro(Time.unscaledTime - introStarted); }
        void LateUpdate()
        {
            var size = new Vector2(Screen.width, Screen.height);
            if (size != previousScreen || Screen.safeArea != previousSafeArea) Layout(Screen.safeArea, size);
        }

        public void Layout(Rect safeArea, Vector2 screen)
        {
            if (Root == null) return;
            previousSafeArea = safeArea; previousScreen = screen;
            Root.localScale = Vector3.one * Mathf.Min(safeArea.width / 480f, safeArea.height / 854f);
            Root.anchoredPosition = safeArea.center - screen * .5f;
        }

        public void RestartIntro() { introStarted = Time.unscaledTime; SampleIntro(0); }
        public void SampleIntro(float seconds)
        {
            float t = Mathf.Clamp01((seconds - .2f) / .68f);
            float scale = t < .6f ? Mathf.Lerp(.52f, 1.12f, Smooth(t / .6f))
                : t < .82f ? Mathf.Lerp(1.12f, .98f, Smooth((t - .6f) / .22f))
                : Mathf.Lerp(.98f, 1, Smooth((t - .82f) / .18f));
            pictureFade.alpha = Smooth(seconds / .16f);
            brandFade.alpha = Smooth((seconds - .2f) / .15f);
            brand.localScale = Vector3.one * scale;
            brand.anchoredPosition = brandPosition + Vector2.down * (1 - t) * 24;
            controlsFade.alpha = Smooth((seconds - .87f) / .33f);
            IntroComplete = seconds >= IntroDuration;
            RefreshButton();
        }
        static float Smooth(float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(t));

        public void SetLoginState(TitleLoginState state, string message = null)
        {
            State = state;
            buttonLabel.text = state == TitleLoginState.SigningIn ? "접속 중..." : state == TitleLoginState.LoadingProgress ? "불러오는 중..." : "게스트 로그인";
            status.text = message ?? (state == TitleLoginState.SigningIn ? "손님 계정에 접속하고 있어요."
                : state == TitleLoginState.LoadingProgress ? "성장 기록을 불러오고 있어요."
                : state == TitleLoginState.Error ? "연결하지 못했어요. 다시 시도해 주세요." : "");
            status.color = state == TitleLoginState.Error ? new Color32(255, 193, 159, 255) : JournalUi.Light;
            RefreshButton();
        }
        void RefreshButton()
        {
            if (GuestButton == null) return;
            bool ready = IntroComplete && (State == TitleLoginState.Ready || State == TitleLoginState.Error) && GuestLoginRequested != null;
            GuestButton.interactable = ready;
            controlsFade.interactable = controlsFade.blocksRaycasts = ready;
            buttonSurface.Disabled = State == TitleLoginState.SigningIn || State == TitleLoginState.LoadingProgress;
        }
        public void ShowConflict(ProgressData local, ProgressData server, Action<bool> choose)
        {
            SetLoginState(TitleLoginState.Conflict, "불러올 성장 기록을 선택해 주세요.");
            if (conflictPanel != null) Destroy(conflictPanel);
            var card = JournalUi.Node(Root, "Save conflict choice", new Rect(28, 304, 424, 322));
            conflictPanel = card.gameObject; JournalUi.Surface(card, JournalKind.Book, Color.white);
            Label(card, "Conflict title", new Rect(20, 18, 384, 38), "서로 다른 성장 기록이 있어요", 22, JournalUi.Ink, true);
            string summary = "서버  ·  " + (server?.money ?? 0).ToString("N0") + "원 / 최고 " + (server?.bestDepth ?? 0) + "M\n" + "이 기기  ·  " + (local?.money ?? 0).ToString("N0") + "원 / 최고 " + (local?.bestDepth ?? 0) + "M";
            Label(card, "Conflict summaries", new Rect(24, 67, 376, 66), summary, 16, JournalUi.Ink);
            Label(card, "Conflict hint", new Rect(24, 135, 376, 39), "재화는 합산되지 않아요.\n서버 기록 선택 시 이 기기 기록을 백업해요.", 13, JournalUi.MutedInk);
            Choice("서버 기록 불러오기", 186, false); Choice("이 기기 기록 사용", 251, true);
            void Choice(string caption, float y, bool useLocal)
            {
                var surface = JournalUi.Surface(JournalUi.Node(card, caption, new Rect(24, y, 376, 50)), useLocal ? JournalKind.PaperButton : JournalKind.Primary, JournalUi.Amber);
                surface.raycastTarget = true; Label(surface.transform, "Label", new Rect(8, 0, 360, 48), caption, 20, JournalUi.Ink, true);
                var button = surface.gameObject.AddComponent<Button>(); button.targetGraphic = surface; button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => { conflictPanel.SetActive(false); choose(useLocal); });
            }
        }
        public void RequestLogin()
        {
            if (!GuestButton.interactable) return;
            SetLoginState(TitleLoginState.SigningIn);
            GuestLoginRequested?.Invoke();
        }

        Text Label(Transform parent, string name, Rect rect, string text, int size, Color color, bool heading = false)
        {
            var label = JournalUi.Node(parent, name, rect).gameObject.AddComponent<Text>();
            label.font = heading ? JournalUi.Heading(font) : font;
            label.fontStyle = heading ? FontStyle.Normal : FontStyle.Bold;
            label.fontSize = size; label.color = color; label.text = text;
            label.alignment = TextAnchor.MiddleCenter; label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }
    }
}
