using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Besper.Lod;

public sealed record LoadedReport(string Version, bool Cancelled, List<FileResult> Files, string? ErrorFolder = null);

public static class ResultDisplay
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static bool Matches(FileResult result, string? status, string? search)
    {
        bool statusMatches = status switch {
            "@Errors" => result.Delivery is { Target: DeliveryTarget.Errors, State: "Kopyalandı" },
            "@Output" => result.Delivery is { Target: DeliveryTarget.Output, State: "Kopyalandı" },
            "@OriginalOutput" => result.Delivery is { Target: DeliveryTarget.Output, Kind: "Orijinal kopyalandı", State: "Kopyalandı" },
            "@CopyFailed" => result.Delivery?.State == "Kopyalanamadı",
            null or "" => true, _ => result.Status == status };
        if (!statusMatches) return false;
        string query = search?.Trim() ?? "";
        if (query.Length == 0) return true;
        bool Has(string? value) => value?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;
        return Has(result.RelativePath) || Has(result.Status) || Has(result.Message) ||
            Has(result.Issue is {} issue ? Issues.Label(issue) : null) || Has(result.Delivery?.Path) || Has(result.Delivery?.Kind) ||
            (result.Warnings?.Any(Has) ?? false) ||
            (result.Details?.Any(g => Has(g.Note) || Has(g.Drawable) || Has(g.Level)) ?? false);
    }

    public static string Format(FileResult result)
    {
        var b = new StringBuilder();
        b.AppendLine($"Dosya: {result.RelativePath}");
        b.AppendLine($"Durum: {result.Status}");
        b.AppendLine().AppendLine("Açıklama").AppendLine(result.Message);
        if (result.Issue is {} issue) b.AppendLine("Hata / sonuç türü: " + Issues.Label(issue));
        if (result.Delivery is {} delivery)
        {
            b.AppendLine().AppendLine("Dosyanın konumu");
            b.AppendLine("Seçilen klasör: " + (delivery.Target == DeliveryTarget.Errors ? "Hata klasörü" : "Çıktı klasörü"));
            b.AppendLine("İçerik: " + delivery.Kind);
            b.AppendLine("Kopyalama: " + delivery.State);
            b.AppendLine("Yol: " + delivery.Path);
            if (!string.IsNullOrWhiteSpace(delivery.Error)) b.AppendLine("Kopyalama hatası: " + delivery.Error);
            if (delivery.Kind == "Orijinal kopyalandı" && result.Status == "Hata")
                b.AppendLine("Bu dosyada LOD üretimi tamamlanmadı. Kopyalanması modelin düzeltildiği anlamına gelmez.");
            if (delivery.Target == DeliveryTarget.Errors && result.Details is { Count: > 0 })
                b.AppendLine("Üretilen LOD çıktı klasörüne gönderilmedi; ayıklama kuralıyla orijinal model ayrıldı.");
        }
        if (result.Status == "Hata" && result.Details is not { Count: > 0 } && result.HighTriangles == 0)
            b.AppendLine().AppendLine("İşlem tamamlanamadığı için üçgen sayıları raporlanmamış.");
        else
            b.AppendLine().AppendLine($"Üçgenler: High {N(result.HighTriangles)}  |  Medium {N(result.MediumTriangles)}  |  Low {N(result.LowTriangles)}");
        if (result.Warnings is { Count: > 0 })
        {
            b.AppendLine().AppendLine("Kaynak uyarıları");
            foreach (string warning in result.Warnings.Where(w => !string.IsNullOrWhiteSpace(w))) b.AppendLine("• " + warning);
        }
        if (result.Details is { Count: > 0 })
        {
            b.AppendLine().AppendLine("Geometri ayrıntıları (indeksler 0'dan başlar)");
            foreach (var g in result.Details)
            {
                b.AppendLine().AppendLine($"{g.Drawable} / {g.Level} / model {g.Model} / geometri {g.Geometry}");
                b.AppendLine($"Üçgen: {N(g.BeforeTriangles)} → {N(g.AfterTriangles)}  |  Hedef: {N(g.TargetTriangles)}");
                b.AppendLine($"Sonuç: {(g.AfterTriangles <= g.TargetTriangles ? "Hedefe ulaşıldı" : "Hedefe ulaşılamadı")}");
                b.AppendLine($"Çıktı vertex: {N(g.AfterVertices)}  |  Kemik nedeniyle kilitli vertex: {N(g.BoneLockedVertices)}");
                b.AppendLine($"Yöntem: {MethodLabel(g.Method)}");
                string error = !g.ErrorMeasured || !float.IsFinite(g.Error) ? "Ölçülmedi; sıfır hata anlamına gelmez."
                    : (g.Error * 100).ToString("0.######", Turkish) + "%" +
                    (g.Method?.StartsWith("Forced", StringComparison.Ordinal) == true ? " (yalnızca konum hatası; kalite sınırı uygulanmadı)" : " (sadeleştirme ölçüsü)");
                b.AppendLine("Hata ölçüsü: " + error);
                if (g.Merge is { } merge)
                {
                    b.AppendLine($"Merge mesafesi: {merge.Distance.ToString("G", Turkish)} (model birimi)");
                    b.AppendLine($"Merge kullanılan vertex: {N(merge.BeforeVertices)} → {N(merge.AfterVertices)}");
                    b.AppendLine($"Ortak konumda toplanan kayıt: {N(merge.JoinedPositions)} | Yeri değişen: {N(merge.MovedVertices)}");
                    b.AppendLine($"Korunan UV/normal/renk ayrımı: {N(merge.PreservedSeams)} | Temizlenen sıfır alanlı üçgen: {N(merge.RemovedTriangles)}");
                    b.AppendLine($"En büyük merge hareketi: {merge.MaxMovement.ToString("G6", Turkish)} model birimi.");
                    b.AppendLine("Merge yalnızca bu LOD kopyasına uygulandı. High değiştirilmedi. Sadeleştirme hata ölçüsü merge hareketini içermez.");
                }
                if (!string.IsNullOrWhiteSpace(g.Note)) b.AppendLine("Not: " + g.Note);
            }
        }
        return b.ToString().TrimEnd();
    }

    public static string FormatErrors(IEnumerable<FileResult> results)
    {
        var errors = results.Where(r => r.Status == "Hata").ToArray();
        return errors.Length == 0 ? "Hata kaydı yok." :
            $"Hata veren dosyalar: {errors.Length}\n\n" + string.Join("\n\n", errors.Select(Format));
    }

    private static string N(long value) => value.ToString("N0", Turkish);
    private static string MethodLabel(string? method) => method switch
    {
        null or "" or "Standard" => "Standart / saç modu",
        "MergeOnly" or "ForcedMergeOnly" => "Merge temizliği; ek sadeleştirme gerekmedi",
        "PropStandard" => "YDR · Standart",
        "PropAdaptive" => "YDR · Otomatik ayrık yüzey",
        "ForcedSimplify" => "Zorlamalı sadeleştirme",
        "ForcedCluster" => "Zorlamalı kümelendirme",
        "ForcedFaceSelection" => "Son çare yüz silme",
        _ => method
    };

    public static LoadedReport ReadReport(string path)
    {
        // Read-only: report paths and contents never become model-processing commands.
        using var stream = File.OpenRead(path);
        if (stream.Length > 64L * 1024 * 1024) throw new InvalidDataException("Rapor 64 MiB görüntüleme sınırını aşıyor.");
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        JsonElement Property(string name)
        {
            if (root.ValueKind == JsonValueKind.Object)
                foreach (var p in root.EnumerateObject()) if (p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return p.Value;
            return default;
        }
        var filesNode = Property("files");
        if (filesNode.ValueKind != JsonValueKind.Array) throw new InvalidDataException("Bu dosyada LOD sonuç listesi (files) bulunamadı.");
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var files = new List<FileResult>();
        foreach (var node in filesNode.EnumerateArray())
        {
            var item = node.Deserialize<FileResult>(options);
            if (item == null || string.IsNullOrWhiteSpace(item.RelativePath) || string.IsNullOrWhiteSpace(item.Status) ||
                item.Details?.Any(g => g == null) == true ||
                (item.Issue is {} issue && !Enum.IsDefined(issue)) || (item.Delivery is {} delivery && !Enum.IsDefined(delivery.Target)))
                throw new InvalidDataException($"Raporun {files.Count + 1}. kaydı eksik veya geçersiz.");
            files.Add(item);
        }
        string? errorFolder = null;
        var routing = Property("routing");
        if (routing.ValueKind == JsonValueKind.Object)
            foreach (var p in routing.EnumerateObject())
                if (p.Name.Equals("ErrorFolder", StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.String)
                    errorFolder = p.Value.GetString();
        var version = Property("version");
        return new(version.ValueKind == JsonValueKind.String ? version.GetString() ?? "bilinmiyor" : "bilinmiyor",
            Property("cancelled").ValueKind == JsonValueKind.True, files, errorFolder);
    }
}
