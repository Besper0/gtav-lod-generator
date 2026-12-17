using Besper.Lod;
using CodeWalker.GameFiles;
using SharpDX;
using System.Security.Cryptography;
using System.Xml;

var root = Path.GetFullPath(args.FirstOrDefault() ?? Path.Combine(Path.GetTempPath(), "besper-lod-tests-" + Guid.NewGuid().ToString("N")));
Directory.CreateDirectory(root);
int passed = 0;
void Check(bool condition, string name)
{ if (!condition) throw new Exception("FAIL: " + name); passed++; Console.WriteLine("PASS: " + name); }
void Reject(Action action, string name)
{
    try { action(); } catch (Exception) { Check(true, name); return; }
    Check(false, name);
}
var input = Path.Combine(root, "input"); var output = Path.Combine(root, "output");
Directory.CreateDirectory(input); Directory.CreateDirectory(output);
var fixturePath = Path.Combine(input, "sample.ydd");
File.WriteAllBytes(fixturePath, Fixtures.Make().Save());
var originalBytes = File.ReadAllBytes(fixturePath);
var source = YddProcessor.LoadLegacy(originalBytes);
Check(source.DrawableDict.Drawables.data_items.Length == 2, "multi-drawable fixture round trip");
var processor = new YddProcessor();
var destination = Path.Combine(output, "sample.ydd");
var result = processor.Process(fixturePath, destination, "sample.ydd", new());
Check(result.Status is "Tamamlandı" or "Hedef sınırlı", "generate missing Medium and Low");
Console.WriteLine($"TRIANGLES: High={result.HighTriangles}, Medium={result.MediumTriangles}, Low={result.LowTriangles}");
Check(result.LowTriangles < result.MediumTriangles && result.MediumTriangles < result.HighTriangles, "actual triangle reduction");
Check(result.Details?.Count == 8, "every material / model / drawable / requested LOD processed");
var reduced = YddProcessor.LoadLegacy(File.ReadAllBytes(destination));
for (int di = 0; di < 2; di++)
{
    var before = source.DrawableDict.Drawables.data_items[di]; var after = reduced.DrawableDict.Drawables.data_items[di];
    Check(YddProcessor.GeometrySignature(before.DrawableModels.High) == YddProcessor.GeometrySignature(after.DrawableModels.High), "High unchanged " + di);
    foreach (var models in new[] { after.DrawableModels.Med, after.DrawableModels.Low })
    {
        for (int gi = 0; gi < models[0].Geometries.Length; gi++)
        {
            var original = before.DrawableModels.High[0].Geometries[gi]; var lod = models[0].Geometries[gi];
            int stride = original.VertexData.VertexStride;
            var originals = Enumerable.Range(0, original.VertexData.VertexCount)
                .Select(v => Convert.ToHexString(original.VertexData.VertexBytes.AsSpan(v * stride, stride))).ToHashSet();
            Check(Enumerable.Range(0, lod.VertexData.VertexCount).All(v => originals.Contains(Convert.ToHexString(lod.VertexData.VertexBytes.AsSpan(v * stride, stride)))),
                "complete vertex records preserved " + di + "/" + gi);
        }
    }
}
Check(File.ReadAllBytes(fixturePath).SequenceEqual(originalBytes), "source file untouched");
var outputHash = SHA256.HashData(File.ReadAllBytes(destination));
Check(processor.Process(fixturePath, destination, "sample.ydd", new()).Status == "Atlandı", "existing output skipped");
Check(SHA256.HashData(File.ReadAllBytes(destination)).SequenceEqual(outputHash), "existing output untouched");
Check(processor.Process(destination, Path.Combine(output, "preserve.ydd"), "preserve.ydd", new()).Status == "Atlandı", "existing LODs preserved by default");
var changed = processor.Process(destination, Path.Combine(output, "replace.ydd"), "replace.ydd", new(0.65f, 0.35f, ReplaceExistingLods: true));
Check(changed.Details?.Count == 8, "explicit LOD replacement");
Check(changed.MediumTriangles > result.MediumTriangles, "replacement uses High as source");
// Independent LOD selection: round-trip missing and existing levels under both replace modes.
Reject(() => new LodOptions(GenerateMedium: false, GenerateLow: false).Validate(), "reject no selected levels");
new LodOptions(MediumRatio: float.NaN, LowRatio: .8f, GenerateMedium: false).Validate();
new LodOptions(MediumRatio: .1f, LowRatio: float.NaN, GenerateLow: false).Validate();
Reject(() => new LodOptions(MediumRatio: 0, GenerateLow: false).Validate(), "reject zero selected Medium");
Reject(() => new LodOptions(LowRatio: 1, GenerateMedium: false).Validate(), "reject 100 percent selected Low");
foreach (bool mediumOnly in new[] { true, false })
foreach (bool existing in new[] { false, true })
foreach (bool replace in new[] { false, true })
{
    string name = $"selected-{mediumOnly}-{existing}-{replace}";
    string src = existing ? destination : fixturePath;
    var original = YddProcessor.LoadLegacy(File.ReadAllBytes(src));
    string dst = Path.Combine(output, name + ".ydd");
    var selected = processor.Process(src, dst, name, new(.6f, .3f, ReplaceExistingLods: replace,
        GenerateMedium: mediumOnly, GenerateLow: !mediumOnly));
    if (existing && !replace)
    {
        Check(selected.Issue == IssueKind.ExistingLods && !File.Exists(dst), name + " skips selected existing level");
        continue;
    }
    Check(selected.Details?.Count == 4 && selected.Details.All(g => g.Level == (mediumOnly ? "Medium" : "Low")), name + " only requested level generated");
    var afterFile = YddProcessor.LoadLegacy(File.ReadAllBytes(dst));
    for (int i = 0; i < original.DrawableDict.Drawables.data_items.Length; i++)
    {
        var a = original.DrawableDict.Drawables.data_items[i]; var b = afterFile.DrawableDict.Drawables.data_items[i];
        Check(YddProcessor.GeometrySignature(a.DrawableModels.High) == YddProcessor.GeometrySignature(b.DrawableModels.High), name + " preserves High");
        Check(YddProcessor.GeometrySignature(mediumOnly ? a.DrawableModels.Low : a.DrawableModels.Med) ==
              YddProcessor.GeometrySignature(mediumOnly ? b.DrawableModels.Low : b.DrawableModels.Med), name + " preserves disabled geometry including absent level");
        Check(mediumOnly ? (a.RenderMaskFlagsLow == b.RenderMaskFlagsLow && a.LodDistLow.Equals(b.LodDistLow)) :
              (a.RenderMaskFlagsMed == b.RenderMaskFlagsMed && a.LodDistMed.Equals(b.LodDistMed)), name + " preserves disabled flags and distance");
        Check(mediumOnly ? b.LodDistMed > 0 && float.IsFinite(b.LodDistMed) : b.LodDistLow > 0 && float.IsFinite(b.LodDistLow), name + " valid selected distance");
    }
}
foreach (bool mediumOnly in new[] { true, false })
{
    string name = "force-merge-selected-" + mediumOnly;
    string dst = Path.Combine(output, name + ".ydd");
    var selected = processor.Process(destination, dst, name, new(ReplaceExistingLods: true,
        ForceTarget: true, MergeByDistance: true, GenerateMedium: mediumOnly, GenerateLow: !mediumOnly));
    Check(selected.Details!.All(g => g.Level == (mediumOnly ? "Medium" : "Low") && g.Merge != null), name + " force and merge only selected level");
    var file = YddProcessor.LoadLegacy(File.ReadAllBytes(dst));
    for (int i = 0; i < file.DrawableDict.Drawables.data_items.Length; i++)
    {
        var a = reduced.DrawableDict.Drawables.data_items[i]; var b = file.DrawableDict.Drawables.data_items[i];
        Check(YddProcessor.GeometrySignature(mediumOnly ? a.DrawableModels.Low : a.DrawableModels.Med) ==
              YddProcessor.GeometrySignature(mediumOnly ? b.DrawableModels.Low : b.DrawableModels.Med), name + " preserves disabled despite replace, force and merge");
    }
}
// A Low-only output must remain usable as the source of a later Medium-only run.
var sparseInput = Path.Combine(output, "selected-False-False-False.ydd");
var filledPath = Path.Combine(output, "fill-medium.ydd");
processor.Process(sparseInput, filledPath, "fill-medium", new(GenerateLow: false));
var sparseBefore = YddProcessor.LoadLegacy(File.ReadAllBytes(sparseInput));
var filled = YddProcessor.LoadLegacy(File.ReadAllBytes(filledPath));
for (int i = 0; i < filled.DrawableDict.Drawables.data_items.Length; i++)
    Check(YddProcessor.GeometrySignature(sparseBefore.DrawableDict.Drawables.data_items[i].DrawableModels.Low) ==
          YddProcessor.GeometrySignature(filled.DrawableDict.Drawables.data_items[i].DrawableModels.Low), "later Medium generation preserves Low-only output");
