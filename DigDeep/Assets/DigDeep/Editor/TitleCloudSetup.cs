using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace DigDeep.Editor
{
    public static class TitleCloudSetup
    {
        public static void ApplyAndRegress()
        {
            if(FirebaseSession.LocalSuffix!=".Verification")throw new Exception("Isolated verification flag required.");
            TitleScreenSetup.ApplyAndVerify();
            var title=TitleScreenSetup.ScenePath;
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(title,true)}.Concat(EditorBuildSettings.scenes.Where(s=>s.path!=title)).ToArray();
            AssetDatabase.SaveAssets();
            JournalUiChecks.RunAll();
            Debug.Log("DIGDEEP_TITLE_CLOUD_SETUP_AND_REGRESSION_PASSED");
        }
    }
}
