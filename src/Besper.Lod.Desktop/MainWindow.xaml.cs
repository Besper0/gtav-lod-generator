using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;

namespace Besper.Lod.Desktop;

public partial class MainWindow : Window
{
    public ObservableCollection<FileResult> Results { get; } = new();
    public ICollectionView ResultsView { get; }
    private CancellationTokenSource? cancellation;
    private string? lastOutput, lastErrors;
    private Dictionary<IssueKind, DeliveryTarget> routingRules = Issues.All.ToDictionary(d => d.Kind, d => d.DefaultTarget);
    private static string PreferencesPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BesperLodTool", "routing.json");
    private bool uiReady, loadingReport;
    private int operation;
    private const string EmptyDetail = "Hata ve uyarıların tamamını görmek için listeden bir dosya seç.";

    public MainWindow()
    {
        ResultsView = CollectionViewSource.GetDefaultView(Results);
        InitializeComponent();
        DataContext = this;
        ResultsView.Filter = item => item is FileResult r && ResultDisplay.Matches(r,
            (StatusFilter.SelectedItem as ComboBoxItem)?.Tag as string, SearchResults.Text);
        uiReady = true;
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        MinHeight = Math.Min(MinHeight, SystemParameters.WorkArea.Height);
        SettingsScroll.MaxHeight = Math.Max(170, Math.Min(400, SystemParameters.WorkArea.Height * .42));
        UpdateResults();
        LoadRouting();
        UpdateRoutingSummary();
    }

