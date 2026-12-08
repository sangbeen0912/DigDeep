using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace DigDeep.Editor
{
    public static class TitleScreenSetup
    {
        public const string ScenePath = "Assets/DigDeep/Scenes/Title.unity";
        const string ArtPath = "Assets/DigDeep/Art/TitleBackground.png";
        static int checks;
        static void Require(bool value, string message) { checks++; if (!value) throw new Exception("Title UI: " + message); }

        [MenuItem("DigDeep/Preview title UI (no login or build)")]
        public static void ApplyAndVerify()
        {
            AssetDatabase.Refresh();
            var importer = (TextureImporter)AssetImporter.GetAtPath(ArtPath);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.maxTextureSize = 1024; importer.isReadable = false; importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point; importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaSource = TextureImporterAlphaSource.None; importer.SaveAndReimport();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera"; camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color32(3, 33, 37, 255);
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            new GameObject("Title UI input", typeof(EventSystem), typeof(InputSystemUIInputModule)).GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            var screen = new GameObject("Title presentation").AddComponent<TitleScreen>();
            screen.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/DigDeep/Fonts/NotoSansKR.ttf");
            screen.background = AssetDatabase.LoadAllAssetsAtPath(ArtPath).OfType<Sprite>().Single();
            var login = screen.gameObject.AddComponent<TitleLoginController>(); login.settings = AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            // Keep the existing five-scene live entry intact until authentication is connected.
            Verify();
            EditorSceneManager.OpenScene(ScenePath);
            Debug.Log("DIGDEEP_TITLE_UI_APPLIED_NO_LOGIN_NO_BUILD");
        }

        public static void Verify()
        {
            checks = 0;
            var buildScenes = string.Join("|", EditorBuildSettings.scenes.Select(s => s.path + ":" + s.enabled));
            EditorSceneManager.OpenScene(ScenePath);
            var screen = UnityEngine.Object.FindFirstObjectByType<TitleScreen>(); screen.Awake();
            Require(screen.background != null && screen.font != null, "background and body font assigned");
            Require(!screen.GuestButton.interactable && screen.State == TitleLoginState.Preview, "preview does not start authentication");
            Require(screen.GetComponentsInChildren<AdStats>(true).Length == 0 && screen.GetComponentsInChildren<TestPurchases>(true).Length == 0, "title has no network or purchase component");
            screen.SampleIntro(.12f); Capture(screen, "01-background", 480, 854);
            Require(screen.Root.Find("Animated DIGDEEP logo").GetComponent<CanvasGroup>().alpha == 0, "background is revealed before the logo");
            screen.SampleIntro(.608f); Capture(screen, "02-logo-pop", 480, 854);
            Require(screen.Root.Find("Animated DIGDEEP logo").localScale.x > 1.1f && !screen.GuestButton.interactable, "logo overshoots and input waits");
            screen.SampleIntro(TitleScreen.IntroDuration); Capture(screen, "03-title-ready", 480, 854);
            Require(screen.IntroComplete && Mathf.Approximately(screen.Root.Find("Animated DIGDEEP logo").localScale.x, 1), "logo settles exactly once at normal scale");
            TextFits(screen);
            int requests = 0; screen.GuestLoginRequested += () => requests++;
            screen.SetLoginState(TitleLoginState.Ready); screen.RequestLogin(); screen.RequestLogin();
            Require(requests == 1 && screen.State == TitleLoginState.SigningIn, "presentation event prevents repeat clicks");
            Capture(screen, "04-signing-in-preview", 480, 854); TextFits(screen);
            screen.SetLoginState(TitleLoginState.LoadingProgress); Capture(screen, "05-loading-growth-preview", 480, 854); TextFits(screen);
            screen.SetLoginState(TitleLoginState.Error); Capture(screen, "06-error-preview", 480, 854); TextFits(screen);
            Require(screen.GuestButton.interactable, "error permits a future retry");
            screen.SetLoginState(TitleLoginState.Preview);
            foreach (var size in new[] { new Vector2Int(390, 844), new Vector2Int(360, 800), new Vector2Int(1366, 900), new Vector2Int(844, 390) })
                Capture(screen, "layout-" + size.x + "x" + size.y, size.x, size.y);
            screen.Layout(new Rect(0, 34, 390, 776), new Vector2(390, 844));
            Require(screen.Root.localScale.x * 854 <= 776.01f && Mathf.Approximately(screen.Root.anchoredPosition.y, 0), "safe-area layout respects inset");
            Require(string.Join("|", EditorBuildSettings.scenes.Select(s => s.path + ":" + s.enabled)) == buildScenes, "live build entry unchanged");
            for (int i = 0; i <= 40; i++) { screen.SampleIntro(i * .05f); Capture(screen, "Animation/frame-" + i.ToString("D3"), 480, 854); }
            Directory.CreateDirectory("Logs/TitleUI"); File.WriteAllText("Logs/TitleUI/checks.txt", "PASS " + checks + " title UI checks. Presentation only; no authentication, save writes, player build or deployment.\n");
            Debug.Log("DIGDEEP_TITLE_UI_CHECKS_PASSED " + checks);
        }

        static void TextFits(TitleScreen screen)
        {
            Canvas.ForceUpdateCanvases();
            Require(screen.Root.GetComponentsInChildren<Text>().All(t => string.IsNullOrEmpty(t.text) || t.preferredHeight <= t.rectTransform.rect.height + 2), "all current text fits");
        }

        static void Capture(TitleScreen screen, string name, int width, int height)
        {
            var canvas = screen.GetComponentInChildren<Canvas>(); var camera = Camera.main;
            var scale = screen.Root.localScale; var position = screen.Root.anchoredPosition;
            var target = new RenderTexture(width, height, 24); target.Create();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            camera.targetTexture = target; screen.Layout(new Rect(0, 0, width, height), new Vector2(width, height)); Canvas.ForceUpdateCanvases();
            var old = RenderTexture.active;
            Texture2D image = null;
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target; image = new Texture2D(width, height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                string path = "Logs/TitleUI/" + name + ".png"; Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = old; camera.targetTexture = null; canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                screen.Root.localScale = scale; screen.Root.anchoredPosition = position;
                if (image != null) UnityEngine.Object.DestroyImmediate(image); target.Release(); UnityEngine.Object.DestroyImmediate(target);
            }
        }
    }
}
