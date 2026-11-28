using WhereIsMyPdf.Core.Services;

namespace WhereIsMyPdf;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ReportFatalError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
            {
                ReportFatalError(ex);
            }
        };

        try
        {
            Application.Run(new MainForm());
        }
        catch (Exception ex)
        {
            ReportFatalError(ex);
        }
    }

    private static void ReportFatalError(Exception ex)
    {
        string logPath = string.Empty;
        try
        {
            logPath = Path.Combine(AppPaths.GetDataDirectory(), "crash.log");
            File.AppendAllText(
                logPath,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}{Environment.NewLine}{new string('-', 60)}{Environment.NewLine}");
        }
        catch
        {
            // Best-effort crash logging
        }

        string details = string.IsNullOrEmpty(logPath)
            ? ex.Message
            : $"{ex.Message}\n\nDetails written to:\n{logPath}";

        try
        {
            MessageBox.Show(
                $"Where Is My PDF encountered an unexpected error:\n\n{details}",
                "Where Is My PDF — Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        catch
        {
            // Ignore if UI cannot be displayed
        }
    }
}