var enhanced = originalBytes.ToArray(); enhanced[4] = 159;
Reject(() => YddProcessor.LoadLegacy(enhanced), "reject Enhanced format");
Reject(() => new LodOptions(0.2f, 0.5f).Validate(), "reject invalid ratios");
new LodOptions(MaxError: 1f).Validate();
Check(true, "accept exactly 100 percent error tolerance");
Reject(() => new LodOptions(MaxError: 1.01f).Validate(), "reject error tolerance above 100 percent");
Reject(() => new LodOptions(MaxError: 0f).Validate(), "reject zero error tolerance");
Reject(() => new LodOptions(MaxError: float.NaN).Validate(), "reject non-finite error tolerance");
var highTolerancePath = Path.Combine(output, "error100.ydd");
var highToleranceResult = processor.Process(fixturePath, highTolerancePath, "error100.ydd", new(MaxError: 1f));
Check(highToleranceResult.Status is "Tamamlandı" or "Hedef sınırlı", "100 percent tolerance completes native reduction and round trip");
Check(YddProcessor.GeometrySignature(YddProcessor.LoadLegacy(File.ReadAllBytes(highTolerancePath)).DrawableDict.Drawables.data_items[0].DrawableModels.High) ==
    YddProcessor.GeometrySignature(source.DrawableDict.Drawables.data_items[0].DrawableModels.High), "High preserved with 100 percent tolerance");
