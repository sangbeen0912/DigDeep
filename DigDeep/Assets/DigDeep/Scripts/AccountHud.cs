using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DigDeep
{
    public sealed class AccountHud : MonoBehaviour
    {
        GameManager game;
        Text state;
        GameObject logout;
        bool closing;
        string shown;
        public void Initialize(GameManager owner)
        {
            game = owner; if (FirebaseSession.Instance == null || !FirebaseSession.Instance.SignedIn) { enabled = false; return; }
            var mark = game.View.UiRoot.Find("Journal mark")?.GetComponent<Text>();
            if (mark != null) mark.text = FirebaseSession.Instance.GuestName;
            var instructions = game.View.UiRoot.Find("Instructions"); if (instructions != null) instructions.gameObject.SetActive(false);
            var button = JournalUi.Node(game.View.UiRoot, "Guest logout", new Rect(14, 814, 90, 34));
            JournalUi.Surface(button, JournalKind.Button, Color.white); Text(button, new Rect(0, 0, 90, 32), "로그아웃", 12, JournalUi.Light);
            logout = button.gameObject; game.View.RegisterOptionalButton("guest-logout", button, Available, () => StartCoroutine(Logout()));
            state = Text(game.View.UiRoot, new Rect(112, 813, 230, 36), "", 11, JournalUi.Light);
        }
        bool Available() => !closing && game.Session.State == SessionState.Ready && game.Modal == GameModal.None && (game.Ads == null || !game.Ads.IsShowing) && !game.Purchases.BlocksInput;
        void LateUpdate()
        {
            if (game == null || state == null) return;
            logout.SetActive(Available());
            string value = closing ? "기록 저장 후 나가는 중" : CloudProgress.Instance?.Status ?? "서버 연결 대기";
            if (value != shown) { shown = value; state.text = value; state.color = CloudProgress.Instance?.HasConflict == true ? new Color32(255, 190, 153, 255) : JournalUi.Light; }
        }
        IEnumerator Logout()
        {
            if (!Available()) yield break;
            game.StopMining(); if (!game.SaveBeforeSceneChange()) { game.View.ShowNotice("기록을 저장하지 못했어요. 저장 공간을 확인해 주세요."); yield break; } closing = true; game.Controls.enabled = false;
            var cloud = CloudProgress.Instance;
            if (cloud != null) { yield return cloud.Flush(); cloud.Disconnect(); }
            SceneManager.LoadScene("Title");
        }
        Text Text(Transform parent, Rect rect, string value, int size, Color color)
        {
            var text = JournalUi.Node(parent, "Account status", rect).gameObject.AddComponent<Text>();
            text.font = JournalUi.Heading(game.font); text.fontSize = size; text.text = value; text.color = color;
            text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false; return text;
        }
    }
}
