using UnityEditor;
namespace DigDeep.Editor
{
    public static class UiRecordSetup
    {
        [MenuItem("DigDeep/Apply buttons, records and validate (no build)")]
        public static void ApplyAndVerify(){JournalUiSetup.ApplyAndVerify();}
    }
}
