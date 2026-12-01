using System;
namespace DigDeep
{
    public sealed class OreEntry
    {
        public readonly Mineral Kind;
        public readonly string Name, Id, Action;
        public readonly bool UpgradeMaterial, UsesStandardSellPrice, MiningDelay;
        public OreEntry(Mineral kind, string name, bool material = false, bool standardSellPrice = true, bool miningDelay = false)
        { Kind = kind; Name = name; Id = kind.ToString(); Action = "sale-" + Id.ToLowerInvariant(); UpgradeMaterial = material; UsesStandardSellPrice = standardSellPrice; MiningDelay = miningDelay; }
    }
    // Sales rows come from this catalog, rather than a separate button per mineral.
    public static class OreCatalog
    {
        public static readonly OreEntry[] All = { new OreEntry(Mineral.Coal, "석탄", true), new OreEntry(Mineral.Iron, "철광석", true), new OreEntry(Mineral.Gold, "금광석", true, false), new OreEntry(Mineral.Diamond, "다이아몬드", true), new OreEntry(Mineral.Oil, "석유", false, false, true), new OreEntry(Mineral.Ruby, "루비", false, false), new OreEntry(Mineral.Sapphire, "사파이어", false, false), new OreEntry(Mineral.Uranium, "우라늄", false, false, true) };
        public static bool HasMiningDelay(Mineral kind) => kind == Mineral.Computer || (Find(kind)?.MiningDelay ?? false);
        public static OreEntry Find(Mineral kind) => Array.Find(All, e => e.Kind == kind);
        public static OreEntry FromId(string id) => Array.Find(All, e => e.Id == id);
        public static OreEntry FromAction(string action) => Array.Find(All, e => e.Action == action);
    }
}
