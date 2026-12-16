using System.Runtime.InteropServices;
using CodeWalker.GameFiles;

namespace Besper.Lod;

public sealed record MergeStats(float Distance, int BeforeVertices, int AfterVertices,
    int JoinedPositions, int MovedVertices, int RemovedTriangles, int PreservedSeams, double MaxMovement);
public sealed record MergeResult(DrawableGeometry Geometry, MergeStats Stats);

// YDD stores UVs/normals on vertices, unlike Blender's face corners. Keep those
// splits as separate records at one welded position; only identical records share an index.
public static class WeldByDistance
{
    [DllImport("meshoptimizer", CallingConvention = CallingConvention.Cdecl)]
    private static extern unsafe nuint meshopt_generateVertexRemap(uint* destination, uint* indices,
        nuint indexCount, byte* vertices, nuint vertexCount, nuint vertexSize);

    public static unsafe MergeResult Apply(DrawableGeometry source, bool skinned, float distance,
        bool forceTarget = false, CancellationToken cancellation = default)
    {
        if (!float.IsFinite(distance) || distance <= 0) throw new ArgumentException("Merge mesafesi sıfırdan büyük, sonlu bir sayı olmalı.");
        if (forceTarget) ForcedReducer.ValidateReadableGeometry(source);
        else MeshReducer.ValidateGeometry(source, skinned);
        var info = source.VertexBuffer.Info;
        int stride = info.Stride, count = source.VertexData.VertexBytes.Length / stride;
        int posOffset = info.GetComponentOffset(0);
        bool hasSkin = (info.Flags & 6) != 0;
        if ((skinned || hasSkin) && ((info.Flags & 6) != 6 ||
            info.GetComponentType(1) is not (VertexComponentType.Colour or VertexComponentType.UByte4) ||
            info.GetComponentType(2) is not (VertexComponentType.Colour or VertexComponentType.UByte4)))
            throw Issues.Tag(new NotSupportedException("Merge: kemik verisi güvenle karşılaştırılamayan vertex düzeni."), IssueKind.Skin);
        var original = source.VertexData.VertexBytes;
        var bytes = (byte[])original.Clone();
        var sourceIndices = source.IndexBuffer.Indices;
        var referenced = sourceIndices.Distinct().OrderBy(v => v).ToArray();
        var positions = new (double X, double Y, double Z)[count];
        var representatives = new int[count];
        var grid = new Dictionary<(double X, double Y, double Z, ulong Skin), List<int>>();
        double radiusSquared = (double)distance * distance;
        int joined = 0, moved = 0;
        double maxMovementSquared = 0;
        foreach (int v in referenced)
        {
            cancellation.ThrowIfCancellationRequested();
            int at = v * stride + posOffset;
            var p = (X: (double)BitConverter.ToSingle(original, at),
                Y: (double)BitConverter.ToSingle(original, at + 4), Z: (double)BitConverter.ToSingle(original, at + 8));
            positions[v] = p;
            // Exact bone bytes deliberately keep even subtly different weights apart.
            ulong skin = hasSkin ? (ulong)BitConverter.ToUInt32(original, v * stride + info.GetComponentOffset(1)) |
                ((ulong)BitConverter.ToUInt32(original, v * stride + info.GetComponentOffset(2)) << 32) : 0;
            var cell = (X: Math.Floor(p.X / distance), Y: Math.Floor(p.Y / distance), Z: Math.Floor(p.Z / distance));
            int best = -1; double bestSquared = double.PositiveInfinity;
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) for (int dz = -1; dz <= 1; dz++)
            {
                if (!grid.TryGetValue((cell.X + dx, cell.Y + dy, cell.Z + dz, skin), out var candidates)) continue;
                foreach (int other in candidates)
                {
                    var q = positions[other];
                    double x = p.X - q.X, y = p.Y - q.Y, z = p.Z - q.Z;
                    double squared = x * x + y * y + z * z;
                    if (squared <= radiusSquared && (squared < bestSquared || (squared == bestSquared && other < best)))
                    { best = other; bestSquared = squared; }
                }
            }
            if (best < 0)
            {
                best = v;
                var key = (cell.X, cell.Y, cell.Z, skin);
                if (!grid.TryGetValue(key, out var bucket)) grid[key] = bucket = new List<int>();
                bucket.Add(v);
            }
            else
            {
                joined++;
                if (bestSquared > 0) moved++;
                maxMovementSquared = Math.Max(maxMovementSquared, bestSquared);
                Buffer.BlockCopy(original, best * stride + posOffset, bytes, at, 12);
            }
            representatives[v] = best;
        }
        // Representatives are never moved or chained, so every changed position
        // remains within the requested distance of its original location.
        var indices = new List<uint>(sourceIndices.Length);
        int removed = 0;
        for (int i = 0; i < sourceIndices.Length; i += 3)
        {
            if ((i & 4095) == 0) cancellation.ThrowIfCancellationRequested();
            int a = sourceIndices[i], b = sourceIndices[i + 1], c = sourceIndices[i + 2];
            var p = positions[representatives[a]]; var q = positions[representatives[b]]; var r = positions[representatives[c]];
            double ux = q.X - p.X, uy = q.Y - p.Y, uz = q.Z - p.Z;
            double vx = r.X - p.X, vy = r.Y - p.Y, vz = r.Z - p.Z;
            double cx = uy * vz - uz * vy, cy = uz * vx - ux * vz, cz = ux * vy - uy * vx;
            if (cx == 0 && cy == 0 && cz == 0) { removed++; continue; }
            indices.Add((uint)a); indices.Add((uint)b); indices.Add((uint)c);
        }
        if (indices.Count == 0)
            throw Issues.Tag(new InvalidDataException("Merge sonrasında bu geometride geçerli üçgen kalmadı. Merge mesafesini küçült veya seçeneği kapat."), IssueKind.Merge);
        cancellation.ThrowIfCancellationRequested();
        var inputIndices = indices.ToArray(); var mapping = new uint[count];
        int unique;
        fixed (uint* remapPtr = mapping, indexPtr = inputIndices)
        fixed (byte* bytesPtr = bytes)
            unique = checked((int)meshopt_generateVertexRemap(remapPtr, indexPtr, (nuint)inputIndices.Length,
                bytesPtr, (nuint)count, (nuint)stride));
        if (unique < 3 || unique > ushort.MaxValue) throw Issues.Tag(new InvalidDataException("Merge geçerli bir vertex listesi üretmedi."), IssueKind.Merge);
        var first = Enumerable.Repeat(-1, unique).ToArray();
        var outputIndices = new ushort[inputIndices.Length];
        var survivingGroups = new HashSet<int>();
        for (int i = 0; i < inputIndices.Length; i++)
        {
            int old = (int)inputIndices[i]; uint mapped = mapping[old];
            if (mapped >= unique) throw Issues.Tag(new InvalidDataException("Merge vertex eşlemesi geçersiz."), IssueKind.Merge);
            if (first[mapped] < 0) first[mapped] = old;
            outputIndices[i] = checked((ushort)mapped);
            survivingGroups.Add(representatives[old]);
        }
        var compact = new byte[unique * stride];
        for (int v = 0; v < unique; v++) Buffer.BlockCopy(bytes, first[v] * stride, compact, v * stride, stride);
        var data = Copy.Shallow(source.VertexData); data.VertexBytes = compact; data.VertexCount = unique;
        var vb = Copy.Shallow(source.VertexBuffer); vb.Data1 = data; vb.Data2 = vb.Data2 == null ? null : data;
        vb.VertexCount = (uint)unique; vb.VertexStride = (ushort)stride;
        if (forceTarget) vb.Flags = 0;
        var ib = Copy.Shallow(source.IndexBuffer); ib.Indices = outputIndices; ib.IndicesCount = (uint)outputIndices.Length;
        var result = Copy.Shallow(source); result.VertexData = data; result.VertexBuffer = vb; result.IndexBuffer = ib;
        result.VerticesCount = (ushort)unique; result.VertexStride = (ushort)stride;
        result.IndicesCount = (uint)outputIndices.Length; result.TrianglesCount = (uint)(outputIndices.Length / 3);
        if (forceTarget) result.Unknown_62h = 3;
        if (forceTarget) ForcedReducer.ValidateReadableGeometry(result); else MeshReducer.ValidateGeometry(result, skinned);
        cancellation.ThrowIfCancellationRequested();
        return new(result, new(distance, referenced.Length, unique, joined, moved, removed,
            unique - survivingGroups.Count, Math.Sqrt(maxMovementSquared)));
    }
}
