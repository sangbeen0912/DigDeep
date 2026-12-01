using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DigDeep.Editor
{
    public static class Line5Setup
    {
        [MenuItem("DigDeep/Apply line five and verify (no build)")]
        public static void ApplyAndVerify()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-digdeep-revision-test") < 0)
                throw new Exception("Isolated verification flag required.");
            AssetDatabase.Refresh();
            foreach (string name in new[] { "RubyOre", "SapphireOre", "UraniumOre" })
                RefiningContentSetup.Import(name, false, 0, 128);
            var settings = AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/DigDeep/GameSettings.asset");
            var lines = settings.spawnLines.Take(4).ToList();
            if (lines.Count != 4) throw new Exception("Expected four existing bands.");
            lines.Add(new SpawnLine { name = "5라인", firstRow = 66, lastRow = 90, ironPercent = 7,
                goldPercent = 5, diamondPercent = 1.5f, oilPercent = .5f, rubyPercent = 2, sapphirePercent = 2, uraniumPercent = .01f });
            settings.spawnLines = lines.ToArray();
            settings.oilHealth = 2; settings.rubyHealth = settings.sapphireHealth = 25; settings.uraniumHealth = 3;
            settings.rubySellPrice = settings.sapphireSellPrice = 75; settings.uraniumSellPrice = 100;
            settings.miningDelayMultiplier = 5;
            var recipes = settings.conversionRecipes.Where(r => r != null && r.mineral != Mineral.Uranium).ToList();
            recipes.Add(new ConversionRecipe { mineral = Mineral.Uranium, energyTenthsPerOre = 100 });
            settings.conversionRecipes = recipes.ToArray(); EditorUtility.SetDirty(settings);
            Sprite Load(string name) => AssetDatabase.LoadAllAssetsAtPath("Assets/DigDeep/Art/" + name + ".png").OfType<Sprite>().Single();
            void Assign(GameManager g) { g.rubyOre = Load("RubyOre"); g.sapphireOre = Load("SapphireOre"); g.uraniumOre = Load("UraniumOre"); }
            const string path = "Assets/DigDeep/Prefabs/DigDeepGame.prefab";
            var prefab = PrefabUtility.LoadPrefabContents(path);
            try { Assign(prefab.GetComponent<GameManager>()); PrefabUtility.SaveAsPrefabAsset(prefab, path); }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            EditorSceneManager.OpenScene(DigDeepSetup.ScenePath);
            var instance = UnityEngine.Object.FindFirstObjectByType<GameManager>(); Assign(instance);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
            EditorSceneManager.MarkSceneDirty(instance.gameObject.scene);
            EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
            Verify();
        }
        public static void Verify()
        {
            Line5FeatureChecks.Run();
            ComputerBlockChecks.Run(); MiningFeatureChecks.Rules(); EquipmentChecks.Run();
            RefiningFeatureChecks.Run(); AdFeatureChecks.Run();
            Debug.Log("DIGDEEP_LINE5_REGRESSIONS_PASSED_NO_BUILD");
        }
    }
}
