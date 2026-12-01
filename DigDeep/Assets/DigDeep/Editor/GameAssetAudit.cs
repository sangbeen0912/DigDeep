using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using DigDeep.Forge;

namespace DigDeep.Editor
{
    public static class GameAssetAudit
    {
        public static void VerifyCleanup()
        {
            // Pixel inspection is confined to editor import tools; runtime sprites need no CPU copy.
            var atlas=(TextureImporter)AssetImporter.GetAtPath("Assets/DigDeep/Art/MiningAtlas.png");
            if(atlas.isReadable){atlas.isReadable=false;atlas.SaveAndReimport();}
            RuleChecks.Run();
            EquipmentChecks.Run();
            UiRecordFeatureChecks.Run();
            ForgeFrameworkChecks.Run();
            Run();
            Debug.Log("DIGDEEP_CLEANUP_VERIFIED_NO_BUILD");
        }
        [Serializable] public sealed class TextureInfo { public string path;public long sourceBytes;public bool referenced,isReadable,mipmaps;public int maximumSize; }
        [Serializable] public sealed class Report { public int startupObjects,startupTexts,startupImages;public TextureInfo[] textures; }
        [MenuItem("DigDeep/Audit active textures and forge UI (no build)")]
        public static void Run()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-digdeep-revision-test")<0)throw new Exception("Isolated verification flag required.");
            var paths=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            var dependencies=new HashSet<string>(AssetDatabase.GetDependencies(paths,true));
            var textures=AssetDatabase.FindAssets("t:Texture2D",new[]{"Assets/DigDeep/Art"}).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p=>p).Select(p=>
            {
                var importer=(TextureImporter)AssetImporter.GetAtPath(p);
                return new TextureInfo {path=p,sourceBytes=new FileInfo(p).Length,referenced=dependencies.Contains(p),maximumSize=importer.maxTextureSize,isReadable=importer.isReadable,mipmaps=importer.mipmapEnabled};
            }).ToArray();
            EditorSceneManager.OpenScene(ForgeNavigation.ScenePath(ForgeNavigation.Forge));var screen=UnityEngine.Object.FindFirstObjectByType<ForgeScreen>();screen.Awake();screen.LateUpdate();
            var report=new Report{startupObjects=screen.Root.GetComponentsInChildren<Transform>(true).Length,startupTexts=screen.Root.GetComponentsInChildren<Text>(true).Length,startupImages=screen.Root.GetComponentsInChildren<Image>(true).Length,textures=textures};
            string label=Environment.GetCommandLineArgs().Contains("-audit-before")?"before":"after";
            Directory.CreateDirectory("Logs/Cleanup-2026-12-01");File.WriteAllText("Logs/Cleanup-2026-12-01/"+label+".json",JsonUtility.ToJson(report,true));
            Debug.Log("DIGDEEP_ASSET_AUDIT "+label+" UI="+report.startupObjects+" Text="+report.startupTexts+" Images="+report.startupImages+" ReferencedTextures="+textures.Count(t=>t.referenced)+"/"+textures.Length);
            EditorSceneManager.OpenScene(DigDeepSetup.ScenePath);
        }
    }
}
