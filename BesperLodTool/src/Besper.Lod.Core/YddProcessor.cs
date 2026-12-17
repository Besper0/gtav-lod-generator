using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CodeWalker.GameFiles;

namespace Besper.Lod;

public sealed class YddProcessor
{
    // CodeWalker has a process-global format switch. All calls stay serial, including verification.
    private static readonly object Gate = new();

    private static void ValidateLegacy(byte[] bytes)
    {
        if (bytes.Length < 16 || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != 0x37435352)
            throw Issues.Tag(new InvalidDataException("Dosya RSC7 biçiminde bir model değil."), IssueKind.Format);
        if (BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4)) != 165)
            throw Issues.Tag(new NotSupportedException("Yalnızca GTA V Legacy YDD / YDR (sürüm 165) destekleniyor."), IssueKind.Format);
        static long ResourceSize(uint f)
        {
            long pages = ((f >> 27) & 1) + (((f >> 26) & 1) << 1) + (((f >> 25) & 1) << 2)
                + (((f >> 24) & 1) << 3) + (((f >> 17) & 127) << 4) + (((f >> 11) & 63) << 5)
                + (((f >> 7) & 15) << 6) + (((f >> 5) & 3) << 7) + (((f >> 4) & 1) << 8);
            return (0x200L << (int)(f & 15)) * pages;
        }
        long size = ResourceSize(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)))
                  + ResourceSize(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(12)));
        if (bytes.Length > 128 * 1024 * 1024 || size <= 0 || size > 512 * 1024 * 1024)
            throw Issues.Tag(new NotSupportedException("Dosya boyutu ilk sürümün sınırını aşıyor."), IssueKind.Format);
        RpfManager.IsGen9 = false;
    }

    public static YdrFile LoadProp(byte[] bytes)
    {
        ValidateLegacy(bytes);
        var file = new YdrFile();
        Issues.During(() => { file.Load(bytes); return true; }, IssueKind.Format);
        if (file.Drawable?.DrawableModels == null)
            throw Issues.Tag(new InvalidDataException("YDR modeli okunamadı."), IssueKind.Structure);
        return file;
    }

    public static YddFile LoadLegacy(byte[] bytes)
    {
        ValidateLegacy(bytes);
        var file = new YddFile();
        Issues.During(() => { file.Load(bytes); return true; }, IssueKind.Format);
        if (file.DrawableDict?.Drawables?.data_items is not { Length: > 0 } draws ||
            file.DrawableDict.Hashes?.Length != draws.Length)
            throw Issues.Tag(new InvalidDataException("Drawable sözlüğü boş veya tutarsız."), IssueKind.Structure);
        return file;
    }

    public static long Triangles(DrawableModel[]? models) => models?.Sum(m => m.Geometries?.Sum(g => (long)(g.IndexBuffer?.Indices?.Length ?? 0) / 3) ?? 0) ?? 0;

    public FileResult Process(string input, string output, string relative, LodOptions options, CancellationToken cancellation = default)
    {
        options.Validate();
        lock (Gate)
        {
            // XML signatures must have the same numeric formatting regardless of the Windows locale.
            var oldCulture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            string? temp = null;
            try
            {
                cancellation.ThrowIfCancellationRequested();
                if (File.Exists(output)) return new(relative, "Atlandı", "Çıktı dosyası zaten var; üzerine yazılmadı.");
                if (new FileInfo(input).Length > 128 * 1024 * 1024)
                    throw Issues.Tag(new NotSupportedException("Dosya 128 MB sınırını aşıyor."), IssueKind.Format);
                var raw = File.ReadAllBytes(input);
                var prop = options.PropMode ? LoadProp(raw) : null;
                var file = options.PropMode ? null : LoadLegacy(raw);
                Drawable[] drawables = prop != null ? [prop.Drawable] : file!.DrawableDict.Drawables.data_items;
                var propBefore = prop == null ? null : PropSignature(prop.Drawable);
                var highBefore = new string[drawables.Length];
                var resourcesBefore = drawables.Select(ResourceSignature).ToArray();
                var mediumBefore = drawables.Select(d => GeometrySignature(d.DrawableModels?.Med)).ToArray();
                var lowBefore = drawables.Select(d => GeometrySignature(d.DrawableModels?.Low)).ToArray();
                var ids = file?.DrawableDict.Hashes.ToArray();
                var details = new List<GeometryResult>();
                int completedTriangleCounts = 0;
                var forcedWarnings = new List<string>();
                int drawableIndex = 0;
                bool changed = false;
                foreach (var d in drawables)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (d.DrawableModels?.High is not { Length: > 0 } high)
                        throw Issues.Tag(new NotSupportedException("Drawable içinde kaynak High LOD yok."), IssueKind.Structure);
                    if (d.DrawableModels.Extra is { Length: > 0 })
                        throw Issues.Tag(new NotSupportedException("Ek model blokları olan model bu sürümde desteklenmiyor."), IssueKind.Structure);
                    foreach (var m in high)
                    {
                        if (m.Geometries is not { Length: > 0 } || m.HasSkin > 1 ||
                            m.ShaderMapping?.Length != m.Geometries.Length ||
                            m.BoundsData?.Length != (m.Geometries.Length > 1 ? m.Geometries.Length + 1 : 1))
                            throw Issues.Tag(new InvalidDataException("Model, materyal veya sınır verileri tutarsız."), IssueKind.Structure);
                        foreach (var g in m.Geometries)
                        {
                            if (g.ShaderID >= (d.ShaderGroup?.Shaders?.data_items?.Length ?? 0))
                                throw Issues.Tag(new InvalidDataException("Materyal indeksi geçersiz."), IssueKind.Structure);
                            if (options.ForceTarget)
                                forcedWarnings.AddRange(ForcedReducer.PrepareSourceGeometry(g).Select(n => $"{d.Name}: {n}"));
                            else if (MeshReducer.PrepareSourceGeometry(g, m.HasSkin == 1)) completedTriangleCounts++;
                        }
                    }
                    highBefore[drawableIndex++] = GeometrySignature(high);
                    var generatedMedium = new Dictionary<(int Model, int Geometry), ReductionResult>();
                    DrawableModel[] Generate(float ratio, string level)
                    {
                        var models = new DrawableModel[high.Length];
                        for (int mi = 0; mi < high.Length; mi++)
                        {
                            cancellation.ThrowIfCancellationRequested();
                            var source = high[mi];
                            var model = Copy.Shallow(source);
                            model.Geometries = new DrawableGeometry[source.Geometries.Length];
                            for (int gi = 0; gi < source.Geometries.Length; gi++)
                            {
                                cancellation.ThrowIfCancellationRequested();
                                var g = source.Geometries[gi];
                                var reduced = MeshReducer.Reduce(g, source.HasSkin == 1, ratio, options.MaxError, options.HairMode, options.ForceTarget,
                                    options.MergeByDistance ? options.MergeDistance : 0, cancellation, propMode: options.PropMode);
                                if (level == "Medium") generatedMedium[(mi, gi)] = reduced;
                                else if (generatedMedium.TryGetValue((mi, gi), out var medium) &&
                                    reduced.Geometry.IndexBuffer.Indices.Length > medium.Geometry.IndexBuffer.Indices.Length)
                                    reduced = medium with { Geometry = Copy.Shallow(medium.Geometry), Target = reduced.Target,
                                        Note = reduced.Note + " Low sonucu Medium'dan büyük olacağı için doğrulanmış Medium geometrisi korundu." };
                                model.Geometries[gi] = reduced.Geometry;
                                details.Add(new(d.Name ?? "drawable", level, mi, gi, g.IndexBuffer.Indices.Length / 3,
                                    reduced.Target, reduced.Geometry.IndexBuffer.Indices.Length / 3,
                                    reduced.Geometry.VertexData.VertexCount, reduced.Error, g.VertexData.VertexCount,
                                    reduced.UniqueVertices, reduced.BoneLockedVertices, reduced.Note, reduced.Method, reduced.ErrorMeasured, reduced.Merge));
                            }
                            models[mi] = model;
                        }
                        return models;
                    }
                    if (options.GenerateMedium && (options.ReplaceExistingLods || d.DrawableModels.Med is not { Length: > 0 }))
                    {
                        d.DrawableModels.Med = Generate(options.MediumRatio, "Medium");
                        d.RenderMaskFlagsMed = d.RenderMaskFlagsHigh;
                        if (!float.IsFinite(d.LodDistMed) || d.LodDistMed <= 0)
                            d.LodDistMed = d.LodDistHigh > 0 && float.IsFinite(d.LodDistHigh) ? d.LodDistHigh : 9998f;
                        changed = true;
                    }
                    if (options.GenerateLow && (options.ReplaceExistingLods || d.DrawableModels.Low is not { Length: > 0 }))
                    {
                        d.DrawableModels.Low = Generate(options.LowRatio, "Low");
                        d.RenderMaskFlagsLow = d.RenderMaskFlagsHigh;
                        if (!float.IsFinite(d.LodDistLow) || d.LodDistLow <= 0)
                            d.LodDistLow = d.LodDistMed > 0 && float.IsFinite(d.LodDistMed) ? d.LodDistMed
                                : d.LodDistHigh > 0 && float.IsFinite(d.LodDistHigh) ? d.LodDistHigh : 9998f;
                        changed = true;
                    }
                    if (prop != null && changed && options.FixPropDistances)
                        RepairPropDistances(d);
                    d.BuildAllModels();
                    d.AssignGeometryShaders(d.ShaderGroup);
                    // Do not rebuild all masks or bounds: source High and untouched levels remain as loaded.
                }
                if (!changed) return new(relative, "Atlandı", "Seçilen LOD seviyeleri zaten mevcut.",
                    drawables.Sum(d => Triangles(d.DrawableModels.High)),
                    drawables.Sum(d => Triangles(d.DrawableModels.Med)), drawables.Sum(d => Triangles(d.DrawableModels.Low)), Issue: IssueKind.ExistingLods);
                var expected = drawables.Select(d => new[] { GeometrySignature(d.DrawableModels.High),
                    GeometrySignature(d.DrawableModels.Med), GeometrySignature(d.DrawableModels.Low),
                    GeometrySignature(d.DrawableModels.VLow) }).ToArray();
                var flags = drawables.Select(d => (d.RenderMaskFlagsHigh, d.RenderMaskFlagsMed, d.RenderMaskFlagsLow,
                    d.RenderMaskFlagsVlow, d.LodDistHigh, d.LodDistMed, d.LodDistLow, d.LodDistVlow)).ToArray();
                for (int i = 0; i < drawables.Length; i++)
                {
                    var m = drawables[i].DrawableModels;
                    if ((m.Low != null && m.Med == null) || (m.VLow != null && (m.Med == null || m.Low == null)))
                        drawables[i] = LegacyDrawableWriter.Wrap(drawables[i]);
                }
                // A sparse LOD layout may have replaced the root drawable with a custom writer.
                if (prop != null) prop.Drawable = drawables[0];
                byte[] result = Issues.During(() => prop != null ? prop.Save() : file!.Save(), IssueKind.Verification);
                cancellation.ThrowIfCancellationRequested();
                Drawable[] checkedDrawables;
                if (prop != null)
                {
                    var reopened = Issues.During(() => LoadProp(result), IssueKind.Verification);
                    if (PropSignature(reopened.Drawable) != propBefore)
                        throw Issues.Tag(new InvalidDataException("Doğrulama: YDR adı, çarpışma veya ışık verisi değişti."), IssueKind.Verification);
                    var models = reopened.Drawable.DrawableModels;
                    if ((options.GenerateMedium && Triangles(models.Med) == 0) ||
                        (options.GenerateLow && Triangles(models.Low) == 0))
                        throw Issues.Tag(new InvalidDataException("YDR: seçilen LOD boş veya eksik."), IssueKind.Verification);
                    checkedDrawables = [reopened.Drawable];
                }
                else
                {
                    var reopened = Issues.During(() => LoadLegacy(result), IssueKind.Verification);
                    if (!reopened.DrawableDict.Hashes.SequenceEqual(ids!))
                        throw Issues.Tag(new InvalidDataException("Doğrulama: drawable kimlikleri değişti."), IssueKind.Verification);
                    checkedDrawables = reopened.DrawableDict.Drawables.data_items;
                }
                for (int i = 0; i < checkedDrawables.Length; i++)
                {
                    var d = checkedDrawables[i];
                    var actual = new[] { GeometrySignature(d.DrawableModels.High), GeometrySignature(d.DrawableModels.Med),
                        GeometrySignature(d.DrawableModels.Low), GeometrySignature(d.DrawableModels.VLow) };
                    if ((!options.GenerateMedium && actual[1] != mediumBefore[i]) ||
                        (!options.GenerateLow && actual[2] != lowBefore[i]))
                        throw Issues.Tag(new InvalidDataException("Doğrulama: kapalı LOD seviyesi değişti."), IssueKind.Verification);
                    if (!actual.SequenceEqual(expected[i]) || actual[0] != highBefore[i])
                        throw Issues.Tag(new InvalidDataException($"Doğrulama: LOD geometri verileri eşleşmedi. Level matches: {string.Join(",", actual.Zip(expected[i], (a,b) => a==b))}; High: {actual[0] == highBefore[i]}"), IssueKind.Verification);
                    if (ResourceSignature(d) != resourcesBefore[i])
                        throw Issues.Tag(new InvalidDataException("Doğrulama: iskelet, materyal veya doku verileri eşleşmedi."), IssueKind.Verification);
                    if ((d.RenderMaskFlagsHigh, d.RenderMaskFlagsMed, d.RenderMaskFlagsLow, d.RenderMaskFlagsVlow,
                        d.LodDistHigh, d.LodDistMed, d.LodDistLow, d.LodDistVlow) != flags[i])
                        throw Issues.Tag(new InvalidDataException("Doğrulama: LOD bayrakları veya mesafeleri eşleşmedi."), IssueKind.Verification);
                }
                cancellation.ThrowIfCancellationRequested();
                Directory.CreateDirectory(Path.GetDirectoryName(output)!);
                temp = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllBytes(temp, result);
                cancellation.ThrowIfCancellationRequested();
                File.Move(temp, output, false);
                temp = null;
                int missed = details.Count(g => g.AfterTriangles > g.TargetTriangles);
                string message = missed == 0 ? "LOD'lar üretildi ve yeniden açılarak doğrulandı."
                    : $"LOD'lar üretildi ve doğrulandı. {missed} parçada hedefe ulaşılamadı; ayrıntılar dosya ayrıntıları panelinde ve raporda.";
                if (completedTriangleCounts > 0)
                    message += $" {completedTriangleCounts} parçanın sıfır bırakılmış üçgen sayısı geçerli indekslerden tamamlandı.";
                if (options.ForceTarget)
                {
                    int cut = details.Count(g => g.Method == "ForcedFaceSelection");
                    message = $"Zorla üretildi ve yeniden açılarak doğrulandı. Kalite korumaları uygulanmadı. Yüz silmeyle tamamlanan parça: {cut}.";
                    if (forcedWarnings.Count > 0) message += $" Yok sayılan / düzeltilen kaynak uyarısı: {forcedWarnings.Count}; dosya ayrıntılarına bak.";
                }
                if (options.MergeByDistance)
                    message += " Medium / Low kopyalarına sadeleştirmeden önce mesafeye göre merge uygulandı; High geometrisi korunuyor.";
                if (prop != null)
                {
                    var saved = checkedDrawables[0];
                    message += $" YDR · High {saved.LodDistHigh:G6} / Medium {saved.LodDistMed:G6} / Low {saved.LodDistLow:G6} (LodDist).";
                }
                return new(relative, options.ForceTarget ? "Zorlandı" : missed == 0 ? "Tamamlandı" : "Hedef sınırlı", message,
                    drawables.Sum(d => Triangles(d.DrawableModels.High)),
                    drawables.Sum(d => Triangles(d.DrawableModels.Med)),
                    drawables.Sum(d => Triangles(d.DrawableModels.Low)), details, forcedWarnings.Count > 0 ? forcedWarnings : null);
            }
            finally
            {
                CultureInfo.CurrentCulture = oldCulture;
                if (temp != null && File.Exists(temp)) File.Delete(temp);
            }
        }
    }

    public static string GeometrySignature(DrawableModel[]? models)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(models?.Length ?? 0);
        foreach (var m in models ?? [])
        {
            w.Write(m.SkeletonBinding); w.Write(m.RenderMaskFlags);
            foreach (var b in m.BoundsData ?? [])
            { w.Write(b.Min.X); w.Write(b.Min.Y); w.Write(b.Min.Z); w.Write(b.Min.W); w.Write(b.Max.X); w.Write(b.Max.Y); w.Write(b.Max.Z); w.Write(b.Max.W); }
            foreach (var g in m.Geometries ?? [])
            {
                w.Write(g.ShaderID); w.Write(g.Unknown_62h);
                w.Write(g.VertexData.VertexCount); w.Write(g.VertexData.VertexStride);
                w.Write(g.VertexBuffer.Info.Flags); w.Write((ulong)g.VertexBuffer.Info.Types);
                w.Write(g.VertexBuffer.Flags);
                // Include secondary stream bytes as force mode may accept special buffers.
                var secondary = g.VertexBuffer.Data2?.VertexBytes;
                w.Write(secondary?.Length ?? 0);
                if (secondary != null) w.Write(secondary);
                w.Write(g.VertexData.VertexBytes.Length); w.Write(g.VertexData.VertexBytes);
                w.Write(g.IndexBuffer.Indices.Length);
                foreach (ushort i in g.IndexBuffer.Indices) w.Write(i);
                w.Write(g.BoneIds?.Length ?? 0);
                foreach (ushort b in g.BoneIds ?? []) w.Write(b);
            }
        }
        return Convert.ToHexString(SHA256.HashData(ms.ToArray()));
    }

    // Only adjust switch distances on props with a missing or unordered transition.
    // Keep the last active cutoff and all absent slots intact.
    private static void RepairPropDistances(Drawable d)
    {
        var slots = new List<int> { 0 };
        if (d.DrawableModels.Med is { Length: > 0 }) slots.Add(1);
        if (d.DrawableModels.Low is { Length: > 0 }) slots.Add(2);
        if (d.DrawableModels.VLow is { Length: > 0 }) slots.Add(3);
        float[] values = [d.LodDistHigh, d.LodDistMed, d.LodDistLow, d.LodDistVlow];
        static bool Positive(float value) => float.IsFinite(value) && value > 0;
        if (!Positive(values[slots[^1]])) values[slots[^1]] = 9998f;
        for (int i = slots.Count - 2; i >= 0; --i)
        {
            int slot = slots[i];
            float next = values[slots[i + 1]];
            if (Positive(values[slot]) && values[slot] < next) continue;
            float preferred = slot switch { 0 => 30f, 1 => 60f, _ => 120f };
            // Retain a usable earlier threshold when repairing a later one.
            float previous = i > 0 ? values[slots[i - 1]] : 0;
            if (Positive(previous) && previous < next && previous >= preferred)
                preferred = previous + (next - previous) / 2;
            values[slot] = preferred < next ? preferred : next * (i + 1) / (i + 2);
        }
        d.LodDistHigh = values[0]; d.LodDistMed = values[1];
        d.LodDistLow = values[2]; d.LodDistVlow = values[3];
    }

    private static string PropSignature(Drawable d)
    {
        var sb = new StringBuilder();
        sb.Append(d.Name).Append('|');
        if (d.Bound != null) Bounds.WriteXmlNode(d.Bound, sb, 0);
        foreach (var light in d.LightAttributes?.data_items ?? []) light.WriteXml(sb, 0);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    private static string ResourceSignature(Drawable d)
    {
        var sb = new StringBuilder();
        d.Skeleton?.WriteXml(sb, 0);
        d.Joints?.WriteXml(sb, 0);
        foreach (var shader in d.ShaderGroup?.Shaders?.data_items ?? []) shader.WriteXml(sb, 0);
        foreach (var texture in d.ShaderGroup?.TextureDictionary?.Textures?.data_items ?? [])
        {
            sb.Append(texture.Name).Append('|').Append(texture.Width).Append('|').Append(texture.Height)
              .Append('|').Append(texture.Depth).Append('|').Append(texture.Levels).Append('|').Append(texture.Format)
              .Append('|').Append(Convert.ToHexString(SHA256.HashData(texture.Data?.FullData ?? [])));
        }
        sb.Append(d.BoundingBoxMin).Append(d.BoundingBoxMax).Append(d.BoundingCenter).Append(d.BoundingSphereRadius);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }
}
