using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
namespace Besper.Lod.Desktop;
public sealed class RouteRow(IssueDefinition definition,DeliveryTarget target):INotifyPropertyChanged
{
    public IssueKind Kind=>definition.Kind;
    public string Label=>UiStrings.T("issue."+definition.Kind);
    public string Description=>UiStrings.T("reason."+definition.Kind);
    private bool send=target==DeliveryTarget.Output;
    public bool SendToOutput { get=>send;set{send=value;PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(SendToOutput)));} }
    public event PropertyChangedEventHandler? PropertyChanged;
}
public partial class RoutingWindow:Window
{
    public ObservableCollection<RouteRow> Rows{get;}
    public Dictionary<IssueKind,DeliveryTarget> SelectedRules=>Rows.ToDictionary(r=>r.Kind,r=>r.SendToOutput?DeliveryTarget.Output:DeliveryTarget.Errors);
    public RoutingWindow(Dictionary<IssueKind,DeliveryTarget> rules)
    {
        Rows=new(Issues.All.Select(d=>new RouteRow(d,rules.GetValueOrDefault(d.Kind,d.DefaultTarget))));
        InitializeComponent();
        RulesHeader0.Header = UiStrings.T("sendOutput");
        RulesHeader1.Header = UiStrings.T("issueType");
        RulesHeader2.Header = UiStrings.T("description");
        DataContext=this;MinHeight=Math.Min(MinHeight,SystemParameters.WorkArea.Height);Height=Math.Min(Height,SystemParameters.WorkArea.Height);
    }
    private void Commit(){RulesGrid.CommitEdit(DataGridEditingUnit.Cell,true);RulesGrid.CommitEdit(DataGridEditingUnit.Row,true);}
    private void Defaults(object sender,RoutedEventArgs e){Commit();foreach(var row in Rows)row.SendToOutput=Issues.Default(row.Kind)==DeliveryTarget.Output;}
    private void AllErrors(object sender,RoutedEventArgs e){Commit();foreach(var row in Rows)row.SendToOutput=false;}
    private void AllOutput(object sender,RoutedEventArgs e){Commit();foreach(var row in Rows)row.SendToOutput=true;}
    private void Apply(object sender,RoutedEventArgs e){Commit();DialogResult=true;}
}
