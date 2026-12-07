using System;

namespace DailyLogic.Games.Stars
{
    public enum TileState
    {
        Empty,
        Cross,
        Star,
    }

    /// <summary>
    /// Một đề Stars: lưới Size × Size chia thành Size vùng màu.
    /// Luật: mỗi hàng, mỗi cột, mỗi vùng có đúng 1 ngôi sao; hai sao không được chạm nhau, kể cả chéo.
    /// </summary>
    [Serializable]
    public sealed class StarsLevel
    {
        public int Size;
        public int Seed;

        /// <summary>Chỉ số vùng của từng ô, đánh theo hàng: index = row * Size + col.</summary>
        public int[] Regions;

        /// <summary>Lời giải: cột của ngôi sao ở mỗi hàng.</summary>
        public int[] SolutionColumns;

        public int Index(int row, int col) => row * Size + col;
        public int Row(int index) => index / Size;
        public int Col(int index) => index % Size;
        public int RegionAt(int index) => Regions[index];
    }
}
