using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DigDeep
{
    [RequireComponent(typeof(TitleScreen))]
    public sealed class TitleLoginController : MonoBehaviour
    {
        public GameSettings settings;
        TitleScreen screen;
        bool running;
        void Start()
        {
            screen = GetComponent<TitleScreen>(); screen.GuestLoginRequested += Begin;
            screen.SetLoginState(TitleLoginState.Ready);
        }
        void OnDestroy() { if (screen != null) screen.GuestLoginRequested -= Begin; }
        void Begin() { if (!running) StartCoroutine(Login()); }
        IEnumerator Login()
        {
            running = true;
            var session = FirebaseSession.Ensure();
            yield return session.Login();
            if (!session.SignedIn || !string.IsNullOrEmpty(session.Error))
            { screen.SetLoginState(TitleLoginState.Error, session.Error); running = false; yield break; }
            screen.SetLoginState(TitleLoginState.LoadingProgress);
            var cloud = CloudProgress.Instance;
            yield return cloud.Load(settings);
            while (cloud.HasConflict)
            {
                bool? local = null;
                screen.ShowConflict(cloud.LocalChoice, cloud.RemoteChoice, value => local = value);
                while (!local.HasValue) yield return null;
                screen.SetLoginState(TitleLoginState.LoadingProgress);
                yield return cloud.Resolve(local.Value);
            }
            if (!cloud.Ready) { screen.SetLoginState(TitleLoginState.Error, cloud.Error); running = false; yield break; }
            DummyAnalytics.Init(session.UserId, session.IdToken);
            SceneManager.LoadScene(Forge.ForgeNavigation.Mining);
        }
    }
}
