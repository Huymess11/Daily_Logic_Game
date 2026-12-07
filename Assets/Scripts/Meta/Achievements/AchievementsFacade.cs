using System;
using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
using DailyLogic.Games;
using DailyLogic.Meta.Challenges;
using DailyLogic.Meta.Gallery;
using DailyLogic.Meta.Progress;
using DailyLogic.Meta.Training;
using VContainer.Unity;

namespace DailyLogic.Meta.Achievements
{
    public sealed class AchievementDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        internal Func<AchievementsFacade, bool> IsMet { get; }

        public AchievementDefinition(string id, string name, string description, Func<AchievementsFacade, bool> isMet)
        {
            Id = id;
            Name = name;
            Description = description;
            IsMet = isMet;
        }
    }

    [Serializable]
    public sealed class UnlockedAchievement
    {
        public string Id;
        public int Date;
    }

    [Serializable]
    public sealed class AchievementsData
    {
        public List<UnlockedAchievement> Unlocked = new();
    }

    public readonly struct AchievementUnlockedEvent : IEvent
    {
        public readonly AchievementDefinition Achievement;
        public AchievementUnlockedEvent(AchievementDefinition achievement) => Achievement = achievement;
    }

    /// <summary>
    /// Thành tựu (tương ứng Badges trong bản phân tích): mỗi thành tựu là một điều kiện đọc từ các facade khác.
    /// Được kiểm tra lại mỗi khi có tiến độ mới; thành tựu vừa mở được giữ lại để cửa sổ kết quả hiển thị.
    /// </summary>
    public sealed class AchievementsFacade
    {
        private const string StorageKey = "achievements";

        private readonly IStorage _storage;
        private readonly EventBus _events;
        private readonly ITimeService _time;
        private readonly AchievementsData _data;
        private readonly List<AchievementDefinition> _recent = new();

        internal ProgressFacade Progress { get; }
        internal TrainingFacade Training { get; }
        internal ChallengeFacade Challenges { get; }
        internal IReadOnlyList<IPuzzleGame> Games { get; }
        internal GalleryFacade Gallery { get; }

        public IReadOnlyList<AchievementDefinition> All { get; }

        public AchievementsFacade(IStorage storage, EventBus events, ITimeService time, ProgressFacade progress,
            TrainingFacade training, ChallengeFacade challenges, IReadOnlyList<IPuzzleGame> games, GalleryFacade gallery)
        {
            Gallery = gallery;
            _storage = storage;
            _events = events;
            _time = time;
            Progress = progress;
            Training = training;
            Challenges = challenges;
            Games = games;
            _data = storage.Load<AchievementsData>(StorageKey);
            All = Definitions(time);
        }

        public int UnlockedCount => _data.Unlocked.Count(u => All.Any(a => a.Id == u.Id));

        public bool TryGetUnlocked(string id, out DateId date)
        {
            var record = _data.Unlocked.Find(u => u.Id == id);
            date = record != null ? new DateId(record.Date) : default;
            return record != null;
        }

        /// <summary>Kiểm tra mọi thành tựu chưa mở; trả về những cái vừa mở lần này.</summary>
        public IReadOnlyList<AchievementDefinition> Evaluate()
        {
            var newly = new List<AchievementDefinition>();
            foreach (var achievement in All)
            {
                if (TryGetUnlocked(achievement.Id, out _) || !achievement.IsMet(this)) continue;
                _data.Unlocked.Add(new UnlockedAchievement { Id = achievement.Id, Date = _time.Today.Value });
                newly.Add(achievement);
            }
            if (newly.Count == 0) return newly;

            _storage.Save(StorageKey, _data);
            _recent.AddRange(newly);
            foreach (var a in newly) _events.Fire(new AchievementUnlockedEvent(a));
            return newly;
        }

        /// <summary>Lấy (và xóa) danh sách thành tựu vừa mở từ lần lấy trước — cho cửa sổ kết quả.</summary>
        public IReadOnlyList<AchievementDefinition> TakeRecent()
        {
            var result = _recent.ToList();
            _recent.Clear();
            return result;
        }

        private static IReadOnlyList<AchievementDefinition> Definitions(ITimeService time)
        {
            int MaxBestStreak(AchievementsFacade f) => f.Games.Max(g => f.Progress.BestStreak(g.Id));

            return new[]
            {
                new AchievementDefinition("first_solve", Loc.T("Bước đầu tiên"), Loc.T("Giải đề hằng ngày đầu tiên."),
                    f => f.Progress.TotalSolved() >= 1),
                new AchievementDefinition("all_games", Loc.T("Đa năng"), Loc.T("Giải ít nhất một đề hằng ngày của mỗi trò."),
                    f => f.Games.All(g => f.Progress.SolvedCount(g.Id) >= 1)),
                new AchievementDefinition("full_day", Loc.T("Trọn vẹn một ngày"), Loc.T("Giải hết các trò trong cùng một ngày, đúng ngày."),
                    f => f.Progress.IsDayComplete(f.Games.Select(g => g.Id).ToList(), time.Today, onTimeOnly: true)),
                new AchievementDefinition("streak_3", Loc.T("Ba ngày liền"), Loc.T("Giải một trò 3 ngày liên tiếp."),
                    f => MaxBestStreak(f) >= 3),
                new AchievementDefinition("streak_7", Loc.T("Một tuần bền bỉ"), Loc.T("Giải một trò 7 ngày liên tiếp."),
                    f => MaxBestStreak(f) >= 7),
                new AchievementDefinition("streak_30", Loc.T("Thói quen"), Loc.T("Giải một trò 30 ngày liên tiếp."),
                    f => MaxBestStreak(f) >= 30),
                new AchievementDefinition("solve_25", Loc.T("Chăm chỉ"), Loc.T("Giải tổng cộng 25 đề hằng ngày."),
                    f => f.Progress.TotalSolved() >= 25),
                new AchievementDefinition("no_hints_10", Loc.T("Tự lực"), Loc.T("Giải 10 đề hằng ngày không dùng gợi ý."),
                    f => f.Progress.NoHintSolves() >= 10),
                new AchievementDefinition("lightning", Loc.T("Nhanh như chớp"), Loc.T("Giải một đề hằng ngày dưới 1 phút, không dùng gợi ý."),
                    f => f.Games.Any(g => f.Progress.Days(g.Id).Any(d => d.Seconds < 60 && d.Hints == 0))),
                new AchievementDefinition("skill_3", Loc.T("Có nghề"), Loc.T("Đạt cấp kỹ năng 3 ở một trò."),
                    f => f.Games.Any(g => f.Training.Skill(g.Id).Level >= 3)),
                new AchievementDefinition("easy_graduate", Loc.T("Tốt nghiệp bậc Dễ"), Loc.T("Xong 20 màn bậc Dễ của một trò."),
                    f => f.Games.Any(g => f.Training.CompletedCount(g.Id, 0) >= 20)),
                new AchievementDefinition("challenge_first", Loc.T("Dám thử thách"), Loc.T("Thắng một thử thách."),
                    f => f.Challenges.TotalWins >= 1),
                new AchievementDefinition("painter", Loc.T("Họa sĩ"), Loc.T("Hoàn thành 5 bức trong bộ sưu tập tranh."),
                    f => f.Gallery.CompletedCount >= 5),
                new AchievementDefinition("challenge_10", Loc.T("Chiến binh"), Loc.T("Thắng 10 thử thách."),
                    f => f.Challenges.TotalWins >= 10),
            };
        }
    }

    /// <summary>Nghe các sự kiện tiến độ và kiểm tra thành tựu ngay lúc đó.</summary>
    public sealed class AchievementsSystem : IStartable, IDisposable
    {
        private readonly AchievementsFacade _achievements;
        private readonly EventBus _events;
        private readonly List<IDisposable> _subscriptions = new();

        public AchievementsSystem(AchievementsFacade achievements, EventBus events)
        {
            _achievements = achievements;
            _events = events;
        }

        public void Start()
        {
            _subscriptions.Add(_events.Subscribe<DaySolvedEvent>(_ => _achievements.Evaluate()));
            _subscriptions.Add(_events.Subscribe<TrainingProgressEvent>(_ => _achievements.Evaluate()));
            _subscriptions.Add(_events.Subscribe<ChallengeProgressEvent>(_ => _achievements.Evaluate()));
            _subscriptions.Add(_events.Subscribe<GalleryProgressEvent>(_ => _achievements.Evaluate()));
            // Bản save cũ có thể đã đủ điều kiện từ trước khi có tính năng thành tựu.
            _achievements.Evaluate();
            _achievements.TakeRecent();
        }

        public void Dispose()
        {
            foreach (var s in _subscriptions) s.Dispose();
            _subscriptions.Clear();
        }
    }
}
