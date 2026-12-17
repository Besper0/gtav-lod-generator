using System.IO;
using System.Windows;
using System.Windows.Media;
namespace Besper.Lod.Desktop;
internal static class UiTheme
{
    public static bool Dark { get; private set; }
    private static string Preference => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BesperLodTool","theme.json");
    public static void Initialize() => Select(ThemePalette.Read(Preference));
    public static void Select(bool dark)
    {
        Dark=dark;
        foreach (var item in ThemePalette.Colors(dark))
        {
            var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(item.Value)); brush.Freeze();
            Application.Current.Resources["Theme."+item.Key]=brush;
        }
    }
    public static void Save() => ThemePalette.Save(Preference,Dark);
}
