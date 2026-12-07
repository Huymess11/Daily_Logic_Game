using System;
using DailyLogic.Core;

namespace DailyLogic.Games.Stars
{
    /// <summary>
    /// Đề Stars của một ngày: sinh tại chỗ từ ngày, nên không cần lưu hàng nghìn file level.
    /// Kích thước tăng dần trong tuần: đầu tuần dễ, cuối tuần khó.
    /// </summary>
    public static class StarsDaily
    {
        public const string GameId = "stars";

        public static int SizeFor(DateId date) => date.DayOfWeek switch
        {
            DayOfWeek.Monday or DayOfWeek.Tuesday => 6,
            DayOfWeek.Wednesday or DayOfWeek.Thursday => 7,
            _ => 8,
        };

        public static StarsLevel ForDate(DateId date) =>
            StarsGenerator.Generate(SizeFor(date), date.Value * 31 + 7);
    }
}
