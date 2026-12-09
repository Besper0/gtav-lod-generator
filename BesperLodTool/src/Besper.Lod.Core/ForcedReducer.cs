using System.Runtime.InteropServices;
using CodeWalker.GameFiles;

namespace Besper.Lod;

// Opt-in destructive reduction. Input addressability and serialization checks remain mandatory.
public static class ForcedReducer
{
    [DllImport("meshoptimizer", CallingConvention = CallingConvention.Cdecl)]
    private static extern unsafe nuint meshopt_generateVertexRemap(uint* destination, uint* indices,
        nuint indexCount, byte* vertices, nuint vertexCount, nuint vertexSize);

    [DllImport("meshoptimizer", CallingConvention = CallingConvention.Cdecl)]
    private static extern unsafe nuint meshopt_simplifyWithAttributes(uint* destination, uint* indices,
        nuint indexCount, float* positions, nuint vertexCount, nuint stride, float* attributes,
        nuint attributeStride, float* weights, nuint attributeCount, byte* locks,
        nuint targetCount, float error, uint options, float* resultError);

    [DllImport("meshoptimizer", CallingConvention = CallingConvention.Cdecl)]
    private static extern unsafe nuint meshopt_simplifySloppy(uint* destination, uint* indices,
        nuint indexCount, float* positions, nuint vertexCount, nuint stride,
        byte* locks, nuint targetCount, float error, float* resultError);

    public static int ValidateReadableGeometry(DrawableGeometry g)
    {
        var data = g.VertexData ?? throw Issues.Tag(new InvalidDataException("Zorla: okunabilir vertex verisi yok."), IssueKind.VertexData);
        var info = g.VertexBuffer?.Info ?? throw Issues.Tag(new InvalidDataException("Zorla: vertex tanımı yok."), IssueKind.Unsupported);
        if (info.Types != VertexDeclarationTypes.GTAV1 || (info.Flags & 1) == 0 ||
            info.GetComponentType(0) != VertexComponentType.Float3)
            throw Issues.Tag(new NotSupportedException("Zorla: konumları çözülemeyen vertex düzeni desteklenmiyor."), IssueKind.Unsupported);
        int stride = info.Stride;
        if (stride < 12 || stride > 256 || data.VertexStride != stride ||
            data.VertexBytes is not { Length: > 0 } bytes || bytes.Length % stride != 0)
            throw Issues.Tag(new InvalidDataException("Zorla: ham vertex uzunluğu / kayıt düzeni okunamıyor."), IssueKind.BufferMismatch);
        int count = bytes.Length / stride;
        if (count < 3 || count > ushort.MaxValue)
            throw Issues.Tag(new InvalidDataException("Zorla: okunabilir vertex sayısı 3–65535 aralığında olmalı."), IssueKind.VertexLimit);
        var indices = g.IndexBuffer?.Indices;
        if (indices is not { Length: > 0 } || indices.Length % 3 != 0 || indices.Any(i => i >= count))
            throw Issues.Tag(new InvalidDataException("Zorla: üçgen indeksleri eksik, üçlü değil veya vertex aralığının dışında."), IssueKind.Indices);
        int offset = info.GetComponentOffset(0);
        for (int v = 0; v < count; v++)
            for (int k = 0; k < 3; k++)
                if (!float.IsFinite(BitConverter.ToSingle(bytes, v * stride + offset + k * 4)))
                    throw Issues.Tag(new InvalidDataException("Zorla: konum verisinde NaN / sonsuz değer var."), IssueKind.VertexData);
        return count;
    }

    // Repair redundant headers from complete, readable arrays, without changing High payload bytes.
    public static List<string> PrepareSourceGeometry(DrawableGeometry g)
    {
        int count = ValidateReadableGeometry(g), stride = g.VertexBuffer.Info.Stride;
        var notes = new List<string>();
        int indices = g.IndexBuffer.Indices.Length;
        if (g.VertexData.VertexCount != count || g.VerticesCount != count || g.VertexBuffer.VertexCount != count ||
            g.VertexStride != stride || g.VertexBuffer.VertexStride != stride ||
            g.IndicesCount != indices || g.IndexBuffer.IndicesCount != indices || g.TrianglesCount != indices / 3)
        {
            notes.Add("Geometri / buffer sayaçları okunabilir veri uzunluklarından düzeltildi.");
            g.VertexData.VertexCount = count; g.VerticesCount = (ushort)count; g.VertexBuffer.VertexCount = (uint)count;
            g.VertexStride = (ushort)stride; g.VertexBuffer.VertexStride = (ushort)stride;
            g.IndicesCount = (uint)indices; g.IndexBuffer.IndicesCount = (uint)indices;
            g.TrianglesCount = (uint)(indices / 3);
        }
        if (g.VertexBuffer.Flags != 0)
            notes.Add($"Özel vertex buffer bayrağı ({g.VertexBuffer.Flags}) LOD üretimini engellemedi; yeni LOD standart bayrakla yazıldı.");
        if (g.Unknown_62h != 3)
            notes.Add($"Kaynağın primitive işareti ({g.Unknown_62h}) LOD için yok sayıldı; indeksler üçgen üçlüleri olarak yorumlandı.");
        if ((g.VertexBuffer.Data1 != null && !g.VertexBuffer.Data1.VertexBytes.SequenceEqual(g.VertexData.VertexBytes)) ||
            (g.VertexBuffer.Data2 != null && !g.VertexBuffer.Data2.VertexBytes.SequenceEqual(g.VertexData.VertexBytes)))
            notes.Add("Farklı vertex akışları mevcut; LOD yalnızca CodeWalker'ın seçtiği ana akıştan üretildi.");
        return notes;
    }