Reject(() => BatchRunner.ValidateFolders(input, input), "reject in-place operation");
Reject(() => BatchRunner.ValidateFolders(input, Path.Combine(input, "nested")), "reject nested output");
File.WriteAllText(Path.Combine(input, "broken.ydd"), "invalid data");
var nested = Path.Combine(input, "nested"); Directory.CreateDirectory(nested);
File.WriteAllBytes(Path.Combine(nested, "sample.YDD"), originalBytes);
var cloth = Path.Combine(input, "cloth"); Directory.CreateDirectory(cloth);
File.WriteAllBytes(Path.Combine(cloth, "sample.ydd"), originalBytes); File.WriteAllText(Path.Combine(cloth, "physics.yld"), "fixture");
var batch = new BatchRunner().Run(input, Path.Combine(root, "batch"), new());
Check(batch.Files.Count == 4 && batch.Files.Count(f => f.Status == "Hata") == 1, "batch continues after a corrupt file");
Check(File.Exists(Path.Combine(root, "batch", "nested", "sample.YDD")), "recursive paths / same basename preserved");
Check(batch.Files.Single(f => f.RelativePath.StartsWith("cloth")).Status == "Atlandı", "cloth physics skipped");
Check(File.Exists(batch.ReportPath) && File.Exists(Path.ChangeExtension(batch.ReportPath, ".json")), "CSV and detailed JSON report");
using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
var stopped = new BatchRunner().Run(input, Path.Combine(root, "cancelled"), new(), cancellation: cancelled.Token);
Check(stopped.Cancelled && stopped.Files.Count == 0 && !Directory.EnumerateFiles(Path.Combine(root, "cancelled"), "*.ydd").Any(), "cancellation produces no partial YDD");

var withExtraModels = Fixtures.Make();
withExtraModels.DrawableDict.Drawables.data_items[0].DrawableModels.High = [
    withExtraModels.DrawableDict.Drawables.data_items[0].DrawableModels.High[0],
    Fixtures.Make().DrawableDict.Drawables.data_items[0].DrawableModels.High[0]];
var multiPath = Path.Combine(root, "multi.ydd"); File.WriteAllBytes(multiPath, withExtraModels.Save());
var multiResult = processor.Process(multiPath, Path.Combine(output, "multi.ydd"), "multi.ydd", new());
Check(multiResult.Details?.Count == 12 && multiResult.HighTriangles == 4800, "multiple models in one drawable");

var mixed = YddProcessor.LoadLegacy(File.ReadAllBytes(destination));
var other = YddProcessor.LoadLegacy(File.ReadAllBytes(destination));
// Use an empty model list so CodeWalker's fixture writer can address a following VLow block.
foreach (var d in mixed.DrawableDict.Drawables.data_items) d.DrawableModels.Low = [];
mixed.DrawableDict.Drawables.data_items[0].DrawableModels.VLow = other.DrawableDict.Drawables.data_items[0].DrawableModels.Low;
mixed.DrawableDict.Drawables.data_items[0].RenderMaskFlagsVlow = 0xFF01;
var mediumBefore = YddProcessor.GeometrySignature(mixed.DrawableDict.Drawables.data_items[0].DrawableModels.Med);
var veryLowBefore = YddProcessor.GeometrySignature(mixed.DrawableDict.Drawables.data_items[0].DrawableModels.VLow);
var mixedPath = Path.Combine(root, "mixed.ydd"); File.WriteAllBytes(mixedPath, mixed.Save());
Check(YddProcessor.GeometrySignature(YddProcessor.LoadLegacy(File.ReadAllBytes(mixedPath)).DrawableDict.Drawables.data_items[0].DrawableModels.VLow) == veryLowBefore,
    "mixed-level fixture preserves Very Low before processing");
var mixedOut = Path.Combine(output, "mixed.ydd");
var mixedResult = processor.Process(mixedPath, mixedOut, "mixed.ydd", new());
var mixedReloaded = YddProcessor.LoadLegacy(File.ReadAllBytes(mixedOut));
Check(mixedResult.Details?.Count == 4 && mixedResult.Details.All(g => g.Level == "Low"), "only missing level generated");
Check(YddProcessor.GeometrySignature(mixedReloaded.DrawableDict.Drawables.data_items[0].DrawableModels.Med) == mediumBefore, "existing Medium survives round trip");
Check(YddProcessor.GeometrySignature(mixedReloaded.DrawableDict.Drawables.data_items[0].DrawableModels.VLow) == veryLowBefore, "Very Low survives round trip");

var transition = Fixtures.Make().DrawableDict.Drawables.data_items[0].DrawableModels.High[0].Geometries[0];
for (int y = 0; y < 21; y++) for (int x = 10; x < 21; x++)
    transition.VertexData.SetColour(y*21+x, 1, new Color((byte)0,(byte)255,(byte)0,(byte)0));
