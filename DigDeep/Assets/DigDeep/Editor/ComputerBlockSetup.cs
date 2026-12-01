using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DigDeep.Editor
{
    public static class ComputerBlockSetup
    {
        [MenuItem("DigDeep/Apply computer block and verify (no build)")]
        public static void ApplyAndVerify()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-digdeep-revision-test") < 0)
                throw new Exception("Isolated verification flag required.");
            AssetDatabase.Refresh();
            RefiningContentSetup.Import("ComputerBlock", false, 0, 128);
            var sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/DigDeep/Art/ComputerBlock.png").OfType<Sprite>().Single();
            var settings = AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");
            settings.computerPercent = .5f; settings.miningDelayMultiplier = 5;
            EditorUtility.SetDirty(settings);
            const string prefabPath = "Assets/DigDeep/Prefabs/DigDeepGame.prefab";
            var prefab = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                prefab.GetComponent<GameManager>().computerBlock = sprite;
                PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            EditorSceneManager.OpenScene(DigDeepSetup.ScenePath);
            var game = UnityEngine.Object.FindFirstObjectByType<GameManager>();
            game.computerBlock = sprite;
            PrefabUtility.RecordPrefabInstancePropertyModifications(game);
            EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
            EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
            ComputerBlockChecks.RunAll();
            Debug.Log("DIGDEEP_COMPUTER_APPLIED_NO_BUILD");
        }
    }
}
