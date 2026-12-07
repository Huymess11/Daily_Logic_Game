using DailyLogic.Core.Ui;
using DailyLogic.Games;
using DailyLogic.Games.Duo;
using DailyLogic.Games.Pixel;
using DailyLogic.Games.Isles;
using DailyLogic.Games.Plumb;
using DailyLogic.Games.Recall;
using DailyLogic.Games.Rects;
using DailyLogic.Games.Slide;
using DailyLogic.Games.Stack;
using DailyLogic.Games.Stars;
using DailyLogic.Games.Sudoku;
using DailyLogic.Games.Tetra;
using DailyLogic.Games.Tint;
using DailyLogic.Games.Trail;
using DailyLogic.Games.Trio;
using DailyLogic.Meta.Achievements;
using DailyLogic.Meta.Challenges;
using DailyLogic.Meta.Gallery;
using DailyLogic.Meta.Selection;
using DailyLogic.Meta.Praise;
using DailyLogic.Meta.Games;
using DailyLogic.Meta.Progress;
using DailyLogic.Meta.Training;
using DailyLogic.Meta.Tutorials;
using DailyLogic.Meta.Ui;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace DailyLogic.App
{
    /// <summary>
    /// Tầng 2: các tính năng meta (tiến độ, streak, khởi chạy game, cửa sổ).
    /// Nằm trong scene Main; autoRun = false, InitFlow tự gọi Build().
    /// </summary>
    public sealed class MetaScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            // Danh sách trò chơi. Thêm trò mới chỉ cần thêm một dòng ở đây.
            builder.Register<StarsGame>(Lifetime.Singleton).As<IPuzzleGame>();
            builder.Register<DuoGame>(Lifetime.Singleton).As<IPuzzleGame>();
            builder.Register<PixelGame>(Lifetime.Singleton).As<IPuzzleGame>();
            builder.Register<RectsGame>(Lifetime.Singleton).As<IPuzzleGame>();
            builder.Register<PlumbGame>(Lifetime.Singleton).As<IPuzzleGame>();
            builder.Register<IslesGame>(Lifetime.Singleton).As<IPuzzleGame>();
            builder.Register<TetraGame>(Lifetime.Singleton).As<IPuzzleGame>();
            builder.Register<SudokuGame>(Lifetime.Singleton).As<IPuzzleGame>();
            builder.Register<TintGame>(Lifetime.Singleton).As<IPuzzleGame>();
            builder.Register<TrailGame>(Lifetime.Singleton).As<IPuzzleGame>();
            builder.Register<SlideGame>(Lifetime.Singleton).As<IPuzzleGame>();
            builder.Register<TrioGame>(Lifetime.Singleton).As<IPuzzleGame>();
            builder.Register<RecallGame>(Lifetime.Singleton).As<IPuzzleGame>();
            builder.Register<StackGame>(Lifetime.Singleton).As<IPuzzleGame>();

            builder.Register<ProgressFacade>(Lifetime.Singleton);
            builder.Register<TrainingFacade>(Lifetime.Singleton);
            builder.Register<ChallengeFacade>(Lifetime.Singleton);
            builder.Register<TutorialFacade>(Lifetime.Singleton);
            builder.Register<GalleryFacade>(Lifetime.Singleton);
            builder.Register<SelectionFacade>(Lifetime.Singleton);
            builder.Register<PraiseService>(Lifetime.Singleton);
            builder.Register<AchievementsFacade>(Lifetime.Singleton);
            builder.RegisterEntryPoint<AchievementsSystem>();
            builder.Register<SessionSaveService>(Lifetime.Singleton);
            builder.Register<GameLauncher>(Lifetime.Singleton);
            builder.RegisterEntryPoint<MetaFlow>();
        }
    }

    /// <summary>Tạo các cửa sổ, inject phụ thuộc cho chúng rồi mở màn hình chính.</summary>
    public sealed class MetaFlow : IStartable
    {
        private readonly IObjectResolver _resolver;
        private readonly UiService _ui;

        public MetaFlow(IObjectResolver resolver, UiService ui)
        {
            _resolver = resolver;
            _ui = ui;
        }

        public void Start()
        {
            _ui.Register(Create<HomeWindow>());
            _ui.Register(Create<GameWindow>());
            _ui.Register(Create<ResultWindow>());
            _ui.Register(Create<RulesWindow>());
            _ui.Register(Create<TrainingWindow>());
            _ui.Register(Create<ChallengeWindow>());
            _ui.Register(Create<StatisticsWindow>());
            _ui.Register(Create<SettingsWindow>());
            _ui.Register(Create<ConfirmWindow>());
            _ui.Register(Create<AchievementsWindow>());
            _ui.Register(Create<GalleryWindow>());
            _ui.Register(Create<OnboardingWindow>());
            _ui.Register(Create<SelectionWindow>());
            _ui.Register(Create<StyleWindow>());
            _ui.Open<HomeWindow>();
            // Lần đầu mở app: màn chào đè lên màn hình chính, xong thì đóng lại.
            if (!_resolver.Resolve<SelectionFacade>().OnboardingDone) _ui.Open<OnboardingWindow>();
        }

        private T Create<T>() where T : UiWindow
        {
            var go = new GameObject(typeof(T).Name, typeof(RectTransform), typeof(CanvasGroup));
            var window = go.AddComponent<T>();
            _resolver.Inject(window);
            return window;
        }
    }
}
