using Besper.Lod.Desktop;
using System.Xml.Linq;
using System.Text.RegularExpressions;
int checks=0;
void Check(bool value,string why){if(!value)throw new Exception(why);checks++;}
void Rejected(Action action,string why){try{action();}catch(InvalidOperationException){checks++;return;}throw new Exception(why);}
var f=new SetupFlow();
Check(!f.ResultsVisible&&!f.CanStart&&f.Active==SetupStage.Source,"Initial screen hides results");
Rejected(f.Begin,"Cannot start before configuration");
Rejected(()=>f.Continue(SetupStage.Rules),"Cannot skip to options");
f.Visit(SetupStage.Options);Check(f.Active==SetupStage.Source,"Locked section cannot be opened");
f.Continue(SetupStage.Source);Check(f.Active==SetupStage.Output&&!f.CanStart&&!f.ResultsVisible,"Source opens only output");
f.Continue(SetupStage.Output);Check(f.Active==SetupStage.Rules&&!f.CanStart,"Output opens error rules");
f.Continue(SetupStage.Rules);Check(f.Active==SetupStage.Options&&f.CanStart&&!f.ResultsVisible,"Ready still hides results");
f.Visit(SetupStage.Source);Check(f.Active==SetupStage.Source&&f.CanStart,"Can revisit an earlier step without editing");
f.Edit(SetupStage.Output);Check(!f.CanStart&&f.Unlocked==SetupStage.Output,"Changed output invalidates later confirmation");
f.Continue(SetupStage.Output);f.Continue(SetupStage.Rules);f.Begin();
Check(f.ResultsVisible&&!f.CanStart,"Only actual start reveals results");
f.Edit(SetupStage.Source);Check(f.ResultsVisible,"Results cannot be changed via hidden setup fields");
Rejected(f.Begin,"Cannot launch again from results screen");
f.Reset();Check(f.Active==SetupStage.Source&&f.Unlocked==SetupStage.Source&&!f.ResultsVisible&&!f.CanStart,"Every new operation restarts all steps");
f.OpenReport();Check(f.ResultsVisible&&!f.CanStart,"Explicit report opening can show results without processing");
f.Reset();Check(!f.ResultsVisible,"New operation after report hides results");
for(int i=0;i<5;i++){f.Continue(SetupStage.Source);f.Continue(SetupStage.Output);f.Continue(SetupStage.Rules);f.Begin();f.Reset();}
Check(f.Active==SetupStage.Source&&!f.ResultsVisible,"Repeated operations do not retain unlocked stages");
string dir=Path.Combine(Path.GetTempPath(),"BesperUi_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
try
{
 string path=Path.Combine(dir,"theme.json");Check(!ThemePalette.Read(path),"Missing theme defaults to light");
 File.WriteAllText(Path.Combine(dir,"language.json"),"unchanged language");File.WriteAllText(Path.Combine(dir,"routing.json"),"unchanged rules");
 foreach(bool dark in new[]{true,false,true}){ThemePalette.Save(path,dark);Check(ThemePalette.Read(path)==dark,"Theme preference round trip");}
 foreach(string broken in new[]{"broken","[]","null","{\"theme\":\"invalid\"}"}){File.WriteAllText(path,broken);Check(!ThemePalette.Read(path),"Bad preference uses light");}
 Check(File.ReadAllText(Path.Combine(dir,"language.json"))=="unchanged language"&&File.ReadAllText(Path.Combine(dir,"routing.json"))=="unchanged rules","Theme does not overwrite other preferences");
 Check(!Directory.GetFiles(dir,"*.tmp").Any(),"Atomic save cleans temporary files");
}
finally{Directory.Delete(dir,true);}
// Contrast uses WCAG relative luminance, checks normal and selected text in each palette.
double L(string hex){var rgb=Enumerable.Range(0,3).Select(i=>Convert.ToInt32(hex.Substring(1+i*2,2),16)/255.0).Select(v=>v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4)).ToArray();return .2126*rgb[0]+.7152*rgb[1]+.0722*rgb[2];}
double Contrast(string a,string b){double x=L(a),y=L(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
foreach(bool dark in new[]{false,true})
{
 var colors=ThemePalette.Colors(dark);
 foreach(string text in new[]{"Text","Muted","Error","Warning","Accent"})
  foreach(string bg in new[]{"Page","Surface","SurfaceAlt"})Check(Contrast(colors[text],colors[bg])>=4.5,$"Contrast: {dark} {text}/{bg}");
 Check(Contrast(colors["SelectionText"],colors["Selection"])>=4.5,"Selection contrast");
 Check(Contrast(colors["OnAccent"],colors["Accent"])>=4.5,"Primary button contrast");
}
string root=Path.GetFullPath(args[0]);
var documents=Directory.GetFiles(Path.Combine(root,"src/Besper.Lod.Desktop"),"*.xaml").Select(XDocument.Load).ToArray();
XNamespace x="http://schemas.microsoft.com/winfx/2006/xaml";
var declared=documents.SelectMany(d=>d.Descendants()).Select(e=>(string?)e.Attribute(x+"Key")).Where(k=>k!=null).ToHashSet();
foreach(var doc in documents)
 foreach(var a in doc.Descendants().Attributes())
  foreach(Match m in Regex.Matches(a.Value,@"\{DynamicResource (Theme\.[^}]+)\}"))Check(declared.Contains(m.Groups[1].Value),"Missing theme resource: "+m.Groups[1].Value);
var main=documents.Single(d=>d.Root?.Attribute(x+"Class")?.Value.EndsWith("MainWindow")==true);
var result=main.Descendants().Single(e=>(string?)e.Attribute(x+"Name")=="ResultsPanel");
Check((string?)result.Attribute("Visibility")=="Collapsed","Results hidden even during XAML initialization");
foreach(string name in new[]{"ResultsGrid","DetailText","Status"})Check(result.Descendants().Any(e=>(string?)e.Attribute(x+"Name")==name),name+" must be inside initially hidden panel");
var top=main.Descendants().Single(e=>(string?)e.Attribute(x+"Name")=="ThemeToggle").Parent!;
Check(top.Elements().First().Attribute(x+"Name")?.Value=="ThemeToggle"&&top.Elements().Any(e=>(string?)e.Attribute(x+"Name")=="LanguageSelector"),"Theme button directly precedes language selection group");
foreach(string name in new[]{"Recursive","Replace","MergeEnabled","HairMode","ForceTarget"})
 Check(main.Descendants().Single(e=>(string?)e.Attribute(x+"Name")==name).Descendants().Any(e=>e.Name.LocalName=="UiIcon"),name+" has a vector icon");
Console.WriteLine($"PASS: {checks} workflow, preference, contrast and markup assertions. Not a Windows UI execution test.");
