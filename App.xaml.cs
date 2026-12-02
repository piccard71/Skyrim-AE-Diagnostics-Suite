using System;
using System.Threading.Tasks;
using System.Windows;

namespace SkyrimAutoDiag
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            // Load persisted UI language before anything else so early messages are localized too
            var startupConfig = AppConfig.LoadOrCreate();
            LocalizationService.CurrentLanguage = string.Equals(startupConfig.Language, "En", StringComparison.OrdinalIgnoreCase)
                ? AppLanguage.English
                : AppLanguage.German;

            // Verhindert, dass sich das Programm bei unerwarteten Fehlern einfach schließt
            this.DispatcherUnhandledException += (s, args) =>
            {
                MessageBox.Show(
                    string.Format(LocalizationService.Get("App_ErrorBody"), args.Exception.Message),
                    LocalizationService.Get("App_ErrorTitle"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                args.Handled = true;
            };

            TaskScheduler.UnobservedTaskException += (s, args) =>
            {
                args.SetObserved();
            };

            // Wichtig: Fenster darf sich nicht schließen, wenn der SplashScreen geschlossen wird!
            this.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            base.OnStartup(e);

            var splash = new SplashScreenWindow();
            bool? accepted = splash.ShowDialog();

            if (accepted == true)
            {
                var mainWindow = new MainWindow();
                this.MainWindow = mainWindow;
                this.ShutdownMode = ShutdownMode.OnMainWindowClose;
                mainWindow.Show();
            }
            else
            {
                Shutdown();
            }
        }
    }
}