using System.Reflection;
using CodeWalker.GameFiles;

namespace Besper.Lod;

// The pinned CodeWalker writer computes Low from GetMedPointer(), which returns 0
// when Medium is absent (likewise VeryLow when Low is absent). Preserve sparse
// LODs by correcting only the four Legacy list pointers after the normal writer.
// All geometry/resources continue to use the upstream serializer unchanged.
internal sealed class LegacyDrawableWriter : Drawable
{
    public static Drawable Wrap(Drawable source)
    {
        var result = new LegacyDrawableWriter();
        for (Type? type = typeof(Drawable); type != null && type != typeof(object); type = type.BaseType)
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                field.SetValue(result, field.GetValue(source));
        return result;
    }

    public override void Write(ResourceDataWriter writer, params object[] parameters)
    {
        long start = writer.Position;
        base.Write(writer, parameters);
        long end = writer.Position;
        long position = DrawableModels.FilePosition;
        ulong Next(DrawableModel[]? models)
        {
            if (models == null) return 0;
            position = (position + 15) & ~15L;
            ulong pointer = (ulong)position;
            position += 16 + 8L * models.Length;
            foreach (var model in models)
            {
                position = (position + 15) & ~15L;
                position += model.BlockLength;
            }
            return pointer;
        }
        DrawableModelsHighPointer = Next(DrawableModels.High);
        DrawableModelsMediumPointer = Next(DrawableModels.Med);
        DrawableModelsLowPointer = Next(DrawableModels.Low);
        DrawableModelsVeryLowPointer = Next(DrawableModels.VLow);
        writer.Position = start + 0x50;
        writer.Write(DrawableModelsHighPointer);
        writer.Write(DrawableModelsMediumPointer);
        writer.Write(DrawableModelsLowPointer);
        writer.Write(DrawableModelsVeryLowPointer);
        writer.Position = end;
    }
}
