using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using SpliceLocal.Services;
using SpliceLocal.ViewModels;
using SpliceLocal.Views;

namespace SpliceLocal
{
    public partial class App : Application
    {
        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            var db = new DatabaseService();
            var scanner = new ScannerService(db);
            var audio = new AudioAnalysisService();
            var player = new AudioPlayerService();

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.MainWindow = new MainWindow
                {
                    DataContext = new MainWindowViewModel(db, scanner, audio, player),
                };
            }

            base.OnFrameworkInitializationCompleted();
        }
    }
}
