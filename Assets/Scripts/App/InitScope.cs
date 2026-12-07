using DailyLogic.Core;
using DailyLogic.Core.Storage;
using DailyLogic.Core.Ui;
using VContainer;
using VContainer.Unity;

namespace DailyLogic.App
{
    /// <summary>
    /// Tầng 1: dịch vụ nền, sống suốt app (nằm trong scene Init, scene này không bao giờ bị unload).
    /// </summary>
    public sealed class InitScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance<IStorage>(new JsonFileStorage());
            builder.Register<LocalTimeService>(Lifetime.Singleton).As<ITimeService>();
            builder.Register<EventBus>(Lifetime.Singleton);
            builder.Register<ThemeService>(Lifetime.Singleton);
            builder.Register<SettingsService>(Lifetime.Singleton);
            builder.Register<HapticsService>(Lifetime.Singleton);
            builder.Register<AudioService>(Lifetime.Singleton);
            builder.Register<FeedbackService>(Lifetime.Singleton);
            builder.Register<UiFactory>(Lifetime.Singleton);
            builder.Register<UiService>(Lifetime.Singleton);
            builder.RegisterEntryPoint<InitFlow>();
        }
    }
}
