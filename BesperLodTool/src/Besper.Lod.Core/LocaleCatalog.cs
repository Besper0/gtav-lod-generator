using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Besper.Lod;

public sealed record LanguageOption(string Code,string Name);
public sealed class LocaleCatalog
{
    public static readonly LanguageOption[] Languages=[new("tr","Türkçe"),new("en","English"),new("de","Deutsch"),new("fr","Français"),new("it","Italiano"),new("es","Español"),new("ru","Русский")];
    private readonly Dictionary<string,string> values;
    private readonly Dictionary<string,string> fallback;
    public string Code{get;}
    public CultureInfo Culture{get;}
    public IReadOnlyDictionary<string,string> Values=>values;
    public LocaleCatalog(string code,string? directory=null)
    {
        Code=Languages.Any(l=>l.Code==code)?code:"tr";Culture=CultureInfo.GetCultureInfo(Code);
        fallback=Embedded("en");values=new(fallback);
        foreach(var pair in Embedded(Code))values[pair.Key]=pair.Value;
        if(directory!=null)
        {
            try
            {
                string file=Path.Combine(directory,Code+".json");
                if(File.Exists(file)&&new FileInfo(file).Length<=1024*1024)
                {
                    var custom=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(file));
                    foreach(var pair in custom??[])
                        if(fallback.TryGetValue(pair.Key,out var basis)&&!string.IsNullOrWhiteSpace(pair.Value)&&Slots(pair.Value)==Slots(basis))
                        {
                            try{_ = string.Format(Culture,pair.Value,Enumerable.Repeat<object>(0,10).ToArray());values[pair.Key]=pair.Value;}catch(FormatException){}
                        }
                }
            }
            catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException){}
        }
    }
    public static string Slots(string value)=>string.Join(",",Regex.Matches(value,@"\{(\d+)(?:[^}]*)\}").Select(m=>m.Groups[1].Value).OrderBy(s=>s));
    private static Dictionary<string,string> Embedded(string code)
    {
        var a=typeof(LocaleCatalog).Assembly;string name=a.GetManifestResourceNames().Single(n=>n.EndsWith(".Locales."+code+".json",StringComparison.Ordinal));
        using var stream=a.GetManifestResourceStream(name)!;
        return JsonSerializer.Deserialize<Dictionary<string,string>>(stream)!;
    }
    public string T(string key,params object[] args)
    {
        string value=values.GetValueOrDefault(key,key);
        if(args.Length==0)return value;
        try{return string.Format(Culture,value,args);}catch(FormatException){return string.Format(Culture,fallback.GetValueOrDefault(key,key),args);}
    }
    public string State(string? value)=>value switch
    {
        "Hata"=>T("errors"),"Hedef sınırlı"=>T("limited"),"Zorlandı"=>T("forced"),"Tamamlandı"=>T("completed"),"Atlandı"=>T("skipped"),
        "Kopyalandı"=>T("copied"),"Kopyalanamadı"=>T("copyFailed"),"Orijinal kopyalandı"=>T("originalCopied"),"LOD üretildi"=>T("lodGenerated"),
        "Orijinal dosya"=>T("originalFile"),"Mevcut dosya"=>T("existingFile"),"LOD dosyası"=>"LOD",_=>value??""
    };
    public static string ReadPreference(string path)
    {
        try {var data=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(path));string code=data?.GetValueOrDefault("language")??"tr";return Languages.Any(l=>l.Code==code)?code:"tr";}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException){return "tr";}
    }
    public static void SavePreference(string path,string code)
    {
        if(!Languages.Any(l=>l.Code==code))throw new ArgumentException("Unsupported language code.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(temp,JsonSerializer.Serialize(new{language=code}));File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
