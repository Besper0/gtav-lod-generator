using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
namespace Besper.Lod.Desktop;
internal static class UiStrings
{
    public static LocaleCatalog Current{get;private set;}=new("tr");
    private static string Preference=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BesperLodTool","language.json");
    public static void Initialize()=>Select(LocaleCatalog.ReadPreference(Preference));
    public static void Select(string code)
    {
        Current=new(code,Path.Combine(AppContext.BaseDirectory,"locales"));
        CultureInfo.CurrentUICulture=Current.Culture;
        foreach(var pair in Current.Values)Application.Current.Resources["loc."+pair.Key]=pair.Value;
    }
    public static void Save()=>LocaleCatalog.SavePreference(Preference,Current.Code);
    public static string T(string key,params object[] args)=>Current.T(key,args);
}
public sealed class LocalizedValueConverter:IValueConverter
{
    public object Convert(object value,Type targetType,object parameter,CultureInfo culture)=>value is FileResult r?LocalizedResult.Summary(r,UiStrings.Current):UiStrings.Current.State(value as string);
    public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>Binding.DoNothing;
}
