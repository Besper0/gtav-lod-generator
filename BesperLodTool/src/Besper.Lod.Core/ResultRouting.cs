using System.Text.Json.Serialization;

namespace Besper.Lod;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum IssueKind { Format, Structure, VertexLimit, BufferMismatch, Indices, VertexData, Skin,
    Unsupported, Merge, Reduction, Verification, FileAccess, ClothSkipped, ExistingLods, Limited, Forced, Other }
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DeliveryTarget { Errors, Output }
public sealed record IssueDefinition(IssueKind Kind, string Label, string Description, DeliveryTarget DefaultTarget = DeliveryTarget.Errors);
public sealed record DeliveryInfo(DeliveryTarget Target, string Kind, string Path, string State, string? Error = null);
public sealed record RoutingOptions(string? ErrorFolder = null, Dictionary<IssueKind, DeliveryTarget>? Rules = null)
{
    public DeliveryTarget For(IssueKind kind) => Rules?.GetValueOrDefault(kind, Issues.Default(kind)) ?? Issues.Default(kind);
    public void Validate()
    {
        if (Rules?.Any(p => !Enum.IsDefined(p.Key) || !Enum.IsDefined(p.Value)) == true)
            throw new ArgumentException("Ayıklama kuralı geçersiz.");
    }
}
public static class Issues
{
    public static readonly IssueDefinition[] All = [
        new(IssueKind.Format,"Dosya biçimi / sürüm / boyut","Bozuk RSC7, Legacy dışı sürüm veya boyut sınırı."),
        new(IssueKind.Structure,"High / model / materyal yapısı","Eksik High veya tutarsız drawable/model/materyal."),
        new(IssueKind.VertexLimit,"Vertex sayısı sınırı","Okunabilir vertex sayısı 3–65535 dışında."),
        new(IssueKind.BufferMismatch,"Geometri / buffer sayaçları","Vertex uzunluğu, stride veya sayaçlar uyuşmuyor."),
        new(IssueKind.Indices,"Üçgen indeksleri","Eksik, üçlü olmayan veya sınır dışı indeksler."),
        new(IssueKind.VertexData,"Konum / UV / normal verisi","Eksik vertex verisi, NaN veya sonsuz değerler."),
        new(IssueKind.Skin,"Kemik / ağırlık verisi","Kemik paleti, ağırlık veya skin düzeni sorunu."),
        new(IssueKind.Unsupported,"Desteklenmeyen vertex / akış yapısı","Özel düzen, buffer bayrağı veya farklı ikincil akış."),
        new(IssueKind.Merge,"Merge işlemi","Birleştirme sonrası boş/geçersiz geometri."),
        new(IssueKind.Reduction,"Sadeleştirme işlemi","Geçersiz azaltma/eşleme sonucu veya sağlanamayan zorlamalı hedef."),
        new(IssueKind.Verification,"Kaydetme / yeniden açma doğrulaması","Üretilen dosya kaydedilemiyor, yeniden açılamıyor veya veriler eşleşmiyor."),
        new(IssueKind.FileAccess,"Dosya okuma / yazma / erişim","İzin, erişim, kilit, disk veya dosya sistemi sorunu."),
        new(IssueKind.ClothSkipped,"YLD nedeniyle atlandı","Kumaş fiziği koruması nedeniyle işlenmeyen YDD."),
        new(IssueKind.Other,"Diğer hatalar","Yukarıdakilere girmeyen üretim hataları."),
        new(IssueKind.Limited,"Hedef sınırlı","LOD üretildi; bazı parçalar hedef orana ulaşamadı.",DeliveryTarget.Output),
        new(IssueKind.Forced,"Zorlandı","LOD kalite korumaları olmadan üretildi.",DeliveryTarget.Output),
        new(IssueKind.ExistingLods,"Medium / Low zaten mevcut","Yenileme kapalı olduğu için işlem yapılmadı.",DeliveryTarget.Output)
    ];
    public static string Label(IssueKind kind) => All.First(x=>x.Kind==kind).Label;
    public static DeliveryTarget Default(IssueKind kind) => All.First(x=>x.Kind==kind).DefaultTarget;
    public static T Tag<T>(T error, IssueKind kind) where T:Exception { error.Data["BesperIssue"] = kind; return error; }
    public static IssueKind Classify(Exception error) => error.Data["BesperIssue"] is IssueKind tagged ? tagged :
        error is IOException or UnauthorizedAccessException or System.Security.SecurityException ? IssueKind.FileAccess : IssueKind.Other;
    public static T During<T>(Func<T> action, IssueKind kind)
    {
        try { return action(); }
        catch(Exception ex) when(ex is not (OperationCanceledException or OutOfMemoryException)) { throw Tag(ex,kind); }
    }
    public static IssueKind? ForResult(FileResult result) => result.Issue ?? result.Status switch
    {
        "Hedef sınırlı" => IssueKind.Limited, "Zorlandı" => IssueKind.Forced, "Hata" => IssueKind.Other, _ => null
    };
}

