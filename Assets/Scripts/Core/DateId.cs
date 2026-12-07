using System;

namespace DailyLogic.Core
{
    /// <summary>
    /// Một ngày lịch, lưu dạng số yyyymmdd. Dùng làm khóa cho đề hằng ngày, streak và lịch.
    /// </summary>
    [Serializable]
    public readonly struct DateId : IEquatable<DateId>, IComparable<DateId>
    {
        public readonly int Value;

        public DateId(int value) => Value = value;

        public static DateId From(DateTime date) => new(date.Year * 10000 + date.Month * 100 + date.Day);

        public DateTime ToDateTime() => new(Value / 10000, Value / 100 % 100, Value % 100);

        public DateId AddDays(int days) => From(ToDateTime().AddDays(days));

        public DayOfWeek DayOfWeek => ToDateTime().DayOfWeek;

        public string ToDisplayString() => ToDateTime().ToString("dd/MM/yyyy");

        public bool Equals(DateId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is DateId other && Equals(other);
        public override int GetHashCode() => Value;
        public int CompareTo(DateId other) => Value.CompareTo(other.Value);
        public override string ToString() => Value.ToString();

        public static bool operator ==(DateId a, DateId b) => a.Value == b.Value;
        public static bool operator !=(DateId a, DateId b) => a.Value != b.Value;
    }

    /// <summary>Nguồn thời gian. Tách interface để test và để sau này thay bằng giờ server.</summary>
    public interface ITimeService
    {
        DateId Today { get; }
    }

    public sealed class LocalTimeService : ITimeService
    {
        public DateId Today => DateId.From(DateTime.Now);
    }
}
