using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;

[assembly: AvaloniaTestApplication(typeof(Dawnloader.Tests.TestApp))]
namespace Dawnloader.Tests
{
    public class TestApp : Application
    {
        public override void Initialize() { Styles.Add(new FluentTheme()); }
        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<TestApp>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}
