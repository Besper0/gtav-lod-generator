using System.Text;
namespace Besper.Lod;
public static class LocalizedResult
{
    public static string Summary(FileResult result,LocaleCatalog c)
    {
        if (result.Delivery is { State: "Kopyalandı", Kind: "Orijinal kopyalandı" } delivery)
            return c.State(delivery.Kind) + " · " + (delivery.Target == DeliveryTarget.Errors ? c.T("errorsFolder") : c.T("output")) +
                " · " + (c.Code == "tr" ? result.Message : Issues.ForResult(result) is {} issueKind ? c.T("reason." + issueKind) : c.State(result.Status));
        if (result.Delivery is { State: "Kopyalandı", Kind: "LOD üretildi" } && result.RelativePath.EndsWith(".ydr", StringComparison.OrdinalIgnoreCase))
            return $"{c.State(result.Delivery.Kind)} · High {result.HighTriangles} / Medium {result.MediumTriangles} / Low {result.LowTriangles}";
        if(c.Code=="tr")return result.Message;
        var issue=Issues.ForResult(result);
        return issue is {} kind?c.T("reason."+kind):c.State(result.Status);
    }
    public static bool Matches(FileResult r,string?status,string?search,LocaleCatalog c)
    {
        if(!ResultDisplay.Matches(r,status,""))return false;
        if(ResultDisplay.Matches(r,null,search))return true;
        string text=c.State(r.Status)+" "+Summary(r,c)+" "+c.State(r.Delivery?.State)+" "+c.State(r.Delivery?.Kind)+" "+(Issues.ForResult(r) is {} issue?c.T("issue."+issue):"");
        return c.Culture.CompareInfo.IndexOf(text,search?.Trim()??"",System.Globalization.CompareOptions.IgnoreCase)>=0;
    }
    public static string Format(FileResult r,LocaleCatalog c)
    {
        if(c.Code=="tr")return ResultDisplay.Format(r);
        var b=new StringBuilder();
        void Line(string key,object value)=>b.AppendLine(c.T(key)+": "+value);
        string N(long n)=>n.ToString("N0",c.Culture);
        Line("file",r.RelativePath);Line("status",c.State(r.Status));
        if(Issues.ForResult(r) is {} issue){Line("issueType",c.T("issue."+issue));Line("description",c.T("reason."+issue));}
        if(r.Delivery is {} d)
        {
            b.AppendLine();Line(d.Target==DeliveryTarget.Errors?"errorsFolder":"output",d.Path);Line("content",c.State(d.Kind));Line("copy",c.State(d.State));
            if(d.Kind=="Orijinal kopyalandı"&&r.Status=="Hata")b.AppendLine(c.T("originalWarning"));
            if(d.Target==DeliveryTarget.Errors&&r.Details is {Count:>0})b.AppendLine(c.T("isolatedWarning"));
            if(!string.IsNullOrWhiteSpace(d.Error))Line("technical",d.Error);
        }
        b.AppendLine();Line("technical",r.Message);
        if(r.Warnings is {Count:>0}){b.AppendLine().AppendLine(c.T("warnings"));foreach(string w in r.Warnings)b.AppendLine("• "+w);}
        if(r.Status=="Hata"&&r.Details is not {Count:>0}&&r.HighTriangles==0)b.AppendLine(c.T("noCounts"));
        else Line("triangles",$"High {N(r.HighTriangles)} / Medium {N(r.MediumTriangles)} / Low {N(r.LowTriangles)}");
        foreach(var g in r.Details??[])
        {
            b.AppendLine().AppendLine($"{g.Drawable} / {g.Level} / {c.T("model")} {g.Model} / {c.T("geometry")} {g.Geometry}");
            Line("triangles",$"{c.T("before")}: {N(g.BeforeTriangles)} → {c.T("after")}: {N(g.AfterTriangles)} / {c.T("target")}: {N(g.TargetTriangles)}");
            Line("status",c.T(g.AfterTriangles<=g.TargetTriangles?"reached":"notReached"));
            Line("vertices",N(g.AfterVertices));Line("boneLocked",N(g.BoneLockedVertices));
            string method=g.Method switch{null or ""=>"Standard","ForcedMergeOnly"=>"MergeOnly",_=>g.Method};
            Line("method",c.Values.ContainsKey("method."+method)?c.T("method."+method):method);
            Line("errorMeasure",!g.ErrorMeasured||!float.IsFinite(g.Error)?c.T("unmeasured"):(g.Error*100).ToString("G6",c.Culture)+"%");
            if(g.ErrorMeasured&&g.Method?.StartsWith("Forced")==true)b.AppendLine(c.T("positionOnly"));
            if(g.Merge is {} m)
            {
                Line("distance",m.Distance.ToString("G",c.Culture)+" "+c.T("units"));Line("vertices",N(m.BeforeVertices)+" → "+N(m.AfterVertices));
                Line("joined",N(m.JoinedPositions));Line("moved",N(m.MovedVertices));Line("removed",N(m.RemovedTriangles));Line("seams",N(m.PreservedSeams));
                Line("maxMovement",m.MaxMovement.ToString("G6",c.Culture)+" "+c.T("units"));b.AppendLine(c.T("mergeScope"));
            }
            if(!string.IsNullOrWhiteSpace(g.Note))Line("technical",g.Note);
        }
        return b.ToString().TrimEnd();
    }
    public static string Errors(IEnumerable<FileResult> results,LocaleCatalog c)
    {
        var errors=results.Where(r=>r.Status=="Hata").ToArray();
        return errors.Length==0?c.T("noErrors"):c.T("errors")+": "+errors.Length+"\n\n"+string.Join("\n\n",errors.Select(r=>Format(r,c)));
    }
}
