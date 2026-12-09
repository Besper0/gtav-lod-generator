using System.IO;
using System.Windows;

namespace Besper.Lod.Desktop;

internal static class UiErrorReporter
{
    public static void Show(Window owner, string context, Exception error)
    {
        string? saved = null;
        foreach (string folder in new[] {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BesperLodTool", "logs"),
            Path.Combine(Path.GetTempPath(), "BesperLodTool", "logs") })
        {
            try
            {
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "arayuz_hatasi_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N")[..6] + ".txt");
                File.WriteAllText(path, "Besper LOD Tool 0.1.9\n" + context + "\n" + DateTime.Now.ToString("O") + "\n" + error);
                saved = path;
                break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        }
        string detail = error.GetBaseException().Message;
        MessageBox.Show(owner, UiStrings.T("windowError") + "\n\n" + detail +
            (saved == null ? "\n\n" + UiStrings.T("logFailed") : "\n\n" + UiStrings.T("log") + ":\n" + saved),
            context, MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
