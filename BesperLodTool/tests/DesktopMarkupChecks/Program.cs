using System.ComponentModel;
using System.Globalization;
using System.Xml.Linq;
var old = XDocument.Load(args[0]); var current = XDocument.Load(args[1]);
var converter = new DoubleConverter();
bool InvalidDouble(string value) { try { converter.ConvertFromInvariantString(value); return false; } catch(ArgumentException) { return true; } }
void Check(bool value, string name) { if(!value) throw new Exception(name); Console.WriteLine("PASS: "+name); }
var oldGrid=old.Descendants().Single(e=>e.Name.LocalName=="DataGrid");
Check(oldGrid.Attribute("RowHeight")?.Value=="Auto" && InvalidDouble("Auto"),"old explicit RowHeight value fails the Double converter");
var grid=current.Descendants().Single(e=>e.Name.LocalName=="DataGrid");
Check(grid.Attribute("RowHeight")==null,"fixed grid uses framework default auto height without converting Auto text");
Check(double.IsNaN((double)converter.ConvertFromInvariantString("NaN")!),"numeric NaN auto-height representation is valid");
foreach(var column in current.Descendants().Where(e=>e.Name.LocalName=="DataGridTextColumn"))
 Check(column.Attribute("Binding")!.Value.Contains("Mode=OneWay"),"read-only column has one-way binding: "+(column.Attribute("Header")?.Value ?? column.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value ?? "column"));
Check(current.Descendants().Single(e=>e.Name.LocalName=="DataGridCheckBoxColumn").Attribute("Binding")!.Value.Contains("Mode=TwoWay"),"rule checkbox retains editable binding");
foreach(var f in Directory.EnumerateFiles(Path.GetDirectoryName(args[1])!,"*.xaml"))
 foreach(var e in XDocument.Load(f).Descendants().Where(e=>e.Name.LocalName=="DataGrid"))
  foreach(string name in new[]{"RowHeight","MinRowHeight","ColumnHeaderHeight","RowHeaderWidth"})
   if(e.Attribute(name) is {} a && !a.Value.StartsWith("{")) Check(!InvalidDouble(a.Value),"numeric grid property converts: "+name);
Console.WriteLine("Markup/converter checks passed. This is not a Windows GUI execution test.");
