using System.Text;
using System.Text.Json;

namespace Besper.Lod;

public sealed class BatchRunner
{
    public static void ValidateFolders(string input, string output, string? errors = null)
    {
        if(string.IsNullOrWhiteSpace(input)||string.IsNullOrWhiteSpace(output))throw new ArgumentException("Girdi ve çıktı klasörlerini seç.");
        var roots=new[]{input,output}.Concat(errors==null?[]:new[]{errors}).Select(p=>Path.TrimEndingDirectorySeparator(Path.GetFullPath(p))).ToArray();
        if(!Directory.Exists(roots[0]))throw new DirectoryNotFoundException("Girdi klasörü bulunamadı.");
        bool Contains(string a,string b)=>a.Equals(b,StringComparison.OrdinalIgnoreCase)||b.StartsWith(
            Path.EndsInDirectorySeparator(a)?a:a+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
        for(int i=0;i<roots.Length;i++)for(int j=i+1;j<roots.Length;j++)
            if(Contains(roots[i],roots[j])||Contains(roots[j],roots[i]))
                throw new ArgumentException("Girdi, çıktı ve hata klasörleri farklı ve iç içe olmayan klasörler olmalı.");
        foreach(string root in roots)ResultRouter.NoLinks(root);
    }

    public BatchResult Run(string input,string output,LodOptions options,IProgress<BatchProgress>? progress=null,
        CancellationToken cancellation=default,RoutingOptions? routing=null)
    {
        options.Validate();routing??=new();routing.Validate();
        // Snapshot mutable rules before processing a batch.
        routing=routing with {Rules=routing.Rules==null?null:new Dictionary<IssueKind,DeliveryTarget>(routing.Rules)};
        ValidateFolders(input,output);
        input=Path.GetFullPath(input);output=Path.GetFullPath(output);
        string errors=ResultRouter.ResolveErrorFolder(output,routing);ValidateFolders(input,output,errors);
        routing=routing with {ErrorFolder=errors};
        var enumeration=new EnumerationOptions {RecurseSubdirectories=options.Recursive,AttributesToSkip=FileAttributes.ReparsePoint,
            IgnoreInaccessible=true,ReturnSpecialDirectories=false};
        string extension=options.PropMode ? ".ydr" : ".ydd";
        var files=Directory.EnumerateFiles(input,"*",enumeration).Where(f=>Path.GetExtension(f).Equals(extension,StringComparison.OrdinalIgnoreCase))
            .OrderBy(f=>f,StringComparer.OrdinalIgnoreCase).ToArray();
        if(files.Length==0)throw new InvalidOperationException($"Bu klasörde {extension} dosyası bulunamadı.");
        Directory.CreateDirectory(output);Directory.CreateDirectory(errors);
        var results=new List<FileResult>();var processor=new YddProcessor();bool cancelled=false;
        string staging=Path.Combine(output,".besper_work_"+Guid.NewGuid().ToString("N"));
        try
        {
            foreach(string file in files)
            {
                if(cancellation.IsCancellationRequested){cancelled=true;break;}
                string relative=Path.GetRelativePath(input,file);
                progress?.Report(new(results.Count,files.Length,relative,null));
                FileResult result;string? generated=null;
                string staged=Path.Combine(staging,Guid.NewGuid().ToString("N")+extension);
                try
                {
                    string existing=Path.Combine(output,relative);
                    if(File.Exists(existing)||Directory.Exists(existing))
                    {
                        result=new(relative,"Atlandı","Çıktı dosyası zaten var; üzerine yazılmadı.",
                            Delivery:new(DeliveryTarget.Output,"Mevcut dosya",existing,"Atlandı"));
                    }
                    else
                    {
                        try
                        {
                            bool hasCloth=!options.PropMode && Directory.EnumerateFiles(Path.GetDirectoryName(file)!,"*")
                                .Any(f=>Path.GetExtension(f).Equals(".yld",StringComparison.OrdinalIgnoreCase));
                            if(hasCloth&&!options.ForceTarget)
                                result=new(relative,"Atlandı","Aynı klasörde .yld kumaş fiziği var; üretim atlandı.",Issue:IssueKind.ClothSkipped);
                            else
                            {
                                result=processor.Process(file,staged,relative,options,cancellation);
                                if(File.Exists(staged))generated=staged;
                                if(hasCloth&&options.ForceTarget&&result.Status=="Zorlandı")
                                {
                                    const string warning="YLD klasör koruması yok sayıldı. YLD fizik verisi güncellenmedi; LOD ile uyumsuz olabilir.";
                                    result=result with {Message=result.Message+" "+warning,Warnings=[..result.Warnings??[],warning]};
                                }
                            }
                        }
                        catch(OperationCanceledException){throw;}
                        catch(Exception ex)when(ex is not OutOfMemoryException){result=new(relative,"Hata",ex.Message,Issue:Issues.Classify(ex));}
                        result=ResultRouter.Deliver(result,file,generated,output,errors,routing,cancellation);
                    }
                }
                catch(OperationCanceledException){cancelled=true;break;}
                finally {if(File.Exists(staged))File.Delete(staged);}
                results.Add(result);progress?.Report(new(results.Count,files.Length,relative,result));
            }
        }
        finally {if(Directory.Exists(staging))Directory.Delete(staging,true);}
        string reportBase=Path.Combine(output,"LOD_rapor_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+"_"+Guid.NewGuid().ToString("N")[..6]);
        File.WriteAllText(reportBase+".json",JsonSerializer.Serialize(new {version="0.2.1",options,routing,cancelled,files=results},
            new JsonSerializerOptions{WriteIndented=true}),new UTF8Encoding(false));
        static string Csv(string value)
        {
            if(value.Length>0&&"=+-@\t\r".Contains(value[0]))value="'"+value;
            return "\""+value.Replace("\"","\"\"")+"\"";
        }
        var csv=new StringBuilder("Dosya;Durum;High üçgen;Medium üçgen;Low üçgen;Açıklama;Tür;Hedef;Kopyalanan;Kopyalama durumu;Dosya yolu\r\n");
        foreach(var r in results)csv.AppendLine($"{Csv(r.RelativePath)};{Csv(r.Status)};{r.HighTriangles};{r.MediumTriangles};{r.LowTriangles};{Csv(r.Message)};"+
            $"{Csv(r.Issue is {} issue?Issues.Label(issue):"")};{Csv(r.Delivery?.Target.ToString()??"")};{Csv(r.Delivery?.Kind??"")};{Csv(r.Delivery?.State??"")};{Csv(r.Delivery?.Path??"")}");
        File.WriteAllText(reportBase+".csv",csv.ToString(),new UTF8Encoding(true));
        return new(results,cancelled,reportBase+".csv",errors);
    }
}
