using System;
using System.Collections.Generic;
using DailyLogic.Core;

namespace DailyLogic.Games
{
    public enum PlayMode
    {
        Daily,
        Training,
        Challenge,
        Tutorial,
        Gallery,

        /// <summary>Đề phụ thứ 2..4 của một ngày (Stage = số thứ tự đề, Tier = bậc độ khó).</summary>
        DailyExtra,

        /// <summary>Thử thách Khổng lồ: một đề lưới rất lớn mỗi ngày (chỉ trò có BigSize > 0).</summary>
        Big,

        /// <summary>Gói đề: màn Stage của gói số Pack, độ khó theo bậc Tier.</summary>
        Pack,
    }

    /// <summary>
    /// Yêu cầu một đề: đề của một ngày, màn thứ Stage ở bậc Tier của chế độ luyện tập,
    /// hoặc thử thách số Stage của một ngày (độ khó lấy theo bậc Tier).
    /// Trò chơi dựa vào đây để sinh đúng đề; meta dùng Key để lưu ván dở.
    /// </summary>
    public readonly struct LevelRequest
    {
        public readonly PlayMode Mode;
        public readonly DateId Date;
        public readonly int Tier;
        public readonly int Stage;

        /// <summary>Số của gói đề (chỉ dùng khi Mode = Pack).</summary>
        public readonly int Pack;

        private LevelRequest(PlayMode mode, DateId date, int tier, int stage, int pack = 0)
        {
            Pack = pack;
            Mode = mode;
            Date = date;
            Tier = tier;
            Stage = stage;
        }

        public static LevelRequest Daily(DateId date) => new(PlayMode.Daily, date, 0, 0);

        /// <summary>
        /// Đề thứ <paramref name="index"/> trong ngày (0 = đề chính). Đề phụ sinh như đề luyện tập ở bậc
        /// <paramref name="tier"/> nhưng seed theo ngày.
        /// </summary>
        public static LevelRequest Daily(DateId date, int index, int tier) =>
            index == 0 ? Daily(date) : new(PlayMode.DailyExtra, date, tier, index);

        public static LevelRequest Big(DateId date) => new(PlayMode.Big, date, 0, 0);

        /// <summary>Màn <paramref name="stage"/> của gói đề số <paramref name="pack"/>, sinh ở bậc <paramref name="tier"/>.</summary>
        public static LevelRequest InPack(int pack, int tier, int stage) => new(PlayMode.Pack, default, tier, stage, pack);

        /// <summary>Số thứ tự đề trong ngày (0 = đề chính).</summary>
        public int DailyIndex => Mode == PlayMode.DailyExtra ? Stage : 0;
        public static LevelRequest Training(int tier, int stage) => new(PlayMode.Training, default, tier, stage);
        public static LevelRequest Challenge(DateId date, int challenge, int tier) => new(PlayMode.Challenge, date, tier, challenge);
        public static LevelRequest Tutorial() => new(PlayMode.Tutorial, default, 0, 0);
        public static LevelRequest Gallery(int picture) => new(PlayMode.Gallery, default, 0, picture);

        public string Key => Mode switch
        {
            PlayMode.Daily => $"d{Date.Value}",
            PlayMode.Training => $"t{Tier}_{Stage}",
            PlayMode.Tutorial => "tutorial",
            PlayMode.Gallery => $"g{Stage}",
            PlayMode.DailyExtra => $"d{Date.Value}_{Stage}",
            PlayMode.Big => $"b{Date.Value}",
            PlayMode.Pack => $"p{Pack}_{Stage}",
            _ => $"c{Date.Value}_{Stage}",
        };
    }

    /// <summary>Một bậc luyện tập: kích thước lưới, khoảng độ khó (theo kỹ thuật khó nhất cần dùng) và số màn.</summary>
    public sealed class TrainingTier
    {
        public string Name { get; }
        public string Description { get; }
        public int Size { get; }
        public int MinGrade { get; }
        public int MaxGrade { get; }

