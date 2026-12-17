using Besper.Lod;
using CodeWalker.GameFiles;
using SharpDX;

static class ForceTests
{
    public static void Run(string root, Action<bool, string> check, Action<Action, string> reject)
    {
        DrawableGeometry Mesh() => Fixtures.Make().DrawableDict.Drawables.data_items[0].DrawableModels.High[0].Geometries[0];
        check(!new LodOptions().ForceTarget, "forced generation is opt-in");
        var g = Mesh(); var originalBytes = g.VertexData.VertexBytes.ToArray(); var originalIndices = g.IndexBuffer.Indices.ToArray();
        // Lock every edge in the normal algorithm by alternating disjoint bone sets.
        for (int v = 0; v < g.VertexData.VertexCount; v++)
            g.VertexData.SetColour(v, 1, v % 2 == 0 ? new Color((byte)255,(byte)0,(byte)0,(byte)0) : new Color((byte)0,(byte)255,(byte)0,(byte)0));
        var bytesWithWeights = g.VertexData.VertexBytes.ToArray();
        var normal = MeshReducer.Reduce(g, true, .01f, .00001f);
        var forced = MeshReducer.Reduce(g, true, .01f, .00001f, forceTarget: true);
        check(normal.Geometry.TrianglesCount > normal.Target && forced.Geometry.TrianglesCount <= forced.Target && forced.Geometry.TrianglesCount > 0,
            "force reaches the budget even when bone locks prevent normal reduction");
        check(forced.BoneLockedVertices == 0 && forced.Method.StartsWith("Forced"), "force reports unlocked reduction method");
        check(g.VertexData.VertexBytes.SequenceEqual(bytesWithWeights) && g.IndexBuffer.Indices.SequenceEqual(originalIndices), "force does not modify source arrays");
        var set = Enumerable.Range(0,g.VertexData.VertexCount).Select(v => Convert.ToHexString(g.VertexData.VertexBytes.AsSpan(v*g.VertexStride,g.VertexStride))).ToHashSet();
        check(Enumerable.Range(0,forced.Geometry.VertexData.VertexCount).All(v=>set.Contains(Convert.ToHexString(forced.Geometry.VertexData.VertexBytes.AsSpan(v*g.VertexStride,g.VertexStride)))),
            "forced LOD retains original vertex records");
        var repeat = MeshReducer.Reduce(g, true, .01f, 1f, true, true);
        check(repeat.Geometry.IndexBuffer.Indices.SequenceEqual(forced.Geometry.IndexBuffer.Indices) && repeat.Geometry.VertexData.VertexBytes.SequenceEqual(forced.Geometry.VertexData.VertexBytes),
            "force ignores error and hair settings and is deterministic");
        MeshReducer.ValidateGeometry(forced.Geometry, true);

        var degenerate = Mesh();
        for(int v=1;v<degenerate.VertexData.VertexCount;v++)
            Buffer.BlockCopy(degenerate.VertexData.VertexBytes,0,degenerate.VertexData.VertexBytes,v*degenerate.VertexStride,degenerate.VertexStride);
        var cut = MeshReducer.Reduce(degenerate,true,.01f,.02f,forceTarget:true);
        check(cut.Geometry.TrianglesCount == cut.Target && cut.Geometry.VertexData.VertexCount >= 3,
            "degenerate topology still satisfies forced budget without invalid buffer size");
        check(cut.Method == "ForcedFaceSelection" && !cut.ErrorMeasured && cut.Note!.Contains("yüzler silindi"),
            "face removal is reported and never claims a measured error");
        MeshReducer.ValidateGeometry(cut.Geometry,true);
        var tiny = MeshReducer.Reduce(g,true,.000001f,.02f,forceTarget:true);
        check(tiny.Target == 1 && tiny.Geometry.TrianglesCount == 1,"force retains one triangle for sub-triangle budgets");

        var metadata = Mesh(); metadata.VertexBuffer.Flags=1024; metadata.TrianglesCount=17;
        metadata.VerticesCount=1; metadata.VertexBuffer.VertexCount=1; metadata.VertexData.VertexCount=1;
        metadata.IndicesCount=7; metadata.IndexBuffer.IndicesCount=7; metadata.VertexStride=12; metadata.VertexBuffer.VertexStride=12;
        var metadataBytes=metadata.VertexData.VertexBytes.ToArray();
        reject(()=>MeshReducer.PrepareSourceGeometry(metadata,true),"normal mode still rejects inconsistent special buffer metadata");
        var notes=ForcedReducer.PrepareSourceGeometry(metadata);
        check(metadata.VertexData.VertexCount==441 && metadata.IndicesCount==2400 && metadata.TrianglesCount==800 && notes.Count==2,
            "force repairs redundant counts and logs ignored special flags");
        check(metadata.VertexData.VertexBytes.SequenceEqual(metadataBytes) && metadata.VertexBuffer.Flags==1024,
            "forced metadata repair preserves High bytes and special flags");
        var special=MeshReducer.Reduce(metadata,true,.2f,.02f,forceTarget:true);
        check(special.Geometry.VertexBuffer.Flags==0 && special.Geometry.TrianglesCount<=160,"force writes a standard LOD buffer from flagged source");
        MeshReducer.ValidateGeometry(special.Geometry,true);
        var primitive=Mesh();primitive.Unknown_62h=0;
        check(ForcedReducer.PrepareSourceGeometry(primitive).Any(n=>n.Contains("primitive")) &&
            MeshReducer.Reduce(primitive,true,.2f,.02f,forceTarget:true).Geometry.Unknown_62h==3 && primitive.Unknown_62h==0,
            "force interprets LOD index triples without changing High primitive metadata");
        var bad=Mesh();bad.IndexBuffer.Indices[0]=ushort.MaxValue;
        reject(()=>MeshReducer.Reduce(bad,true,.2f,.02f,forceTarget:true),"force rejects indices outside readable vertex data");
        bad=Mesh();bad.VertexData.VertexBytes=bad.VertexData.VertexBytes[..^1];
        reject(()=>ForcedReducer.PrepareSourceGeometry(bad),"force rejects truncated vertex records");
        bad=Mesh();bad.VertexData.SetVector3(0,0,new Vector3(float.NaN,0,0));
        reject(()=>MeshReducer.Reduce(bad,true,.2f,.02f,forceTarget:true),"force rejects non-finite positions before native call");
        var extreme=Mesh();extreme.VertexData.SetVector3(0,0,new Vector3(float.MaxValue,0,0));extreme.VertexData.SetVector3(1,0,new Vector3(-float.MaxValue,0,0));
        check(MeshReducer.Reduce(extreme,true,.01f,.02f,forceTarget:true).Geometry.TrianglesCount<=8,"force normalizes extreme finite positions without overflow");

        var file=Fixtures.Make();file.DrawableDict.Drawables.data_items[0].DrawableModels.High[0].Geometries[0].VertexBuffer.Flags=1024;
        string input=Path.Combine(root,"force-special.ydd"), output=Path.Combine(root,"force-special-output.ydd");
        File.WriteAllBytes(input,file.Save());var sourceBytes=File.ReadAllBytes(input);
        var loaded=YddProcessor.LoadLegacy(sourceBytes);
        var result=new YddProcessor().Process(input,output,"force-special.ydd",new(.4f,.01f,.02f,ForceTarget:true));
        var loadedOut=YddProcessor.LoadLegacy(File.ReadAllBytes(output));
        check(result.Status=="Zorlandı" && result.Warnings?.Any(w=>w.Contains("1024"))==true,"special flagged file round trip reports forced generation");
        check(loaded.DrawableDict.Drawables.data_items.Select(d=>YddProcessor.GeometrySignature(d.DrawableModels.High)).SequenceEqual(
            loadedOut.DrawableDict.Drawables.data_items.Select(d=>YddProcessor.GeometrySignature(d.DrawableModels.High))),"force round trip preserves complete High payload and flags");
        check(File.ReadAllBytes(input).SequenceEqual(sourceBytes),"force export never writes to original file");
        var batch=new BatchRunner().Run(Path.Combine(root,"input"),Path.Combine(root,"force-batch"),new(ForceTarget:true));
        check(batch.Files.Count(f=>f.Status=="Hata")==1 && batch.Files.Count(f=>f.Status=="Zorlandı")==3,
            "forced batch continues after unreadable input and processes YLD directory");
        check(batch.Files.Single(f=>f.RelativePath.StartsWith("cloth")).Warnings!.Any(w=>w.Contains("YLD")) &&
            !File.Exists(Path.Combine(root,"force-batch","cloth","physics.yld")),"YLD bypass is reported without fabricating physics data");
        check(File.ReadAllText(Path.ChangeExtension(batch.ReportPath,".json")).Contains("\"ForceTarget\": true"),"report records force option");
    }
}
