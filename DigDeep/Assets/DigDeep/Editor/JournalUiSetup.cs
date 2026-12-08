using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using DigDeep.Forge;
namespace DigDeep.Editor
{
    public static class JournalUiSetup
    {
        [MenuItem("DigDeep/Apply journal UI (no build)")]
        public static void Apply()
        {
            AssetDatabase.Refresh();
            void Clear(GameObject root)
            {
                foreach(var game in root.GetComponentsInChildren<GameManager>(true))
                {game.shopSkin=game.inventorySkin=game.upgradeSkin=game.digSkin=null;EditorUtility.SetDirty(game);}
                foreach(var portal in root.GetComponentsInChildren<ForgePortal>(true)){portal.skin=null;EditorUtility.SetDirty(portal);}
                foreach(var screen in root.GetComponentsInChildren<ForgeScreen>(true))
                {screen.frameSkin=screen.primarySkin=screen.shopSkin=screen.inventorySkin=null;EditorUtility.SetDirty(screen);}
            }
            const string prefabPath="Assets/DigDeep/Prefabs/DigDeepGame.prefab";
            var prefab=PrefabUtility.LoadPrefabContents(prefabPath);
            try{Clear(prefab);PrefabUtility.SaveAsPrefabAsset(prefab,prefabPath);}finally{PrefabUtility.UnloadPrefabContents(prefab);}
            foreach(var path in EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path))
            {
                var scene=EditorSceneManager.OpenScene(path);foreach(var root in scene.GetRootGameObjects())Clear(root);
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            }
            // Only the three replaced UI atlases are retired. World art, items, icons and scrolls stay.
            foreach(var name in new[]{"MenuButtons","DigButton","ForgeFrame"})
            {
                string path="Assets/DigDeep/Art/"+name+".png";
                if(AssetDatabase.LoadAssetAtPath<Texture2D>(path)==null)continue;
                var dependencies=EditorBuildSettings.scenes.Where(s=>s.enabled).SelectMany(s=>AssetDatabase.GetDependencies(s.path,true));
                if(dependencies.Contains(path))throw new Exception("Retired UI texture still referenced: "+path);
                AssetDatabase.DeleteAsset(path);
            }
            AssetDatabase.SaveAssets();EditorSceneManager.OpenScene(DigDeepSetup.ScenePath);
            Debug.Log("DIGDEEP_JOURNAL_UI_APPLIED_NO_BUILD");
        }
        public static void ApplyAndVerify(){Apply();JournalUiChecks.Run();}
    }
}
