using System;
using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Storage;

namespace DailyLogic.Meta.Progress
{
    [Serializable]
    public sealed class DayRecord
    {
        public int Date;
        public float Seconds;

        /// <summary>Giải ngay trong ngày của đề (mới tính vào streak).</summary>
        public bool OnTime;

        /// <summary>Số gợi ý / hoàn tác ít nhất trong các lần giải đề này.</summary>
        public int Hints;
        public int Undos;
    }

    [Serializable]
    public sealed class GameProgress
    {
        public string GameId;
        public List<DayRecord> Days = new();

        /// <summary>Các đề phụ (đề 2..4 trong ngày) đã giải.</summary>
        public List<ExtraRecord> Extras = new();
    }

    [Serializable]
    public sealed class ExtraRecord
    {
        public int Date;
        public int Index;
        public float Seconds;
    }

    [Serializable]
    public sealed class ProgressData
    {
        public List<GameProgress> Games = new();
    }

    public readonly struct DaySolvedEvent : IEvent
    {
        public readonly string GameId;
        public readonly DateId Date;
        public readonly float Seconds;
        public readonly int Hints;
        public readonly int Undos;

        public DaySolvedEvent(string gameId, DateId date, float seconds, int hints, int undos)
        {
            GameId = gameId;
            Date = date;
            Seconds = seconds;
            Hints = hints;
            Undos = undos;
        }
    }

    /// <summary>
    /// API duy nhất để đọc/ghi tiến độ hằng ngày. Mô-đun khác không chạm trực tiếp vào ProgressData.
    /// </summary>
    public sealed class ProgressFacade
    {
        private const string StorageKey = "progress";

        private readonly IStorage _storage;
        private readonly ITimeService _time;
        private readonly EventBus _events;
        private readonly ProgressData _data;

        public ProgressFacade(IStorage storage, ITimeService time, EventBus events)
        {
            _storage = storage;
            _time = time;
            _events = events;
            _data = storage.Load<ProgressData>(StorageKey);
        }

        public bool TryGetDay(string gameId, DateId date, out DayRecord record)
        {
            record = Game(gameId).Days.Find(d => d.Date == date.Value);
            return record != null;
        }

        public void RecordSolved(string gameId, DateId date, float seconds, int hints = 0, int undos = 0)
        {
            var onTime = date == _time.Today;
            if (TryGetDay(gameId, date, out var record))
            {
                record.Seconds = Math.Min(record.Seconds, seconds);
                record.OnTime |= onTime;
                record.Hints = Math.Min(record.Hints, hints);
                record.Undos = Math.Min(record.Undos, undos);
            }
            else
            {
                Game(gameId).Days.Add(new DayRecord
                {
                    Date = date.Value, Seconds = seconds, OnTime = onTime, Hints = hints, Undos = undos,
                });
            }
            _storage.Save(StorageKey, _data);
            _events.Fire(new DaySolvedEvent(gameId, date, seconds, hints, undos));
        }

        /// <summary>Ghi đề thứ <paramref name="index"/> trong ngày; đề 0 đi qua RecordSolved (tính chuỗi).</summary>
        public void RecordDailySolved(string gameId, DateId date, int index, float seconds)
        {
            if (index == 0)
            {
                RecordSolved(gameId, date, seconds);
                return;
            }
            var game = Game(gameId);
            game.Extras ??= new List<ExtraRecord>();
            var record = game.Extras.Find(e => e.Date == date.Value && e.Index == index);
            if (record != null) record.Seconds = Math.Min(record.Seconds, seconds);
            else game.Extras.Add(new ExtraRecord { Date = date.Value, Index = index, Seconds = seconds });
            _storage.Save(StorageKey, _data);
        }

        public bool IsDailySolved(string gameId, DateId date, int index) => index == 0
            ? TryGetDay(gameId, date, out _)
            : Game(gameId).Extras?.Exists(e => e.Date == date.Value && e.Index == index) == true;

