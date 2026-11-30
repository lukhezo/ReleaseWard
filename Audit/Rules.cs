using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Razor;
using System.Web.Razor.Parser.SyntaxTree;
using HtmlAgilityPack;

namespace BeautifyCode;

public sealed class Finding
{
    public string Severity {get;set;} = "Review";
    public string Rule { get; set; }
    public string File { get; set; }
    public int Line { get; set; }
    public string Area { get; set; }
    public string Guidance { get; set; }
    public bool Fixable => Insert != null;
    internal string Insert;
    internal string AssetUrl;
    internal int At;
    internal int RemoveLength;
}

internal static class Rules
{
    // Only edit an opening tag if its entire original attribute list is literal and unambiguous.
    static readonly Regex LiteralTag = new Regex(@"^<[a-z][\w:-]*(?:\s+[\w:-]+(?:\s*=\s*(?:""[^""@<>]*""|'[^'@<>]*'))?)*\s*/?>", RegexOptions.IgnoreCase);
    internal static List<Finding> Inspect(string source, string path, IReadOnlyDictionary<string,string> pins)
    {
        var findings = new List<Finding>();
        var parts = path.Split('\\','/');
        int areaIndex = Array.FindLastIndex(parts, x => x.Equals("Areas", StringComparison.OrdinalIgnoreCase));
        var area = areaIndex >= 0 && areaIndex + 2 < parts.Length ? parts[areaIndex + 1] : "";
        var starts = new List<int>{0};
        for (int i=0; i<source.Length; i++) if(source[i]=='\n') starts.Add(i+1);
        void Add(string id,int position,string guidance,string insert=null,int at=0)
        {
            int line = starts.BinarySearch(position);
            findings.Add(new Finding{Rule=id,File=path,Area=area,Line=line>=0?line+1:~line,
                Guidance=guidance,Insert=insert,At=at});
        }

        var markup = source.ToCharArray();
        bool parserClean = true;
        if(path.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase))
        {
            var parser = new RazorTemplateEngine(new RazorEngineHost(new CSharpRazorCodeLanguage()));
            string parserInput = source;
            if (Path.GetFileName(path).Equals("_ViewImports.cshtml", StringComparison.OrdinalIgnoreCase))
            {
                // The classic parser understands @using. Preserve every markup offset when adapting
                // an ASP.NET Core namespace directive in the imports preamble.
                const string namespaceDirective = @"\A(?:(?:[ \t]*|[ \t]*@using[ \t]+[\w.]+[ \t]*)\r?\n)*[ \t]*@(?<keyword>namespace)(?=[ \t]+[\p{L}_][\w]*(?:\.[\p{L}_][\w]*)*[ \t]*(?:\r?\n|\z))";
                var keyword = Regex.Match(source, namespaceDirective).Groups["keyword"];
                if (keyword.Success)
                    parserInput = source.Remove(keyword.Index, keyword.Length).Insert(keyword.Index, "using    ");
            }
            var parsed = parser.ParseTemplate(new StringReader(parserInput));
            var errors = parsed.ParserErrors.ToList();
            parserClean = errors.Count == 0;
            if (!parserClean)
            {
                var first = errors[0];
                var detail = first.Message.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                Add("COVERAGE", first.Location.AbsoluteIndex,
                    $"BeautifyCode's classic Razor parser could only partially analyse this file ({errors.Count} parser diagnostics). First diagnostic: {detail} Automatic edits disabled.");
            }
            foreach (var span in parsed.Document.Flatten().Where(x=>x.Kind!=SpanKind.Markup))
            {
                int offset = span.Start.AbsoluteIndex;
                if(span.Kind==SpanKind.Code)
                {
                    foreach(Match m in Regex.Matches(span.Content, @"\bHtml\.Raw\s*\("))
                        Add("RAW-HTML",offset+m.Index,"Review the input to Html.Raw. Encode or sanitize untrusted content.");
                }
                for(int j=offset;j<offset+span.Length;j++)
                    if(markup[j]!='\n' && markup[j]!='\r') markup[j]=' ';
            }
        }
        if(new[]{".aspx",".master",".ascx"}.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase))
        {
            // Keep offsets for literal HTML. Server expressions and server-side scripts can generate markup at runtime.
            const string serverSyntax=@"<%--[\s\S]*?(?:--%>|\z)|<%[\s\S]*?(?:%>|\z)|<script\b(?=[^>]*\brunat\s*=\s*['""]?server\b)[^>]*>[\s\S]*?(?:</script\s*>|\z)";
            foreach(Match match in Regex.Matches(source,serverSyntax,RegexOptions.IgnoreCase))
                for(int i=match.Index;i<match.Index+match.Length;i++)
                    if(markup[i]!='\r' && markup[i]!='\n') markup[i]=' ';
        }
        var doc = new HtmlDocument();
        doc.LoadHtml(new string(markup));
        foreach(var node in doc.DocumentNode.Descendants().Where(n=>n.Name=="script" || n.Name=="link"))
        {
            string Attr(string name) => node.GetAttributeValue(name,"");
            if(node.Name=="link" && !Regex.IsMatch(Attr("rel"),@"(?:^|\s)stylesheet(?:$|\s)",RegexOptions.IgnoreCase)) continue;
            string address = Attr(node.Name=="link"?"href":"src").Trim();
            int start = node.StreamPosition;
            if(start<0) continue;
            string asset=address.Split('?', '#')[0];
            int firstVersionFinding=findings.Count;
            var jquery=Regex.Match(asset,@"(?:^|/)jquery(?:[-@/])(\d+\.\d+\.\d+)(?:/[^?#]*)?(?:\.slim)?(?:\.min)?\.js$",RegexOptions.IgnoreCase);
            if(node.Name=="script" && jquery.Success && Version.TryParse(jquery.Groups[1].Value,out var version) &&
                version>=new Version(1,2,0) && version<new Version(3,5,0))
                Add(version>=new Version(1,12,0)?"CVE-2020-11022":"JQUERY-WAS-112383",start,"The reference names a jQuery version in the reported range. Compare with the asset banner and deployed bytes.");
            var bootstrap=Regex.Match(asset,@"(?:^|/)bootstrap[-@/](\d+\.\d+\.\d+)(?:/[^?#]*)?(?:\.bundle)?(?:\.min)?\.(?:js|css)$",RegexOptions.IgnoreCase);
            if(bootstrap.Success && Version.TryParse(bootstrap.Groups[1].Value,out var bv) && bv.Major==4)
            {
                Add("BOOTSTRAP-EOL",start,"Bootstrap 4 is out of upstream support. Check vendor patch status and migrate templates and components.");
                if(node.Name=="script" && bv<=new Version(4,6,2)) Add("BOOTSTRAP-WAS-114899",start,"The reference names Bootstrap 4.x through 4.6.2. Compare with the asset banner and deployed bytes.");
            }
            for(int n=firstVersionFinding;n<findings.Count;n++) findings[n].AssetUrl=asset;
            if(Regex.IsMatch(address,@"^http://",RegexOptions.IgnoreCase))
                Add("HTTP-ASSET",start,"Confirm an HTTPS endpoint and update the resource URL.");
            var literal = LiteralTag.Match(source.Substring(start,Math.Min(8192,source.Length-start)));
            bool editable = parserClean && literal.Success && !literal.Value.Contains("&") &&
                !node.Attributes.GroupBy(a=>a.Name,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1);
            int at = start+literal.Length-1;
            if(editable && source[at-1]=='/') at--;
            bool cors = node.Attributes["crossorigin"]!=null;
            var integrity=Attr("integrity");
            // Preserve the slim/minified distribution and all other literal tag attributes.
            const string legacySlim="https://code.jquery.com/jquery-3.4.1.slim.min.js";
            const string oldDigest="sha256-pasqAKBDmFT4eHoN2ndd6lN370kFiGUFyTiUHWhU7k8=";
            if(editable && address==legacySlim && integrity==oldDigest && Attr("crossorigin")=="anonymous" &&
                findings.Count==firstVersionFinding+1 && findings[firstVersionFinding].Rule=="CVE-2020-11022" &&
                literal.Value.Split(new[]{legacySlim},StringSplitOptions.None).Length==2 &&
                literal.Value.Split(new[]{oldDigest},StringSplitOptions.None).Length==2 && !pins.ContainsKey(address))
            {
                var upgrade=findings[firstVersionFinding];
                upgrade.At=start;
                upgrade.RemoveLength=literal.Length;
                upgrade.Insert=literal.Value.Replace(legacySlim,"https://code.jquery.com/jquery-3.7.1.slim.min.js")
                    .Replace(oldDigest,"sha256-kmHvs0B+OpCW5GVHUNjv9rOmY0IvSIRcf7zGUDTDQM8=");
                upgrade.Guidance="Update the pinned jQuery slim CDN reference from 3.4.1 to 3.7.1 and replace its integrity hash. Test page behaviour before release.";
            }
            var tokens=Regex.Split(integrity.Trim(),@"\s+");
            bool simple=tokens.Length==1 && Scan.ValidDigest(tokens[0]);
            bool approvedPin=pins.TryGetValue(address,out var pin);
            bool mismatch=simple && approvedPin && integrity.Split('-')[0]==pin.Split('-')[0] && integrity.Trim()!=pin;
            if(!string.IsNullOrWhiteSpace(integrity) && (mismatch || !tokens.Any(Scan.ValidDigest)))
            {
                string replacement=null;
                int index=0;
                if(editable && approvedPin)
                {
                    var attribute=node.Attributes["integrity"];
                    index=attribute.ValueStartIndex;
                    if(index>=start && index+integrity.Length<=start+literal.Length &&
                       string.CompareOrdinal(source,index,integrity,0,integrity.Length)==0)
                        replacement=pin;
                }
                Add("INVALID-SRI",start,mismatch?"Digest differs from the trusted pin.":"No recognized standard SHA-256/384/512 digest. Review integrity metadata.",replacement,index);
                if(replacement!=null) findings[findings.Count-1].RemoveLength=integrity.Length;
            }
            if(!(address.StartsWith("//") || Regex.IsMatch(address,@"^https?://",RegexOptions.IgnoreCase))) continue;
            if(string.IsNullOrWhiteSpace(Attr("integrity")))
            {
                pins.TryGetValue(address,out string digest);
                string insert = editable && digest!=null && node.Attributes["integrity"]==null ?
                    " integrity=\""+digest+"\""+(cors?"":" crossorigin=\"anonymous\"") : null;
                Add("ASSET-SRI",start,"Verify asset origin and version. For a public CDN, pin the exact approved bytes.",insert,at);
            }
            else if(!cors)
                Add("SRI-CORS",start,"For a cross-origin public asset verify anonymous CORS support. A trusted URL and matching digest enable the edit.",
                    editable && pins.TryGetValue(address,out var approved) && (approved==Attr("integrity") || findings.Any(f=>f.Rule=="INVALID-SRI" && f.Fixable && f.At>=start && f.At<at)) ?
                    " crossorigin=\"anonymous\"" : null,at);
        }
        return findings;
    }
}