        /// <summary>Số màn của bậc; mỗi trò khai báo theo số màn Journey của trò tương ứng trong game gốc.</summary>
        public int Stages { get; }

        public TrainingTier(string name, string description, int size, int minGrade, int maxGrade, int stages = 300)
        {
            Stages = stages;
            Name = name;
            Description = description;
            Size = size;
            MinGrade = minGrade;
            MaxGrade = maxGrade;
        }

        public bool Accepts(int grade) => grade >= MinGrade && grade <= MaxGrade;
    }

    /// <summary>
    /// Chấm độ khó một đề bằng cách tự giải nó bằng gợi ý chiến thuật:
    /// độ khó = kỹ thuật khó nhất buộc phải dùng (1 = chỉ cần kỹ thuật cơ bản, 5 = có bước phải đoán/mở ô).
    /// Tương ứng "LevelPlanning" và "HintUsageData" trong bản phân tích.
    /// </summary>
    public static class PuzzleGrader
    {
        /// <summary>Độ khó và số bước suy luận cần để giải (dùng để chọn đề khó nhất cho thử thách Bất khả).</summary>
        public static (int grade, int steps) Measure(IPuzzleBoard board, int maxSteps = 3000)
        {
            int grade = 0, steps = 0;
            for (; steps < maxSteps && !board.IsSolved; steps++)
            {
                var tactic = board.FindTactic();
                if (tactic == null) break;
                grade = Math.Max(grade, tactic.Difficulty);
                board.ApplyTactic(tactic);
            }
            return (grade, steps);
        }

        public static int Grade(IPuzzleBoard board, int maxSteps = 1000)
        {
            var grade = 0;
            for (var step = 0; step < maxSteps && !board.IsSolved; step++)
            {
                var tactic = board.FindTactic();
                if (tactic == null) break;
                grade = Math.Max(grade, tactic.Difficulty);
                board.ApplyTactic(tactic);
            }
            return grade;
        }

        /// <summary>
        /// Sinh lần lượt theo các seed suy ra từ baseSeed cho tới khi được đề có độ khó nằm trong bậc.
        /// Tất định: cùng tham số luôn ra cùng đề.
        /// </summary>
        public static TLevel FindLevel<TLevel>(TrainingTier tier, int baseSeed, Func<int, TLevel> generate,
            Func<TLevel, IPuzzleBoard> createBoard, int maxAttempts = 80)
        {
            var fallback = default(TLevel);
            var bestDistance = int.MaxValue;
            for (var attempt = 0; attempt < maxAttempts; attempt++)
            {
                var level = generate(unchecked(baseSeed * 31 + attempt * 7919));
                var grade = Grade(createBoard(level));
                if (tier.Accepts(grade)) return level;

                // Không tìm được đề vừa khít thì dùng đề gần nhất.
                var distance = grade < tier.MinGrade ? tier.MinGrade - grade : grade - tier.MaxGrade;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                fallback = level;
            }
            return fallback;
        }

        /// <summary>Seed cho đề luyện tập hoặc thử thách: tất định theo trò + yêu cầu.</summary>
        public static int SeedFor(string gameId, LevelRequest request) => request.Mode switch
        {
            PlayMode.Challenge => unchecked(TrainingSeed(gameId, request.Tier, request.Stage) ^ (request.Date.Value * 486187739)),
            PlayMode.DailyExtra => unchecked(TrainingSeed(gameId, request.Tier, request.Stage) ^ (request.Date.Value * 694847539 + 17)),
            PlayMode.Pack => unchecked(TrainingSeed(gameId, request.Tier, request.Stage) ^ (request.Pack * 15485863 + 92821)),
            _ => TrainingSeed(gameId, request.Tier, request.Stage),
        };

        public static int TrainingSeed(string gameId, int tier, int stage)
        {
            var hash = 17;
            foreach (var ch in gameId) hash = unchecked(hash * 31 + ch);
            return unchecked(hash * 1000003 + tier * 7919 + stage * 104729);
        }
    }
}
