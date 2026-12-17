using System.Reflection;
using System.Runtime.InteropServices;
using CodeWalker.GameFiles;

namespace Besper.Lod;

internal static class Copy
{
    private static readonly MethodInfo CloneMethod = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance)!;
    public static T Shallow<T>(T source) where T : class => (T)CloneMethod.Invoke(source, null)!;
}

public static class MeshReducer
{
    [DllImport("meshoptimizer", CallingConvention = CallingConvention.Cdecl)]
    private static extern unsafe nuint meshopt_generateVertexRemap(
        uint* destination, uint* indices, nuint indexCount, byte* vertices, nuint vertexCount, nuint vertexSize);

    [DllImport("meshoptimizer", CallingConvention = CallingConvention.Cdecl)]
    private static extern unsafe nuint meshopt_simplifyWithAttributes(
        uint* destination, uint* indices, nuint indexCount, float* positions, nuint vertexCount,
        nuint positionStride, float* attributes, nuint attributeStride, float* weights,
        nuint attributeCount, byte* locks, nuint targetCount, float error, uint options, float* resultError);

    // Some Legacy exporters leave only this redundant count at zero. Never infer any
    // vertex/index buffer size or accept a nonzero contradictory triangle count.
    public static bool PrepareSourceGeometry(DrawableGeometry g, bool skinned)
    {
        bool missing = g.TrianglesCount == 0 && g.IndexBuffer?.Indices is { Length: > 0 };
        ValidateGeometry(g, skinned, missing);
        if (missing) g.TrianglesCount = (uint)(g.IndexBuffer!.Indices.Length / 3);
        return missing;
    }

    public static void ValidateGeometry(DrawableGeometry g, bool skinned) => ValidateGeometry(g, skinned, false);

