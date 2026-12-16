using System.Text.Json;
using System.IO;
namespace Besper.Lod.Desktop;

public static class ThemePalette
{
    public static IReadOnlyDictionary<string,string> Colors(bool dark) => new Dictionary<string,string>
    {
        ["Page"] = dark ? "#15161C" : "#F5F3F5",
        ["Surface"] = dark ? "#202129" : "#FFFFFF",
        ["SurfaceAlt"] = dark ? "#292A35" : "#EEEAEF",
        ["Border"] = dark ? "#494A5A" : "#D5D1D9",
        ["Text"] = dark ? "#EFEFF4" : "#26252C",
        ["Muted"] = dark ? "#B5B5C6" : "#635F6D",
        ["Accent"] = dark ? "#EF99B1" : "#8A2D46",
        ["AccentSoft"] = dark ? "#3B2933" : "#F4E5EA",
        ["OnAccent"] = dark ? "#24121A" : "#FFFFFF",
        ["Error"] = dark ? "#FFA3AB" : "#A32632",
        ["Warning"] = dark ? "#F1CF83" : "#795C00",
        ["Selection"] = dark ? "#503246" : "#F0DCE5",
        ["SelectionText"] = dark ? "#FFFFFF" : "#3E1525",
        ["Hover"] = dark ? "#343543" : "#F3EDF1"
    };
    public static bool Read(string path)
    {
        try { return JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(path))?.GetValueOrDefault("theme") == "dark"; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return false; }
    }
    public static void Save(string path,bool dark)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllText(temp,JsonSerializer.Serialize(new {theme=dark?"dark":"light"})); File.Move(temp,path,true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