public static class ResultRouter
{
    public static string ResolveErrorFolder(string output, RoutingOptions options) => Path.GetFullPath(
        string.IsNullOrWhiteSpace(options.ErrorFolder) ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(output))+"_Hatalar" : options.ErrorFolder);
    public static void NoLinks(string path)
    {
        var current=Path.GetFullPath(path);
        while(true)
        {
            if ((File.Exists(current)||Directory.Exists(current)) && (File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Bağlantı / junction içeren hedefe kopyalanmadı.");
            string? parent=Path.GetDirectoryName(current); if(string.IsNullOrEmpty(parent)||parent==current)break; current=parent;
        }
    }
    public static string Destination(string root,string relative)
    {
        if(Path.IsPathRooted(relative))throw new ArgumentException("Göreli dosya yolu bekleniyor.");
        string fullRoot=Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        string full=Path.GetFullPath(Path.Combine(fullRoot,relative));
        if(!full.StartsWith(fullRoot+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Dosya yolu hedef klasörünün dışında.");
        NoLinks(full);return full;
    }
    // Temp and final file share a directory: cancellation/copy errors never leave a partial final YDD.
    public static void CopyAtomic(string source,string destination,CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested(); NoLinks(source); NoLinks(destination);
        if(File.Exists(destination)||Directory.Exists(destination))throw new IOException("Hedef dosya zaten var; üzerine yazılmadı.");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!); NoLinks(destination);
        string temp=destination+"."+Guid.NewGuid().ToString("N")+".copytmp";
        try
        {
            using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                var buffer=new byte[1024*1024];int read;
                while((read=input.Read(buffer))>0){cancellation.ThrowIfCancellationRequested();output.Write(buffer,0,read);}
                output.Flush(true);
            }
            if (destination.EndsWith(".ydr", StringComparison.OrdinalIgnoreCase))
            {
                // Verify the exact copy before making it visible, including on network drives.
                using var src = File.OpenRead(source);
                using var dst = File.OpenRead(temp);
                if (src.Length != dst.Length || !System.Security.Cryptography.SHA256.HashData(src)
                    .SequenceEqual(System.Security.Cryptography.SHA256.HashData(dst)))
                    throw new IOException("YDR kopyası kaynakla eşleşmiyor.");
            }
            cancellation.ThrowIfCancellationRequested();NoLinks(destination);File.Move(temp,destination,false);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public static FileResult Deliver(FileResult result,string original,string? generated,string output,string errors,
        RoutingOptions options,CancellationToken cancellation)
    {
        var issue=Issues.ForResult(result);
        var target=issue is {} kind?options.For(kind):DeliveryTarget.Output;
        bool useGenerated=target==DeliveryTarget.Output && generated!=null;
        string kindLabel=useGenerated?"LOD üretildi":"Orijinal kopyalandı";
        string destination=Path.Combine(target==DeliveryTarget.Output?output:errors,result.RelativePath);
        try
        {
            destination=Destination(target==DeliveryTarget.Output?output:errors,result.RelativePath);
            CopyAtomic(useGenerated?generated!:original,destination,cancellation);
            return result with { Issue=issue,Delivery=new(target,kindLabel,destination,"Kopyalandı") };
        }
        catch(OperationCanceledException){throw;}
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            return result with { Status="Hata", Issue=issue??IssueKind.FileAccess,
                Message=result.Message+" Kopyalama tamamlanamadı: "+ex.Message,
                Delivery=new(target,useGenerated?"LOD dosyası":"Orijinal dosya",destination,"Kopyalanamadı",ex.Message) };
        }
    }
}
