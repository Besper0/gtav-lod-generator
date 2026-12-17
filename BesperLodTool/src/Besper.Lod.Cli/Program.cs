using Besper.Lod;
using System.Globalization;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;
if (args.Length < 2)
{
    Console.WriteLine("Besper LOD Tool 0.2.2 — GTA V Legacy / FiveM\nKullanım: Besper.Lod.Cli <girdi> <çıktı> [--props] [--keep-distances] [--medium 50] [--low 20] [--no-medium] [--no-low] [--error 2] [--replace] [--no-recursive] [--hair] [--force-target] [--merge] [--merge-distance 0.0001] [--error-folder klasor] [--route VertexLimit=Output]\nHata sınırı: 0'dan büyük, en fazla 100. Örnek: --error 100\n--hair: Saç / ayrık yüzey modu; açık kenar ve UV / normal ayrımı korumasını gevşetir.\n--force-target: Kalite sınırlarını yok sayar; gerekirse yüzleri silerek hedefi aşmayan LOD üretir.");
    return 1;
}
try
{
    float Read(string key, float fallback)
    {
        int i = Array.IndexOf(args, key);
        return i < 0 ? fallback : float.Parse(args[i + 1], CultureInfo.InvariantCulture) / 100;
    }
    int mergeIndex = Array.IndexOf(args, "--merge-distance");
    float mergeDistance = mergeIndex < 0 ? .0001f : float.Parse(args[mergeIndex + 1].Replace(',', '.'), CultureInfo.InvariantCulture);
    var rules = new Dictionary<IssueKind, DeliveryTarget>();
    string? errorFolder = null;
    for (int i = 2; i < args.Length; i++)
    {
        if (args[i] == "--error-folder") errorFolder = args[++i];
        else if (args[i] == "--route")
        {
            var parts = args[++i].Split('=');
            if (parts.Length != 2 || !Enum.TryParse<IssueKind>(parts[0], true, out var kind) || !Enum.IsDefined(kind) ||
                !Enum.TryParse<DeliveryTarget>(parts[1], true, out var target) || !Enum.IsDefined(target))
                throw new ArgumentException("Kural örneği: --route VertexLimit=Output veya --route Limited=Errors");
            rules[kind] = target;
        }
    }
    using var stop = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
    var options = new LodOptions(Read("--medium", 0.5f), Read("--low", 0.2f), args.Contains("--force-target") ? .02f : Read("--error", 0.02f),
        args.Contains("--replace"), !args.Contains("--no-recursive"), !args.Contains("--props") && args.Contains("--hair"), args.Contains("--force-target"),
        args.Contains("--merge") || mergeIndex >= 0, mergeDistance, GenerateMedium: !args.Contains("--no-medium"), GenerateLow: !args.Contains("--no-low"), PropMode: args.Contains("--props"), FixPropDistances: !args.Contains("--keep-distances"));
    var result = new BatchRunner().Run(args[0], args[1], options, new DirectProgress(p =>
    {
        if (p.Result != null) Console.WriteLine($"[{p.Completed}/{p.Total}] {p.File}: {p.Result.Status} — {p.Result.Message} [{p.Result.Delivery?.State}: {p.Result.Delivery?.Kind} → {p.Result.Delivery?.Path}]");
    }), stop.Token, new(errorFolder, rules));
    Console.WriteLine("Rapor: " + result.ReportPath);
    return result.Cancelled ? 2 : result.Files.Any(f => f.Status == "Hata") ? 3 : 0;
}
catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }

sealed class DirectProgress(Action<BatchProgress> callback) : IProgress<BatchProgress>
{ public void Report(BatchProgress value) => callback(value); }