    private static void ValidateGeometry(DrawableGeometry g, bool skinned, bool allowMissingTriangleCount)
    {
        var vd = g.VertexData ?? throw Issues.Tag(new InvalidDataException("Vertex verisi yok."), IssueKind.VertexData);
        var info = g.VertexBuffer?.Info ?? throw Issues.Tag(new InvalidDataException("Vertex tanımı yok."), IssueKind.Unsupported);
        if (info.Types != VertexDeclarationTypes.GTAV1)
            throw Issues.Tag(new NotSupportedException("Bu vertex düzeni ilk sürümde desteklenmiyor (kumaş fiziği veya özel format olabilir)."), IssueKind.Unsupported);
        if ((info.Flags & 1) == 0 || info.GetComponentType(0) != VertexComponentType.Float3)
            throw Issues.Tag(new NotSupportedException("Standart Float3 konum verisi bulunamadı."), IssueKind.Unsupported);
        if (vd.VertexCount < 3 || vd.VertexCount > ushort.MaxValue)
            throw Issues.Tag(new InvalidDataException("Vertex sayısı 3–65535 aralığında olmalı."), IssueKind.VertexLimit);
        if (g.Unknown_62h != 3 ||
            vd.VertexStride != info.Stride || vd.VertexStride <= 0 ||
            vd.VertexBytes?.Length != checked(vd.VertexCount * info.Stride))
            throw Issues.Tag(new InvalidDataException("Geometri sayıları veya vertex uzunluğu geçersiz."), IssueKind.BufferMismatch);
        if (g.VertexBuffer.Data1 != null && !g.VertexBuffer.Data1.VertexBytes.SequenceEqual(vd.VertexBytes))
            throw Issues.Tag(new NotSupportedException("Birden fazla farklı vertex akışı desteklenmiyor."), IssueKind.Unsupported);
        if (g.VertexBuffer.Data2 != null && !g.VertexBuffer.Data2.VertexBytes.SequenceEqual(vd.VertexBytes))
            throw Issues.Tag(new NotSupportedException("İkincil vertex akışı farklı; dosya atlandı."), IssueKind.Unsupported);
        var indices = g.IndexBuffer?.Indices ?? throw Issues.Tag(new InvalidDataException("Üçgen indeksleri yok."), IssueKind.Indices);
        if (indices.Length == 0 || indices.Length % 3 != 0 || indices.Any(i => i >= vd.VertexCount))
            throw Issues.Tag(new InvalidDataException("Üçgen indeksleri geçersiz."), IssueKind.Indices);
        if (g.VertexStride != info.Stride || g.VertexBuffer.VertexStride != info.Stride || g.VertexBuffer.VertexCount != vd.VertexCount ||
            g.VerticesCount != vd.VertexCount || g.IndexBuffer.IndicesCount != indices.Length ||
            g.IndicesCount != indices.Length || (g.TrianglesCount != indices.Length / 3 && !allowMissingTriangleCount))
            throw Issues.Tag(new InvalidDataException($"Geometri / buffer eşleşmiyor: vertex {g.VerticesCount}/{g.VertexBuffer.VertexCount}/{vd.VertexCount}; " +
                $"stride {g.VertexStride}/{g.VertexBuffer.VertexStride}/{info.Stride}; indeks {g.IndicesCount}/{g.IndexBuffer.IndicesCount}/{indices.Length}; " +
                $"üçgen {g.TrianglesCount}/{indices.Length / 3}. Dosya değiştirilmedi."), IssueKind.BufferMismatch);
        if (g.VertexBuffer.Flags != 0)
            throw Issues.Tag(new NotSupportedException("Özel vertex buffer bayrakları bu sürümde desteklenmiyor."), IssueKind.Unsupported);
        if (skinned && ((info.Flags & 6) != 6 ||
            info.GetComponentType(1) is not (VertexComponentType.Colour or VertexComponentType.UByte4) ||
            info.GetComponentType(2) is not (VertexComponentType.Colour or VertexComponentType.UByte4)))
            throw Issues.Tag(new NotSupportedException("Standart kemik ağırlığı / kemik indeksi bulunamadı."), IssueKind.Skin);
        for (int v = 0; v < vd.VertexCount; v++)
        {
            var p = vd.GetVector3(v, 0);
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z))
                throw Issues.Tag(new InvalidDataException("Geometride geçersiz konum var."), IssueKind.VertexData);
            if (skinned)
            {
                int sum = 0;
                int at = v * info.Stride;
                int wo = info.GetComponentOffset(1), io = info.GetComponentOffset(2);
                for (int j = 0; j < 4; j++)
                {
                    int weight = vd.VertexBytes[at + wo + j];
                    sum += weight;
                    if (weight > 0 && g.BoneIds?.Length > 0 && vd.VertexBytes[at + io + j] >= g.BoneIds.Length)
                        throw Issues.Tag(new InvalidDataException("Kemik indeksi geometri paletinin dışında."), IssueKind.Skin);
                }
                if (sum < 250 || sum > 260)
                    throw Issues.Tag(new InvalidDataException("Kemik ağırlıkları normalize değil; dosya değiştirilmedi."), IssueKind.Skin);
            }
        }
    }

    public static ReductionResult Reduce(DrawableGeometry source, bool skinned, float ratio, float maxError,
        bool hairMode = false, bool forceTarget = false, float mergeDistance = 0, CancellationToken cancellation = default, bool propMode = false)
    {
        if (!float.IsFinite(mergeDistance) || mergeDistance < 0) throw new ArgumentException("Merge mesafesi geçersiz.");
        ReductionResult Simplify(DrawableGeometry input, int? target = null)
        {
            var first = ReduceCore(input, skinned, ratio, maxError, !propMode && hairMode, forceTarget, target);
            if (!propMode || forceTarget) return first;
            first = first with { Method = "PropStandard" };
            int triangles = first.Geometry.IndexBuffer.Indices.Length / 3;
            if (triangles <= first.Target) return first;
            cancellation.ThrowIfCancellationRequested();
            // Retry from the same input, including any weld. Never stack two simplifications.
            try
            {
                var alternate = ReduceCore(input, skinned, ratio, maxError, true, false, first.Target);
                int count = alternate.Geometry.IndexBuffer.Indices.Length / 3;
                if (count > 0 && Math.Abs(count - first.Target) < triangles - first.Target &&
                    float.IsFinite(alternate.Error) && alternate.Error <= maxError)
                    return alternate with { Method = "PropAdaptive", Note = count > first.Target
                        ? "YDR: Ayrık yüzey denemesinde de hedefe ulaşılamadı." : null };
            }
            catch (Exception ex) when (ex is InvalidDataException or NotSupportedException)
            {
                return first with { Note = first.Note + " YDR: " + ex.Message };
            }
            return first;
        }
        if (mergeDistance == 0) return Simplify(source);
        if (!float.IsFinite(ratio) || ratio <= 0 || ratio >= 1) throw new ArgumentException("Oran 0 ile 1 arasında olmalı.");
        var merged = WeldByDistance.Apply(source, skinned, mergeDistance, forceTarget, cancellation);
        int target = Math.Max(1, (int)Math.Floor(source.IndexBuffer.Indices.Length / 3 * ratio));
        ReductionResult reduced;
        if (merged.Geometry.TrianglesCount <= target)
            reduced = new(merged.Geometry, target, 0, merged.Geometry.VertexData.VertexCount, 0,
                "Merge temizliğiyle hedef üst sınırı sağlandı; ek sadeleştirme gerekmedi.",
                forceTarget ? "ForcedMergeOnly" : "MergeOnly", false);
        else
            reduced = Simplify(merged.Geometry, target);
        return reduced with { Merge = merged.Stats };
    }

    private static unsafe ReductionResult ReduceCore(DrawableGeometry source, bool skinned, float ratio,
        float maxError, bool hairMode, bool forceTarget, int? targetTriangles = null)
    {
        if (forceTarget) return ForcedReducer.Reduce(source, ratio, targetTriangles);
        ValidateGeometry(source, skinned);
        var data = source.VertexData;
        var info = source.VertexBuffer.Info;
        int n = data.VertexCount;
        var indices = source.IndexBuffer.Indices.Select(i => (uint)i).ToArray();
        int target = targetTriangles ?? Math.Max(1, (int)Math.Floor(indices.Length / 3 * ratio));
        // Reindex byte-identical records only. Compact a private working buffer so
        // unused duplicate vertices cannot be mistaken for attribute seams.
        var vertexRemap = new uint[n];
        int uniqueVertices;
        fixed (uint* remapPtr = vertexRemap, indexPtr = indices)
        fixed (byte* bytesPtr = data.VertexBytes)
            uniqueVertices = checked((int)meshopt_generateVertexRemap(remapPtr, indexPtr, (nuint)indices.Length,
                bytesPtr, (nuint)n, (nuint)info.Stride));
        var representatives = new uint[uniqueVertices];
        Array.Fill(representatives, uint.MaxValue);
        for (int i = 0; i < indices.Length; i++)
        {
            uint old = indices[i], mapped = vertexRemap[old];
            if (mapped >= uniqueVertices) throw Issues.Tag(new InvalidDataException("Vertex eşleme sonucu geçersiz."), IssueKind.Reduction);
            if (representatives[mapped] == uint.MaxValue) representatives[mapped] = old;
            indices[i] = mapped;
        }
        var indexedBytes = new byte[uniqueVertices * info.Stride];
        for (int v = 0; v < uniqueVertices; v++)
            Buffer.BlockCopy(data.VertexBytes, checked((int)representatives[v] * info.Stride),
                indexedBytes, v * info.Stride, info.Stride);
        data = Copy.Shallow(data);
        data.VertexBytes = indexedBytes; data.VertexCount = uniqueVertices;
        n = uniqueVertices;
        var positions = new float[n * 3];
        var locks = new byte[n];
        // UVs and normals contribute to the error, while their original bytes are retained.
        var attributeFields = new List<(int Semantic, int Count, float Weight)>();
        if ((info.Flags & 8) != 0 && info.GetComponentType(3) == VertexComponentType.Float3)
            attributeFields.Add((3, 3, 0.1f));
        for (int s = 4; s <= 5; s++)
            if (((info.Flags >> s) & 1) != 0 && info.GetComponentType(s) == VertexComponentType.Colour)
                attributeFields.Add((s, 4, 0.25f));
        for (int s = 6; s <= 13; s++)
            if (((info.Flags >> s) & 1) != 0 && info.GetComponentType(s) == VertexComponentType.Float2)
                attributeFields.Add((s, 2, 0.1f));
        int attributeCount = attributeFields.Sum(a => a.Count) + (skinned ? 4 : 0);
        var attributes = new float[n * attributeCount];
        var weights = attributeFields.SelectMany(a => Enumerable.Repeat(a.Weight, a.Count))
            .Concat(skinned ? Enumerable.Repeat(1f, 4) : []).ToArray();
        var influenceKeys = new ulong[n];
        for (int v = 0; v < n; v++)
        {
            var p = data.GetVector3(v, 0);
            positions[v * 3] = p.X; positions[v * 3 + 1] = p.Y; positions[v * 3 + 2] = p.Z;
            int dst = v * attributeCount;
            foreach (var field in attributeFields)
            {
                int offset = v * info.Stride + info.GetComponentOffset(field.Semantic);
                for (int k = 0; k < field.Count; k++)
                {
                    float value = info.GetComponentType(field.Semantic) == VertexComponentType.Colour
                        ? data.VertexBytes[offset + k] / 255f : BitConverter.ToSingle(data.VertexBytes, offset + k * 4);
                    if (!float.IsFinite(value)) throw Issues.Tag(new InvalidDataException("UV / normal verisinde geçersiz sayı var."), IssueKind.VertexData);
                    attributes[dst++] = value;
                }
            }
            if (skinned)
            {
                int offset = v * info.Stride;
                int wo = info.GetComponentOffset(1), io = info.GetComponentOffset(2);
                // Merge duplicate bones, then sort by bone index. Numeric bone IDs are NOT interpolated.
                var influences = new SortedDictionary<int, int>();
                for (int k = 0; k < 4; k++)
                {
                    byte w = data.VertexBytes[offset + wo + k], b = data.VertexBytes[offset + io + k];
                    if (w > 0) influences[b] = influences.GetValueOrDefault(b) + w;
                }
                ulong key = (ulong)influences.Count;
                int c = 0;
                foreach (var influence in influences)
                {
                    key |= (ulong)influence.Key << (8 + c * 8);
                    attributes[dst + c++] = influence.Value / 255f;
                }
                influenceKeys[v] = key;
            }
        }
        // Lock edges across different bone sets. Weight error is comparable within each set.
        if (skinned)
        {
            void Protect(uint a, uint b)
            { if (influenceKeys[a] != influenceKeys[b]) { locks[a] = 1; locks[b] = 1; } }
            for (int i = 0; i < indices.Length; i += 3)
            { Protect(indices[i], indices[i + 1]); Protect(indices[i + 1], indices[i + 2]); Protect(indices[i + 2], indices[i]); }
            // Permissive collapses may cross split seams. Protect coincident vertices
            // with different bone sets even when no indexed edge connects them.
            if (hairMode)
            {
                var byPosition = new Dictionary<(float, float, float), (ulong Key, bool Mixed)>();
                var referenced = indices.Distinct().ToArray();
                foreach (uint v in referenced)
                {
                    var p = (positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]);
                    if (!byPosition.TryGetValue(p, out var entry)) byPosition.Add(p, (influenceKeys[v], false));
                    else if (entry.Key != influenceKeys[v]) byPosition[p] = (entry.Key, true);
                }
                foreach (uint v in referenced)
                    if (byPosition[(positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2])].Mixed)
                        locks[v] = 1;
            }
        }
        var destination = new uint[indices.Length];
        float achievedError = 0;
        nuint resultCount;
        fixed (uint* destPtr = destination, indexPtr = indices)
        fixed (float* posPtr = positions, attrPtr = attributes, weightPtr = weights)
        fixed (byte* lockPtr = locks)
        {
            resultCount = meshopt_simplifyWithAttributes(destPtr, indexPtr, (nuint)indices.Length,
                posPtr, (nuint)n, 12, attrPtr, (nuint)(attributeCount * 4), weightPtr,
                (nuint)attributeCount, lockPtr, (nuint)(target * 3), maxError,
                hairMode ? 32u /* Permissive: allow attribute seams and open borders */
                    : 1u /* LockBorder: protect joins between clothing parts/materials */, &achievedError);
        }
        int count = checked((int)resultCount);
        if (count > indices.Length || count % 3 != 0 || !float.IsFinite(achievedError))
            throw Issues.Tag(new InvalidDataException("Sadeleştirme geçerli bir üçgen listesi üretmedi."), IssueKind.Reduction);
        string? note = null;
        if (count == 0)
        {
            // Never export an empty material/geometry when all faces collapse.
            return new(Copy.Shallow(source), target, 0, uniqueVertices, locks.Count(v => v != 0),
                "Sadeleştirme boş sonuç verdi; kaynak parça korundu.");
        }
        else if (count / 3 > target)
            note = hairMode ? "Saç modu açık; topoloji veya hata sınırı hedefe ulaşmayı sınırladı."
                : "Sınır koruması açık; topoloji, kemik koruması veya hata sınırı hedefe ulaşmayı sınırladı.";
        // Compact complete vertex records byte-for-byte, including weights, UVs, colours and tangents.
        var remap = new Dictionary<uint, ushort>();
        var used = new List<uint>();
        var resultIndices = new ushort[count];
        for (int i = 0; i < count; i++)
        {
            uint old = destination[i];
            if (old >= n) throw Issues.Tag(new InvalidDataException("Sadeleştirme indeksi sınır dışında."), IssueKind.Reduction);
            if (!remap.TryGetValue(old, out ushort next))
            { next = checked((ushort)used.Count); used.Add(old); remap.Add(old, next); }
            resultIndices[i] = next;
        }
        if (used.Count < 3)
            return new(Copy.Shallow(source), target, 0, uniqueVertices, locks.Count(v => v != 0),
                "Sadeleştirme üçten az vertex bıraktı; kaynak parça korundu.");
        var bytes = new byte[used.Count * info.Stride];
        for (int v = 0; v < used.Count; v++)
            Buffer.BlockCopy(data.VertexBytes, checked((int)used[v] * info.Stride), bytes, v * info.Stride, info.Stride);
        var newData = Copy.Shallow(data);
        newData.VertexBytes = bytes; newData.VertexCount = used.Count;
        var vb = Copy.Shallow(source.VertexBuffer);
        vb.Data1 = newData; vb.Data2 = source.VertexBuffer.Data2 == null ? null : newData;
        vb.VertexCount = (uint)used.Count;
        var ib = Copy.Shallow(source.IndexBuffer);
        ib.Indices = resultIndices; ib.IndicesCount = (uint)count;
        var result = Copy.Shallow(source);
        result.VertexData = newData; result.VertexBuffer = vb; result.IndexBuffer = ib;
        result.VerticesCount = (ushort)used.Count; result.IndicesCount = (uint)count;
        result.TrianglesCount = (uint)(count / 3);
        ValidateGeometry(result, skinned);
        return new(result, target, achievedError, uniqueVertices, locks.Count(v => v != 0), note);
    }
}
