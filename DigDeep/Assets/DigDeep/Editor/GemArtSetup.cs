using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DigDeep.Editor
{
    public static class GemArtSetup
    {
        [MenuItem("DigDeep/Refresh gem art and verify (no build)")]
        public static void ApplyAndVerify()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-digdeep-revision-test") < 0)
                throw new Exception("Isolated verification flag required.");
            AssetDatabase.Refresh();
            foreach (string name in new[] { "RubyOre", "SapphireOre" })
                RefiningContentSetup.Import(name, false, 0, 128);
            AssetDatabase.SaveAssets();
            Line5Setup.Verify();
            Debug.Log("DIGDEEP_PRIMAL_GEM_ART_VERIFIED");
        }
    }
}
