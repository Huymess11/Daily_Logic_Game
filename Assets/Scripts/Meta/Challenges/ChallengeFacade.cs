using System;
using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
using DailyLogic.Games;

namespace DailyLogic.Meta.Challenges
{
    public enum ChallengeType
    {
        TimeAttack = 0,
        ThreeLives = 1,

        /// <summary>Đua: giải liên tiếp nhiều đề nhỏ, mỗi đề xong được cộng thêm giờ.</summary>
        Race = 2,

        /// <summary>Bất khả: đề khó nhất trong ngày ở bậc cao nhất, không gợi ý.</summary>
        Impossible = 3,

        /// <summary>Khổng lồ: một đề lưới rất lớn (game gốc chỉ có ở Pipes).</summary>
        Big = 4,
    }

    /// <summary>
    /// Thông số thử thách Đua của từng trò, lấy theo cấu hình của game gốc:
    /// số giây được cộng cho mỗi đề và số đề phải giải (đổi theo ngày trong khoảng Min..Max).
    /// </summary>
    public readonly struct RaceSettings
    {
        public readonly float SecondsPerLevel;
        public readonly int MinGoal;
        public readonly int MaxGoal;

        public RaceSettings(float secondsPerLevel, int minGoal, int maxGoal)
        {
            SecondsPerLevel = secondsPerLevel;
            MinGoal = minGoal;
            MaxGoal = maxGoal;
        }

        public const float ReviveSeconds = 20f;

        private static readonly Dictionary<string, RaceSettings> ByGame = new()
        {
            ["duo"] = new RaceSettings(41, 2, 3), // Tango
            ["trio"] = new RaceSettings(21, 4, 6), // Sets
            ["rects"] = new RaceSettings(18, 5, 7), // Shikaku
            ["tint"] = new RaceSettings(18, 5, 7), // Kami
            ["tetra"] = new RaceSettings(18, 5, 7), // LITS
            ["isles"] = new RaceSettings(20, 5, 6), // Bridges
            ["trail"] = new RaceSettings(7, 8, 10), // Zip
        };

        public static bool TryGet(string gameId, out RaceSettings settings) => ByGame.TryGetValue(gameId, out settings);

        /// <summary>Số đề phải giải trong ngày: tất định theo trò + ngày.</summary>
        public int GoalFor(string gameId, DateId date)
        {
            var hash = date.Value;
            foreach (var ch in gameId) hash = unchecked(hash * 31 + ch);
            return MinGoal + (int)((uint)hash % (uint)(MaxGoal - MinGoal + 1));
        }
    }

    /// <summary>Định nghĩa một loại thử thách: tên, luật thêm, và bậc độ khó của đề.</summary>
    public sealed class ChallengeDefinition
    {
        public ChallengeType Type { get; }
        public string Name { get; }
        public string Description { get; }

        /// <summary>Đề lấy độ khó theo bậc luyện tập này (0 = Dễ, 1 = Vừa, 2 = Khó).</summary>
        public int Tier { get; }

        /// <summary>Trò nào có thử thách này (game gốc không mở mọi thử thách cho mọi trò).</summary>
        public bool Supports(IPuzzleGame game) => Type switch
        {
            _ when game.TrainingTiers.Count == 0 || game.Id == "stack" => Type == ChallengeType.Big && game.BigSize > 0,
            ChallengeType.ThreeLives => game.SupportsStrictMistakes,
            ChallengeType.Race => RaceSettings.TryGet(game.Id, out _),
            ChallengeType.Impossible => ImpossibleGames.Contains(game.Id),
            ChallengeType.Big => game.BigSize > 0,
            _ => true,
        };

        /// <summary>Bậc độ khó của đề cho một trò: Bất khả lấy bậc cao nhất, Đua lấy bậc dễ nhất.</summary>
        public int TierFor(IPuzzleGame game) => Type switch
        {
            ChallengeType.Impossible => game.TrainingTiers.Count - 1,
            ChallengeType.Race => 0,
            _ => Math.Min(Tier, Math.Max(0, game.TrainingTiers.Count - 1)),
        };