    public static unsafe ReductionResult Reduce(DrawableGeometry source, float ratio, int? targetTriangles = null)
    {
        if (!float.IsFinite(ratio) || ratio <= 0 || ratio >= 1) throw new ArgumentException("Zorla: oran 0 ile 1 arasında olmalı.");
        int originalCount = ValidateReadableGeometry(source), stride = source.VertexBuffer.Info.Stride;
        var indices = source.IndexBuffer.Indices.Select(i => (uint)i).ToArray();
        int target = targetTriangles ?? Math.Max(1, (int)Math.Floor(indices.Length / 3 * ratio));
        if (target < 1 || target > indices.Length / 3) throw new ArgumentException("Zorla: hedef üçgen sayısı geçersiz.");
        var mapping = new uint[originalCount];
        int unique;
        fixed (uint* mapPtr = mapping, indexPtr = indices)
        fixed (byte* bytesPtr = source.VertexData.VertexBytes)
            unique = checked((int)meshopt_generateVertexRemap(mapPtr, indexPtr, (nuint)indices.Length,
                bytesPtr, (nuint)originalCount, (nuint)stride));
        if (unique < 1 || unique > originalCount) throw Issues.Tag(new InvalidDataException("Zorla: vertex eşleme sonucu geçersiz."), IssueKind.Reduction);
        var first = Enumerable.Repeat(uint.MaxValue, unique).ToArray();
        for (int i = 0; i < indices.Length; i++)
        {
            uint old = indices[i], mapped = mapping[old];
            if (mapped >= unique) throw Issues.Tag(new InvalidDataException("Zorla: vertex eşlemesi sınır dışında."), IssueKind.Reduction);
            if (first[mapped] == uint.MaxValue) first[mapped] = old;
            indices[i] = mapped;
        }
        var positions = new float[unique * 3];
        int positionOffset = source.VertexBuffer.Info.GetComponentOffset(0);
        for (int v = 0; v < unique; v++)
            for (int k = 0; k < 3; k++)
                positions[v * 3 + k] = BitConverter.ToSingle(source.VertexData.VertexBytes,
                    checked((int)first[v] * stride + positionOffset + k * 4));

        // Work in normalized finite coordinates, even for unusually large finite inputs.
        var minimum = new double[] { double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity };
        var maximum = new double[] { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
        for (int v = 0; v < unique; v++) for (int k = 0; k < 3; k++)
        { minimum[k] = Math.Min(minimum[k], positions[v * 3 + k]); maximum[k] = Math.Max(maximum[k], positions[v * 3 + k]); }
        double extent = Enumerable.Range(0, 3).Max(k => maximum[k] - minimum[k]);
        if (extent > 0)
            for (int v = 0; v < unique; v++) for (int k = 0; k < 3; k++)
                positions[v * 3 + k] = (float)(((double)positions[v * 3 + k] - minimum[k]) / extent);

        uint[] best = indices; int count = indices.Length;
        float error = 0; bool errorMeasured = false;
        string method = "ForcedFaceSelection";
        // Ignore vertex attributes, seam locks, bone-set locks and the user's error limit.
        var candidate = new uint[indices.Length];
        float nativeError = 0; nuint nativeCount;
        fixed (uint* destPtr = candidate, indexPtr = indices)
        fixed (float* posPtr = positions)
            nativeCount = meshopt_simplifyWithAttributes(destPtr, indexPtr, (nuint)indices.Length,
                posPtr, (nuint)unique, 12, null, 0, null, 0, null,
                (nuint)(target * 3), 1f, 32u | 8u /* Permissive | Prune */, &nativeError);
        bool ValidCandidate(uint[] values, nuint length, float measuredError)
        {
            if (length == 0 || length > (nuint)indices.Length || length % 3 != 0 || !float.IsFinite(measuredError)) return false;
            for (int i = 0; i < (int)length; i++) if (values[i] >= unique) return false;
            return true;
        }
        if (ValidCandidate(candidate, nativeCount, nativeError))
        { best = candidate; count = (int)nativeCount; error = nativeError; errorMeasured = true; method = "ForcedSimplify"; }
        if (count / 3 > target)
        {
            var clustered = new uint[indices.Length]; nativeError = 0;
            fixed (uint* destPtr = clustered, indexPtr = indices)
            fixed (float* posPtr = positions)
                nativeCount = meshopt_simplifySloppy(destPtr, indexPtr, (nuint)indices.Length,
                    posPtr, (nuint)unique, 12, null, (nuint)(target * 3), 1f, &nativeError);
            if (ValidCandidate(clustered, nativeCount, nativeError) && nativeCount < (nuint)count)
            { best = clustered; count = (int)nativeCount; error = nativeError; errorMeasured = true; method = "ForcedCluster"; }
        }
        if (count / 3 > target)
        {
            // Last resort: retain the largest-area triangles, with stable tie-breaking.
            // This is face removal (may leave holes), not an error-bounded decimation.
            best = SelectLargestFaces(best, count, positions, target);
            count = best.Length; error = 0; errorMeasured = false; method = "ForcedFaceSelection";
        }
        var used = new List<uint>(); var remap = new Dictionary<uint, ushort>();
        var outputIndices = new ushort[count];
        for (int i = 0; i < count; i++)
        {
            uint old = best[i];
            if (!remap.TryGetValue(old, out ushort mapped))
            { mapped = checked((ushort)used.Count); remap.Add(old, mapped); used.Add(old); }
            outputIndices[i] = mapped;
        }
        // Degenerate input can deduplicate to one vertex. Padding unused records keeps
        // a legal buffer without restoring the original (over-budget) triangle list.
        while (used.Count < 3) used.Add(used[0]);
        var bytes = new byte[used.Count * stride];
        for (int i = 0; i < used.Count; i++)
            Buffer.BlockCopy(source.VertexData.VertexBytes, checked((int)first[used[i]] * stride), bytes, i * stride, stride);
        var data = Copy.Shallow(source.VertexData); data.VertexCount = used.Count; data.VertexBytes = bytes;
        var vb = Copy.Shallow(source.VertexBuffer); vb.VertexCount = (uint)used.Count; vb.VertexStride = (ushort)stride;
        vb.Flags = 0; vb.Data1 = data; vb.Data2 = source.VertexBuffer.Data2 == null ? null : data;
        var ib = Copy.Shallow(source.IndexBuffer); ib.Indices = outputIndices; ib.IndicesCount = (uint)count;
        var result = Copy.Shallow(source); result.VertexBuffer = vb; result.VertexData = data; result.IndexBuffer = ib;
        result.VerticesCount = (ushort)used.Count; result.VertexStride = (ushort)stride;
        result.IndicesCount = (uint)count; result.TrianglesCount = (uint)(count / 3); result.Unknown_62h = 3;
        ValidateReadableGeometry(result);
        if (count / 3 > target) throw Issues.Tag(new InvalidDataException("Zorla: hedef üst sınırı sağlanamadı."), IssueKind.Reduction);
        string note = method == "ForcedFaceSelection"
            ? "Zorla: hedefe ulaşmak için yüzler silindi; delikler oluşabilir. Hata ölçülmedi (Error alanı kullanılamaz)."
            : "Zorla: hata sınırı, kenar/UV/normal ve kemik geçişi korumaları uygulanmadı. Error yalnızca konum hatasıdır.";
        return new(result, target, error, unique, 0, note, method, errorMeasured);
    }

    internal static uint[] SelectLargestFaces(uint[] indices, int count, float[] positions, int target)
    {
        double AreaSquared(int triangle)
        {
            int a = (int)indices[triangle * 3] * 3, b = (int)indices[triangle * 3 + 1] * 3, c = (int)indices[triangle * 3 + 2] * 3;
            double ux = (double)positions[b] - positions[a], uy = (double)positions[b + 1] - positions[a + 1], uz = (double)positions[b + 2] - positions[a + 2];
            double vx = (double)positions[c] - positions[a], vy = (double)positions[c + 1] - positions[a + 1], vz = (double)positions[c + 2] - positions[a + 2];
            double x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx;
            return x * x + y * y + z * z;
        }
        var keep = Enumerable.Range(0, count / 3).OrderByDescending(AreaSquared).ThenBy(i => i).Take(target).OrderBy(i => i);
        return keep.SelectMany(i => new[] { indices[i * 3], indices[i * 3 + 1], indices[i * 3 + 2] }).ToArray();
    }
}