var transitionLod = MeshReducer.Reduce(transition, true, 0.2f, 0.02f).Geometry;
int ts = transition.VertexData.VertexStride;
var remaining = Enumerable.Range(0, transitionLod.VertexData.VertexCount)
    .Select(v => Convert.ToHexString(transitionLod.VertexData.VertexBytes.AsSpan(v*ts,ts))).ToHashSet();
Check(Enumerable.Range(0,21).All(y => new[] {9,10}.All(x => remaining.Contains(Convert.ToHexString(transition.VertexData.VertexBytes.AsSpan((y*21+x)*ts,ts))))),
    "bone influence transition vertices locked");
var invalid = Fixtures.Make().DrawableDict.Drawables.data_items[0].DrawableModels.High[0].Geometries[0];
invalid.VertexData.SetColour(0, 2, new Color((byte)9,(byte)1,(byte)0,(byte)0));
Reject(() => MeshReducer.ValidateGeometry(invalid, true), "reject out-of-palette bone index");

var missingCount = Fixtures.Make().DrawableDict.Drawables.data_items[0].DrawableModels.High[0].Geometries[0];
var missingVertices = missingCount.VertexData.VertexBytes.ToArray();
var missingIndices = missingCount.IndexBuffer.Indices.ToArray();
missingCount.TrianglesCount = 0;
Reject(() => MeshReducer.ValidateGeometry(missingCount, true), "strict output validation rejects zero triangle count");
Check(MeshReducer.PrepareSourceGeometry(missingCount, true) && missingCount.TrianglesCount == 800,
    "source-only recovery of zero triangle count from validated indices");
Check(missingVertices.SequenceEqual(missingCount.VertexData.VertexBytes) && missingIndices.SequenceEqual(missingCount.IndexBuffer.Indices),
    "triangle count recovery preserves all vertex and index bytes");
Check(!MeshReducer.PrepareSourceGeometry(missingCount, true), "consistent metadata does not need recovery");
missingCount.TrianglesCount = 799;
Reject(() => MeshReducer.PrepareSourceGeometry(missingCount, true), "nonzero contradictory triangle count is not repaired");
missingCount.TrianglesCount = 0; missingCount.IndicesCount--;
Reject(() => MeshReducer.PrepareSourceGeometry(missingCount, true), "zero triangle count does not bypass index count mismatch");
Check(missingCount.TrianglesCount == 0, "failed validation does not mutate triangle metadata");
missingCount.IndicesCount++; missingCount.IndexBuffer.Indices[0] = ushort.MaxValue;
Reject(() => MeshReducer.PrepareSourceGeometry(missingCount, true), "zero triangle count does not bypass invalid index");

var unindexed = Fixtures.Exploded(false);
var dedupResult = MeshReducer.Reduce(unindexed, true, .5f, .02f);
Check(dedupResult.UniqueVertices == 441 && dedupResult.Geometry.TrianglesCount < unindexed.TrianglesCount,
    "byte-identical exploded vertices are reindexed and reduced");
var split = Fixtures.Exploded(true);
var splitOriginalBytes = split.VertexData.VertexBytes.ToArray();
var splitOriginalIndices = split.IndexBuffer.Indices.ToArray();
var protectedSplit = MeshReducer.Reduce(split, true, .2f, 1f);
var hairSplit = MeshReducer.Reduce(split, true, .2f, 1f, true);
Check(hairSplit.Geometry.TrianglesCount < protectedSplit.Geometry.TrianglesCount, "hair mode reduces split normal seams");
Check(split.VertexData.VertexBytes.SequenceEqual(splitOriginalBytes) && split.IndexBuffer.Indices.SequenceEqual(splitOriginalIndices),
    "hair mode and reindexing leave source arrays untouched");
var splitRecords = Enumerable.Range(0, split.VertexData.VertexCount)
    .Select(v => Convert.ToHexString(split.VertexData.VertexBytes.AsSpan(v * split.VertexStride, split.VertexStride))).ToHashSet();
Check(Enumerable.Range(0, hairSplit.Geometry.VertexData.VertexCount).All(v => splitRecords.Contains(
    Convert.ToHexString(hairSplit.Geometry.VertexData.VertexBytes.AsSpan(v * split.VertexStride, split.VertexStride)))),
    "hair mode retains complete original vertex records including UVs and skin weights");
var hairTransition = MeshReducer.Reduce(transition, true, .2f, 1f, true).Geometry;
var hairTransitionRecords = Enumerable.Range(0, hairTransition.VertexData.VertexCount)
    .Select(v => Convert.ToHexString(hairTransition.VertexData.VertexBytes.AsSpan(v * ts, ts))).ToHashSet();
Check(Enumerable.Range(0,21).All(y => new[] {9,10}.All(x => hairTransitionRecords.Contains(
    Convert.ToHexString(transition.VertexData.VertexBytes.AsSpan((y*21+x)*ts,ts))))), "hair mode still locks bone-set transitions");

