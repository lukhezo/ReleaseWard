using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace BeautifyCode;

internal sealed class Scan
{
    internal readonly List<Finding> Findings = new();
    internal readonly List<string> Errors = new();
    internal readonly List<ClientAsset> Assets = new();
    internal readonly List<LegacyPackage> LegacyPackages = new();
    internal int FindingCount => Findings.Count(f=>f.Rule!="LIBRARY-DECLARATION");
    internal readonly List<BaselineResult> Controls = new();
    internal int Files;
    internal readonly string BackupFolder = Path.Combine(Path.GetTempPath(),"BeautifyCode","Backups",Guid.NewGuid().ToString("N"));
    readonly Dictionary<string,byte[]> snapshots = new();
    readonly string root;
    static readonly UTF8Encoding Utf8 = new(false,true);
    static readonly Encoding Utf8Bom = new UTF8Encoding(true,true);
    static readonly Encoding Western = Encoding.GetEncoding(1252,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback);
    static readonly HashSet<string> Markup = new(StringComparer.OrdinalIgnoreCase){".cshtml",".html",".htm",".aspx",".ascx",".master"};
    static readonly HashSet<string> Ignored = new(StringComparer.OrdinalIgnoreCase)
        {".git",".vs","bin","obj","packages","node_modules"};
    Scan(string root) { this.root=root; }

    internal static Scan Run(string directory,string pinFile,Advisories feed=null,bool auditBaseline=false)
    {
        var scan = new Scan(Path.GetFullPath(directory));
        var pins = new Dictionary<string,string>(StringComparer.Ordinal);
        if(pinFile!=null)
        {
            int line=0;
            foreach(var row in File.ReadLines(pinFile))
            {
                line++;
                if(string.IsNullOrWhiteSpace(row) || row.StartsWith("#")) continue;
                var fields=row.Split('\t');
                if(fields.Length!=2 || !Uri.TryCreate(fields[0],UriKind.Absolute,out var uri) ||
                    uri.Scheme!="https" || !ValidDigest(fields[1]))
                    throw new FormatException($"Invalid URL or SRI digest at pin file line {line}.");
                pins.Add(fields[0],fields[1]);
            }
        }
        var dirs = new Stack<string>();
        dirs.Push(scan.root);
        while(dirs.Count>0)
        {
            var dir=dirs.Pop();
            try {
                foreach(var entry in new DirectoryInfo(dir).EnumerateFileSystemInfos())
                {
                    if((entry.Attributes & FileAttributes.ReparsePoint)!=0) continue;
                    if(entry is DirectoryInfo) { if(!Ignored.Contains(entry.Name)) dirs.Push(entry.FullName); continue; }
                    bool config=entry.Name.Equals("web.config",StringComparison.OrdinalIgnoreCase) && Directory.EnumerateFiles(dir,"*.*proj").Any(f=>f.EndsWith(".csproj",StringComparison.OrdinalIgnoreCase)||f.EndsWith(".vbproj",StringComparison.OrdinalIgnoreCase));
                    bool manifest=ProjectInventory.Manifest(entry.Name);
                    bool asset=ClientAsset.Candidate(entry.Name);
                    bool locked=feed!=null && entry.Name.Equals("packages.lock.json",StringComparison.OrdinalIgnoreCase);
                    if(!locked && !config && !manifest && !asset && !Markup.Contains(entry.Extension)) continue;
                    try {
                        var bytes=File.ReadAllBytes(entry.FullName);

                        var relative=entry.FullName.Substring(scan.root.TrimEnd('\\','/').Length+1);
                        if(asset)
                        {
                            var item=ClientAsset.Identify(relative,bytes);
                            scan.Assets.Add(item);
                            string rule=null;
                            if(item.Library=="jquery" && item.Version>=new Version(1,2,0) && item.Version<new Version(3,5,0)) rule="JQUERY-LOCAL";
                            if(item.Library=="bootstrap" && item.Version?.Major==4) rule="BOOTSTRAP-LOCAL-EOL";
                            if(rule!=null)scan.Findings.Add(new Finding{File=relative,Rule=rule,Line=1,Guidance=$"Shipped {item.Library} banner identifies {item.Version}. Review usage and open the library updater."});
                            scan.Files++;
                            continue;
                        }
                        var source=Decode(bytes,relative,out _);
                        if(feed!=null && (entry.Extension.Equals(".csproj",StringComparison.OrdinalIgnoreCase) || entry.Extension.Equals(".vbproj",StringComparison.OrdinalIgnoreCase)) &&
                            !File.Exists(Path.Combine(dir,"packages.lock.json")) && !File.Exists(Path.Combine(dir,"packages.config")))
                            scan.Errors.Add(relative+" - no adjacent resolved dependency inventory. NuGet coverage unknown for this project.");
                        if(config && auditBaseline)
                        {
                            var controls=Baseline.Check(relative,source).ToList();
                            scan.Controls.AddRange(controls);
                            foreach(var c in controls.Where(c=>c.Status=="Fail"))
                                scan.Findings.Add(new Finding{File=relative,Rule="RW-BASELINE",Severity="Moderate",Guidance=c.Name+". "+c.Guidance});
                        }
                        if(feed!=null && (locked || entry.Name.Equals("packages.config",StringComparison.OrdinalIgnoreCase)))
                            scan.Findings.AddRange(feed.Inspect(relative,source));
                        if(entry.Name.Equals("packages.config",StringComparison.OrdinalIgnoreCase))scan.LegacyPackages.AddRange(LegacyPackage.Read(scan.root,relative,source));
                        var results=locked?new List<Finding>():manifest?ProjectInventory.Inspect(relative,source):config?IisConfiguration.Inspect(source,relative):Rules.Inspect(source,relative,pins);
                        scan.Findings.AddRange(results);
                        if(results.Any(x=>x.Fixable)) scan.snapshots[relative]=Hash(bytes);
                        scan.Files++;
                    } catch(Exception e){scan.Errors.Add(entry.FullName+" — "+e.Message);}
                }
            } catch(Exception e){scan.Errors.Add(dir+" — "+e.Message);}
        }
        scan.ResolveVersionedReferences();
        return scan;
    }

