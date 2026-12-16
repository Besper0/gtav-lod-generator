using Besper.Lod;
using CodeWalker.GameFiles;
using SharpDX;

static class WeldTests
{
    public static void Run(string root, Action<bool, string> check, Action<Action, string> reject, string? realDirectory)
    {
        check(!new LodOptions().MergeByDistance && new LodOptions().MergeDistance == .0001f, "merge opt-in with small default distance");
        foreach (float invalid in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
            reject(() => new LodOptions(MergeByDistance: true, MergeDistance: invalid).Validate(), "invalid enabled merge distance rejected " + invalid);
        var plane = Plane(); var originalBytes = (byte[])plane.VertexData.VertexBytes.Clone();
        var originalIndices = (ushort[])plane.IndexBuffer.Indices.Clone();
        var weld = WeldByDistance.Apply(plane, true, .0001f);
        check(weld.Geometry.VertexData.VertexCount == 4 && weld.Stats.JoinedPositions == 2 && weld.Stats.MovedVertices == 2,
            "near split plane is welded to four indexed vertices");
        check(Components(plane) == 2 && Components(weld.Geometry) == 1, "weld joins disconnected near-coincident triangles");
        check(weld.Stats.MaxMovement <= .0001 && weld.Geometry.TrianglesCount == 2, "merge movement bounded and noncollapsed faces retained");
        check(plane.VertexData.VertexBytes.SequenceEqual(originalBytes) && plane.IndexBuffer.Indices.SequenceEqual(originalIndices), "merge never mutates source arrays");
        check(!ReferenceEquals(plane, weld.Geometry) && !ReferenceEquals(plane.VertexBuffer, weld.Geometry.VertexBuffer) &&
            !ReferenceEquals(plane.VertexData, weld.Geometry.VertexData) && !ReferenceEquals(plane.IndexBuffer, weld.Geometry.IndexBuffer), "merge creates independent geometry and buffers");
        check(WeldByDistance.Apply(plane, true, .00001f).Geometry.VertexData.VertexCount == 6, "points outside distance remain separate");
        var seamPlane = Plane(); seamPlane.VertexData.SetVector2(3, 6, new Vector2(.7f,.9f)); seamPlane.VertexData.SetVector3(5, 3, new Vector3(0,1,0));
        var seam = WeldByDistance.Apply(seamPlane, true, .0001f);
        check(seam.Geometry.VertexData.VertexCount == 6 && seam.Stats.PreservedSeams == 2 && seam.Stats.JoinedPositions == 2,
            "UV and normal seams retain separate records at welded positions");
        check(AttributesPreserved(seamPlane, seam.Geometry), "UV normal colour tangent and skin bytes preserved across merge");
        var bones = Plane();
        foreach (int i in new[] { 3, 5 }) { var at = i * bones.VertexStride + bones.VertexBuffer.Info.GetComponentOffset(1); bones.VertexData.VertexBytes[at]++; bones.VertexData.VertexBytes[at + 1]--; }
        var separated = WeldByDistance.Apply(bones, true, .0001f);
        check(separated.Stats.JoinedPositions == 0 && separated.Geometry.VertexData.VertexCount == 6, "different bone weights never welded");
        var forcedSeparated = WeldByDistance.Apply(bones, true, .0001f, true);
        check(forcedSeparated.Stats.JoinedPositions == 0, "force mode does not bypass merge bone comparison");
        var negative = Tiny([new(-.00001f,0,0),new(-1,0,0),new(0,1,0),new(.00001f,0,0),new(1,0,0),new(0,-1,0)]);
        check(WeldByDistance.Apply(negative, true, .00003f).Stats.JoinedPositions == 1, "spatial search crosses negative cell boundary");
        var chain = Tiny([new(0,0,0),new(1,1,0),new(1,2,0),new(.00009f,0,0),new(2,1,0),new(2,2,0),new(.00018f,0,0),new(3,1,0),new(3,2,0)]);
        var bounded = WeldByDistance.Apply(chain, true, .0001f);
        check(bounded.Stats.JoinedPositions == 1 && bounded.Stats.MaxMovement <= .0001 &&
            Enumerable.Range(0,bounded.Geometry.VertexData.VertexCount).Any(v => bounded.Geometry.VertexData.GetVector3(v,0).X == .00018f), "near-neighbour chains cannot move points beyond threshold");
        reject(() => WeldByDistance.Apply(plane, true, 10), "overlarge merge distance rejects empty geometry");
        check(plane.VertexData.VertexBytes.SequenceEqual(originalBytes), "failed merge leaves source bytes untouched");
        using (var cts = new CancellationTokenSource()) { cts.Cancel(); reject(() => WeldByDistance.Apply(plane, true, .0001f, cancellation:cts.Token), "merge honours cancellation"); }
        var folded = Tiny([new(0,0,0),new(.00005f,0,0),new(0,1,0),new(2,0,0),new(3,0,0),new(2,1,0)]);
        var cleaned = MeshReducer.Reduce(folded, true, .75f, .02f, mergeDistance:.0001f);
        check(cleaned.Geometry.TrianglesCount == 1 && cleaned.Target == 1 && cleaned.Merge?.RemovedTriangles == 1 && cleaned.Method == "MergeOnly", "collapsed face cleaned before reduction, no redundant decimation");
        var forcedClean = MeshReducer.Reduce(folded, true, .75f, .02f, forceTarget:true, mergeDistance:.0001f);
        check(forcedClean.Method == "ForcedMergeOnly" && forcedClean.Target == 1 && !forcedClean.ErrorMeasured, "merge-only forced result still reports target and no measured simplification error");
        var doubleSided = Tiny([new(0,0,0),new(1,0,0),new(0,1,0),new(0,1,0),new(1,0,0),new(0,0,0)]);
        check(WeldByDistance.Apply(doubleSided, true, .0001f).Geometry.TrianglesCount == 2, "opposite-facing coincident triangles are not deleted");
        var targetPoints = new List<Vector3>();
        for (int i=0;i<10;i++) { targetPoints.Add(new(i*2,0,0)); targetPoints.Add(new(i*2+(i<2?.00001f:1),0,0)); targetPoints.Add(new(i*2,1,0)); }
        var target = MeshReducer.Reduce(Tiny(targetPoints.ToArray()), true, .5f, .02f, forceTarget:true, mergeDistance:.0001f);
        check(target.Target == 5 && target.Merge?.RemovedTriangles == 2 && target.Geometry.TrianglesCount <= 5, "target percentage is based on High, not merged triangle count");
        var exploded = Jittered(); var untouched = (byte[])exploded.VertexData.VertexBytes.Clone();
        var without = MeshReducer.Reduce(exploded, true, .4f, .02f);
        var with = MeshReducer.Reduce(exploded, true, .4f, .02f, mergeDistance:.0001f);
        check(with.Geometry.TrianglesCount < without.Geometry.TrianglesCount && with.Merge!.MovedVertices > 0, "pre-merge lets disconnected grid simplify further under border protection");
        check(exploded.VertexData.VertexBytes.SequenceEqual(untouched), "pre-merge and simplification leave High payload unchanged");
        var again = MeshReducer.Reduce(exploded, true, .4f, .02f, mergeDistance:.0001f);
        check(with.Geometry.VertexData.VertexBytes.SequenceEqual(again.Geometry.VertexData.VertexBytes) && with.Geometry.IndexBuffer.Indices.SequenceEqual(again.Geometry.IndexBuffer.Indices), "merge and reduction are deterministic");
        var disabled = MeshReducer.Reduce(exploded, true, .4f, .02f, mergeDistance:0);
        check(disabled.Geometry.VertexData.VertexBytes.SequenceEqual(without.Geometry.VertexData.VertexBytes) && disabled.Geometry.IndexBuffer.Indices.SequenceEqual(without.Geometry.IndexBuffer.Indices) && disabled.Merge == null, "merge disabled reproduces original reduction");
        var fixture = Fixtures.Make();
        foreach (var d in fixture.DrawableDict.Drawables.data_items) d.DrawableModels.High[0].Geometries[0] = Jittered();
        string input = Path.Combine(root,"merge-source.ydd"); File.WriteAllBytes(input,fixture.Save());
        var before = File.ReadAllBytes(input); var parsed = YddProcessor.LoadLegacy(before);
        var processor = new YddProcessor();
        foreach (bool force in new[] { false, true })
        {
            string output = Path.Combine(root,$"merge-out-{force}.ydd");
            var result = processor.Process(input,output,"merge-source.ydd",new(.4f,.1f,.02f,ForceTarget:force,MergeByDistance:true));
            var after = YddProcessor.LoadLegacy(File.ReadAllBytes(output));
            check(result.Details!.All(g => g.Merge != null && g.TargetTriangles == Math.Max(1,(int)Math.Floor(g.BeforeTriangles*(g.Level=="Medium"?.4f:.1f)))), "both LOD levels pre-merged and targets reference High: " + force);
            check(parsed.DrawableDict.Drawables.data_items.Zip(after.DrawableDict.Drawables.data_items).All(pair=> YddProcessor.GeometrySignature(pair.First.DrawableModels.High)==YddProcessor.GeometrySignature(pair.Second.DrawableModels.High)), "High signature survives merge save and reload: " + force);
            check(File.ReadAllBytes(input).SequenceEqual(before), "input YDD file byte-identical: " + force);
            check(result.LowTriangles <= result.MediumTriangles && result.MediumTriangles <= result.HighTriangles, "merged LOD counts remain monotonic: " + force);
            if (force) check(result.Details!.All(g=>g.AfterTriangles<=g.TargetTriangles), "force+merge reaches every target upper bound");
            check(ResultDisplay.Format(result).Contains("Merge mesafesi:") && ResultDisplay.Format(result).Contains("merge hareketini içermez"), "UI details show merge stats and error scope: " + force);
        }
        var existing = YddProcessor.LoadLegacy(File.ReadAllBytes(Path.Combine(root,"merge-out-False.ydd")));
        foreach (var d in existing.DrawableDict.Drawables.data_items) { d.DrawableModels.VLow = d.DrawableModels.Med; d.DrawableModels.Low = null; d.BuildAllModels(); }
        string partial = Path.Combine(root,"merge-partial.ydd"), partialOutput = Path.Combine(root,"merge-partial-out.ydd"); File.WriteAllBytes(partial,existing.Save());
        existing=YddProcessor.LoadLegacy(File.ReadAllBytes(partial));
        var partialResult = processor.Process(partial,partialOutput,"partial.ydd",new(MergeByDistance:true));
        var partialAfter = YddProcessor.LoadLegacy(File.ReadAllBytes(partialOutput));
        check(partialResult.Details!.All(g=>g.Level=="Low" && g.Merge!=null), "only missing Low is merged when replacement disabled");
        check(existing.DrawableDict.Drawables.data_items.Zip(partialAfter.DrawableDict.Drawables.data_items).All(pair=>
            YddProcessor.GeometrySignature(pair.First.DrawableModels.Med)==YddProcessor.GeometrySignature(pair.Second.DrawableModels.Med) &&
            YddProcessor.GeometrySignature(pair.First.DrawableModels.VLow)==YddProcessor.GeometrySignature(pair.Second.DrawableModels.VLow)), "existing Medium and Very Low stay unchanged");
        string reportInput=Path.Combine(root,"merge-batch-input"); Directory.CreateDirectory(reportInput); File.WriteAllBytes(Path.Combine(reportInput,"sample.ydd"), before);
        var batch= new BatchRunner().Run(reportInput,Path.Combine(root,"merge-batch-output"),new(MergeByDistance:true));
        var report=ResultDisplay.ReadReport(Path.ChangeExtension(batch.ReportPath,".json"));
        check(report.Files[0].Details!.All(g=>g.Merge!=null), "merge stats survive JSON write and UI report import");
        if (realDirectory != null) foreach (string path in Directory.EnumerateFiles(realDirectory,"*.ydd"))
        {
            byte[] raw=File.ReadAllBytes(path); var real=YddProcessor.LoadLegacy(raw);
            foreach(var profile in new[]{ (Name:"merge-standard",Hair:false,Force:false),(Name:"merge-hair",Hair:true,Force:false),(Name:"merge-force",Hair:false,Force:true) })
            {
                string output=Path.Combine(root,profile.Name,Path.GetFileName(path));
                var result=processor.Process(path,output,Path.GetFileName(path),new(.4f,.01f,.02f,true,false,profile.Hair,profile.Force,true,.0001f));
                var loaded=YddProcessor.LoadLegacy(File.ReadAllBytes(output)); string label=Path.GetFileName(path)+"/"+profile.Name;
                check(result.Status is "Tamamlandı" or "Hedef sınırlı" or "Zorlandı", "real merge output validates and reopens "+label);
                check(real.DrawableDict.Drawables.data_items.Zip(loaded.DrawableDict.Drawables.data_items).All(pair=>YddProcessor.GeometrySignature(pair.First.DrawableModels.High)==YddProcessor.GeometrySignature(pair.Second.DrawableModels.High)), "real merge High geometry signature unchanged "+label);
                check(result.Details!.All(g=>g.Merge!=null && g.Merge.MaxMovement<=g.Merge.Distance*1.000001), "real merge displacement stays within distance "+label);
                check(!profile.Force || result.Details!.All(g=>g.AfterTriangles<=g.TargetTriangles), "real merge forced budgets respected "+label);
                check(raw.SequenceEqual(File.ReadAllBytes(path)), "real merge input file unchanged "+label);
                for(int di=0;di<real.DrawableDict.Drawables.data_items.Length;di++)
                {
                    var a=real.DrawableDict.Drawables.data_items[di];var b=loaded.DrawableDict.Drawables.data_items[di];
                    foreach(var level in new[]{b.DrawableModels.Med,b.DrawableModels.Low})
                        for(int mi=0;mi<level.Length;mi++)for(int gi=0;gi<level[mi].Geometries.Length;gi++)
                            check(AttributesPreserved(a.DrawableModels.High[mi].Geometries[gi],level[mi].Geometries[gi]),"real merge non-position attributes preserved "+label);
                }
                Console.WriteLine($"MERGE REAL: {label}: {result.HighTriangles}/{result.MediumTriangles}/{result.LowTriangles}; moved={result.Details!.Sum(g=>g.Merge!.MovedVertices)}");
            }
        }
    }
    static DrawableGeometry Plane()=>Tiny([new(0,0,0),new(1,0,0),new(0,1,0),new(1.00005f,0,0),new(1,1,0),new(0,.99995f,0)]);
    static DrawableGeometry Tiny(Vector3[] positions)
    {
        var g=Fixtures.Make().DrawableDict.Drawables.data_items[0].DrawableModels.High[0].Geometries[0];
        byte[] record=g.VertexData.VertexBytes[..g.VertexStride]; var bytes=new byte[positions.Length*g.VertexStride];
        for(int i=0;i<positions.Length;i++) Buffer.BlockCopy(record,0,bytes,i*g.VertexStride,g.VertexStride);
        g.VertexData.VertexBytes=bytes;g.VertexData.VertexCount=positions.Length;g.VerticesCount=(ushort)positions.Length;g.VertexBuffer.VertexCount=(uint)positions.Length;
        for(int i=0;i<positions.Length;i++)g.VertexData.SetVector3(i,0,positions[i]);
        g.IndexBuffer.Indices=Enumerable.Range(0,positions.Length).Select(i=>(ushort)i).ToArray();
        g.IndexBuffer.IndicesCount=(uint)positions.Length;g.IndicesCount=(uint)positions.Length;g.TrianglesCount=(uint)(positions.Length/3);
        return g;
    }
    static DrawableGeometry Jittered()
    {
        var g=Fixtures.Exploded(false);
        for(int i=0;i<g.VertexData.VertexCount;i++) {var p=g.VertexData.GetVector3(i,0);p.Z+=(i%7)*.000005f;g.VertexData.SetVector3(i,0,p);}
        return g;
    }
    static int Components(DrawableGeometry g)
    {
        var parent=Enumerable.Range(0,g.VertexData.VertexCount).ToArray();
        int Find(int i){while(parent[i]!=i)i=parent[i];return i;}
        var ids=g.IndexBuffer.Indices;
        for(int i=0;i<ids.Length;i+=3){parent[Find(ids[i+1])]=Find(ids[i]);parent[Find(ids[i+2])]=Find(ids[i]);}
        return ids.Select(i=>Find(i)).Distinct().Count();
    }
    static bool AttributesPreserved(DrawableGeometry a,DrawableGeometry b)
    {
        string Key(DrawableGeometry g,int v)
        {
            int stride=g.VertexStride,offset=g.VertexBuffer.Info.GetComponentOffset(0);var record=g.VertexData.VertexBytes.AsSpan(v*stride,stride).ToArray();
            Array.Clear(record,offset,12);return Convert.ToHexString(record);
        }
        var set=Enumerable.Range(0,a.VertexData.VertexCount).Select(v=>Key(a,v)).ToHashSet();
        return Enumerable.Range(0,b.VertexData.VertexCount).All(v=>set.Contains(Key(b,v)));
    }
}