// Two disconnected copies at identical positions, each with a distinct bone set:
// permissive seam handling must not blend or move either group's vertices.
var mixedSeam = Fixtures.Exploded(true);
int half = mixedSeam.VertexData.VertexCount / 2;
for (int v = 0; v < half; v++)
{
    Buffer.BlockCopy(mixedSeam.VertexData.VertexBytes, v * mixedSeam.VertexStride,
        mixedSeam.VertexData.VertexBytes, (v + half) * mixedSeam.VertexStride, mixedSeam.VertexStride);
    mixedSeam.VertexData.SetColour(v, 1, new Color((byte)255, (byte)0, (byte)0, (byte)0));
    mixedSeam.VertexData.SetColour(v + half, 1, new Color((byte)0, (byte)255, (byte)0, (byte)0));
}
var mixedSeamResult = MeshReducer.Reduce(mixedSeam, true, .2f, 1f, true);
Check(mixedSeamResult.BoneLockedVertices == mixedSeamResult.UniqueVertices &&
    mixedSeamResult.Geometry.TrianglesCount == mixedSeam.TrianglesCount, "coincident split seams with different bone sets remain locked");

var hairOutputPath = Path.Combine(output, "hair-mode.ydd");
var hairOutput = processor.Process(fixturePath, hairOutputPath, "hair-mode.ydd", new(.4f, .01f, 1f, HairMode: true));
Check(hairOutput.LowTriangles <= hairOutput.MediumTriangles && hairOutput.MediumTriangles <= hairOutput.HighTriangles,
    "generated levels remain monotonic in hair mode");
Check(hairOutput.Details!.All(g => g.UniqueVertices > 0 && g.BeforeVertices > 0 && float.IsFinite(g.Error)),
    "reports include vertex indexing and lock diagnostics");

var collapsedSource = Fixtures.Make().DrawableDict.Drawables.data_items[0].DrawableModels.High[0].Geometries[0];
for (int v = 1; v < collapsedSource.VertexData.VertexCount; v++)
    Buffer.BlockCopy(collapsedSource.VertexData.VertexBytes, 0, collapsedSource.VertexData.VertexBytes,
        v * collapsedSource.VertexStride, collapsedSource.VertexStride);
var nonemptyFallback = MeshReducer.Reduce(collapsedSource, true, .01f, 1f, true);
Check(nonemptyFallback.Note?.Contains("kaynak parça korundu") == true && nonemptyFallback.Geometry.TrianglesCount == collapsedSource.TrianglesCount &&
    nonemptyFallback.Geometry.VertexData.VertexBytes.SequenceEqual(collapsedSource.VertexData.VertexBytes) &&
    nonemptyFallback.Geometry.IndexBuffer.Indices.SequenceEqual(collapsedSource.IndexBuffer.Indices),
    "collapsed degenerate result preserves full source geometry instead of invalid vertex count");
MeshReducer.ValidateGeometry(nonemptyFallback.Geometry, true);

ForceTests.Run(root, Check, Reject);
RoutingTests.Run(root, Check, Reject);
WeldTests.Run(root, Check, Reject, args.Length > 1 ? args[1] : null);
ReportDisplayTests.Run(root, Check, Reject, args.Length > 2 ? args[2] : null);

