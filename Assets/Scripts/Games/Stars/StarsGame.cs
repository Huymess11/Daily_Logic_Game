using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using UnityEngine;
using VContainer;

namespace DailyLogic.Games.Stars
{
    public sealed class StarsGame : IPuzzleGame
    {
        public string Id => StarsDaily.GameId;
        public string DisplayName => "Stars";

        public string Summary =>
            Loc.T("Mỗi hàng, mỗi cột và mỗi vùng màu có đúng một ngôi sao. Hai sao không được chạm nhau, kể cả theo đường chéo.");

        public string Rules =>
            Loc.T("1. Mỗi hàng có đúng một ngôi sao.\n") +
            Loc.T("2. Mỗi cột có đúng một ngôi sao.\n") +
            Loc.T("3. Mỗi vùng màu có đúng một ngôi sao.\n") +
            Loc.T("4. Hai ngôi sao không được chạm nhau, kể cả theo đường chéo.\n\n") +
            Loc.T("Mẹo: đánh X vào những ô chắc chắn không thể có sao. Khi một vùng chỉ còn một ô trống, đó là vị trí của sao.");

        public string ControlsHint => Loc.T("Chạm: X → sao → trống. Giữ và kéo để đánh X nhiều ô.");

        public int SizeFor(DateId date) => StarsDaily.SizeFor(date);

        /// <summary>Độ khó theo kỹ thuật cần dùng: 1 cơ bản, 2 bị giam một đường, 3+ nhóm bị giam / thử đặt sao.</summary>
        public IReadOnlyList<TrainingTier> TrainingTiers { get; } = new[]
        {
            new TrainingTier(Loc.T("Dễ"), Loc.T("Lưới 6×6, chỉ cần kỹ thuật cơ bản"), 6, 1, 1, 300),
            new TrainingTier(Loc.T("Vừa"), Loc.T("Lưới 7×7, cần suy luận bị giam trong một đường"), 7, 2, 2, 300),
            new TrainingTier(Loc.T("Khó"), Loc.T("Lưới 8×8, cần nhóm bị giam hoặc thử đặt sao"), 8, 3, 5, 299),
            new TrainingTier(Loc.T("Chuyên gia"), Loc.T("Lưới 9×9, cần nhóm bị giam hoặc thử đặt sao"), 9, 3, 5, 300),
        };

        public IReadOnlyList<(string title, string text)> TutorialIntro { get; } = new[]
        {
            (Loc.T("Chào mừng tới Stars"), Loc.T("Mục tiêu: đặt các ngôi sao lên lưới sao cho mỗi hàng, mỗi cột và mỗi vùng màu có đúng một ngôi sao.")),
            (Loc.T("Không được chạm nhau"), Loc.T("Hai ngôi sao không được nằm cạnh nhau, kể cả theo đường chéo.")),
            (Loc.T("Cách thao tác"), Loc.T("Chạm một ô để đánh X (chắc chắn không có sao). Chạm lần nữa để đặt sao, lần nữa để xóa. Giữ và kéo để đánh X nhiều ô một lúc.")),
            (Loc.T("Cùng giải thử"), Loc.T("Bàn này nhỏ hơn bình thường. Ở mỗi bước, ô tô nhạt là lý do, ô tô đậm là nơi bạn cần làm.")),
        };

        public string TutorialMoveHint(int value) => (TileState)value switch
        {
            TileState.Star => Loc.T("đặt sao (chạm 2 lần)"),
            TileState.Cross => Loc.T("đánh X (chạm 1 lần)"),
            _ => Loc.T("xóa"),
        };

        private static readonly TrainingTier TutorialTier = new(Loc.T("Hướng dẫn"), "", 5, 1, 1);

        public StarsLevel LevelFor(LevelRequest request)
        {
            if (request.Mode == PlayMode.Daily) return StarsDaily.ForDate(request.Date);
            if (request.Mode == PlayMode.Tutorial)
                return PuzzleGrader.FindLevel(TutorialTier, 2026, seed => StarsGenerator.Generate(5, seed), level => new StarsBoardModel(level));
            var tier = TrainingTiers[request.Tier];
            return PuzzleGrader.FindLevel(tier, PuzzleGrader.SeedFor(Id, request),
                seed => StarsGenerator.Generate(tier.Size, seed), level => new StarsBoardModel(level));
        }

        public void ConfigureSession(IContainerBuilder builder, LevelRequest request)
        {
            builder.RegisterInstance(LevelFor(request));
            builder.Register<StarsBoardModel>(Lifetime.Scoped).AsSelf().As<IPuzzleBoard>();
            builder.Register<StarsViewFactory>(Lifetime.Scoped).As<IBoardViewFactory>();
        }
    }

    public sealed class StarsViewFactory : IBoardViewFactory
    {
        private readonly StarsBoardModel _model;

        public StarsViewFactory(StarsBoardModel model) => _model = model;

        public void Create(UiFactory ui, RectTransform parent)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect("StarsBoard", parent), 6, 6, 6, 6);
            rt.gameObject.AddComponent<StarsBoardView>().Build(ui, _model);
        }
    }
}
