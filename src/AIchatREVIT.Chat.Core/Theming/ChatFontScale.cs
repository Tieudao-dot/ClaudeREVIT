using System;

namespace AIchatREVIT.Chat.Theming
{
    /// <summary>
    /// Các mức cỡ chữ của khung chat (đợt UX 2, U14): 85, 100, 115, 130, 150 phần trăm (chủ dự án chốt 15/12/2026). Chỉ nhân các cỡ chữ của file theme
    /// (<see cref="RevitTheme"/>); màu và khoảng cách không đổi. Đổi các mức thì đổi ở đây.
    /// </summary>
    public static class ChatFontScale
    {
        public const int DefaultPercent = 100;

        private static readonly int[] LevelsArray = { 85, 100, 115, 130, 150 };

        /// <summary>Các mức, từ nhỏ tới lớn.</summary>
        public static System.Collections.Generic.IReadOnlyList<int> Levels => LevelsArray;

        public static int MinPercent => LevelsArray[0];

        public static int MaxPercent => LevelsArray[LevelsArray.Length - 1];

        /// <summary>Đưa một số về mức gần nhất (số lạ, âm, quá lớn đều về một mức hợp lệ; hai mức cách đều thì lấy mức nhỏ).</summary>
        public static int Normalize(int percent)
        {
            int best = LevelsArray[0];
            foreach (int level in LevelsArray)
            {
                if (Math.Abs(level - percent) < Math.Abs(best - percent))
                {
                    best = level;
                }
            }

            return best;
        }

        /// <summary>Mức kế tiếp (<paramref name="steps"/> = +1 lớn hơn, -1 nhỏ hơn); tới đầu hay cuối thì giữ nguyên.</summary>
        public static int Step(int percent, int steps)
        {
            int index = Array.IndexOf(LevelsArray, Normalize(percent)) + steps;
            index = Math.Max(0, Math.Min(LevelsArray.Length - 1, index));
            return LevelsArray[index];
        }
    }
}
