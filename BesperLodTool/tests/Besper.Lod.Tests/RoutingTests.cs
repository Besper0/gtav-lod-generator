using Besper.Lod;
using CodeWalker.GameFiles;
using System.Text.Json;

static class RoutingTests
{
    public static void Run(string root,Action<bool,string> check,Action<Action,string> reject)
    {
        string area=Path.Combine(root,"routing"),input=Path.Combine(area,"input");Directory.CreateDirectory(input);
        byte[] model=Fixtures.Make().Save(),broken=[1,2,3,4];
        File.WriteAllBytes(Path.Combine(input,"good.ydd"),model);
        File.WriteAllBytes(Path.Combine(input,"bad.ydd"),broken);
        foreach(string name in new[]{"a","b"}){Directory.CreateDirectory(Path.Combine(input,name));File.WriteAllBytes(Path.Combine(input,name,"same.ydd"),broken);}
        string output=Path.Combine(area,"out");
        var basic=new BatchRunner().Run(input,output,new());
        string errors=output+"_Hatalar";
        check(basic.ErrorFolder==errors && Directory.Exists(errors),"separate default sibling error folder created");
        check(File.Exists(Path.Combine(output,"good.ydd"))&&!File.Exists(Path.Combine(output,"bad.ydd"))&&File.ReadAllBytes(Path.Combine(errors,"bad.ydd")).SequenceEqual(broken),"default routes successful LOD to output and corrupt original to errors");
        check(new[]{"a","b"}.All(name=>File.ReadAllBytes(Path.Combine(errors,name,"same.ydd")).SequenceEqual(broken)),"relative directories preserve duplicate basenames");
        check(File.ReadAllBytes(Path.Combine(input,"good.ydd")).SequenceEqual(model)&&File.ReadAllBytes(Path.Combine(input,"bad.ydd")).SequenceEqual(broken),"routing never moves or edits originals");
        check(basic.Files.Where(f=>f.Status=="Hata").All(f=>f.Issue==IssueKind.Format&&f.Delivery is {State:"Kopyalandı",Target:DeliveryTarget.Errors,Kind:"Orijinal kopyalandı"}),"tagged format errors have explicit original/error-folder delivery");
        check(basic.Files.Single(f=>f.RelativePath=="good.ydd").Delivery is {Target:DeliveryTarget.Output,Kind:"LOD üretildi",State:"Kopyalandı"},"successful generated payload identified");
        string custom=Path.Combine(area,"custom-errors"),fallback=Path.Combine(area,"fallback-output");
        var fallbackRun=new BatchRunner().Run(input,fallback,new(),routing:new(custom,new(){{IssueKind.Format,DeliveryTarget.Output}}));
        var fallbackError=fallbackRun.Files.Single(f=>f.RelativePath=="bad.ydd");
        check(File.ReadAllBytes(Path.Combine(fallback,"bad.ydd")).SequenceEqual(broken)&&!File.Exists(Path.Combine(custom,"bad.ydd")),"selected error type copies original unchanged to output");
        check(fallbackError.Status=="Hata"&&fallbackError.Delivery is {Target:DeliveryTarget.Output,Kind:"Orijinal kopyalandı"},"fallback copy never masquerades as successful LOD generation");
        check(ResultDisplay.Format(fallbackError).Contains("LOD üretimi tamamlanmadı")&&ResultDisplay.Format(fallbackError).Contains(Path.Combine(fallback,"bad.ydd")),"detail panel explains original fallback and exact destination");
        check(ResultDisplay.Matches(fallbackError,"@OriginalOutput","")&&!ResultDisplay.Matches(fallbackError,"@Errors","")&&ResultDisplay.Matches(basic.Files.First(f=>f.Status=="Hata"),"@Errors",""),"delivery filters separate isolated and original-output files");
        var loaded=ResultDisplay.ReadReport(Path.ChangeExtension(fallbackRun.ReportPath,".json"));
        check(loaded.ErrorFolder==custom&&loaded.Files.Single(f=>f.RelativePath=="bad.ydd").Delivery?.Target==DeliveryTarget.Output,"new report reload preserves route and folder");
        using(var doc=JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(fallbackRun.ReportPath,".json"))))
            check(doc.RootElement.GetProperty("routing").GetProperty("Rules").GetProperty("Format").GetString()=="Output","report persists exact rule snapshot");
        // Existing files are neither replaced nor reused as proof of a successful new copy.
        string conflictOutput=Path.Combine(area,"conflict-out"),conflictErrors=conflictOutput+"_Hatalar";Directory.CreateDirectory(conflictErrors);
        File.WriteAllText(Path.Combine(conflictErrors,"bad.ydd"),"keep-me");
        var conflict=new BatchRunner().Run(input,conflictOutput,new());var conflictRow=conflict.Files.Single(f=>f.RelativePath=="bad.ydd");
        check(File.ReadAllText(Path.Combine(conflictErrors,"bad.ydd"))=="keep-me"&&conflictRow.Delivery?.State=="Kopyalanamadı","error destination collision preserves existing bytes and reports failed copy");
        check(ResultDisplay.Matches(conflictRow,"@CopyFailed","")&&!ResultDisplay.Matches(conflictRow,"@Errors",""),"copy failure filter excludes uncompleted isolation");
        byte[] prior=File.ReadAllBytes(Path.Combine(output,"good.ydd"));
        var rerun=new BatchRunner().Run(input,output,new());
        check(rerun.Files.Single(f=>f.RelativePath=="good.ydd") is {Status:"Atlandı",Delivery.State:"Atlandı"}&&File.ReadAllBytes(Path.Combine(output,"good.ydd")).SequenceEqual(prior),"existing output remains untouched on repeat batch");
        // Successful but limited/forced results can be intentionally isolated as original models.
        string forcedOutput=Path.Combine(area,"forced-out");
        var forced=new BatchRunner().Run(input,forcedOutput,new(ForceTarget:true),routing:new(Rules:new(){{IssueKind.Forced,DeliveryTarget.Errors}}));
        var forcedRow=forced.Files.Single(f=>f.RelativePath=="good.ydd");
        check(forcedRow.Status=="Zorlandı"&&forcedRow.Issue==IssueKind.Forced&&!File.Exists(Path.Combine(forcedOutput,"good.ydd"))&&File.ReadAllBytes(Path.Combine(forcedOutput+"_Hatalar","good.ydd")).SequenceEqual(model),"forced success can be isolated as original, generated staging is not published");
        check(ResultDisplay.Format(forcedRow).Contains("Üretilen LOD çıktı klasörüne gönderilmedi"),"isolation of generated result is explained accurately");
        var limitedFile=Fixtures.Make();foreach(var d in limitedFile.DrawableDict.Drawables.data_items)d.DrawableModels.High[0].Geometries[0]=Fixtures.Exploded(true);
        string limitedInput=Path.Combine(area,"limited-input");Directory.CreateDirectory(limitedInput);byte[] limitedBytes=limitedFile.Save();File.WriteAllBytes(Path.Combine(limitedInput,"limited.ydd"),limitedBytes);
        string limitedOutput=Path.Combine(area,"limited-out");
        var limited=new BatchRunner().Run(limitedInput,limitedOutput,new(.4f,.01f,.000001f),routing:new(Rules:new(){{IssueKind.Limited,DeliveryTarget.Errors}}));
        check(limited.Files[0].Status=="Hedef sınırlı"&&limited.Files[0].Delivery?.Target==DeliveryTarget.Errors&&File.ReadAllBytes(Path.Combine(limitedOutput+"_Hatalar","limited.ydd")).SequenceEqual(limitedBytes)&&!File.Exists(Path.Combine(limitedOutput,"limited.ydd")),"target-limited result obeys its independent rule");
        // Already-complete inputs and cloth skips are selectable, without pretending they were processed.
        string completeInput=Path.Combine(area,"complete-input");Directory.CreateDirectory(completeInput);File.WriteAllBytes(Path.Combine(completeInput,"done.ydd"),prior);
        string completeOutput=Path.Combine(area,"complete-out");var complete=new BatchRunner().Run(completeInput,completeOutput,new());
        check(complete.Files[0].Issue==IssueKind.ExistingLods&&complete.Files[0].Status=="Atlandı"&&File.ReadAllBytes(Path.Combine(completeOutput,"done.ydd")).SequenceEqual(prior),"existing LOD input can be copied unchanged to output");
        string clothInput=Path.Combine(area,"cloth-input");Directory.CreateDirectory(clothInput);File.WriteAllBytes(Path.Combine(clothInput,"cloth.ydd"),model);File.WriteAllText(Path.Combine(clothInput,"physics.yld"),"dummy");
        var cloth=new BatchRunner().Run(clothInput,Path.Combine(area,"cloth-out"),new(),routing:new(Rules:new(){{IssueKind.ClothSkipped,DeliveryTarget.Output}}));
        check(cloth.Files[0].Issue==IssueKind.ClothSkipped&&cloth.Files[0].Delivery?.Kind=="Orijinal kopyalandı"&&File.Exists(Path.Combine(area,"cloth-out","cloth.ydd")),"YLD skip routing copies original YDD when selected");
        check(!File.Exists(Path.Combine(area,"cloth-out","physics.yld")),"routing only copies YDD, not unrelated companion files");
        // Explicit categories are stable and independent of localized message wording.
        check(Issues.Classify(Issues.Tag(new InvalidDataException("different words"),IssueKind.VertexLimit))==IssueKind.VertexLimit,"explicit issue classification does not depend on message text");
        check(Issues.Classify(new UnauthorizedAccessException("denied"))==IssueKind.FileAccess&&Issues.Classify(new InvalidOperationException("unknown"))==IssueKind.Other,"untyped file-access and unknown failures have fallback categories");
        foreach(var definition in Issues.All)
        {
            var row=new FileResult("route.ydd","Hata","test",Issue:definition.Kind);
            string dest=Path.Combine(area,"rules",definition.Kind.ToString());
            var routed=ResultRouter.Deliver(row,Path.Combine(input,"bad.ydd"),null,Path.Combine(dest,"out"),Path.Combine(dest,"err"),new(Rules:new(){{definition.Kind,DeliveryTarget.Output}}),default);
            check(routed.Delivery?.Target==DeliveryTarget.Output&&routed.Delivery.State=="Kopyalandı","every selectable kind obeys output rule: "+definition.Kind);
        }
        string source=Path.Combine(input,"bad.ydd"),missing=Path.Combine(area,"missing.ydd");
        var missingResult=ResultRouter.Deliver(new("gone.ydd","Hata","missing",Issue:IssueKind.FileAccess),missing,null,Path.Combine(area,"missing-out"),Path.Combine(area,"missing-err"),new(),default);
        check(missingResult.Delivery?.State=="Kopyalanamadı"&&!File.Exists(Path.Combine(area,"missing-err","gone.ydd")),"unreadable original is reported, never claimed as copied");
        using(var cts=new CancellationTokenSource())
        {
            cts.Cancel();string cancelledOutput=Path.Combine(area,"cancelled");
            var cancelled=new BatchRunner().Run(input,cancelledOutput,new(),cancellation:cts.Token);
            check(cancelled.Cancelled&&cancelled.Files.Count==0&&!Directory.EnumerateFiles(cancelledOutput,"*.ydd",SearchOption.AllDirectories).Any(),"cancelled batch publishes no models");
            reject(()=>ResultRouter.CopyAtomic(source,Path.Combine(area,"cancelled-copy.ydd"),cts.Token),"cancelled copy stops before creating destination");
        }
        reject(()=>BatchRunner.ValidateFolders(input,Path.Combine(area,"valid-out"),Path.Combine(input,"nested-errors")),"reject errors nested in input");
        reject(()=>BatchRunner.ValidateFolders(input,Path.Combine(area,"valid-out"),Path.Combine(area,"valid-out","errors")),"reject errors inside output");
        reject(()=>BatchRunner.ValidateFolders(input,Path.Combine(area,"valid-out"),input),"reject error folder equal to input");
        reject(()=>ResultRouter.Destination(output,"../escape.ydd"),"reject relative destination traversal");
        reject(()=>new RoutingOptions(Rules:new(){{(IssueKind)999,DeliveryTarget.Output}}).Validate(),"invalid routing enum rejected");
        if(!OperatingSystem.IsWindows())
        {
            string linkOutput=Path.Combine(area,"link-output"),outside=Path.Combine(area,"outside");Directory.CreateDirectory(linkOutput);Directory.CreateDirectory(outside);Directory.CreateSymbolicLink(Path.Combine(linkOutput,"a"),outside);
            var linked=new BatchRunner().Run(input,linkOutput,new(),routing:new(Rules:new(){{IssueKind.Format,DeliveryTarget.Output}}));
            check(linked.Files.Single(f=>f.RelativePath==Path.Combine("a","same.ydd")).Delivery?.State=="Kopyalanamadı"&&!File.Exists(Path.Combine(outside,"same.ydd")),"nested destination symlink cannot redirect writes");
        }
        check(!Directory.EnumerateDirectories(area,".besper_work_*",SearchOption.AllDirectories).Any()&&!Directory.EnumerateFiles(area,"*.copytmp",SearchOption.AllDirectories).Any(),"no staging or partial copy files left after routing");
    }
}
