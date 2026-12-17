using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Besper.Lod.Desktop;

// Vector strokes avoid dependence on emoji fonts or external image files.
public sealed class UiIcon : Control
{
    public static readonly DependencyProperty KindProperty=DependencyProperty.Register(nameof(Kind),typeof(string),typeof(UiIcon),new FrameworkPropertyMetadata("Folder",FrameworkPropertyMetadataOptions.AffectsRender));
    public string Kind { get => (string)GetValue(KindProperty); set => SetValue(KindProperty,value); }
    private static readonly Dictionary<string,Geometry> Shapes = new Dictionary<string,string>
    {
        ["Folder"]="M3,7 L3,19 L21,19 L21,7 L11,7 L9,4 L3,4 Z",
        ["Output"]="M3,9 L3,20 L21,20 L21,9 M12,2 L12,14 M8,10 L12,14 L16,10",
        ["Filter"]="M3,4 L21,4 L14,12 L14,20 L10,18 L10,12 Z",
        ["Options"]="M4,6 L20,6 M4,12 L20,12 M4,18 L20,18 M8,3 L8,9 M16,9 L16,15 M10,15 L10,21",
        ["Tree"]="M5,3 L5,18 L10,18 M5,8 L10,8 M11,5 L20,5 L20,11 L11,11 Z M11,15 L20,15 L20,21 L11,21 Z",
        ["Refresh"]="M19,7 C16,1 6,2 4,9 M19,3 L19,8 L14,8 M5,17 C8,23 18,22 20,15 M5,21 L5,16 L10,16",
        ["Merge"]="M2,4 L9,11 M22,4 L15,11 M12,15 L12,22 M9,3 L9,9 L3,9 M15,3 L15,9 L21,9 M9,13 A3,3 0 1 0 15,13 A3,3 0 1 0 9,13",
        ["Hair"]="M5,21 C2,11 5,3 12,3 C19,3 22,11 19,21 M9,21 C7,12 8,6 12,3 M15,21 C17,12 16,6 12,3 M12,6 L12,21",
        ["Bolt"]="M14,2 L4,14 L11,14 L9,22 L20,9 L13,9 Z",
        ["Sun"]="M8,12 A4,4 0 1 0 16,12 A4,4 0 1 0 8,12 M12,1 L12,4 M12,20 L12,23 M1,12 L4,12 M20,12 L23,12 M4,4 L6,6 M18,18 L20,20 M4,20 L6,18 M18,6 L20,4",
        ["Moon"]="M19,16 C11,19 5,12 8,4 C1,7 2,17 8,20 C13,23 19,20 21,15 Z",
        ["Plus"]="M12,4 L12,20 M4,12 L20,12",
        ["Play"]="M7,3 L21,12 L7,21 Z",
        ["Arrow"]="M3,12 L21,12 M15,6 L21,12 L15,18",
        ["Report"]="M5,2 L15,2 L20,7 L20,22 L5,22 Z M15,2 L15,7 L20,7 M8,11 L17,11 M8,15 L17,15 M8,19 L14,19",
        ["Shield"]="M12,2 L21,6 L20,14 C19,18 15,21 12,23 C9,21 5,18 4,14 L3,6 Z M8,12 L11,15 L17,9"
    }.ToDictionary(p=>p.Key,p=>Geometry.Parse(p.Value));
    static UiIcon() => ForegroundProperty.OverrideMetadata(typeof(UiIcon),new FrameworkPropertyMetadata(SystemColors.ControlTextBrush,FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));
    public UiIcon() { Width=22;Height=22;Focusable=false;IsHitTestVisible=false; }
    protected override void OnRender(DrawingContext drawing)
    {
        base.OnRender(drawing);
        if (!Shapes.TryGetValue(Kind,out var geometry)) return;
        double scale=Math.Min(ActualWidth,ActualHeight)/24;
        drawing.PushTransform(new TranslateTransform((ActualWidth-24*scale)/2,(ActualHeight-24*scale)/2));
        drawing.PushTransform(new ScaleTransform(scale,scale));
        drawing.DrawGeometry(null,new Pen(Foreground,1.6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round},geometry);
        drawing.Pop();drawing.Pop();
    }
}
