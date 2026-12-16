using Besper.Lod;
using Besper.Lod.Desktop;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

// Run on Windows: dotnet run --project tests/DesktopLanguageChecks/Checks.csproj
// Tests real WPF columns, including an empty grid, language switching, and saved-language startup.
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        string preference=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BesperLodTool","language.json");
        byte[]? original=File.Exists(preference)?File.ReadAllBytes(preference):null;
        string themePreference=Path.Combine(Path.GetDirectoryName(preference)!,"theme.json");
        byte[]? originalTheme=File.Exists(themePreference)?File.ReadAllBytes(themePreference):null;
        string fixture=Path.Combine(Path.GetTempPath(),"BesperDesktop_"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fixture);
        var app=new App();app.InitializeComponent();app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        MainWindow? window=null;
        int checks=0;
        void Check(bool value,string message){if(!value)throw new Exception(message);checks++;}
        void Headers(DataGrid grid,LocaleCatalog c,string[] keys)
        {
            Check(grid.Columns.Count==keys.Length,"Column count");
            for(int i=0;i<keys.Length;i++)Check(Equals(grid.Columns[i].Header,c.T(keys[i])),c.Code+": "+keys[i]);
        }
        try
        {
            LocaleCatalog.SavePreference(preference,"tr");
            window=new MainWindow();window.Show();
            Check(((Grid)window.FindName("ResultsPanel")).Visibility==Visibility.Collapsed,"Initial results and details hidden");
            Check(((Expander)window.FindName("SourceStep")).IsExpanded&&!((Expander)window.FindName("OutputStep")).IsEnabled,"Only source is available initially");
            void Click(string name) => ((Button)window.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var enableMedium = (CheckBox)window.FindName("EnableMedium");
            var enableLow = (CheckBox)window.FindName("EnableLow");
            Check(enableMedium.IsChecked == true && enableLow.IsChecked == true, "Both levels enabled by default");
            enableMedium.IsChecked = false;
            Check(!((TextBox)window.FindName("Medium")).IsEnabled && ((TextBox)window.FindName("Low")).IsEnabled, "Medium disabled independently");
            enableLow.IsChecked = false;
            Check(!((TextBox)window.FindName("Low")).IsEnabled && !((Button)window.FindName("Start")).IsEnabled, "No levels blocks start");
            enableMedium.IsChecked = enableLow.IsChecked = true;
            var beforeColor=((System.Windows.Media.SolidColorBrush)window.Background).Color;
            Click("ThemeToggle");
            Check(((System.Windows.Media.SolidColorBrush)window.Background).Color!=beforeColor,"Theme changes the window surface");
            Click("ThemeToggle");
            Check(((System.Windows.Media.SolidColorBrush)window.Background).Color==beforeColor,"Theme toggles back");
            var selector=(ComboBox)window.FindName("LanguageSelector");
            var grid=(DataGrid)window.FindName("ResultsGrid");
            // Regression: a bound DataGrid must be able to query the view while the final
            // results replace progress rows (and while a saved report is populated).
            for (int attempt = 0; attempt < 3; attempt++)
            {
                window.Results.Clear();
                window.Results.Add(new FileResult("previous.ydd", "Zorlandı", "previous"));
                grid.SelectedItem = window.Results[0];
                window.Results.Clear();
                for (int row = 0; row < 11; row++)
                    window.Results.Add(new FileResult($"model-{row}.ydd", "Zorlandı", "generated"));
                window.ResultsView.Refresh();
                grid.SelectedItem = window.Results[10];
                grid.UpdateLayout();
                Check(grid.Items.Count == 11 && grid.SelectedItem == window.Results[10], "Final results replacement stays readable, attempt " + attempt);
            }
            window.Results.Clear();
            var input=(TextBox)window.FindName("InputFolder");input.Text="C:\\Models\\Test";
            foreach(var language in LocaleCatalog.Languages.Concat(LocaleCatalog.Languages.Reverse()))
            {
                selector.SelectedValue=language.Code;
                window.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                var c=new LocaleCatalog(language.Code,Path.Combine(AppContext.BaseDirectory,"locales"));
                Headers(grid,c,["file","status","copy","description"]);
                Check(grid.Items.Count==0,"Empty grid headers must update without results");
                Check(input.Text=="C:\\Models\\Test","Folder value preserved");
                var rules=new RoutingWindow(Issues.All.ToDictionary(d=>d.Kind,d=>d.DefaultTarget)){Owner=window};
                rules.Show();rules.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                Headers((DataGrid)rules.FindName("RulesGrid"),c,["sendOutput","issueType","description"]);
                rules.Close();
            }
            string source=Path.Combine(fixture,"source");Directory.CreateDirectory(source);
            File.WriteAllBytes(Path.Combine(source,"invalid.ydd"),[1,2,3]);
            input.Text=source; Click("SourceNext");
            Check(((Expander)window.FindName("OutputStep")).IsExpanded,"Source confirmation opens output");
            Click("OutputNext");Check(((Expander)window.FindName("RulesStep")).IsExpanded,"Output confirmation opens rules");
            Click("RulesNext");Check(((Expander)window.FindName("OptionsStep")).IsExpanded&&((Button)window.FindName("Start")).IsEnabled,"Rules confirmation opens options");
            Check(((Grid)window.FindName("ResultsPanel")).Visibility==Visibility.Collapsed,"Configured but not started still hides results");
            Click("Start");
            Check(((Grid)window.FindName("ResultsPanel")).Visibility==Visibility.Visible,"Starting reveals results");
            var until=DateTime.UtcNow.AddSeconds(30);
            while(((Button)window.FindName("Stop")).IsEnabled&&DateTime.UtcNow<until)
            { window.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);Thread.Sleep(10); }
            Check(!((Button)window.FindName("Stop")).IsEnabled,"Batch finished within test timeout");
            window.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
            Check(window.Results.Count==1&&window.Results[0].Status=="Hata","Invalid test file is recorded without closing app");
            Click("NewBatch");
            Check(window.Results.Count==0&&input.Text==""&&((Grid)window.FindName("ResultsPanel")).Visibility==Visibility.Collapsed,"New operation hides results and clears paths");
            Check(((Expander)window.FindName("SourceStep")).IsExpanded&&!((Expander)window.FindName("OutputStep")).IsEnabled,"New operation restarts from source");
            window.Results.Add(new("test.ydd","Hata","Original error",Issue:IssueKind.Format));
            selector.SelectedValue="en";
            window.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
            Headers(grid,new LocaleCatalog("en",Path.Combine(AppContext.BaseDirectory,"locales")),["file","status","copy","description"]);
            Check(window.Results.Count==1&&window.Results[0].Status=="Hata","Language switch preserves records");
            window.Close();window=null;
            foreach(var language in LocaleCatalog.Languages)
            {
                LocaleCatalog.SavePreference(preference,language.Code);
                window=new MainWindow();window.Show();window.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                Headers((DataGrid)window.FindName("ResultsGrid"),new LocaleCatalog(language.Code,Path.Combine(AppContext.BaseDirectory,"locales")),["file","status","copy","description"]);
                window.Close();window=null;
            }
            Console.WriteLine($"PASS: {checks} Windows WPF language, theme and workflow checks.");
        }
        finally
        {
            window?.Close();
            if(original==null){if(File.Exists(preference))File.Delete(preference);}
            else File.WriteAllBytes(preference,original);
            if(originalTheme==null){if(File.Exists(themePreference))File.Delete(themePreference);}
            else File.WriteAllBytes(themePreference,originalTheme);
            if(Directory.Exists(fixture))Directory.Delete(fixture,true);
            app.Shutdown();
        }
    }
}
