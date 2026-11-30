using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BeautifyCode;

internal static class AssessmentReport
{
    internal const string Score="55% capability overlap (5.5/10; previous 15%)";
    internal static int Write(string root,string output,string feedFile,Action<string> announce,Evidence evidence=null,IReadOnlyList<Finding> edits=null,string pins=null)
    {
        root=new DirectoryInfo(root).FullName;
        output=new DirectoryInfo(output).FullName;
        if(!Directory.Exists(root))throw new DirectoryNotFoundException(root);
        if((output.TrimEnd(Path.DirectorySeparatorChar)+"\\").StartsWith(root.TrimEnd(Path.DirectorySeparatorChar)+"\\",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a report directory outside the scanned tree.");
        var feed=feedFile==null?null:Advisories.Load(feedFile);
        var scan=Scan.Run(root,pins,feed,true);
        var errors=scan.Errors.ToList();
        if(scan.Files==0)errors.Add("No supported files scanned.");
        if(feed!=null && feed.Checked==0)errors.Add("Advisory check requested but no resolved packages were available.");
        if(feed!=null && DateTimeOffset.UtcNow-feed.Updated>TimeSpan.FromDays(7))errors.Add("Advisory snapshot older than seven days; refresh before relying on these results.");
        var evidenceRows=evidence?.Findings??new List<Finding>();
        var all=scan.Findings.Concat(evidenceRows).Where(f=>f.Rule!="LIBRARY-DECLARATION").ToList();
        errors.AddRange(all.Where(f=>f.Rule=="COVERAGE").Select(f=>f.File+" — "+f.Guidance));
        var findings=all.Where(f=>f.Rule!="COVERAGE").OrderBy(f=>Rank(f.Severity)).ThenBy(f=>f.File).ThenBy(f=>f.Line).ToList();
        bool complete=errors.Count==0 && findings.All(f=>f.Rule!="COVERAGE");
        var now=DateTimeOffset.UtcNow;
        Directory.CreateDirectory(output);
        var previous=new List<string>();
        foreach(string dir in Directory.EnumerateDirectories(output,"rw-*").OrderByDescending(s=>s,StringComparer.Ordinal))
        {
            var path=Path.Combine(dir,"assessment.json");
            if(!File.Exists(path))continue;
            try {
                var past=JObject.Parse(File.ReadAllText(path));
                if((int?)past["schema"]!=1 || !string.Equals((string)past["root"],root,StringComparison.OrdinalIgnoreCase) ||
                    (bool?)past["complete"]!=true || (bool?)past["withAdvisories"]!=(feed!=null) || evidence!=null || past["evidenceSummary"]?.Type==JTokenType.String)continue;
                previous.Add($"{past["utc"].ToObject<DateTimeOffset>():u} | {past["count"]} findings");
                if(previous.Count==10)break;
            } catch(JsonException){continue;}
        }
        var data=new {schema=1,utc=now,root,complete,count=findings.Count,files=scan.Files,withAdvisories=feed!=null,
            advisoryUpdated=feed?.Updated,packageVersionsChecked=feed?.Checked,errors,findings,controls=scan.Controls,previous,evidenceSummary=evidence?.Summary,sessionEdits=edits??Array.Empty<Finding>()};
        string id=now.ToString("yyyyMMdd-HHmmssfffffff")+"-"+Guid.NewGuid().ToString("N").Substring(0,8);
        string temp=Path.Combine(output,"pending-"+id), final=Path.Combine(output,"rw-"+id);
        Directory.CreateDirectory(temp);
        string E(object value)=>WebUtility.HtmlEncode(value?.ToString()??"");
        var html=new StringBuilder("<!doctype html><meta charset=utf-8><title>BeautifyCode assessment</title><style>body{font:16px system-ui;max-width:1150px;margin:3em auto;padding:1em;color:#182837}table{border-collapse:collapse;width:100%}td,th{text-align:left;padding:.6em;border-bottom:1px solid #ccc;vertical-align:top}h2{margin-top:2em}</style>");
        html.Append($"<h1>BeautifyCode assessment</h1><p>{E(root)} · {now:u}</p><p><strong>{findings.Count} findings across {scan.Files} files</strong> · {(complete?"Completed":"Incomplete coverage")}</p>");
        html.Append($"<p>{E(feed==null?"NuGet advisory matching was not requested.":$"NuGet advisory data dated {feed.Updated:u}; {feed.Checked} resolved package entries checked.")}</p>");
        html.Append($"<p>{E(evidence?.Summary??"Source assessment only. Deployed headers, cookies and TLS require separate observations.")}</p>");
        string Category(Finding f)=>evidenceRows.Contains(f)?"Deployment evidence":"Source";
        string ActionFor(Finding f)=>f.Fixable?"Review automatic fix":"Developer review";
        html.Append("<h2>Edits applied in this review session</h2>");
        if(edits==null || edits.Count==0)html.Append("<p>No automatic edits recorded in this session.</p>");
        else foreach(var edit in edits)html.Append($"<p>{E(edit.Rule)} | {E(edit.File)} (line {edit.Line}) | {E(edit.Guidance)}</p>");
        html.Append("<h2>Coverage exceptions</h2><ul>");
        foreach(var error in errors)html.Append($"<li>{E(error)}</li>");
        html.Append("</ul><h2>Prioritized findings</h2><table><tr><th>Evidence<th>Priority<th>Rule<th>Location<th>Action<th>Remediation");
        foreach(var f in findings)html.Append($"<tr><td>{E(Category(f))}<td>{E(f.Severity)}<td>{E(f.Rule)}<td>{E(f.File)} {E(f.Line>0?$"line {f.Line}":"")}<td>{E(ActionFor(f))}<td>{E(f.Guidance)}");
        html.Append("</table><h2>BeautifyCode configuration baseline</h2><table><tr><th>File<th>Control<th>Result");
        foreach(var c in scan.Controls)html.Append($"<tr><td>{E(c.File)}<td>{E(c.Name)}<td>{E(c.Status)}");
        html.Append("</table><h2>Earlier completed runs</h2><p>Same source root and advisory mode. Counts can change with scope, rules and feed revisions.</p><ul>");
        foreach(var p in previous)html.Append($"<li>{E(p)}</li>");
        html.Append("</ul>");
        File.WriteAllText(Path.Combine(temp,"assessment.html"),html.ToString(),Encoding.UTF8);
        File.WriteAllText(Path.Combine(temp,"assessment.json"),JsonConvert.SerializeObject(data,Formatting.Indented),Encoding.UTF8);
        string Cell(string value)
        {
            value=value??"";
            if(value.Length>0 && ("=+-@".Contains(value.TrimStart().FirstOrDefault()) || char.IsControl(value[0])))value="'"+value;
            return "\""+value.Replace("\"","\"\"")+"\"";
        }
        using(var csv=new StreamWriter(Path.Combine(temp,"ciso-actions.csv"),false,new UTF8Encoding(true)))
        {
            csv.WriteLine("Status,Evidence,Priority,Rule,Location,Line,Area,Action");
            void Row(params string[] cells)=>csv.WriteLine(string.Join(",",cells.Select(Cell)));
            foreach(var f in findings)Row(ActionFor(f),Category(f),f.Severity,f.Rule,f.File,f.Line>0?f.Line.ToString():"",f.Area,f.Guidance);
            foreach(var error in errors)Row("Coverage exception","","","COVERAGE","","","",error);
            foreach(var f in edits??Array.Empty<Finding>())Row("Edit applied this session","Source",f.Severity,f.Rule,f.File,f.Line.ToString(),f.Area,f.Guidance);
        }
        Directory.Move(temp,final);
        announce(Path.Combine(final,"assessment.html"));
        return !complete?2:findings.Count>0?1:0;
    }
    internal static int Rank(string severity)=>severity switch{"Critical"=>0,"High"=>1,"Moderate"=>2,"Low"=>3,_=>4};
}