// Optional real-file regression suite. User assets are supplied externally, never bundled in source.
if (args.Length > 1)
{
    var profiles = new (string Name, LodOptions Options)[] {
        ("protected", new(.4f, .01f, .02f, true, false)),
        ("force-40-1", new(.4f, .01f, .00001f, true, false, false, true)),
        ("hair-40-1-2", new(.4f, .01f, .02f, true, false, true)),
        ("hair-40-20-5", new(.4f, .2f, .05f, true, false, true)),
        ("hair-40-1-100", new(.4f, .01f, 1f, true, false, true))
    };
    foreach (var realPath in Directory.EnumerateFiles(args[1], "*.ydd").OrderBy(p => p))
    {
        var realBytes = File.ReadAllBytes(realPath);
        var realSource = YddProcessor.LoadLegacy(realBytes);
        foreach (var profile in profiles)
        {
            string label = Path.GetFileName(realPath) + " / " + profile.Name;
            string outPath = Path.Combine(root, "real", profile.Name, Path.GetFileName(realPath));
            var realResult = processor.Process(realPath, outPath, Path.GetFileName(realPath), profile.Options);
            Check(realResult.Status is "Tamamlandı" or "Hedef sınırlı" or "Zorlandı", "real file exports and reopens " + label);
            var actual = YddProcessor.LoadLegacy(File.ReadAllBytes(outPath));
            for (int di = 0; di < realSource.DrawableDict.Drawables.data_items.Length; di++)
            {
                var src = realSource.DrawableDict.Drawables.data_items[di];
                var dst = actual.DrawableDict.Drawables.data_items[di];
                Check(YddProcessor.GeometrySignature(src.DrawableModels.High) == YddProcessor.GeometrySignature(dst.DrawableModels.High),
                    "real High data unchanged " + label);
                foreach (var m in dst.DrawableModels.High) foreach (var g in m.Geometries)
                    MeshReducer.ValidateGeometry(g, m.HasSkin == 1);
                foreach (var level in new[] { dst.DrawableModels.Med, dst.DrawableModels.Low })
                for (int mi = 0; mi < level.Length; mi++)
                for (int gi = 0; gi < level[mi].Geometries.Length; gi++)
                {
                    var a = src.DrawableModels.High[mi].Geometries[gi]; var b = level[mi].Geometries[gi];
                    MeshReducer.ValidateGeometry(b, level[mi].HasSkin == 1);
                    var set = Enumerable.Range(0, a.VertexData.VertexCount).Select(v => Convert.ToHexString(
                        a.VertexData.VertexBytes.AsSpan(v * a.VertexStride, a.VertexStride))).ToHashSet();
                    Check(Enumerable.Range(0, b.VertexData.VertexCount).All(v => set.Contains(Convert.ToHexString(
                        b.VertexData.VertexBytes.AsSpan(v * b.VertexStride, b.VertexStride)))), "real vertex attributes preserved " + label + " / " + mi + "/" + gi);
                }
            }
            Check(realResult.LowTriangles <= realResult.MediumTriangles && realResult.MediumTriangles <= realResult.HighTriangles,
                "real level sizes are monotonic " + label);
            Check(realResult.Details!.All(g => float.IsFinite(g.Error) && (profile.Options.ForceTarget || g.Error <= profile.Options.MaxError + 1e-6f)),
                "real simplification respects configured error " + label);
            Check(File.ReadAllBytes(realPath).SequenceEqual(realBytes), "real source file untouched " + label);
            if (profile.Options.ForceTarget)
                Check(realResult.Status == "Zorlandı" && realResult.Details!.All(g => g.AfterTriangles > 0 && g.AfterTriangles <= g.TargetTriangles && g.Method.StartsWith("Forced")),
                    "real forced targets reached and clearly reported " + label);
            Console.WriteLine($"REAL RESULT: {label}: High={realResult.HighTriangles}, Medium={realResult.MediumTriangles}, Low={realResult.LowTriangles}; {realResult.Message}");
        }
    }
}
// A regular grid can hit an easy target without relaxing borders. At a very
// low target the open perimeter is the bottleneck, so compare both candidates.
var gridProp = Fixtures.Grid(0, true);
var easyProp = MeshReducer.Reduce(gridProp, false, .8f, .2f, propMode:true);
Check(easyProp.Method == "PropStandard" && easyProp.Geometry.TrianglesCount <= easyProp.Target, "YDR retains successful standard pass");
var lockedProp = MeshReducer.Reduce(gridProp, false, .01f, 1f);
var adaptiveProp = MeshReducer.Reduce(gridProp, false, .01f, 1f, propMode:true);
Check(adaptiveProp.Method == "PropAdaptive" && adaptiveProp.Geometry.TrianglesCount < lockedProp.Geometry.TrianglesCount, "YDR improves a border-limited grid");
Check(lockedProp.Method == "Standard", "YDD does not automatically relax borders");
Check(MeshReducer.Reduce(gridProp,false,.1f,.02f,forceTarget:true,propMode:true).Method.StartsWith("Forced"), "YDR explicit force stays separate");
var props = Path.Combine(root, "props");
Directory.CreateDirectory(props);
var prop = Fixtures.Make().DrawableDict.Drawables.data_items[0];
prop.Skeleton = null;
var rigidModel = prop.DrawableModels.High[0];
rigidModel.HasSkin = 0;
rigidModel.Geometries = [Fixtures.Grid(0, true), Fixtures.Grid(1, true)];
prop.LightAttributes.data_items = [new LightAttributes { Intensity = 3, Position = new Vector3(1,2,3) }];
prop.Bound = new BoundBox { Type = BoundsType.Box, BoxMin = new Vector3(-1), BoxMax = new Vector3(1) };
prop.BuildAllModels(); prop.AssignGeometryShaders(prop.ShaderGroup);
var propBytes = new YdrFile { Drawable = prop }.Save();
string propPath = Path.Combine(props, "test.YDR");
File.WriteAllBytes(propPath, propBytes);
File.WriteAllBytes(Path.Combine(props,"broken.ydr"), [1,2,3]);
File.WriteAllBytes(Path.Combine(props,"clothing.ydd"), originalBytes);
File.WriteAllBytes(Path.Combine(props,"cloth.yld"), []);
var propOriginal = YddProcessor.LoadProp(propBytes).Drawable;
foreach (var (med,low) in new[]{(true,true),(true,false),(false,true)})
{
    string dest = Path.Combine(root, $"props-{med}-{low}");
    var opt = new LodOptions(GenerateMedium: med, GenerateLow: low, PropMode: true);
    var run = new BatchRunner().Run(props, dest, opt);
    Check(run.Files.Count == 2 && run.Files.Single(f=>f.RelativePath=="broken.ydr").Issue == IssueKind.Format, "props only, corrupt file isolated");
    var item = run.Files.Single(f=>f.RelativePath=="test.YDR");
    Check(item.Delivery?.Kind == "LOD üretildi", "YDR generated " + item.Message);
    var target = Path.Combine(dest,"test.YDR");
    var saved = YddProcessor.LoadProp(File.ReadAllBytes(target)).Drawable;
    Check((saved.DrawableModels.Med?.Length>0)==med && (saved.DrawableModels.Low?.Length>0)==low, "YDR selected levels");
    Check(YddProcessor.GeometrySignature(saved.DrawableModels.High)==YddProcessor.GeometrySignature(propOriginal.DrawableModels.High), "YDR High preserved");
    Check(saved.LodDistHigh == 30 && (med && low ? saved.LodDistMed == 60 : saved.LodDistMed == 9998)
        && saved.LodDistLow == 9998, "YDR fixes flat switch distances without modifying last cutoff");
    var preservedPath = target + ".keep";
    processor.Process(propPath, preservedPath, "test.YDR", opt with { FixPropDistances = false });
    var preserved = YddProcessor.LoadProp(File.ReadAllBytes(preservedPath)).Drawable;
    Check(preserved.LodDistHigh == 9998 && preserved.LodDistMed == 9998, "YDR repair opt-out");
    Check(saved.Bound is BoundBox && saved.LightAttributes.data_items.Single().Intensity==3 && saved.Name==propOriginal.Name, "YDR collision, light and name preserved");
    Check(item.Details!.All(g=>g.AfterTriangles < g.BeforeTriangles), "rigid prop triangle reduction");
    Check(processor.Process(target,target+".skip","test.YDR",opt).Issue==IssueKind.ExistingLods,"YDR respects existing levels");
    Check(processor.Process(target,target+".replace","test.YDR",opt with {ReplaceExistingLods=true, MergeByDistance=true, ForceTarget=true}).Status=="Zorlandı","YDR force/merge replacement");
    Check(ResultDisplay.ReadReport(Path.ChangeExtension(run.ReportPath,".json")).Files.Count==2,"YDR report loads");
}
prop.LodDistHigh=14; prop.LodDistMed=39; prop.LodDistLow=95;
var validSrc=Path.Combine(root,"valid.ydr"); var validDest=Path.Combine(root,"valid-out.ydr");
File.WriteAllBytes(validSrc,new YdrFile { Drawable=prop }.Save());
processor.Process(validSrc,validDest,"valid.ydr",new(PropMode:true));
var valid=YddProcessor.LoadProp(File.ReadAllBytes(validDest)).Drawable;
Check(valid.LodDistHigh==14 && valid.LodDistMed==39 && valid.LodDistLow==95,"Valid prop distances unchanged");
Check(File.ReadAllBytes(propPath).SequenceEqual(propBytes), "YDR source unchanged");
Check(new BatchRunner().Run(props,Path.Combine(root,"onlyYdd"),new()).Files.Single().RelativePath=="clothing.ydd","YDD default ignores props");
Console.WriteLine($"ALL {passed} CHECKS PASSED. Fixtures: {root}");

