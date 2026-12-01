using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using DigDeep.Forge;

namespace DigDeep.Editor
{
    public static class ForgeFrameworkSetup
    {
        [MenuItem("DigDeep/Apply forge framework (no build)")]
        public static void ApplyAndVerify()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-digdeep-revision-test")<0)throw new Exception("Isolated verification flag required.");
            AssetDatabase.Refresh();
            const string path="Assets/DigDeep/Forge/ForgeSettings.asset";
            var settings=AssetDatabase.LoadAssetAtPath<ForgeSettings>(path);
            if(settings==null){settings=ScriptableObject.CreateInstance<ForgeSettings>();AssetDatabase.CreateAsset(settings,path);}
            var mining=AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");
            var font=AssetDatabase.LoadAssetAtPath<Font>("Assets/DigDeep/Fonts/NotoSansKR.ttf");
            Sprite Icon(string name)=>AssetDatabase.LoadAllAssetsAtPath("Assets/DigDeep/Art/"+name+".png").OfType<Sprite>().Single();
            const string prefabPath="Assets/DigDeep/Prefabs/DigDeepGame.prefab";
            var prefab=PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Transform target=prefab.transform.Find("ForgeAccess");
                if(target==null){target=new GameObject("ForgeAccess").transform;target.SetParent(prefab.transform,false);}
                target.name="ForgeAccess";if(target.GetComponent<ForgePortal>()==null)target.gameObject.AddComponent<ForgePortal>();
                target.GetComponent<ForgePortal>().skin=prefab.GetComponent<GameManager>().upgradeSkin;
                PrefabUtility.SaveAsPrefabAsset(prefab,prefabPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(prefab);}
            foreach(var kind in new[]{ForgePage.Forge,ForgePage.Map,ForgePage.Battle,ForgePage.Codex})
            {
                string name=kind==ForgePage.Forge?ForgeNavigation.Forge:kind==ForgePage.Map?ForgeNavigation.Map:kind==ForgePage.Battle?ForgeNavigation.Battle:ForgeNavigation.Codex;
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var camera=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener));camera.tag="MainCamera";camera.transform.position=new Vector3(0,0,-10);
                var lens=camera.GetComponent<Camera>();lens.orthographic=true;lens.clearFlags=CameraClearFlags.SolidColor;lens.backgroundColor=new Color32(12,21,28,255);camera.AddComponent<UniversalAdditionalCameraData>();
                var screen=new GameObject("Forge content").AddComponent<ForgeScreen>();screen.page=kind;screen.settings=settings;screen.miningSettings=mining;screen.font=font;screen.moneyIcon=Icon("MoneyIcon");screen.energyIcon=Icon("EnergyIcon");ForgeVisualSetup.Assign(screen);
                EditorSceneManager.SaveScene(scene,ForgeNavigation.ScenePath(name));
            }
            var paths=new[]{DigDeepSetup.ScenePath}.Concat(ForgeNavigation.AdventureScenes.Select(ForgeNavigation.ScenePath)).ToArray();
            var other=EditorBuildSettings.scenes.Where(s=>!paths.Contains(s.path));
            EditorBuildSettings.scenes=paths.Select(p=>new EditorBuildSettingsScene(p,true)).Concat(other).ToArray();
            AssetDatabase.SaveAssets();EditorSceneManager.OpenScene(DigDeepSetup.ScenePath);
            ForgeFrameworkChecks.Run();MiningFeatureChecks.Rules();EquipmentChecks.Run();ComputerBlockChecks.Run();AdFeatureChecks.Run();
            EditorSceneManager.OpenScene(DigDeepSetup.ScenePath);
            Debug.Log("DIGDEEP_FORGE_FRAMEWORK_APPLIED_NO_BUILD");
        }
    }
}
