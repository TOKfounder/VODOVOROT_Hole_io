using UnityEngine;
using Vodovorot.Stage3;
using YG;

namespace Vodovorot.RoundExperience
{
    public static class SkinAcquisition
    {
        private static readonly int[] Levels = { 0, 1, 4, 7, 10 };
        private static readonly int[] Prices = { 0, 20, 270, 800, 2400 };
        public const int CoinsPerDiamond = 5;
        public static int Count => Levels.Length;
        public static int Level(int index) => Levels[index];
        public static int Coins(int index) => Prices[index];
        public static bool Owned(SavesYG save, int index) =>
            save.massiveOfObtaining != null && index < save.massiveOfObtaining.Length && save.massiveOfObtaining[index] == 1;

        public static int Next(SavesYG save)
        {
            for (int index = 1; index < Count; index++)
                if (!Owned(save, index))
                    return index;
            return -1;
        }

        public static string NextGoal(SavesYG save, int expPerLevel, bool ru)
        {
            int next = Next(save);
            if (next < 0)
                return ProgressReadout.AccountGoal(save.exp, expPerLevel, ru);

            SkinVisualCatalog.Entry item = SkinVisualCatalog.Load().GetByLegacyIndex(next);
            string name = (ru ? item.nameRu : item.nameEn).Replace('\n', ' ');
            int gap = Mathf.Max(0, Coins(next) - save.goldCoins);
            int levelsToGo = Mathf.Max(0, Level(next) - save.exp / Mathf.Max(1, expPerLevel));
            if (levelsToGo == 0)
                return ru ? $"{name} · Можно забрать" : $"{name} · Ready to claim";
            if (gap == 0)
                return ru ? $"{name} · Можно купить" : $"{name} · Ready to buy";
            int diamonds = Mathf.Max(0, save.diamonds);
            int exchange = diamonds * CoinsPerDiamond;
            if (exchange > 0)
            {
                int afterExchange = Mathf.Max(0, gap - exchange);
                return ru ? $"{name}\nОбмен {diamonds} брил. даст {exchange} монет. Осталось {afterExchange}."
                    : $"{name}\nExchange {diamonds} diamonds for {exchange} coins. {afterExchange} to go.";
            }
            return ru ? $"{name}\nЕщё {gap} монет или ур. {Level(next)}"
                : $"{name}\n{gap} more coins or Lv. {Level(next)}";
        }
    }
}
