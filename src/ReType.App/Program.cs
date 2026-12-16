using ReType.Core.Logging;

namespace ReType.App;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        using var singleInstance = new Mutex(true, "Local\\ReType.SingleInstance", out var isFirstInstance);
        if (!isFirstInstance)
        {
            return 0;
        }

        ApplicationConfiguration.Initialize();

        // Last-resort diagnostics: a tray app has no console, so anything that
        // escapes the conversion pipeline would otherwise vanish silently.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            Log.Error("Unhandled UI thread exception", e.Exception);
            MessageBox.Show(
                $"予期しないエラーが発生しました。\n\n{e.Exception.Message}\n\n詳細はトレイメニューの「ログを開く」から確認できます。",
                "ReType", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log.Error("Unhandled domain exception", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error("Unobserved task exception", e.Exception);
            e.SetObserved();
        };

        using var context = new TrayContext();
        Application.Run(context);
        return 0;
    }
}
