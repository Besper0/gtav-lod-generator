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
    private readonly SetupFlow setup = new();
    private bool syncingSteps, changingPaths;

    private void UpdateThemeButton()
    {
        ThemeIcon.Kind = UiTheme.Dark ? "Sun" : "Moon";
        string label = UiStrings.T(UiTheme.Dark ? "themeLight" : "themeDark");
        ThemeToggle.ToolTip = label;
        System.Windows.Automation.AutomationProperties.SetName(ThemeToggle, label);
    }
    private void ToggleTheme(object sender, RoutedEventArgs e)
    {
        UiTheme.Select(!UiTheme.Dark); UpdateThemeButton();
        try { UiTheme.Save(); }
        catch (Exception ex) { MessageBox.Show(this, UiStrings.T("themeSaveError") + "\n" + ex.Message,
            "Besper LOD Tool", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void RenderSetup()
    {
        if (!uiReady) return;
        bool busy = cancellation != null || loadingReport;
        syncingSteps = true;
        try
        {
            Expander[] steps = [SourceStep, OutputStep, RulesStep, OptionsStep];
            for (int i = 0; i < steps.Length; i++)
            {
                steps[i].IsEnabled = !busy && i <= (int)setup.Unlocked;
                steps[i].IsExpanded = !setup.ResultsVisible && i == (int)setup.Active;
            }
        }
        finally { syncingSteps = false; }
        Settings.Visibility = setup.ResultsVisible ? Visibility.Collapsed : Visibility.Visible;
        ResultsPanel.Visibility = setup.ResultsVisible ? Visibility.Visible : Visibility.Collapsed;
        Start.Visibility = setup.ResultsVisible ? Visibility.Collapsed : Visibility.Visible;
        Start.IsEnabled = !busy && setup.CanStart && (EnableMedium.IsChecked == true || EnableLow.IsChecked == true);
        Stop.Visibility = setup.ResultsVisible ? Visibility.Visible : Visibility.Collapsed;
        NewBatch.Visibility = setup.ResultsVisible ? Visibility.Visible : Visibility.Collapsed;
        NewBatch.IsEnabled = !busy;
        OpenErrors.Visibility = OpenOutput.Visibility = setup.ResultsVisible ? Visibility.Visible : Visibility.Collapsed;
        Settings.IsEnabled = !busy;
    }
    private void StepExpanded(object sender, RoutedEventArgs e)
    {
        if (!uiReady || syncingSteps || sender is not Expander step || !Equals(e.OriginalSource, sender)) return;
        setup.Visit((SetupStage)int.Parse((string)step.Tag, CultureInfo.InvariantCulture));
        RenderSetup();
    }
    private void ModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!uiReady) return;
        HairPanel.Visibility = FileMode.SelectedIndex == 1 ? Visibility.Collapsed : Visibility.Visible;
        PropAutoHint.Visibility = FileMode.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        FixPropDistances.Visibility = FileMode.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        string key = FileMode.SelectedIndex == 1 ? "loc.propInputHint" : "loc.inputHint";
        SourceHint.SetResourceReference(TextBlock.TextProperty, key);
        InputFolder.SetResourceReference(ToolTipProperty, key);
        InputFolder.SetResourceReference(System.Windows.Automation.AutomationProperties.NameProperty, key);
    }
    private void SourceEdited(object sender, TextChangedEventArgs e) => PathEdited(SetupStage.Source);
    private void OutputEdited(object sender, TextChangedEventArgs e) => PathEdited(SetupStage.Output);
    private void RulesEdited(object sender, TextChangedEventArgs e) => PathEdited(SetupStage.Rules);
    private void PathEdited(SetupStage stage)
    {
        if (!uiReady || changingPaths || cancellation != null || loadingReport) return;
        setup.Edit(stage); RenderSetup();
    }
    private void ContinueSource(object sender, RoutedEventArgs e) => Advance(SetupStage.Source);
    private void ContinueOutput(object sender, RoutedEventArgs e) => Advance(SetupStage.Output);
    private void ContinueRules(object sender, RoutedEventArgs e) => Advance(SetupStage.Rules);
    private void Advance(SetupStage stage)
    {
        if (cancellation != null || loadingReport || setup.ResultsVisible) return;
        try
        {
            string input = InputFolder.Text.Trim(), output = OutputFolder.Text.Trim();
            if (!Directory.Exists(input)) throw new ArgumentException(UiStrings.T("sourceMissing"));
            if (stage == SetupStage.Source && string.IsNullOrWhiteSpace(output))
            {
                changingPaths = true;
                try { OutputFolder.Text = Path.TrimEndingDirectorySeparator(input) + "_LOD"; }
                finally { changingPaths = false; }
            }
            if (stage >= SetupStage.Output) BatchRunner.ValidateFolders(input, output);
            if (stage == SetupStage.Rules)
                BatchRunner.ValidateFolders(input, output, ResultRouter.ResolveErrorFolder(output, new RoutingOptions(ErrorFolder.Text.Trim())));
            setup.Continue(stage); RenderSetup();
            // Keep the newly opened step visible when the options list is taller than the window.
            SettingsScroll.ScrollToTop();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, UiStrings.T("checkSettings"), MessageBoxButton.OK, MessageBoxImage.Information); }
    }
    private void NewOperation(object sender, RoutedEventArgs e)
    {
        if (cancellation != null || loadingReport) return;
        setup.Reset();
        changingPaths = true;
        try { InputFolder.Clear(); OutputFolder.Clear(); ErrorFolder.Clear(); }
        finally { changingPaths = false; }
        ResetResults(); lastOutput = lastErrors = null; OpenOutput.IsEnabled = OpenErrors.IsEnabled = false;
        Progress.Value = 0; SetStatus(() => UiStrings.T("ready"));
        RenderSetup(); SettingsScroll.ScrollToTop(); InputFolder.Focus();
    }
    private static string EmptyDetail => UiStrings.T("selectFile");
    private Func<string> statusMessage = () => UiStrings.T("ready");
    private void SetStatus(Func<string> message) { statusMessage = message; Status.Text = message(); }

    // DataGridColumn is outside the visual tree; update headers explicitly on every language change.
    private void UpdateColumnHeaders()
    {
        ResultsHeader0.Header = UiStrings.T("file");
        ResultsHeader1.Header = UiStrings.T("status");
        ResultsHeader2.Header = UiStrings.T("copy");
        ResultsHeader3.Header = UiStrings.T("description");
    }

    private void LanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!uiReady || LanguageSelector.SelectedItem is not LanguageOption language) return;
        var selected = ResultsGrid.SelectedItem as FileResult;
        UiStrings.Select(language.Code);
        UpdateColumnHeaders(); UpdateThemeButton();
        Language = System.Windows.Markup.XmlLanguage.GetLanguage(language.Code);
        // Recreate cells so converters refresh even though the underlying results are unchanged.
        ResultsView.Refresh();
        ResultsGrid.ItemsSource = null;
        ResultsGrid.ItemsSource = ResultsView;
        if (selected != null && ResultsView.Contains(selected)) ResultsGrid.SelectedItem = selected;
        UpdateResults(); ShowDetail(); UpdateRoutingSummary();
        Status.Text = statusMessage();
        try { UiStrings.Save(); }
        catch (Exception ex) { MessageBox.Show(this, UiStrings.T("languageSaveError") + "\n" + ex.Message,
            UiStrings.T("language"), MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    public MainWindow()
    {
        ResultsView = CollectionViewSource.GetDefaultView(Results);
        UiStrings.Initialize(); UiTheme.Initialize();
        InitializeComponent();
        UpdateThemeButton();
        UpdateColumnHeaders();
        LanguageSelector.ItemsSource = LocaleCatalog.Languages;
        LanguageSelector.SelectedValue = UiStrings.Current.Code;
        Language = System.Windows.Markup.XmlLanguage.GetLanguage(UiStrings.Current.Code);
        DataContext = this;
        ResultsView.Filter = item => item is FileResult r && LocalizedResult.Matches(r,
            (StatusFilter.SelectedItem as ComboBoxItem)?.Tag as string, SearchResults.Text, UiStrings.Current);
        uiReady = true;
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        MinHeight = Math.Min(MinHeight, SystemParameters.WorkArea.Height);
        RenderSetup();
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
        ResultsSummary.Text = Results.Count == 0 ? UiStrings.T("noResults") :
            UiStrings.T("summary", visible.Length, Results.Count, errors,
                Results.Count(r => r.Status == "Zorlandı"), Results.Count(r => r.Status == "Hedef sınırlı"),
                Results.Count(r => r.Status == "Tamamlandı"), Results.Count(r => r.Status == "Atlandı"));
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
        DetailText.Text = selected == null ? EmptyDetail : LocalizedResult.Format(selected, UiStrings.Current);
        DetailText.ScrollToHome();
        CopySelected.IsEnabled = selected != null;
    }
    private void CopyText(string text)
    {
        try { Clipboard.SetText(text); }
        catch (Exception ex) { MessageBox.Show(this, UiStrings.T("copyError") + "\n" + ex.Message,
            UiStrings.T("copy"), MessageBoxButton.OK, MessageBoxImage.Information); }
    }
    private void CopyCurrentDetail(object sender, RoutedEventArgs e)
    {
        if (ResultsGrid.SelectedItem is FileResult selected) CopyText(LocalizedResult.Format(selected, UiStrings.Current));
    }
    private void CopyAllErrors(object sender, RoutedEventArgs e) => CopyText(LocalizedResult.Errors(Results, UiStrings.Current));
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
        var dialog = new OpenFileDialog { Title = UiStrings.T("report"), Filter = UiStrings.T("report") + " (*.json)|*.json", CheckFileExists = true };
        if (dialog.ShowDialog(this) != true) return;
        loadingReport = true; RenderSetup(); LanguageSelector.IsEnabled = false; OpenReport.IsEnabled = false; Start.IsEnabled = false; Settings.IsEnabled = false;
        try
        {
            var report = await Task.Run(() => ResultDisplay.ReadReport(dialog.FileName));
            ResetResults();
            // DataGrid queries its view synchronously on collection changes; do not defer refresh here.
            foreach (var file in report.Files) Results.Add(file);
            setup.OpenReport(); RenderSetup();
            FocusErrors();
            lastOutput = Path.GetDirectoryName(dialog.FileName);
            OpenOutput.IsEnabled = true;
            lastErrors = report.ErrorFolder; OpenErrors.IsEnabled = lastErrors != null && Directory.Exists(lastErrors);
            Progress.Value = 0;
            SetStatus(() => UiStrings.T("reportLoaded", report.Files.Count, report.Version) + (report.Cancelled ? " " + UiStrings.T("reportStopped") : ""));
        }
        catch (Exception ex) { MessageBox.Show(this, UiStrings.T("reportError") + "\n" + ex.Message, UiStrings.T("report"), MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally { loadingReport = false; LanguageSelector.IsEnabled = true; OpenReport.IsEnabled = true; RenderSetup(); }
    }
    private void ChooseInput(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = UiStrings.T("input") };
        if (dialog.ShowDialog(this) != true) return;
        InputFolder.Text = dialog.FolderName;
        Advance(SetupStage.Source);
    }
    private void ChooseOutput(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = UiStrings.T("output") };
        if (dialog.ShowDialog(this) == true) { OutputFolder.Text = dialog.FolderName; Advance(SetupStage.Output); }
    }
    private void ChooseErrors(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = UiStrings.T("errorsFolder") };
        if (dialog.ShowDialog(this) == true) ErrorFolder.Text = dialog.FolderName;
    }
    private void UpdateRoutingSummary() => RoutingSummary.Text = UiStrings.T("routingSummary", routingRules.Count(p => p.Value == DeliveryTarget.Errors), routingRules.Count(p => p.Value == DeliveryTarget.Output));
    private void LoadRouting()
    {
        try
        {
            if (!File.Exists(PreferencesPath)) return;
            var saved = JsonSerializer.Deserialize<RoutingOptions>(File.ReadAllText(PreferencesPath));
            saved?.Validate();
            if (saved?.Rules != null) foreach (var pair in saved.Rules) routingRules[pair.Key] = pair.Value;
        }
        catch (Exception) { SetStatus(() => UiStrings.T("rulesLoadError")); }
    }
    private void EditRouting(object sender, RoutedEventArgs e)
    {
        Dictionary<IssueKind, DeliveryTarget>? selected = null;
        RoutingWindow? dialog = null;
        bool failed = false;
        System.Windows.Threading.DispatcherUnhandledExceptionEventHandler handleError = (_, args) =>
        {
            if (args.Exception is OutOfMemoryException or AccessViolationException) return;
            failed = true;
            args.Handled = true;
            try { dialog?.Close(); } catch { /* Keep the main window available. */ }
            UiErrorReporter.Show(this, UiStrings.T("rulesTitle"), args.Exception);
        };
        try
        {
            // Only intercept UI exceptions during this modal dialog, never batch processing.
            Dispatcher.UnhandledException += handleError;
            dialog = new RoutingWindow(routingRules) { Owner = this };
            if (dialog.ShowDialog() == true && !failed) selected = dialog.SelectedRules;
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or AccessViolationException))
        {
            failed = true;
            try { dialog?.Close(); } catch { }
            UiErrorReporter.Show(this, UiStrings.T("rulesTitle"), ex);
        }
        finally { Dispatcher.UnhandledException -= handleError; }
        if (failed || selected == null) return;
        routingRules = selected; UpdateRoutingSummary();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PreferencesPath)!);
            string temp = PreferencesPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try { File.WriteAllText(temp, JsonSerializer.Serialize(new RoutingOptions(Rules: routingRules))); File.Move(temp, PreferencesPath, true); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        catch (Exception ex) { MessageBox.Show(this, UiStrings.T("rulesSaveError") + "\n" + ex.Message, UiStrings.T("rulesTitle")); }
    }
    private void ShowErrors(object sender, RoutedEventArgs e)
    {
        if (lastErrors != null && Directory.Exists(lastErrors)) Process.Start(new ProcessStartInfo(lastErrors) { UseShellExecute = true });
    }
    private void LodSelectionChanged(object sender, RoutedEventArgs e)
    {
        if (uiReady) RenderSetup();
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
        if (cancellation != null || loadingReport || !setup.CanStart) return;
        try
        {
            float Percent(string value) => float.Parse(value.Trim().Replace(',', '.'), CultureInfo.InvariantCulture) / 100;
            bool medium = EnableMedium.IsChecked == true, low = EnableLow.IsChecked == true;
            if (!medium && !low) { MessageBox.Show(this, UiStrings.T("lodSelectionHint")); return; }
            var options = new LodOptions(medium ? Percent(Medium.Text) : .5f, low ? Percent(Low.Text) : .2f, ForceTarget.IsChecked == true ? .02f : Percent(MaxError.Text), Replace.IsChecked == true,
                Recursive.IsChecked == true, FileMode.SelectedIndex != 1 && HairMode.IsChecked == true, ForceTarget.IsChecked == true,
                MergeEnabled.IsChecked == true, MergeEnabled.IsChecked == true ?
                    float.Parse(MergeDistance.Text.Trim().Replace(',', '.'), CultureInfo.InvariantCulture) : .0001f, GenerateMedium: medium, GenerateLow: low, PropMode: FileMode.SelectedIndex == 1, FixPropDistances: FixPropDistances.IsChecked == true);
            options.Validate();
            string input = InputFolder.Text.Trim(), output = OutputFolder.Text.Trim();
            var routing = new RoutingOptions(ErrorFolder.Text.Trim(), new(routingRules));
            BatchRunner.ValidateFolders(input, output, ResultRouter.ResolveErrorFolder(output, routing));
            ResetResults(); Progress.Value = 0;
            cancellation = new CancellationTokenSource();
            int currentOperation = ++operation;
            setup.Begin(); RenderSetup(); Stop.IsEnabled = true; LanguageSelector.IsEnabled = false;
            OpenOutput.IsEnabled = false; OpenErrors.IsEnabled = false; OpenReport.IsEnabled = false;
            SetStatus(() => UiStrings.T(options.PropMode ? "propScanning" : "scanning"));
            var progress = new Progress<BatchProgress>(p => {
                if (operation != currentOperation) return;
                Progress.Value = p.Total == 0 ? 0 : p.Completed * 100.0 / p.Total;
                SetStatus(() => UiStrings.T("progress", p.Completed, p.Total, p.File));
                if (p.Result != null) { Results.Add(p.Result); UpdateResults(); }
            });
            var token = cancellation.Token;
            var result = await Task.Run(() => new BatchRunner().Run(input, output, options, progress, token, routing));
            // Reconcile all results before closing progress delivery; queued callbacks must not add duplicates.
            ++operation;
            Results.Clear();
            // Keep the view readable while DataGrid processes each collection notification.
            foreach (var file in result.Files) Results.Add(file);
            lastOutput = output; OpenOutput.IsEnabled = true;
            lastErrors = result.ErrorFolder; OpenErrors.IsEnabled = lastErrors != null && Directory.Exists(lastErrors);
            int outCount = result.Files.Count(f => f.Delivery is { Target: DeliveryTarget.Output, State: "Kopyalandı" });
            int originals = result.Files.Count(f => f.Delivery is { Target: DeliveryTarget.Output, State: "Kopyalandı", Kind: "Orijinal kopyalandı" });
            int isolated = result.Files.Count(f => f.Delivery is { Target: DeliveryTarget.Errors, State: "Kopyalandı" });
            int errors = result.Files.Count(f => f.Status == "Hata");
            SetStatus(() => UiStrings.T(result.Cancelled ? "stopped" : "completed") + " · " + UiStrings.T("batchSummary", outCount, originals, isolated, errors));
            FocusErrors();
            if (!result.Cancelled) Progress.Value = 100;
        }
        catch (FormatException) { MessageBox.Show(this, UiStrings.T("invalidNumbers"), UiStrings.T("checkSettings"), MessageBoxButton.OK, MessageBoxImage.Information); }
        catch (Exception ex) { SetStatus(() => UiStrings.T("operationFailed")); MessageBox.Show(this, UiStrings.T("operationFailed") + "\n\n" + UiStrings.T("technical") + ":\n" + ex.Message, "Besper LOD Tool", MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally
        {
            ++operation;
            cancellation?.Dispose(); cancellation = null;
            Stop.IsEnabled = false; OpenReport.IsEnabled = true; LanguageSelector.IsEnabled = true; RenderSetup();
            UpdateResults();
        }
    }
    private void StopBatch(object sender, RoutedEventArgs e)
    {
        cancellation?.Cancel(); Stop.IsEnabled = false;
        SetStatus(() => UiStrings.T("stopping"));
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
        SetStatus(() => UiStrings.T(loadingReport ? "loadingReport" : "stopping"));
    }
}
