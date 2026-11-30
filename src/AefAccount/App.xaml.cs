using System.IO;
using System.Windows;
using System.Windows.Threading;
using AefAccount.Localization;
using AefAccount.Services;

namespace AefAccount;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            AppLog.Error("appdomain", args.ExceptionObject as Exception ?? new Exception("unknown"));
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            var failures = args.Exception.Flatten().InnerExceptions;
            if (failures.Any(failure => failure is not OperationCanceledException))
                AppLog.Error("task", args.Exception);
            args.SetObserved();
        };
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        // Арт ищем до создания MainWindow: биндинги карточек читают OperatorArt сразу.
        var artDir = e.Args
            .FirstOrDefault(arg => arg.StartsWith("--art-dir=", StringComparison.OrdinalIgnoreCase))
            ?.Split('=', 2)[1];
        ArtPack.Initialize(artDir);
        ContentCatalog.Initialize();
        var artCacheRoot = Path.Combine(DataService.FindRepoRoot(), "data", "art_cache");
        OperatorArt.Initialize(artCacheRoot);
        OperatorArtCache.Initialize(artCacheRoot);

        base.OnStartup(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var path = AppLog.Error("dispatcher", e.Exception);
        e.Handled = true;

        try
        {
            if (MainWindow is AefAccount.MainWindow window)
            {
                window.ViewModel.SetStatus(L.T("crash_logged", path ?? "-"), true);
            }
            else
            {
                MessageBox.Show(
                    L.T("crash_message", path ?? "-"),
                    L.T("crash_title"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
        catch (Exception)
        {
            // The log is the last resort; never throw from the handler.
        }
    }
}