        public int DailySolvedCount(string gameId, DateId date, int puzzles)
        {
            var count = 0;
            for (var i = 0; i < puzzles; i++)
                if (IsDailySolved(gameId, date, i)) count++;
            return count;
        }

        /// <summary>Số đề hằng ngày (mọi trò) đã giải mà không dùng gợi ý.</summary>
        public int NoHintSolves()
        {
            var count = 0;
            foreach (var game in _data.Games)
                foreach (var day in game.Days)
                    if (day.Hints == 0) count++;
            return count;
        }

        public int TotalSolved()
        {
            var count = 0;
            foreach (var game in _data.Games) count += game.Days.Count;
            return count;
        }

        /// <summary>
        /// Số ngày liên tiếp đã giải đúng ngày. Hôm nay chưa giải thì streak vẫn giữ nếu hôm qua đã giải.
        /// </summary>
        public int CurrentStreak(string gameId) => CurrentStreak(day => IsOnTime(gameId, day));

        /// <summary>
        /// Chuỗi "hoàn thành ngày": mọi trò trong danh sách đều được giải đúng ngày
        /// (giống ý tưởng DailyStreakRequiredCompletedGames trong bản phân tích).
        /// </summary>
        public int CurrentAllGamesStreak(IReadOnlyList<string> gameIds) =>
            CurrentStreak(day => IsDayComplete(gameIds, day, onTimeOnly: true));

        public bool IsDayComplete(IReadOnlyList<string> gameIds, DateId date, bool onTimeOnly = false)
        {
            foreach (var id in gameIds)
            {
                if (!TryGetDay(id, date, out var record)) return false;
                if (onTimeOnly && !record.OnTime) return false;
            }
            return gameIds.Count > 0;
        }

        private int CurrentStreak(Func<DateId, bool> countsOn)
        {
            var day = _time.Today;
            if (!countsOn(day)) day = day.AddDays(-1);
            var streak = 0;
            while (countsOn(day))
            {
                streak++;
                day = day.AddDays(-1);
            }
            return streak;
        }

        public float? BestTime(string gameId)
        {
            float? best = null;
            foreach (var d in Game(gameId).Days)
                if (best == null || d.Seconds < best) best = d.Seconds;
            return best;
        }

        public int SolvedCount(string gameId) => Game(gameId).Days.Count;

        public IReadOnlyList<DayRecord> Days(string gameId) => Game(gameId).Days;

        public float? AverageTime(string gameId)
        {
            var days = Game(gameId).Days;
            if (days.Count == 0) return null;
            var sum = 0f;
            foreach (var d in days) sum += d.Seconds;
            return sum / days.Count;
        }

        /// <summary>Chuỗi dài nhất từng đạt: dãy ngày liên tiếp dài nhất được giải đúng ngày.</summary>
        public int BestStreak(string gameId)
        {
            var onTime = new List<int>();
            foreach (var d in Game(gameId).Days)
                if (d.OnTime) onTime.Add(d.Date);
            onTime.Sort();

            int best = 0, run = 0;
            DateId? previous = null;
            foreach (var value in onTime)
            {
                var day = new DateId(value);
                run = previous.HasValue && previous.Value.AddDays(1) == day ? run + 1 : 1;
                best = Math.Max(best, run);
                previous = day;
            }
            return best;
        }

        /// <summary>Số ngày đã giải đúng ngày trong <paramref name="days"/> ngày gần nhất (tính cả hôm nay).</summary>
        public int OnTimeDaysInLast(string gameId, int days)
        {
            var count = 0;
            for (var i = 0; i < days; i++)
                if (IsOnTime(gameId, _time.Today.AddDays(-i))) count++;
            return count;
        }

        private bool IsOnTime(string gameId, DateId date) => TryGetDay(gameId, date, out var r) && r.OnTime;

        private GameProgress Game(string gameId)
        {
            var game = _data.Games.Find(g => g.GameId == gameId);
            if (game != null) return game;
            game = new GameProgress { GameId = gameId };
            _data.Games.Add(game);
            return game;
        }
    }
}
