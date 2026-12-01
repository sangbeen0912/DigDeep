using System;
using UnityEngine;
using UnityEngine.Serialization;
namespace DigDeep
{
    [Serializable]
    public sealed class SpawnLine
    {
        public string name;
        [Min(1)] public int firstRow, lastRow;
        [Range(0, 100)] public float coalPercent, ironPercent, goldPercent, diamondPercent, oilPercent, rubyPercent, sapphirePercent, uraniumPercent;
        public int RowCount => Math.Max(0, lastRow - firstRow + 1);
        public bool guaranteeOne = true;
    }
    [Serializable]
    public sealed class ConversionRecipe
    {
        public Mineral mineral;
        [Min(1)] public int energyTenthsPerOre = 1;
    }
    [CreateAssetMenu(menuName = "DigDeep/Game Settings")]
    public sealed class GameSettings : ScriptableObject
    {
        [Header("Blocks and ore")]
        [Min(1)] public int blockHealth = 1;
        [Min(0)] public int blockReward = 1;
        [Min(1)] public int coalHealth = 5, ironOreHealth = 15, goldOreHealth = 15, diamondOreHealth = 30, oilHealth = 2, rubyHealth = 25, sapphireHealth = 25, uraniumHealth = 3;
        [Min(0)] public int goldSellPrice = 40, oilSellPrice = 60, rubySellPrice = 75, sapphireSellPrice = 75, uraniumSellPrice = 100;
        public SpawnLine[] spawnLines = {
            new SpawnLine { name = "1라인", firstRow = 2, lastRow = 10, coalPercent = 5 },
            new SpawnLine { name = "2라인", firstRow = 11, lastRow = 25, coalPercent = 5, ironPercent = 5 },
            new SpawnLine { name = "3라인", firstRow = 26, lastRow = 45, coalPercent = 1, ironPercent = 7, goldPercent = .8f },
            new SpawnLine { name = "4라인", firstRow = 46, lastRow = 65, coalPercent = 1, ironPercent = 10, goldPercent = 2, diamondPercent = .5f, oilPercent = .1f },
            new SpawnLine { name = "5라인", firstRow = 66, lastRow = 90, ironPercent = 7, goldPercent = 5, diamondPercent = 1.5f, oilPercent = .5f, rubyPercent = 2, sapphirePercent = 2, uraniumPercent = .01f }
        };
        [Header("Buried computer block")]
        [Range(0, 100)] public float computerPercent = .5f;
        [FormerlySerializedAs("computerMiningTimeMultiplier"), Min(1)] public float miningDelayMultiplier = 5;
        public const int ComputerHealth = 1;
        [Header("Pickaxes")]
        [Min(1)] public float woodPower = 1, stonePower = 1, ironPower = 2, alloyPower = 2.5f, diamondPower = 3, superalloyPower = 5;
        [Min(1)] public int woodDurability = 20, stoneDurability = 30, ironDurability = 50, alloyDurability = 80, diamondDurability = 110, superalloyDurability = 150;
        public int[] purchasePrices = { 100, 1000, 10000 };
        [Min(0)] public int stoneUpgradeCost = 50, ironUpgradeCost = 200;
        [Min(0)] public int ironUpgradeOre = 7;
        [Min(0)] public int stoneUpgradeCoal = 3, ironUpgradeCoal = 14;
        [Min(0)] public int alloyUpgradeCost = 500, alloyUpgradeCoal = 30, alloyUpgradeIron = 10, alloyUpgradeGold = 5;
        [Min(0)] public int diamondUpgradeCost = 1000, diamondUpgradeOre = 20, diamondUpgradeEnergyTenths = 50;
        [Min(0)] public int superalloyUpgradeCost = 2000, superalloyUpgradeIron = 50, superalloyUpgradeDiamond = 10, superalloyUpgradeEnergyTenths = 100;
        [Header("Equipment branches")]
        [Min(0)] public int equipmentCost = 5000, equipmentEnergyTenths = 1000;
        public int drillDurability = 60, tungstenDurability = 250, crusherDurability = 20, dynamiteDurability = 5;
        public float drillPower = 3, tungstenPower = 7, crusherPower = 20, dynamitePower = 500;
        public float drillSpeed = 3, tungstenSpeed = 1.5f, crusherSpeed = .33f;
        [Min(0)] public int crusherExtraDrops = 1;
        [Header("Mineral to energy conversion (integer tenths)")]
        public ConversionRecipe[] conversionRecipes = { new ConversionRecipe { mineral = Mineral.Coal, energyTenthsPerOre = 1 }, new ConversionRecipe { mineral = Mineral.Oil, energyTenthsPerOre = 10 }, new ConversionRecipe { mineral = Mineral.Uranium, energyTenthsPerOre = 100 } };
        [Header("Controls")]
        [Min(.1f)] public float holdDelay = .28f, strikeInterval = .34f;
        [Min(.1f)] public float ironSpeed = 1.1f, alloySpeed = 1.2f, diamondSpeed = 1.3f, superalloySpeed = 1.5f;
        [Min(1)] public float dragThreshold = 10f;
        public const int Columns = 5, ClimbLimit = 5, VerticalClimbLimit = 2, MaximumPicks = 4;
        public const string MoneyKey = "DigDeep.Money.v1";
        public int OreHealth(Mineral kind) => kind == Mineral.Computer ? ComputerHealth : kind == Mineral.Coal ? Math.Max(1, coalHealth) : kind == Mineral.Iron ? Math.Max(1, ironOreHealth) : kind == Mineral.Gold ? Math.Max(1, goldOreHealth) : kind == Mineral.Diamond ? Math.Max(1, diamondOreHealth) : kind == Mineral.Oil ? Math.Max(1, oilHealth) : kind == Mineral.Ruby ? Math.Max(1, rubyHealth) : kind == Mineral.Sapphire ? Math.Max(1, sapphireHealth) : kind == Mineral.Uranium ? Math.Max(1, uraniumHealth) : Math.Max(1, blockHealth);
        public int SellPrice(Mineral kind) => kind == Mineral.Stone || kind == Mineral.Computer ? 0 : kind == Mineral.Gold ? Math.Max(0, goldSellPrice) : kind == Mineral.Oil ? Math.Max(0, oilSellPrice) : kind == Mineral.Ruby ? Math.Max(0, rubySellPrice) : kind == Mineral.Sapphire ? Math.Max(0, sapphireSellPrice) : kind == Mineral.Uranium ? Math.Max(0, uraniumSellPrice) : (int)((long)OreHealth(kind) * 125 / 100);
        public SpawnLine LineAtRow(int row) => spawnLines == null ? null : Array.Find(spawnLines, l => l != null && row >= l.firstRow && row <= l.lastRow);
        public static float SpawnPercent(SpawnLine line, Mineral kind) => line == null ? 0 : kind == Mineral.Coal ? line.coalPercent : kind == Mineral.Iron ? line.ironPercent : kind == Mineral.Gold ? line.goldPercent : kind == Mineral.Diamond ? line.diamondPercent : kind == Mineral.Oil ? line.oilPercent : kind == Mineral.Ruby ? line.rubyPercent : kind == Mineral.Sapphire ? line.sapphirePercent : kind == Mineral.Uranium ? line.uraniumPercent : 0;
        public int ComputerReward(int row)
        {
            var line = row > 1 ? LineAtRow(row) : null;
            if (line == null) return 0;
            long sum = 0; int count = 0;
            foreach (var ore in OreCatalog.All)
                if (ore.UsesStandardSellPrice && SpawnPercent(line, ore.Kind) > 0)
                { sum += SellPrice(ore.Kind); count++; }
            // Round the doubled mean once, halfway up. Candidate probabilities do not weight the mean.
            return count == 0 ? 0 : (int)Math.Min(int.MaxValue, (sum * 4 + count) / (count * 2L));
        }
        public float MiningTimeMultiplier(Mineral kind) => OreCatalog.HasMiningDelay(kind) ? Mathf.Max(1, miningDelayMultiplier) : 1;
        public static readonly string[] EquipmentChoices = { "DRILL", "TUNGSTEN", "CRUSHER", "DYNAMITE" };
        public static bool IsEquipment(string id) => id == "DRILL" || id == "TUNGSTEN" || id == "CRUSHER" || id == "DYNAMITE";
        public static bool KnownPick(string id) => IsEquipment(id) || id == "WOOD" || id == "STONE" || id == "IRON" || id == "ALLOY" || id == "DIAMOND" || id == "SUPERALLOY";
        public int ExtraDrops(string id) => id == "CRUSHER" ? Math.Max(0, crusherExtraDrops) : 0;
        public float Power(string id) => id == "DRILL" ? drillPower : id == "TUNGSTEN" ? tungstenPower : id == "CRUSHER" ? crusherPower : id == "DYNAMITE" ? dynamitePower : id == "SUPERALLOY" ? superalloyPower : id == "DIAMOND" ? diamondPower : id == "ALLOY" ? alloyPower : id == "IRON" ? ironPower : id == "STONE" ? stonePower : woodPower;
        public int Durability(string id) => id == "DRILL" ? drillDurability : id == "TUNGSTEN" ? tungstenDurability : id == "CRUSHER" ? crusherDurability : id == "DYNAMITE" ? dynamiteDurability : id == "SUPERALLOY" ? superalloyDurability : id == "DIAMOND" ? diamondDurability : id == "ALLOY" ? alloyDurability : id == "IRON" ? ironDurability : id == "STONE" ? stoneDurability : woodDurability;
        public static int Tier(string id) => IsEquipment(id) ? 6 : id == "SUPERALLOY" ? 5 : id == "DIAMOND" ? 4 : id == "ALLOY" ? 3 : id == "IRON" ? 2 : id == "STONE" ? 1 : 0;
        public static string NextPick(string id) => id == "WOOD" ? "STONE" : id == "STONE" ? "IRON" : id == "IRON" ? "ALLOY" : id == "ALLOY" ? "DIAMOND" : id == "DIAMOND" ? "SUPERALLOY" : null;
        public float SpeedMultiplier(string id) => Mathf.Max(.1f, id == "DRILL" ? drillSpeed : id == "TUNGSTEN" ? tungstenSpeed : id == "CRUSHER" ? crusherSpeed : id == "DYNAMITE" ? 1 : id == "SUPERALLOY" ? superalloySpeed : id == "DIAMOND" ? diamondSpeed : id == "ALLOY" ? alloySpeed : id == "IRON" ? ironSpeed : 1f);
        public float StrikeInterval(string id) => Mathf.Max(.1f, strikeInterval) / SpeedMultiplier(id);
        public int ConversionRate(Mineral kind) => OreCatalog.Find(kind) == null || conversionRecipes == null ? 0 : Math.Max(0, Array.Find(conversionRecipes, r => r != null && r.mineral == kind)?.energyTenthsPerOre ?? 0);
        public static string FormatEnergy(int tenths) => (tenths / 10).ToString("N0") + "." + Math.Abs(tenths % 10);
    }
}
