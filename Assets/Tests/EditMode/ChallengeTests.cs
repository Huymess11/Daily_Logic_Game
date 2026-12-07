using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
using DailyLogic.Games;
using DailyLogic.Games.Duo;
using DailyLogic.Games.Stars;
using DailyLogic.Meta.Challenges;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class ChallengeTests
    {
        private sealed class MemoryStorage : IStorage
        {
            private readonly Dictionary<string, string> _items = new();
            public T Load<T>(string key) where T : new() =>
                _items.TryGetValue(key, out var json) ? UnityEngine.JsonUtility.FromJson<T>(json) : new T();
            public void Save<T>(string key, T data) => _items[key] = UnityEngine.JsonUtility.ToJson(data);
            public bool Exists(string key) => _items.ContainsKey(key);
            public void Delete(string key) => _items.Remove(key);
            public void DeleteAll() => _items.Clear();
        }

        [Test]
        public void Lives_lose_on_wrong_moves_which_are_reverted()
        {
            var level = StarsGenerator.Generate(6, 21);
            var board = new StarsBoardModel(level);
            var lives = new LivesCondition(board);
            var lost = 0;
            lives.Lost += () => lost++;

            // Đặt sao đúng ở hàng 0: phải đi qua X trên chính ô có sao, không được tính là sai.
            var star = level.Index(0, level.SolutionColumns[0]);
            board.Tap(star);
            board.Tap(star);
            Assert.AreEqual(TileState.Star, board.States[star]);
            Assert.AreEqual(3, lives.Lives, "trạng thái trung gian không mất mạng");

            // Sao thứ hai chạm sao đầu (ngay bên dưới): phạm luật → bị hủy, mất mạng.
            var touching = level.Index(1, level.SolutionColumns[0]);
            board.Tap(touching);
            Assert.AreEqual(TileState.Cross, board.States[touching], "X không bao giờ phạm luật");
            board.Tap(touching);
            Assert.AreEqual(TileState.Cross, board.States[touching], "nước đi phạm luật bị hủy, ô trở về như trước");
            Assert.AreEqual(2, lives.Lives);

            board.Tap(touching);
            board.Tap(touching);
            board.Tap(touching);
            board.Tap(touching);
            Assert.AreEqual(0, lives.Lives);
            Assert.AreEqual(1, lost);
            Assert.IsTrue(lives.CanRevive);

            lives.Revive();
            Assert.AreEqual(1, lives.Lives);
            Assert.IsFalse(lives.IsLost);
            Assert.IsFalse(lives.CanRevive);
            lives.Dispose();
        }

        [Test]
        public void Frozen_board_ignores_moves()
        {
            var board = new DuoBoardModel(DuoGenerator.Generate(6, 1));
            var free = System.Array.IndexOf(board.Level.Givens, false);
            board.Frozen = true;
            board.Tap(free);
            Assert.AreEqual(DuoMark.Empty, board.States[free]);
            board.Frozen = false;
            board.Tap(free);
            Assert.AreEqual(DuoMark.Dot, board.States[free]);
        }

        [Test]
        public void Time_limit_runs_out_and_can_be_revived_once()
        {
            var time = new TimeLimitCondition(10);
            var lost = 0;
            time.Lost += () => lost++;
            time.Tick(6);
            Assert.IsFalse(time.IsLost);
            Assert.AreEqual("00:04", time.HudText);
            time.Tick(5);
            Assert.IsTrue(time.IsLost);
            Assert.AreEqual(1, lost);

            time.Revive();
            Assert.IsFalse(time.IsLost);
            Assert.AreEqual(TimeLimitCondition.ReviveSeconds, time.Remaining);
            Assert.IsFalse(time.CanRevive);
            Assert.AreEqual(240f, TimeLimitCondition.LimitFor(8));
        }

        [Test]
        public void Challenge_records_track_attempts_and_wins()
        {
            var facade = new ChallengeFacade(new MemoryStorage(), new EventBus());
            var day = new DateId(20261201);
            facade.RecordLoss("stars", day, ChallengeType.ThreeLives);
            facade.RecordWin("stars", day, ChallengeType.ThreeLives, 120);
            facade.RecordWin("stars", day, ChallengeType.ThreeLives, 90);

            var record = facade.Get("stars", day, ChallengeType.ThreeLives);
            Assert.IsTrue(record.Won);
            Assert.AreEqual(3, record.Attempts);
            Assert.AreEqual(90f, record.BestSeconds);
            Assert.AreEqual(1, facade.TotalWins);
            Assert.IsNull(facade.Get("duo", day, ChallengeType.ThreeLives));
        }

        [Test]
        public void Challenge_levels_change_daily_and_use_the_challenge_tier()
        {
            var stars = new StarsGame();
            var timeAttack = ChallengeDefinition.All[0];
            var today = stars.LevelFor(LevelRequest.Challenge(new DateId(20261201), (int)timeAttack.Type, timeAttack.Tier));
            var again = stars.LevelFor(LevelRequest.Challenge(new DateId(20261201), (int)timeAttack.Type, timeAttack.Tier));
            var tomorrow = stars.LevelFor(LevelRequest.Challenge(new DateId(20261202), (int)timeAttack.Type, timeAttack.Tier));

            CollectionAssert.AreEqual(today.Regions, again.Regions);
            CollectionAssert.AreNotEqual(today.Regions, tomorrow.Regions);
            Assert.AreEqual(stars.TrainingTiers[timeAttack.Tier].Size, today.Size);
            var grade = PuzzleGrader.Grade(new StarsBoardModel(today));
            Assert.IsTrue(stars.TrainingTiers[timeAttack.Tier].Accepts(grade), $"grade {grade}");
        }
    }
}