        /// <summary>Game gốc có thử thách Bất khả cho Tango, Queens, Sets, Shikaku, Pipes, LITS, Bridges.</summary>
        private static readonly HashSet<string> ImpossibleGames = new() { "duo", "stars", "trio", "rects", "plumb", "tetra", "isles" };

        public ChallengeDefinition(ChallengeType type, string name, string description, int tier)
        {
            Type = type;
            Name = name;
            Description = description;
            Tier = tier;
        }

        /// <summary>Tạo mới mỗi lần đọc để tên/mô tả theo đúng ngôn ngữ hiện tại.</summary>
        public static ChallengeDefinition[] All => new ChallengeDefinition[]
        {
            new(ChallengeType.TimeAttack, Loc.T("Hẹn giờ"),
                Loc.T("Giải trước khi hết giờ, không có gợi ý. Hết giờ được cứu một lần (+30 giây)."), 1),
            new(ChallengeType.ThreeLives, Loc.T("Ba mạng"),
                Loc.T("Mỗi nước đi phạm luật bị hủy và mất một mạng, không có gợi ý. Hết mạng được cứu một lần (+1 mạng)."), 2),
            new(ChallengeType.Race, Loc.T("Đua"),
                Loc.T("Giải liên tiếp nhiều đề nhỏ. Mỗi đề xong được cộng thêm giờ; hết giờ được cứu một lần (+20 giây)."), 0),
            new(ChallengeType.Impossible, Loc.T("Bất khả"),
                Loc.T("Đề khó nhất hôm nay, ở bậc cao nhất. Không gợi ý, không giới hạn thời gian."), 3),
            new(ChallengeType.Big, Loc.T("Khổng lồ"),
                Loc.T("Một đề lưới rất lớn, đổi mỗi ngày. Không gợi ý, không giới hạn thời gian."), 1),
        };
    }

    [Serializable]
    public sealed class ChallengeRecord
    {
        public string GameId;
        public int Date;
        public int Type;
        public bool Won;
        public float BestSeconds;
        public int Attempts;
    }

    [Serializable]
    public sealed class ChallengeData
    {
        public List<ChallengeRecord> Records = new();
    }

    public readonly struct ChallengeProgressEvent : IEvent { }

    /// <summary>
    /// Thử thách hằng ngày: mỗi ngày, mỗi trò có một đề cho mỗi loại thử thách.
    /// Lưu số lần thử, đã thắng hay chưa và thời gian tốt nhất.
    /// </summary>
    public sealed class ChallengeFacade
    {
        private const string StorageKey = "challenges";

        private readonly IStorage _storage;
        private readonly EventBus _events;
        private readonly ChallengeData _data;

        public ChallengeFacade(IStorage storage, EventBus events)
        {
            _storage = storage;
            _events = events;
            _data = storage.Load<ChallengeData>(StorageKey);
        }

        public ChallengeRecord Get(string gameId, DateId date, ChallengeType type) =>
            _data.Records.Find(r => r.GameId == gameId && r.Date == date.Value && r.Type == (int)type);

        public int TotalWins => _data.Records.FindAll(r => r.Won).Count;

        public int WinsFor(string gameId, ChallengeType type) =>
            _data.Records.FindAll(r => r.Won && r.GameId == gameId && r.Type == (int)type).Count;

        public int WinsOn(DateId date) => _data.Records.FindAll(r => r.Won && r.Date == date.Value).Count;

        public void RecordLoss(string gameId, DateId date, ChallengeType type)
        {
            GetOrCreate(gameId, date, type).Attempts++;
            Save();
        }

        public void RecordWin(string gameId, DateId date, ChallengeType type, float seconds)
        {
            var record = GetOrCreate(gameId, date, type);
            record.Attempts++;
            record.BestSeconds = record.Won ? Math.Min(record.BestSeconds, seconds) : seconds;
            record.Won = true;
            Save();
        }

        private ChallengeRecord GetOrCreate(string gameId, DateId date, ChallengeType type)
        {
            var record = Get(gameId, date, type);
            if (record != null) return record;
            record = new ChallengeRecord { GameId = gameId, Date = date.Value, Type = (int)type };
            _data.Records.Add(record);
            return record;
        }

        private void Save()
        {
            _storage.Save(StorageKey, _data);
            _events.Fire(new ChallengeProgressEvent());
        }
    }
}
