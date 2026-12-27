using System;

namespace Paws.Core
{
    /// <summary>
    /// 一副牌的图：一张大图切成几列几行，一格一张。小游戏想用自己画的牌，就造一份写成 static readonly，再从 PartyRules.Cards 交出来，
    /// 手里的、桌上飞的、大堂大桌上摊着的都会换成它。
    /// </summary>
    public sealed class CardSheet
    {
        /// <summary>图在哪里：Resources 里的路径，不带后缀。放在 Resources/Paws/Cards/ 下面会自动套用牌面的导入设置。</summary>
        public readonly string Picture;
        /// <summary>几列几行；牌背在第几格，-1 是用爪下留牌那张牌背。格子从左上角往右数，从 0 开始。</summary>
        public readonly int Columns, Rows, Back;
        /// <summary>摆样子时拿哪几张。</summary>
        public readonly int[] Samples;
        readonly Func<int, int> cell;

        /// <summary>cell：编号是几的牌在第几格。</summary>
        public CardSheet(string picture, int columns, int rows, int back, Func<int, int> cell, params int[] samples) { Picture = picture; Columns = columns; Rows = rows; Back = back; this.cell = cell; Samples = samples; }
        public int Cell(int card) => card == Poker.Hidden ? Back : cell(card);
        /// <summary>第几格在图上的左下角，图的宽高都算 1。</summary>
        public (float U, float V) Corner(int cell) => (cell % Columns / (float)Columns, (Rows - 1 - cell / Columns) / (float)Rows);

        /// <summary>52 张扑克牌，二十一点用的那副。不说用什么牌的小游戏也用它。</summary>
        public static readonly CardSheet Standard = new CardSheet("Paws/Cards/Poker", 13, 4, -1, c => c, 0, 25, 37, 48);
    }
}
