using Besper.Lod;
using System.Security.Cryptography;

static class ReportDisplayTests
{
    public static void Run(string root, Action<bool, string> check, Action<Action, string> reject, string? actualReport)
    {
        var error = new FileResult("folder/hair_081.ydd", "Hata", "Vertex sınırı aşıldı.\nTam hata mesajı.");
        var detail = new GeometryResult("drawable", "Low", 0, 1, 1000, 10, 10, 30, 0,
            Note: "Yüz silme ayrıntısı", Method: "ForcedFaceSelection", ErrorMeasured: false);
        var forced = new FileResult("forced.ydd", "Zorlandı", "Üretildi.", 1000, 400, 10, [detail], ["Buffer sayaç uyarısı"]);
        var limited = new FileResult("limited.ydd", "Hedef sınırlı", "Hedefe ulaşılamadı.");
        FileResult[] records = [error, forced, limited];
        var copied = ResultDisplay.FormatErrors(records);
        check(copied.Contains(error.RelativePath) && copied.Contains(error.Message) && !copied.Contains(forced.RelativePath) && !copied.Contains(limited.RelativePath), "copy errors excludes forced and target-limited results");
        check(ResultDisplay.FormatErrors([forced]) == "Hata kaydı yok.", "no errors is explicit");
        check(ResultDisplay.Matches(error, "Hata", "HAIR_081") && !ResultDisplay.Matches(forced, "Hata", ""), "status and case-insensitive filename filters combine");
        check(ResultDisplay.Matches(error, "", "Tam hata") && ResultDisplay.Matches(forced, null, "Buffer") && ResultDisplay.Matches(forced, "Zorlandı", "Yüz silme"), "search finds full messages warnings and geometry notes");
        check(!ResultDisplay.Matches(error, "Hata", "missing-file") && ResultDisplay.Matches(error, null, "  "), "unmatched and empty searches");
        string formatted = ResultDisplay.Format(forced);
        check(formatted.Contains("Buffer sayaç uyarısı") && formatted.Contains("Yüz silme ayrıntısı") && formatted.Contains("Hedef: 10"), "selected detail keeps warnings notes and target counts");
        check(formatted.Contains("Ölçülmedi; sıfır hata anlamına gelmez") && !formatted.Contains("Hata ölçüsü: 0%"), "unmeasured forced error is not shown as zero");
        check(ResultDisplay.Format(forced with { Details = [detail with { Method = "ForcedSimplify", ErrorMeasured = true, Error = .025f }] }).Contains("2,5% (yalnızca konum hatası"), "measured forced error identifies position-only metric");
        check(ResultDisplay.Format(error).Contains("üçgen sayıları raporlanmamış"), "failed file does not present unknown counts as zero");
        string path = Path.Combine(root, "display-report.json");
        File.WriteAllText(path, """
        {"version":"0.1.3","cancelled":true,"files":[{"RelativePath":"old.ydd","Status":"Hata","Message":"old error"}]}
        """);
        byte[] before = File.ReadAllBytes(path);
        var old = ResultDisplay.ReadReport(path);
        check(old.Version == "0.1.3" && old.Cancelled && old.Files.Count == 1 && old.Files[0].Details == null, "previous reports and absent optional details load");
        check(File.ReadAllBytes(path).SequenceEqual(before), "report import is read-only");
        File.WriteAllText(path, "{\"FILES\":[],\"VERSION\":\"0.1.4\"}");
        check(ResultDisplay.ReadReport(path).Files.Count == 0, "empty case-insensitive report schema loads");
        foreach (string bad in new[] { "not json", "{}", "{\"files\":{}}", "{\"files\":[null]}", "{\"files\":[{\"Status\":\"Hata\"}]}", "{\"files\":[{\"RelativePath\":\"x\",\"Status\":\"Hata\",\"Details\":[null]}]}" })
        {
            File.WriteAllText(path, bad);
            reject(() => ResultDisplay.ReadReport(path), "reject invalid report: " + bad);
        }
        using (var stream = File.Create(path)) stream.SetLength(64L * 1024 * 1024 + 1);
        reject(() => ResultDisplay.ReadReport(path), "reject oversized report before parsing");
        File.Delete(path);
        if (actualReport != null)
        {
            var hash = SHA256.HashData(File.ReadAllBytes(actualReport));
            var actual = ResultDisplay.ReadReport(actualReport);
            check(actual.Files.Count == 544 && actual.Files.Count(f => f.Status == "Hata") == 6 && actual.Files.Count(f => f.Status == "Zorlandı") == 538, "actual 0.1.3 report: 544 rows, 6 errors, 538 forced");
            var actualErrors = actual.Files.Where(f => ResultDisplay.Matches(f, "Hata", "")).ToArray();
            string copiedActual = ResultDisplay.FormatErrors(actual.Files);
            check(actualErrors.Length == 6 && actualErrors.All(f => copiedActual.Contains(f.RelativePath)) && actual.Files.Where(f => f.Status == "Zorlandı").All(f => !copiedActual.Contains(f.RelativePath)), "actual report error filter and copy agree, no forced rows");
            check(actual.Files.All(f => ResultDisplay.Format(f).Contains(f.Message)), "all 544 actual records render their full message");
            check(SHA256.HashData(File.ReadAllBytes(actualReport)).SequenceEqual(hash), "actual report remains byte-identical");
        }
    }
}
