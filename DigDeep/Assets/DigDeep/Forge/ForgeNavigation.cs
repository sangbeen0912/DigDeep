using UnityEngine;
using UnityEngine.SceneManagement;

namespace DigDeep.Forge
{
    public static class ForgeNavigation
    {
        public const string Mining = "DigDeep", Forge = "Forge", Map = "HuntMap", Battle = "HuntBattle", Codex = "MonsterCodex";
        public static readonly string[] AdventureScenes = { Forge, Map, Battle, Codex };
        public static string ScenePath(string scene) => "Assets/DigDeep/Scenes/" + scene + ".unity";
#if UNITY_EDITOR
        public static string LastRequestedScene { get; private set; }
#endif
        public static void Go(string scene)
        {
#if UNITY_EDITOR
            LastRequestedScene = scene;
            if (!Application.isPlaying) return;
#endif
            SceneManager.LoadScene(scene, LoadSceneMode.Single);
        }
    }
}
