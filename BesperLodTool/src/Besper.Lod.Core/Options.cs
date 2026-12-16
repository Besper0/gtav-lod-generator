using CodeWalker.GameFiles;

namespace Besper.Lod;

public sealed record LodOptions(
    float MediumRatio = 0.5f, float LowRatio = 0.2f, float MaxError = 0.02f,
    bool ReplaceExistingLods = false, bool Recursive = true, bool HairMode = false, bool ForceTarget = false,
    bool MergeByDistance = false, float MergeDistance = 0.0001f, bool GenerateMedium = true, bool GenerateLow = true, bool PropMode = false, bool FixPropDistances = true)
{
    public void Validate()
    {
        if (MergeByDistance && (!float.IsFinite(MergeDistance) || MergeDistance <= 0))
            throw new ArgumentException("Merge mesafesi sıfırdan büyük, sonlu bir sayı olmalı.");
        if (!GenerateMedium && !GenerateLow)
            throw new ArgumentException("En az bir LOD seviyesi seçilmeli.");
        if ((GenerateMedium && (!float.IsFinite(MediumRatio) || MediumRatio <= 0 || MediumRatio >= 1)) ||
            (GenerateLow && (!float.IsFinite(LowRatio) || LowRatio <= 0 || LowRatio >= 1)) ||
            (GenerateMedium && GenerateLow && LowRatio >= MediumRatio))
            throw new ArgumentException("Seçili oranlar 0 ile 100 arasında olmalı; ikisi seçiliyse Low, Medium'dan küçük olmalı.");
        if (!float.IsFinite(MaxError) || MaxError <= 0 || MaxError > 1f)
            throw new ArgumentException("Hata sınırı %0'dan büyük ve en fazla %100 olmalı.");
    }
}

public sealed record GeometryResult(string Drawable, string Level, int Model, int Geometry,
    int BeforeTriangles, int TargetTriangles, int AfterTriangles, int AfterVertices, float Error,
    int BeforeVertices = 0, int UniqueVertices = 0, int BoneLockedVertices = 0, string? Note = null,
    string Method = "Standard", bool ErrorMeasured = true, MergeStats? Merge = null);

public sealed record ReductionResult(DrawableGeometry Geometry, int Target, float Error,
    int UniqueVertices, int BoneLockedVertices, string? Note = null,
    string Method = "Standard", bool ErrorMeasured = true, MergeStats? Merge = null);

public sealed record FileResult(string RelativePath, string Status, string Message,
    long HighTriangles = 0, long MediumTriangles = 0, long LowTriangles = 0,
    List<GeometryResult>? Details = null, List<string>? Warnings = null, IssueKind? Issue = null, DeliveryInfo? Delivery = null);

public sealed record BatchProgress(int Completed, int Total, string File, FileResult? Result);
public sealed record BatchResult(List<FileResult> Files, bool Cancelled, string ReportPath, string? ErrorFolder = null);
