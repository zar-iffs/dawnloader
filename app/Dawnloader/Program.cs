using System;
using Avalonia;
using Avalonia.Themes.Fluent;

namespace Dawnloader
{
    public class App : Application
    {
        public override void Initialize() { Styles.Add(new FluentTheme()); }
        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime d)
                d.MainWindow = new MainWindow();
            base.OnFrameworkInitializationCompleted();
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main(string[] args) { BuildApp().StartWithClassicDesktopLifetime(args); }
        public static AppBuilder BuildApp() { return AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace(); }
    }
}