static class Fixtures
{
    public static DrawableGeometry Exploded(bool splitNormals)
    {
        var g = Make().DrawableDict.Drawables.data_items[0].DrawableModels.High[0].Geometries[0];
        var old = g.VertexData.VertexBytes; var indices = g.IndexBuffer.Indices;
        var bytes = new byte[indices.Length * g.VertexStride];
        for (int i = 0; i < indices.Length; i++)
            Buffer.BlockCopy(old, indices[i] * g.VertexStride, bytes, i * g.VertexStride, g.VertexStride);
        g.VertexData.VertexBytes = bytes; g.VertexData.VertexCount = indices.Length;
        g.VertexBuffer.VertexCount = (uint)indices.Length; g.VerticesCount = (ushort)indices.Length;
        g.IndexBuffer.Indices = Enumerable.Range(0, indices.Length).Select(i => (ushort)i).ToArray();
        if (splitNormals)
            for (int i = 0; i < indices.Length; i++)
                g.VertexData.SetVector3(i, 3, new Vector3((i / 3 % 11) * .001f, 0, 1));
        return g;
    }
    public static YddFile Make()
    {
        RpfManager.IsGen9 = false;
        var draws = Enumerable.Range(0, 2).Select(MakeDrawable).ToArray();
        return new YddFile { DrawableDict = new DrawableDictionary {
            Hashes = draws.Select(d => JenkHash.GenHash(d.Name)).ToArray(),
            Drawables = new ResourcePointerArray64<Drawable> { data_items = draws } } };
    }
    static Drawable MakeDrawable(int index)
    {
        var shaders = new[] { "ped", "ped_default" }.Select(name => {
            var s = new ShaderFX(); var doc = new XmlDocument();
            doc.LoadXml($"<Item><Name>{name}</Name><FileName>{name}.sps</FileName><RenderBucket value='0'/><Parameters><Item name='specularIntensityMult' type='Vector' x='0.5' y='0' z='0' w='0'/></Parameters></Item>");
            s.ReadXml(doc.DocumentElement!); return s;
        }).ToArray();
        var geometries = new[] { Grid(0), Grid(1) };
        var bounds = new AABB_s { Min = new Vector4(0, 0, 0, 0), Max = new Vector4(3, 1, 0.1f, 0) };
        var model = new DrawableModel {
            Geometries = geometries, ShaderMapping = [0, 1], BoundsData = [bounds, bounds, bounds],
            GeometriesCount1 = 2, GeometriesCount2 = 2, GeometriesCount3 = 2,
            HasSkin = 1, RenderMask = 255 };
        var skeleton = new Skeleton(); var sx = new XmlDocument();
        sx.LoadXml("<Skeleton><Bones><Item><Name>root</Name><Tag value='0'/><Index value='0'/><ParentIndex value='-1'/><SiblingIndex value='-1'/><Flags>RotX, RotY, RotZ, TransX, TransY, TransZ</Flags><Translation x='0' y='0' z='0'/><Rotation x='0' y='0' z='0' w='1'/><Scale x='1' y='1' z='1'/><TransformUnk x='0' y='0' z='0' w='1'/></Item><Item><Name>child</Name><Tag value='1'/><Index value='1'/><ParentIndex value='0'/><SiblingIndex value='-1'/><Flags>RotX, RotY, RotZ</Flags><Translation x='0' y='0.5' z='0'/><Rotation x='0' y='0' z='0' w='1'/><Scale x='1' y='1' z='1'/><TransformUnk x='0' y='0' z='0' w='1'/></Item></Bones></Skeleton>");
        skeleton.ReadXml(sx.DocumentElement!);
        var texture = new Texture { Name = "test_texture", NameHash = JenkHash.GenHash("test_texture"),
            Width = 4, Height = 4, Depth = 1, Stride = 16, Levels = 1, Format = TextureFormat.D3DFMT_A8R8G8B8,
            Data = new TextureData { FullData = Enumerable.Range(0, 64).Select(i => (byte)i).ToArray() } };
        var d = new Drawable {
            Name = "fixture_" + index, FileVFT = 1079456120, Skeleton = skeleton,
            DrawableModels = new DrawableModelsBlock { High = [model] },
            ShaderGroup = new ShaderGroup { Shaders = new ResourcePointerArray64<ShaderFX> { data_items = shaders },
                TextureDictionary = new TextureDictionary { TextureNameHashes = new ResourceSimpleList64_uint { data_items = [texture.NameHash] },
                    Textures = new ResourcePointerList64<Texture> { data_items = [texture] } } },
            BoundingBoxMin = new Vector3(0,0,0), BoundingBoxMax = new Vector3(3,1,0.1f),
            BoundingCenter = new Vector3(1.5f, 0.5f, 0), BoundingSphereRadius = 2,
            LodDistHigh = 9998, LodDistMed = 9998, LodDistLow = 9998, LodDistVlow = 9998,
            LightAttributes = new ResourceSimpleList64<LightAttributes>() };
        d.DrawableModels.Owner = d; d.BuildAllModels(); d.BuildRenderMasks(); d.AssignGeometryShaders(d.ShaderGroup);
        return d;
    }
    public static DrawableGeometry Grid(int material, bool rigid = false)
    {
        const int side = 21; const int count = side * side;
        var declaration = new VertexDeclaration { Flags = rigid ? 89u : 95u, Types = VertexDeclarationTypes.GTAV1 };
        declaration.UpdateCountAndStride();
        var vd = new VertexData { Info = declaration, VertexStride = declaration.Stride, VertexType = (VertexType)declaration.Flags };
        vd.AllocateData(count);
        for (int y = 0; y < side; y++) for (int x = 0; x < side; x++)
        {
            int v = y * side + x; float fx = x / 20f, fy = y / 20f;
            vd.SetVector3(v, 0, new Vector3(fx + material * 2, fy, 0.04f * MathF.Sin(fx * MathF.PI)));
            byte w = (byte)(50 + y * 7);
            if (!rigid) vd.SetColour(v, 1, new Color(w, (byte)(255-w), (byte)0, (byte)0));
            if (!rigid) vd.SetColour(v, 2, new Color((byte)0, (byte)1, (byte)0, (byte)0));
            vd.SetVector3(v, 3, new Vector3(0,0,1)); vd.SetColour(v, 4, new Color((byte)x, (byte)y, (byte)255, (byte)255));
            vd.SetVector2(v, 6, new Vector2(fx, fy));
        }
        var indices = new List<ushort>();
        for (int y = 0; y < side-1; y++) for (int x = 0; x < side-1; x++)
        {
            ushort a = (ushort)(y*side+x), b = (ushort)(a+1), c = (ushort)(a+side), e = (ushort)(c+1);
            indices.AddRange([a,b,c,b,e,c]);
        }
        var bounds = new AABB_s { Min = new Vector4(material*2,0,0,0), Max = new Vector4(material*2+1,1,0.1f,0) };
        return new DrawableGeometry { VertexBuffer = new VertexBuffer { Data1 = vd, Info = declaration,
            VertexStride = declaration.Stride, VertexCount = count }, VertexData = vd,
            IndexBuffer = new IndexBuffer { Indices = indices.ToArray(), IndicesCount = (uint)indices.Count },
            VerticesCount = count, VertexStride = declaration.Stride, BoneIds = rigid ? null : [0,1], BoneIdsCount = (ushort)(rigid ? 0 : 2),
            ShaderID = (ushort)material, AABB = bounds, IndicesCount = (uint)indices.Count, TrianglesCount = (uint)indices.Count/3 };
    }
}
