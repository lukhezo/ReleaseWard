using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BeautifyCode;

internal sealed class Evidence
{
    internal readonly List<Finding> Findings = new();
    internal int Observations;
    internal string Summary;
    void Add(string rule,string location,string guidance) =>
        Findings.Add(new Finding { Rule=rule, File=location, Guidance=guidance });

    internal static Evidence Load(string path,string host)
    {
        if(Uri.CheckHostName(host)==UriHostNameType.Unknown)
            throw new ArgumentException("Enter the application hostname without scheme, port or path.");
        using var input=File.OpenText(path);
        using var reader=new JsonTextReader(input){MaxDepth=96,DateParseHandling=DateParseHandling.None};
        var doc=JObject.Load(reader);
        var result=new Evidence();
        if(doc["log"]?["entries"] is JArray entries) result.Har(entries,host);
        else result.Tls(doc,host);
        return result;
    }

    internal static async System.Threading.Tasks.Task<Evidence> LocalResponse(string address)
    {
        if(!HttpUrl(address,out var url) || !url.IsLoopback || url.UserInfo.Length!=0)
            throw new ArgumentException("Enter a loopback URL for the running application, for example https://localhost:5001/.");
        using var handler=new System.Net.Http.HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false,UseProxy=false};
        using var client=new System.Net.Http.HttpClient(handler){Timeout=TimeSpan.FromSeconds(10)};
        using var response=await client.GetAsync(url,System.Net.Http.HttpCompletionOption.ResponseHeadersRead);
        var headers=new JArray();
        foreach(var field in response.Headers.Concat(response.Content.Headers))
            foreach(var value in field.Value)headers.Add(new JObject{["name"]=field.Key,["value"]=value});
        var entry=new JObject{
            ["request"]=new JObject{["url"]=url.AbsoluteUri},
            ["response"]=new JObject{["status"]=(int)response.StatusCode,["headers"]=headers}
        };
        var observed=new Evidence();
        observed.Har(new JArray(entry),url.Host);
        observed.Summary="Developer machine GET "+Location(url)+" (HTTP "+(int)response.StatusCode+"). "+observed.Summary;
        return observed;
    }

    static bool HttpUrl(string value,out Uri url) =>
        Uri.TryCreate(value,UriKind.Absolute,out url) && (url.Scheme=="https" || url.Scheme=="http");
    static bool SameHost(Uri url,string host)=>string.Equals(url.Host,host,StringComparison.OrdinalIgnoreCase);
    static string Location(Uri url)=>url.Scheme+"://"+url.Authority+url.AbsolutePath;

    void Har(JArray entries,string host)
    {
        int html=0, cookieLines=0, http=0;
        foreach(var entry in entries)
        {
            if(!HttpUrl((string)entry["request"]?["url"],out var url)) continue;
            var response=entry["response"];
            int status=(int?)response?["status"]??0;
            var location=Location(url);
            if(!SameHost(url,host))
            {
                string kind=(string)entry["_resourceType"];
                var referer=(entry["request"]?["headers"] as JArray)?.FirstOrDefault(h=>string.Equals((string)h["name"],"Referer",StringComparison.OrdinalIgnoreCase));
                if(status>=400 && HttpUrl((string)referer?["value"],out var parent) && SameHost(parent,host) &&
                   new[]{"script","stylesheet","image","font","media"}.Contains(kind))
                    Add("EXTERNAL-BROKEN",location,$"Captured HTTP {status} for a {kind} referenced from {Location(parent)}. Replace or repair this reference.");
                continue;
            }
            if(status<=0 || status==304 || (bool?)entry["_fromCache"]==true) continue;
            Observations++;
            if(!(response["headers"] is JArray raw)){Add("COVERAGE",location,"Response headers unavailable.");continue;}
            var headers=raw.ToLookup(h=>(string)h["name"]??"",h=>(string)h["value"]??"",StringComparer.OrdinalIgnoreCase);
            bool Has(string key)=>headers[key].Any(v=>!string.IsNullOrWhiteSpace(v));
            foreach(var line in headers["Set-Cookie"])
            {
                cookieLines++;
                var attrs=line.Split(';').Skip(1).Select(x=>x.Trim()).ToArray();
                if(!attrs.Any(x=>Regex.IsMatch(x,@"^SameSite\s*=\s*(Strict|Lax|None)$",RegexOptions.IgnoreCase)))
                    Add("COOKIE-SAMESITE",location,"Set an explicit SameSite policy compatible with the cookie's sign-in flow.");
                if(!attrs.Contains("HttpOnly",StringComparer.OrdinalIgnoreCase))
                    Add("COOKIE-HTTPONLY",location,"Mark server-only cookies HttpOnly. Review any client-side need for this cookie.");
            }
            foreach(string name in new[]{"X-Powered-By","X-AspNet-Version","X-AspNetMvc-Version","Server"})
                if(Has(name) && (name!="Server" || headers[name].Any(x=>Regex.IsMatch(x,@"[/ ]\d"))))
                    Add("HEADER-DISCLOSURE",location,"Review and suppress the technology disclosure in "+name+" at its originating server or proxy.");
            if(url.Scheme=="http")
            {
                http++;
                if(status>=200 && status<300)
                    Add("HTTP-REDIRECT",location,"Captured a successful HTTP response. Configure an HTTPS redirect at the public listener.");
                else if(status>=300 && status<400)
                {
                    var target=headers["Location"].FirstOrDefault();
                    if(string.IsNullOrWhiteSpace(target) || !Uri.TryCreate(url,target,out var next) || next.Scheme!="https")
                        Add("REDIRECT-REVIEW",location,"This redirect did not go directly to HTTPS. Verify the complete redirect chain.");
                }
            }
            var mime=(string)response["content"]?["mimeType"]??"";
            if(!(new[]{mime}.Concat(headers["Content-Type"]).Any(x=>x.Split(';')[0].Trim().Equals("text/html",StringComparison.OrdinalIgnoreCase)))) continue;
            html++;
            foreach(var pair in HtmlHeaders)
                if(!Has(pair.Key)) Add(pair.Value.Item1,location,pair.Value.Item2);
            if(url.Scheme=="https")
            {
                var hsts=headers["Strict-Transport-Security"].FirstOrDefault();
                if(string.IsNullOrWhiteSpace(hsts)) Add("HSTS-MISSING",location,"Configure HSTS at the public HTTPS endpoint after validating HTTPS coverage.");
                else {
                    var age=Regex.Match(hsts,@"(?:^|;)\s*max-age\s*=\s*""?(\d+)""?\s*(?:;|$)",RegexOptions.IgnoreCase);
                    if(!long.TryParse(age.Groups[1].Value,out var seconds) || seconds<31536000 ||
                       !Regex.IsMatch(hsts,@"(?:^|;)\s*includeSubDomains\s*(?:;|$)",RegexOptions.IgnoreCase))
                        Add("HSTS-PERMISSIVE",location,"Local baseline is one year and includeSubDomains. Verify HTTPS readiness for all affected subdomains before changing policy.");
                }
            }
        }
        if(Observations==0) throw new InvalidDataException("No usable responses for the selected host.");
        Summary=$"{Observations} first-party responses, {html} HTML responses, {cookieLines} visible Set-Cookie fields, {http} HTTP responses. Omitted fields and unvisited routes have no coverage.";
    }

    internal static readonly Dictionary<string,(string,string)> HtmlHeaders=new()
    {
        ["Cache-Control"]=("CACHE-MISSING","Choose an explicit caching policy for this route. Review no-store for sensitive pages."),
        ["Content-Security-Policy"]=("CSP-MISSING","Develop a CSP for this application, test it in report-only mode and deploy the enforcing response header."),
        ["X-Content-Type-Options"]=("NOSNIFF-MISSING","Send X-Content-Type-Options: nosniff and verify asset MIME types."),
        ["X-Frame-Options"]=("FRAME-MISSING","Review embedding requirements and any CSP frame-ancestors policy before configuring DENY or SAMEORIGIN.")
    };

    void Tls(JObject doc,string host)
    {
        if(!string.Equals((string)doc["host"],host,StringComparison.OrdinalIgnoreCase) ||
            (string)doc["status"]!="READY" || !(doc["endpoints"] is JArray endpoints))
            throw new InvalidDataException("Expected a HAR or a completed SSL Labs v3 host report matching the hostname.");
        foreach(var endpoint in endpoints)
        {
            var location=host+" ("+(string)endpoint["ipAddress"]+")";
            var details=endpoint["details"];
            if((string)endpoint["statusMessage"]!="Ready" || !(details?["suites"] is JArray groups) || groups.Count==0)
            {Add("COVERAGE",location,"Endpoint cipher inventory unavailable.");continue;}
            var suites=groups.SelectMany(g=>g["list"] as JArray??new JArray()).ToList();
            if(suites.Count==0){Add("COVERAGE",location,"No cipher suites in endpoint inventory.");continue;}
            Observations++;
            foreach(var suite in suites.Where(s=>(int?)s["q"]==0 || (int?)s["q"]==1).Select(s=>(string)s["name"]).Distinct())
                Add("TLS-WEAK",location,"The imported assessment classifies "+suite+" as weak or insecure. Review the TLS listener's allowed suites.");
            if(suites.All(s=>Regex.IsMatch((string)s["name"]??"", @"^(TLS|SSL)_(RSA|DH|ECDH)_WITH_",RegexOptions.IgnoreCase)))
                Add("TLS-FS-MISSING",location,"The captured inventory contains only static key-exchange suites. Enable appropriate ephemeral suites at the TLS listener.");
            else if(details["forwardSecrecy"]==null) Add("COVERAGE",location,"Forward secrecy simulation unavailable.");
            else if((int)details["forwardSecrecy"]==0)
                Add("TLS-FS-REVIEW",location,"No simulated client negotiated forward secrecy. Check the listener's supported ephemeral key exchanges.");
        }
        if(Observations==0 && Findings.Count==0) throw new InvalidDataException("No endpoint data.");
        Summary=$"{Observations} assessed TLS endpoints. Results describe the saved assessment.";
    }
}