    void ResolveVersionedReferences()
    {
        // Only an application-relative URL has a stable meaning inside a shared server-side view.
        var assets=Assets.ToDictionary(a=>Path.GetFullPath(Path.Combine(root,a.File)),StringComparer.OrdinalIgnoreCase);
        foreach(var finding in Findings.Where(f=>f.AssetUrl?.StartsWith("~/",StringComparison.Ordinal)==true))
        {
            var segments=finding.AssetUrl.Substring(2).Split('/');
            if(segments.Any(s=>s.Length==0 || s=="." || s==".." || s.IndexOfAny(Path.GetInvalidFileNameChars())>=0))continue;
            var directory=new DirectoryInfo(Path.GetDirectoryName(Path.Combine(root,finding.File)));
            while(directory!=null && !Directory.EnumerateFiles(directory.FullName,"*.csproj").Any() &&
                  !Directory.EnumerateFiles(directory.FullName,"*.vbproj").Any())
                directory=directory.FullName.Equals(root.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)?null:directory.Parent;
            if(directory==null)continue;
            string rel=Path.Combine(segments);
            var matches=new[]{Path.Combine(directory.FullName,rel),Path.Combine(directory.FullName,"wwwroot",rel)}
                .Where(assets.ContainsKey).Select(path=>assets[path]).ToList();
            if(matches.Count!=1 || matches[0].Version==null)continue;
            var asset=matches[0];
            bool old=asset.Library=="jquery"?asset.Version<new Version(3,5,0):asset.Version.Major==4;
            if(!old)
            {
                finding.Rule="LEGACY-ASSET-NAME";
                finding.Guidance=$"The URL contains an older version. Local {asset.File} has release banner {asset.Version}. Verify the deployed asset and cache invalidation.";
            }
        }
    }

    internal static bool ValidDigest(string value)
    {
        var m=Regex.Match(value,@"\Asha(256|384|512)-([A-Za-z0-9+/]+={0,2})\z");
        if(!m.Success) return false;
        try{return Convert.FromBase64String(m.Groups[2].Value).Length*8==int.Parse(m.Groups[1].Value);}
        catch(FormatException){return false;}
    }
    static byte[] Hash(byte[] data){using var sha=SHA256.Create();return sha.ComputeHash(data);}
    static string Decode(byte[] data,string path,out Encoding encoding)
    {
        if(Array.IndexOf(data,(byte)0)>=0)
            throw new InvalidDataException("This file contains null bytes. Check its encoding before scanning.");
        bool bom=data.Length>=3 && data[0]==239 && data[1]==187 && data[2]==191;
        encoding=bom?Utf8Bom:Utf8;
        int offset=bom?3:0;
        try { return encoding.GetString(data,offset,data.Length-offset); }
        catch(DecoderFallbackException) when(!bom && Markup.Contains(Path.GetExtension(path)))
        {
            // Older Windows templates often contain single-byte punctuation such as 0x96 (en dash).
            encoding=Western;
            string source=encoding.GetString(data);
            if(!encoding.GetBytes(source).SequenceEqual(data))
                throw new InvalidDataException("The template cannot be read losslessly as Windows-1252.");
            return source;
        }
    }
    internal readonly List<Finding> Applied = new();
    internal int Apply(ISet<Finding> selected=null)
    {
        int count=0;
        foreach(var file in snapshots)
        {
            var edits=Findings.Where(x=>x.File==file.Key && x.Fixable && (selected==null || selected.Contains(x))).OrderByDescending(x=>x.At).ToList();
            if(edits.Count==0)continue;
            var path=Path.Combine(root,file.Key);
            var temp=Path.Combine(Path.GetDirectoryName(path),Path.GetRandomFileName());
            try {
                for(var info=new FileInfo(path) as FileSystemInfo; info!=null; info=Directory.GetParent(info.FullName))
                    if((info.Attributes & FileAttributes.ReparsePoint)!=0) throw new IOException("Path now crosses a reparse point.");
                using var held=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
                using var content=new MemoryStream();
                held.CopyTo(content);
                var bytes=content.ToArray();
                if(!Hash(bytes).SequenceEqual(file.Value)) throw new IOException("File changed after scan. Rescan before editing.");
                string updated=Decode(bytes,file.Key,out var encoding);

                foreach(var edit in edits) updated=updated.Remove(edit.At,edit.RemoveLength).Insert(edit.At,edit.Insert);
                File.WriteAllText(temp,updated,encoding);
                var backup=Path.Combine(BackupFolder,file.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                File.Replace(temp,path,backup);
                Applied.AddRange(edits);
                count+=edits.Count;
            } catch(Exception e){Errors.Add(file.Key+" — "+e.Message);}
            finally { if(File.Exists(temp)) File.Delete(temp); }
        }
        return count;
    }
}
