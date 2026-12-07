using DailyLogic.Core.Ui;
using UnityEngine;

namespace DailyLogic.Games
{
    /// <summary>
    /// 8 biểu tượng biển đảo, kho báu vẽ tay (Resources/Art/Icons/treasure_0..7: vỏ ốc, sao biển, mỏ neo, la bàn, rương, tiền vàng, chai thư, cây dừa) cho các trò ghép hình như Stack và Recall.
    /// Thiếu ảnh thì trò dùng lại hình tròn / sao / vòng tô màu.
    /// </summary>
    public static class FruitIcons
    {
        public const int Count = 8;

        public static bool Available => For(0) != null;

        public static Sprite For(int kind) => ArtResources.Sprite($"Art/Icons/treasure_{(kind % Count + Count) % Count}");
    }
}
