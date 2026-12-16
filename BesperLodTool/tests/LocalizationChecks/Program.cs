using Besper.Lod;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

int checks=0;
void Check(bool value,string message){if(!value)throw new Exception(message);checks++;}
var english=new LocaleCatalog("en");
string project=Path.GetFullPath(args[0]);
string scratch=Path.Combine(Path.GetTempPath(),"BesperLocaleChecks_"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(scratch);
try
{
    var initialCulture=CultureInfo.CurrentCulture;
    var initialUiCulture=CultureInfo.CurrentUICulture;
    var r=new FileResult("kıyafet/тест.ydd","Hata","Geometri / buffer sayıları uyuşmuyor.",Issue:IssueKind.BufferMismatch,
        Delivery:new(DeliveryTarget.Output,"Orijinal kopyalandı",Path.Combine(scratch,"çıktı.ydd"),"Kopyalandı"));
    var g=new GeometryResult("mesh","Medium",0,0,100,20,20,18,0,Method:"ForcedFaceSelection",ErrorMeasured:false,
        Merge:new(.0001f,80,60,20,20,3,5,.00007));
    var forced=new FileResult("forced.ydd","Zorlandı","Zorlamayla üretildi.",100,20,10,[g],Issue:IssueKind.Forced);
    string snapshot=JsonSerializer.Serialize(new[]{r,forced});
    var preference=Path.Combine(scratch,"language.json");
    var rules=Path.Combine(scratch,"routing.json");File.WriteAllText(rules,"original routing");
    var xamlKeys=Directory.GetFiles(Path.Combine(project,"src/Besper.Lod.Desktop"),"*.xaml")
        .SelectMany(path=>Regex.Matches(File.ReadAllText(path),@"\{DynamicResource loc\.([^}]+)\}").Select(m=>m.Groups[1].Value)).Distinct().ToArray();
    foreach(var language in LocaleCatalog.Languages)
    {
        var c=new LocaleCatalog(language.Code);
        var json=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(project,"src/Besper.Lod.Core/Locales",language.Code+".json")))!;
        Check(json.Keys.Order().SequenceEqual(english.Values.Keys.Order()),language.Code+": complete keys");
        Check(c.Code==language.Code,language.Code+": selected language");
        foreach(var pair in json)
        {
            Check(!string.IsNullOrWhiteSpace(pair.Value),language.Code+": empty "+pair.Key);
            Check(LocaleCatalog.Slots(pair.Value)==LocaleCatalog.Slots(english.Values[pair.Key]),language.Code+": placeholders "+pair.Key);
            _=string.Format(c.Culture,pair.Value,Enumerable.Repeat<object>(42,10).ToArray());
        }
        foreach(string key in xamlKeys)Check(c.Values.ContainsKey(key),language.Code+": XAML resource "+key);
        foreach(var issue in Enum.GetValues<IssueKind>())
            Check(c.Values.ContainsKey("issue."+issue)&&c.Values.ContainsKey("reason."+issue),language.Code+": category "+issue);
        string detail=LocalizedResult.Format(r,c);
        Check(detail.Contains(r.Message)&&detail.Contains(r.RelativePath)&&detail.Contains(r.Delivery!.Path),language.Code+": original diagnostics and paths preserved");
        Check(LocalizedResult.Matches(r,"Hata",c.T("issue.BufferMismatch"),c),language.Code+": translated category search");
        Check(LocalizedResult.Matches(r,"@OriginalOutput",c.State("Hata"),c),language.Code+": stable routing filter");
        Check(!LocalizedResult.Matches(r,"Zorlandı","",c),language.Code+": status filtering remains exact");
        Check(!LocalizedResult.Errors([r,forced],c).Contains("forced.ydd"),language.Code+": forced excluded from error copy");
        string forcedDetail=LocalizedResult.Format(forced,c);
        if(language.Code!="tr")
        {
            Check(forcedDetail.Contains(c.T("unmeasured")),language.Code+": unmeasured error not zero");
            Check(forcedDetail.Contains(c.T("mergeScope")),language.Code+": merge error scope retained");
            Check(forcedDetail.Contains(c.T("method.ForcedFaceSelection")),language.Code+": destructive method explicitly described");
            Check(detail.Contains(c.T("originalWarning")),language.Code+": original copying not reported as repaired");
        }
        LocaleCatalog.SavePreference(preference,language.Code);
        Check(LocaleCatalog.ReadPreference(preference)==language.Code,language.Code+": preference round trip");
        Check(File.ReadAllText(rules)=="original routing",language.Code+": rules unchanged");
        Console.WriteLine("PASS: "+language.Name+" — resources, formatting, search, error details, preferences");
    }
    Check(initialCulture.Equals(CultureInfo.CurrentCulture)&&initialUiCulture.Equals(CultureInfo.CurrentUICulture),"Catalog must not change thread cultures");
    Check(snapshot==JsonSerializer.Serialize(new[]{r,forced}),"Localization must not mutate report records");
    Check(new LocaleCatalog("xx").Code=="tr","Unknown language falls back to Turkish");
    foreach(string invalid in new[]{"{", "[]", "null", "{\"language\":null}","{\"language\":\"xx\"}"})
    {
        File.WriteAllText(preference,invalid);Check(LocaleCatalog.ReadPreference(preference)=="tr","Invalid preference fallback: "+invalid);
    }
    File.Delete(preference);Check(LocaleCatalog.ReadPreference(preference)=="tr","Missing preference fallback");
    File.WriteAllText(Path.Combine(scratch,"en.json"),"{\"language\":\"Custom language\",\"summary\":\"bad {99}\",\"progress\":\"{0}/{1} {2} {\",\"ready\":\"\"}");
    var custom=new LocaleCatalog("en",scratch);
    Check(custom.T("language")=="Custom language","Valid custom translation loaded");
    Check(custom.T("summary")==english.T("summary"),"Invalid placeholders rejected");
    Check(custom.T("progress")==english.T("progress"),"Malformed composite format rejected");
    Check(custom.T("ready")==english.T("ready"),"Empty custom value rejected");
    File.WriteAllText(Path.Combine(scratch,"en.json"),"broken");
    Check(new LocaleCatalog("en",scratch).T("language")=="Language","Broken external JSON uses embedded resources");
    File.Delete(Path.Combine(scratch,"en.json"));
    Check(new LocaleCatalog("en",scratch).T("language")=="Language","Missing external JSON uses embedded resources");
    string reportPath=Path.Combine(scratch,"report.json");
    File.WriteAllText(reportPath,JsonSerializer.Serialize(new{version="0.1.6.1",files=new[]{r,forced}}));
    var loaded=ResultDisplay.ReadReport(reportPath);
    Check(loaded.Files[0].Status=="Hata"&&loaded.Files[0].Issue==IssueKind.BufferMismatch,"Old report codes retained");
    Check(LocalizedResult.Format(loaded.Files[0],english).Contains("Geometry / buffer counts"),"Old report displayed in selected language");
    var xml=XDocument.Load(Path.Combine(project,"src/Besper.Lod.Desktop/MainWindow.xaml"));
    XNamespace x="http://schemas.microsoft.com/winfx/2006/xaml";
    Check(xml.Descendants().Any(e=>(string?)e.Attribute(x+"Name")=="LanguageSelector"&&(string?)e.Attribute("SelectionChanged")=="LanguageChanged"),"Language selector wired");
    Console.WriteLine($"PASS: {checks} localization assertions. Windows UI interaction was not executed.");
}
finally{Directory.Delete(scratch,true);}
