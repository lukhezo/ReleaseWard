using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using Microsoft.VisualBasic.FileIO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BeautifyCode;

internal sealed class Reconciliation
{
    static readonly (string Id,string Name,string Rule)[] Mapping={
        ("115540","Cookie Without SameSite Flag Detected","COOKIE-SAMESITE"),
        ("114386","External Broken Resources Detected","EXTERNAL-BROKEN"),
        ("112553","Missing 'Cache-Control' Header","CACHE-MISSING"),
        ("112551","Missing Content Security Policy","CSP-MISSING"),
        ("112529","Missing 'X-Content-Type-Options' Header","NOSNIFF-MISSING"),
        ("98060","Missing 'X-Frame-Options' Header","FRAME-MISSING"),
        ("112383","jQuery 1.2.0 < 3.5.0 Cross-Site Scripting","JQUERY"),
        ("114899","Bootstrap 4.x <= 4.6.2 Cross-Site Scripting","BOOTSTRAP")
    };
    sealed class Row
    {
        public int Record {get;set;}
        public string Plugin {get;set;}
        public string Name {get;set;}
        public string Endpoint {get;set;}
        public string Baseline {get;set;}
        public string Retest {get;set;}
        public string Source {get;set;}
    }
    static bool Web(string text,out Uri url)=>Uri.TryCreate(text,UriKind.Absolute,out url) &&
        (url.Scheme=="https" || url.Scheme=="http") && url.UserInfo.Length==0;
    static string Route(Uri url)=>url.GetLeftPart(UriPartial.Query);
    static string Display(Uri url)=>url.GetLeftPart(UriPartial.Path);
    static string Key(string text)=>new string((text??"").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    sealed class Capture
    {
        readonly Dictionary<(string,string),List<JToken>> routes=new();
        internal Capture(string file)
        {
            using var input=File.OpenText(file);
            using var reader=new JsonTextReader(input){MaxDepth=96,DateParseHandling=DateParseHandling.None};
            var entries=JObject.Load(reader)["log"]?["entries"] as JArray??throw new InvalidDataException("Expected HAR log.entries.");
            foreach(var entry in entries)
            {
                if(!Web((string)entry["request"]?["url"],out var url))continue;
                string method=(string)entry["request"]?["method"];
                if(string.IsNullOrWhiteSpace(method))continue;
                var key=(Route(url),method.ToUpperInvariant());
                if(!routes.TryGetValue(key,out var found))routes[key]=found=new List<JToken>();
                found.Add(entry);
            }
        }

        internal string Compare(Uri url,string method,string rule,string cookie,string resource)
        {
            if(rule=="EXTERNAL-BROKEN")
            {
                if(!Web(resource,out var external) || external.Authority==url.Authority)return "Resource URL required";
                if(!routes.TryGetValue((Route(external),"GET"),out var resources))return "Insufficient evidence";
                var statuses=resources.Where(e=>(e["request"]?["headers"] as JArray)?.Any(h=>
                    string.Equals((string)h["name"],"Referer",StringComparison.OrdinalIgnoreCase) && Web((string)h["value"],out var parent) && Route(parent)==Route(url))==true)
                    .Select(e=>(int?)e["response"]?["status"]??0).ToList();
                if(statuses.Any(s=>s>=400))return "Observed in HAR";
                return statuses.Any(s=>s>=200 && s<300)?"Resource served in capture":"Insufficient evidence";
            }
            if(!routes.TryGetValue((Route(url),method),out var records))return "Route or method not captured";
            bool positive=false,negative=false;
            foreach(var entry in records)
            {
                var response=entry["response"];
                int status=(int?)response?["status"]??0;
                if(status<200 || status>=300 || (bool?)entry["_fromCache"]==true || !(response["headers"] is JArray raw) || raw.Count==0)continue;
                var headers=raw.ToLookup(h=>(string)h["name"]??"",h=>(string)h["value"]??"",StringComparer.OrdinalIgnoreCase);
                if(rule=="COOKIE-SAMESITE")
                {
                    foreach(var value in headers["Set-Cookie"])
                    {
                        var attrs=value.Split(';');
                        if(cookie.Length>0 && attrs[0].Split('=')[0].Trim()!=cookie)continue;
                        bool valid=attrs.Skip(1).Any(a=>System.Text.RegularExpressions.Regex.IsMatch(a.Trim(),@"^SameSite\s*=\s*(Strict|Lax|None)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase));
                        if(!valid)positive=true;else if(cookie.Length>0)negative=true;
                    }
                }
                else
                {
                    var name=Evidence.HtmlHeaders.FirstOrDefault(h=>h.Value.Item1==rule).Key;
                    if(name==null)return "Requires different evidence";
                    if(!headers["Content-Type"].Concat(new[]{(string)response["content"]?["mimeType"]??""})
                        .Any(m=>m.Split(';')[0].Trim().Equals("text/html",StringComparison.OrdinalIgnoreCase)))continue;
                    if(headers[name].Any(v=>!string.IsNullOrWhiteSpace(v)))negative=true;else positive=true;
                }
            }
            if(positive && negative)return "Mixed observations";
            if(positive)return rule=="COOKIE-SAMESITE" && cookie.Length==0?"Cookie issue at endpoint (identity unverified)":"Observed in HAR";
            return negative?"Control present in capture":"Insufficient evidence";
        }
    }

    internal static string Run(string project,string host,string csv,string before,string output,string after=null)
    {
        if(!Directory.Exists(project) || Uri.CheckHostName(host)==UriHostNameType.Unknown)throw new ArgumentException("Supply the application project directory and hostname.");
        var scan=Scan.Run(project,null);
        var baseline=before=="-"?null:new Capture(before);
        var retest=after==null?null:new Capture(after);
        var rows=new List<Row>();
        using var parser=new TextFieldParser(csv,Encoding.UTF8,true){TextFieldType=FieldType.Delimited,HasFieldsEnclosedInQuotes=true};
        parser.SetDelimiters(",");
        var names=parser.ReadFields()?.Select(Key).ToArray()??throw new InvalidDataException("Empty CSV.");
        int Column(params string[] options)=>Array.FindIndex(names,n=>options.Contains(n));
        int plugin=Column("pluginid","definitionid"),name=Column("name","pluginname","definitionname","vulnerabilityname"),
            endpoint=Column("url","affectedurl","uri","findingurl"),method=Column("httpmethod","method"),cookie=Column("cookiename"),resource=Column("resourceurl");
        if(endpoint<0 || (plugin<0 && name<0))throw new InvalidDataException("CSV requires URL and Plugin ID or Plugin Name.");
        while(!parser.EndOfData)
        {
            var fields=parser.ReadFields();
            if(fields.Length!=names.Length)throw new InvalidDataException($"Column count mismatch at record {rows.Count+1}.");
            string Get(int i)=>i<0?"":fields[i].Trim();
            var match=Mapping.FirstOrDefault(m=>m.Id==Get(plugin) || (Get(plugin)=="" && Key(m.Name)==Key(Get(name))));
            var row=new Row{Record=rows.Count+1,Plugin=Get(plugin),Name=match.Name??Get(name),Retest=after==null?"Not supplied":"Insufficient evidence",Source="No independent source match"};
            rows.Add(row);
            if(!Web(Get(endpoint),out var url)){row.Baseline="Missing absolute URL";continue;}
            row.Endpoint=Display(url);
            if(!string.Equals(url.Host,host,StringComparison.OrdinalIgnoreCase)){row.Baseline="Outside selected host";continue;}
            if(match.Rule==null){row.Baseline="Unmapped plugin";continue;}
            if(match.Rule=="JQUERY" || match.Rule=="BOOTSTRAP")
            {
                string rel=url.AbsolutePath.TrimStart('/').Replace('/','\\');
                var files=scan.Assets.Where(a=>a.File.Equals(rel,StringComparison.Ordinal) || a.File.Equals("wwwroot\\"+rel,StringComparison.Ordinal)).ToList();
                if(files.Count==1 && files[0].Version!=null){
                    var a=files[0];
                    bool affected=match.Rule=="JQUERY"?a.Library=="jquery" && a.Version>=new Version(1,2,0) && a.Version<new Version(3,5,0):
                        a.Library=="bootstrap" && a.Variant.EndsWith(".js") && a.Version.Major==4 && a.Version<=new Version(4,6,2);
                    if(affected)row.Source=$"Independently detected in source: {a.File} ({a.Version}). Confirm deployment identity.";
                }
            }
            string verb=Get(method).ToUpperInvariant();
            if(verb=="")verb="GET";
            row.Baseline=baseline?.Compare(url,verb,match.Rule,Get(cookie),Get(resource))??"No capture supplied";
            if(retest!=null)row.Retest=retest.Compare(url,verb,match.Rule,Get(cookie),Get(resource));
        }
        if(rows.Count==0)throw new InvalidDataException("CSV contains no finding instances.");
        var destination=Path.GetFullPath(output);
        string projectPrefix=Path.GetFullPath(project).TrimEnd('\\')+"\\";
        if((destination.TrimEnd('\\')+"\\").StartsWith(projectPrefix,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Choose an output directory outside the project.");
        Directory.CreateDirectory(destination);
        string id=Guid.NewGuid().ToString("N");
        var temp=Directory.CreateDirectory(Path.Combine(destination,"pending-"+id)).FullName;
        string final=Path.Combine(destination,"reconciliation-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+id.Substring(0,8));
        var result=new {host,utc=DateTimeOffset.UtcNow,records=rows.Count,sourceFiles=scan.Files,sourceErrors=scan.Errors,rows};
        File.WriteAllText(Path.Combine(temp,"comparison.json"),JsonConvert.SerializeObject(result,Formatting.Indented));
        string E(string value)=>WebUtility.HtmlEncode(value??"");
        var html=new StringBuilder("<!doctype html><meta charset=utf-8><title>BeautifyCode reconciliation</title><style>body{font:16px system-ui;margin:3em}th,td{text-align:left;padding:.5em;border-bottom:1px solid #ccc}</style><h1>Tenable finding reconciliation</h1>");
        html.Append($"<p>{E(host)} | {rows.Count} exported records | {scan.Files} source files | {scan.Errors.Count} source errors</p><p>Retest results describe the supplied capture. Verify deployment, session and Tenable rescan before closure.</p>");
        html.Append("<table><tr><th>Record<th>Plugin<th>Endpoint<th>Source<th>Baseline<th>Retest");
        foreach(var r in rows)html.Append($"<tr><td>{r.Record}<td>{E(r.Plugin)} {E(r.Name)}<td>{E(r.Endpoint)}<td>{E(r.Source)}<td>{E(r.Baseline)}<td>{E(r.Retest)}");
        File.WriteAllText(Path.Combine(temp,"comparison.html"),html.Append("</table>").ToString());
        Directory.Move(temp,final);
        return Path.Combine(final,"comparison.html");
    }
}