    private void FilterChanged(object sender, SelectionChangedEventArgs e) => RefreshResults();
    private void SearchChanged(object sender, TextChangedEventArgs e) => RefreshResults();
    private void RefreshResults()
    {
        if (!uiReady) return;
        ResultsView.Refresh();
        UpdateResults();
    }
    private void UpdateResults()
    {
        if (!uiReady) return;
        var visible = ResultsView.Cast<FileResult>().ToArray();
        int errors = Results.Count(r => r.Status == "Hata");
        ResultsSummary.Text = Results.Count == 0 ? "Henüz sonuç yok. İşlemi başlat veya bir rapor aç." :
            $"{visible.Length} / {Results.Count} gösteriliyor · {errors} hata · {Results.Count(r => r.Status == "Zorlandı")} zorlandı · {Results.Count(r => r.Status == "Hedef sınırlı")} hedef sınırlı · {Results.Count(r => r.Status == "Tamamlandı")} tamamlandı · {Results.Count(r => r.Status == "Atlandı")} atlandı";
        CopyErrors.IsEnabled = errors > 0;
        if (ResultsGrid.SelectedItem is not FileResult selected || !visible.Contains(selected))
            ResultsGrid.SelectedItem = visible.FirstOrDefault();
        if (ResultsGrid.SelectedItem == null) ShowDetail();
    }
    private void ResultSelected(object sender, SelectionChangedEventArgs e)
    {
        if (uiReady) ShowDetail();
    }
    private void ShowDetail()
    {
        var selected = ResultsGrid.SelectedItem as FileResult;
        DetailText.Text = selected == null ? EmptyDetail : ResultDisplay.Format(selected);
        DetailText.ScrollToHome();
        CopySelected.IsEnabled = selected != null;
    }
    private void CopyText(string text)
    {
        try { Clipboard.SetText(text); }
        catch (Exception ex) { MessageBox.Show(this, "Panoya kopyalanamadı. Tekrar deneyebilirsin.\n" + ex.Message,
            "Kopyalama", MessageBoxButton.OK, MessageBoxImage.Information); }
    }
    private void CopyCurrentDetail(object sender, RoutedEventArgs e)
    {
        if (ResultsGrid.SelectedItem is FileResult selected) CopyText(ResultDisplay.Format(selected));
    }
    private void CopyAllErrors(object sender, RoutedEventArgs e) => CopyText(ResultDisplay.FormatErrors(Results));
    private void ResetResults()
    {
        Results.Clear();
        SearchResults.Clear(); StatusFilter.SelectedIndex = 0;
        RefreshResults();
    }
    private void FocusErrors()
    {
        if (Results.Any(r => r.Status == "Hata") && StatusFilter.SelectedIndex == 0 && string.IsNullOrWhiteSpace(SearchResults.Text))
            StatusFilter.SelectedItem = StatusFilter.Items.Cast<ComboBoxItem>().First(item => (string?)item.Tag == "Hata");
        UpdateResults();
    }
    private async void ReadSavedReport(object sender, RoutedEventArgs e)
    {
        if (cancellation != null || loadingReport) return;
        var dialog = new OpenFileDialog { Title = "Önceki LOD raporunu aç", Filter = "LOD raporu (*.json)|*.json", CheckFileExists = true };
        if (dialog.ShowDialog(this) != true) return;
        loadingReport = true; OpenReport.IsEnabled = false; Start.IsEnabled = false; Settings.IsEnabled = false;
        try
        {
            var report = await Task.Run(() => ResultDisplay.ReadReport(dialog.FileName));
            ResetResults();
            using (ResultsView.DeferRefresh()) foreach (var file in report.Files) Results.Add(file);
            Settings.IsExpanded = false;
            FocusErrors();
            lastOutput = Path.GetDirectoryName(dialog.FileName);
            OpenOutput.IsEnabled = true;
            lastErrors = report.ErrorFolder; OpenErrors.IsEnabled = lastErrors != null && Directory.Exists(lastErrors);
            Progress.Value = 0;
            Status.Text = $"Rapor yüklendi · {report.Files.Count} dosya · sürüm {report.Version}{(report.Cancelled ? " · durdurulmuş işlem" : "")}. Modeller yeniden işlenmedi.";
        }
        catch (Exception ex) { MessageBox.Show(this, "Rapor açılamadı.\n" + ex.Message, "Rapor aç", MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally { loadingReport = false; OpenReport.IsEnabled = true; Start.IsEnabled = true; Settings.IsEnabled = true; }
    }
    private void ChooseInput(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "YDD dosyalarının bulunduğu klasör" };
        if (dialog.ShowDialog(this) != true) return;
        InputFolder.Text = dialog.FolderName;
        if (string.IsNullOrWhiteSpace(OutputFolder.Text))
            OutputFolder.Text = Path.TrimEndingDirectorySeparator(dialog.FolderName) + "_LOD";
    }
    private void ChooseOutput(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Üretilen YDD dosyalarının kaydedileceği klasör" };
        if (dialog.ShowDialog(this) == true) OutputFolder.Text = dialog.FolderName;
    }
    private void ChooseErrors(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Hatalı modellerin ayrılacağı klasör" };
        if (dialog.ShowDialog(this) == true) ErrorFolder.Text = dialog.FolderName;
    }
    private void UpdateRoutingSummary() => RoutingSummary.Text = $"{routingRules.Count(p => p.Value == DeliveryTarget.Errors)} tür hata klasörüne · {routingRules.Count(p => p.Value == DeliveryTarget.Output)} tür çıktıya";
    private void LoadRouting()
    {
        try
        {
            if (!File.Exists(PreferencesPath)) return;
            var saved = JsonSerializer.Deserialize<RoutingOptions>(File.ReadAllText(PreferencesPath));
            saved?.Validate();
            if (saved?.Rules != null) foreach (var pair in saved.Rules) routingRules[pair.Key] = pair.Value;
        }
        catch (Exception) { Status.Text = "Kaydedilmiş ayıklama kuralları okunamadı; varsayılanlar kullanılıyor."; }
    }
    private void EditRouting(object sender, RoutedEventArgs e)
    {
        var dialog = new RoutingWindow(routingRules) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        routingRules = dialog.SelectedRules; UpdateRoutingSummary();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PreferencesPath)!);
            string temp = PreferencesPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try { File.WriteAllText(temp, JsonSerializer.Serialize(new RoutingOptions(Rules: routingRules))); File.Move(temp, PreferencesPath, true); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        catch (Exception ex) { MessageBox.Show(this, "Kurallar bu oturumda uygulanacak, ancak sonraki açılış için kaydedilemedi.\n" + ex.Message, "Ayıklama kuralları"); }
    }
    private void ShowErrors(object sender, RoutedEventArgs e)
    {
        if (lastErrors != null && Directory.Exists(lastErrors)) Process.Start(new ProcessStartInfo(lastErrors) { UseShellExecute = true });
    }
    private void MergeChanged(object sender, RoutedEventArgs e)
    {
        if (MergeDistance != null) MergeDistance.IsEnabled = MergeEnabled.IsChecked == true;
    }
    private void ForceChanged(object sender, RoutedEventArgs e)
    {
        bool force = ForceTarget.IsChecked == true;
        MaxError.IsEnabled = !force; HairMode.IsEnabled = !force;
    }
    private async void StartBatch(object sender, RoutedEventArgs e)
    {
        if (cancellation != null || loadingReport) return;
        try
        {
            float Percent(string value) => float.Parse(value.Trim().Replace(',', '.'), CultureInfo.InvariantCulture) / 100;
            var options = new LodOptions(Percent(Medium.Text), Percent(Low.Text), ForceTarget.IsChecked == true ? .02f : Percent(MaxError.Text), Replace.IsChecked == true,
                Recursive.IsChecked == true, HairMode.IsChecked == true, ForceTarget.IsChecked == true,
                MergeEnabled.IsChecked == true, MergeEnabled.IsChecked == true ?
                    float.Parse(MergeDistance.Text.Trim().Replace(',', '.'), CultureInfo.InvariantCulture) : .0001f);
            options.Validate();
            string input = InputFolder.Text.Trim(), output = OutputFolder.Text.Trim();
            var routing = new RoutingOptions(ErrorFolder.Text.Trim(), new(routingRules));
            BatchRunner.ValidateFolders(input, output, ResultRouter.ResolveErrorFolder(output, routing));
            ResetResults(); Progress.Value = 0;
            cancellation = new CancellationTokenSource();
            int currentOperation = ++operation;
            Settings.IsExpanded = false; Settings.IsEnabled = false; Start.IsEnabled = false; Stop.IsEnabled = true;
            OpenOutput.IsEnabled = false; OpenErrors.IsEnabled = false; OpenReport.IsEnabled = false;
            Status.Text = "YDD dosyaları taranıyor…";
            var progress = new Progress<BatchProgress>(p => {
                if (operation != currentOperation) return;
                Progress.Value = p.Total == 0 ? 0 : p.Completed * 100.0 / p.Total;
                Status.Text = $"{p.Completed} / {p.Total} dosya · {p.File}";
                if (p.Result != null) { Results.Add(p.Result); UpdateResults(); }
            });
            var token = cancellation.Token;
            var result = await Task.Run(() => new BatchRunner().Run(input, output, options, progress, token, routing));
            // Reconcile all results before closing progress delivery; queued callbacks must not add duplicates.
            ++operation;
            Results.Clear();
            using (ResultsView.DeferRefresh()) foreach (var file in result.Files) Results.Add(file);
            lastOutput = output; OpenOutput.IsEnabled = true;
            lastErrors = result.ErrorFolder; OpenErrors.IsEnabled = lastErrors != null && Directory.Exists(lastErrors);
            int outCount = result.Files.Count(f => f.Delivery is { Target: DeliveryTarget.Output, State: "Kopyalandı" });
            int originals = result.Files.Count(f => f.Delivery is { Target: DeliveryTarget.Output, State: "Kopyalandı", Kind: "Orijinal kopyalandı" });
            int isolated = result.Files.Count(f => f.Delivery is { Target: DeliveryTarget.Errors, State: "Kopyalandı" });
            int errors = result.Files.Count(f => f.Status == "Hata");
            Status.Text = $"{(result.Cancelled ? "Durduruldu" : "Tamamlandı")} · Çıktıda {outCount} dosya ({originals} orijinal) · Hata klasöründe {isolated} · {errors} hata. Ayrıntılar aşağıda.";
            FocusErrors();
            if (!result.Cancelled) Progress.Value = 100;
        }
        catch (FormatException) { MessageBox.Show(this, "Oranlara ve merge mesafesine geçerli sayılar gir. Örnek: Medium 50, Low 20, hata 2; merge mesafesi 0.0001.", "Ayarları kontrol et", MessageBoxButton.OK, MessageBoxImage.Information); }
        catch (Exception ex) { Status.Text = "İşlem tamamlanamadı."; MessageBox.Show(this, ex.Message, "Besper LOD Tool", MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally
        {
            ++operation;
            cancellation?.Dispose(); cancellation = null;
            Settings.IsEnabled = true; Start.IsEnabled = true; Stop.IsEnabled = false; OpenReport.IsEnabled = true;
            UpdateResults();
        }
    }
    private void StopBatch(object sender, RoutedEventArgs e)
    {
        cancellation?.Cancel(); Stop.IsEnabled = false;
        Status.Text = "Durduruluyor… Devam eden geometri işlemi bitince duracak.";
    }
    private void ShowOutput(object sender, RoutedEventArgs e)
    {
        if (lastOutput != null && Directory.Exists(lastOutput))
            Process.Start(new ProcessStartInfo(lastOutput) { UseShellExecute = true });
    }
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (cancellation == null && !loadingReport) return;
        e.Cancel = true; cancellation?.Cancel(); Stop.IsEnabled = false;
        Status.Text = loadingReport ? "Rapor yükleniyor. Tamamlanınca pencereyi kapatabilirsin." :
            "İşlem durduruluyor. Durduğunda pencereyi kapatabilirsin.";
    }
}
