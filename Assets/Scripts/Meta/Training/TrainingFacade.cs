using System;
using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Storage;

namespace DailyLogic.Meta.Training
{
    [Serializable]
    public sealed class StageRecord
    {
        public int Tier;
        public int Stage;
        public float Seconds;
    }

    [Serializable]
    public sealed class TrainingGameData
    {
        public string GameId;
        public int Exp;
        public List<StageRecord> Stages = new();
    }

    [Serializable]
    public sealed class TrainingData
    {
        public List<TrainingGameData> Games = new();
    }

    public readonly struct SkillLevel
    {
        public readonly int Level;
        public readonly int ExpIntoLevel;
        public readonly int ExpForNextLevel;

        public SkillLevel(int level, int into, int forNext)
        {
            Level = level;
            ExpIntoLevel = into;
            ExpForNextLevel = forNext;
        }
    }

    public readonly struct TrainingReward
    {
        public readonly bool FirstTime;
        public readonly int ExpGained;
        public readonly SkillLevel Before;
        public readonly SkillLevel After;

        public TrainingReward(bool firstTime, int expGained, SkillLevel before, SkillLevel after)
        {
            FirstTime = firstTime;
            ExpGained = expGained;
            Before = before;
            After = after;
        }

        public bool LeveledUp => After.Level > Before.Level;
    }

    public readonly struct TrainingProgressEvent : IEvent
    {
        public readonly string GameId;
        public TrainingProgressEvent(string gameId) => GameId = gameId;
    }

    /// <summary>
    /// Chế độ luyện tập: mỗi trò có 4 bậc (Dễ/Vừa/Khó/Chuyên gia), mỗi bậc 300 màn mở khóa lần lượt
    /// (cùng quy mô Journey của game gốc, nhưng đề được sinh bằng code nên không cần lưu file level).
    /// Hoàn thành màn lần đầu được EXP; EXP cộng dồn thành cấp kỹ năng của trò đó.
    /// Bậc sau mở khi đã xong 5 màn của bậc trước.
    /// </summary>
    public sealed class TrainingFacade
    {
        /// <summary>Số màn mặc định của một bậc (mỗi trò có thể khai báo khác trong TrainingTier.Stages).</summary>
        public const int StagesPerTier = 300;
        public const int StagesToUnlockNextTier = 5;
        private const string StorageKey = "training";
        private static readonly int[] ExpPerTier = { 10, 20, 35, 55 };

        private readonly IStorage _storage;
        private readonly EventBus _events;
        private readonly TrainingData _data;

        public TrainingFacade(IStorage storage, EventBus events)
        {
            _storage = storage;
            _events = events;
            _data = storage.Load<TrainingData>(StorageKey);
        }

        public static int ExpFor(int tier) => ExpPerTier[Math.Min(tier, ExpPerTier.Length - 1)];

        /// <summary>Cấp L cần tổng cộng 25·L·(L+1) EXP: 50, 150, 300, 500...</summary>
        public static SkillLevel LevelFromExp(int exp)
        {
            var level = 0;
            while (exp >= Threshold(level + 1)) level++;
            return new SkillLevel(level, exp - Threshold(level), Threshold(level + 1) - Threshold(level));

            static int Threshold(int l) => 25 * l * (l + 1);
        }

        public SkillLevel Skill(string gameId) => LevelFromExp(Game(gameId).Exp);

        public bool IsCompleted(string gameId, int tier, int stage) => Find(gameId, tier, stage) != null;

        public bool TryGetBest(string gameId, int tier, int stage, out float seconds)
        {
            var record = Find(gameId, tier, stage);
            seconds = record?.Seconds ?? 0f;
            return record != null;
        }

        public int CompletedCount(string gameId, int tier) => Game(gameId).Stages.FindAll(s => s.Tier == tier).Count;

        public bool IsTierUnlocked(string gameId, int tier) =>
            tier == 0 || CompletedCount(gameId, tier - 1) >= StagesToUnlockNextTier;

        public bool IsStageUnlocked(string gameId, int tier, int stage) =>
            IsTierUnlocked(gameId, tier) && (stage == 0 || IsCompleted(gameId, tier, stage - 1));

        /// <summary>Màn đầu tiên chưa hoàn thành của bậc (hoặc màn cuối nếu đã xong hết).</summary>
        public int NextStage(string gameId, int tier, int stageCount = StagesPerTier)
        {
            for (var s = 0; s < stageCount; s++)
                if (!IsCompleted(gameId, tier, s)) return s;
            return stageCount - 1;
        }

        public TrainingReward RecordCompleted(string gameId, int tier, int stage, float seconds)
        {
            var game = Game(gameId);
            var before = LevelFromExp(game.Exp);
            var record = Find(gameId, tier, stage);
            var firstTime = record == null;
            var exp = 0;

            if (firstTime)
            {
                exp = ExpFor(tier);
                game.Exp += exp;
                game.Stages.Add(new StageRecord { Tier = tier, Stage = stage, Seconds = seconds });
            }
            else
            {
                record.Seconds = Math.Min(record.Seconds, seconds);
            }

            _storage.Save(StorageKey, _data);
            _events.Fire(new TrainingProgressEvent(gameId));
            return new TrainingReward(firstTime, exp, before, LevelFromExp(game.Exp));
        }

        private StageRecord Find(string gameId, int tier, int stage) =>
            Game(gameId).Stages.Find(s => s.Tier == tier && s.Stage == stage);

        private TrainingGameData Game(string gameId)
        {
            var game = _data.Games.Find(g => g.GameId == gameId);
            if (game != null) return game;
            game = new TrainingGameData { GameId = gameId };
            _data.Games.Add(game);
            return game;
        }
    }
}
