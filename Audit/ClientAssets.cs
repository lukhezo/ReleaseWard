using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace BeautifyCode;

internal sealed class ClientAsset
{
    static readonly Regex Name = new(@"^(jquery|bootstrap)(?:-(\d+\.\d+\.\d+))?((?:\.slim|\.bundle|\.rtl)?(?:\.min)?\.(?:js|css))$",RegexOptions.IgnoreCase);
    internal static bool Candidate(string name)=>Name.IsMatch(name);
    public string File { get; private set; }
    public string Library { get; private set; }
    public Version Version { get; private set; }
    public string Variant { get; private set; }
    public string FilenameVersion { get; private set; }

    internal static ClientAsset Identify(string path,byte[] bytes)
    {
        var match=Name.Match(Path.GetFileName(path));
        if(!match.Success) return null;
        string library=match.Groups[1].Value.ToLowerInvariant();
        string head=Encoding.UTF8.GetString(bytes,0,Math.Min(4096,bytes.Length)).TrimStart('\uFEFF');
        if (path.EndsWith(".css", StringComparison.OrdinalIgnoreCase))
            head = Regex.Replace(head, @"^\s*@charset\s+""UTF-8""\s*;", "", RegexOptions.IgnoreCase);
        string variant=match.Groups[3].Value.ToLowerInvariant();
        string slimSuffix=library=="jquery" && (variant==".slim.js" || variant==".slim.min.js") ? @"(?:\+slim)?" : "";
        var banner=Regex.Match(head,@"^\s*/\*[\s*!]*(?:@preserve\s+)?"+library+
            @"(?: JavaScript Library)?\s+v?(\d+\.\d+\.\d+)"+slimSuffix+@"(?=[\s|(*]|$)",RegexOptions.IgnoreCase);
        return new ClientAsset{File=path,Library=library,Variant=variant,
            FilenameVersion=match.Groups[2].Value,Version=banner.Success?System.Version.Parse(banner.Groups[1].Value):null};
    }
    internal byte[] ApprovedRelease(string path,out Version version)
    {
        var bytes=System.IO.File.ReadAllBytes(path);
        var candidate=Identify(path,bytes);
        if(candidate?.Version==null || candidate.Library!=Library || candidate.Variant!=Variant)
            throw new InvalidDataException("Select an approved distribution with the same library name, variant and file type.");
        version=candidate.Version;
        if(Version==null || version<=Version) throw new InvalidDataException("A recognized current version and a newer stable release are required.");
        return bytes;
    }
    internal Uri DownloadUri(Version version)
    {
        string file=Library+Variant;
        return Library=="jquery"?new Uri($"https://code.jquery.com/jquery-{version}{Variant}"):
            new Uri($"https://cdn.jsdelivr.net/npm/bootstrap@{version}/dist/{(Variant.EndsWith(".css")?"css":"js")}/{file}");
    }

    internal static async Task<byte[]> Fetch(Uri uri,int limit)
    {
        using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(30)};
        using var response=await client.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        using var stream=await response.Content.ReadAsStreamAsync();
        using var buffer=new MemoryStream();
        var chunk=new byte[8192];
        int read;
        while((read=await stream.ReadAsync(chunk,0,chunk.Length))>0)
        {
            if(buffer.Length+read>limit) throw new InvalidDataException("Unexpected download size.");
            buffer.Write(chunk,0,read);
        }
        return buffer.ToArray();
    }
    internal async Task<Version> Latest()
    {
        var bytes=await Fetch(new Uri("https://registry.npmjs.org/-/package/"+Library+"/dist-tags"),65536);
        string tag=(string)JObject.Parse(Encoding.UTF8.GetString(bytes))["latest"];
        if(tag==null || !Regex.IsMatch(tag,@"^\d+\.\d+\.\d+$") || !System.Version.TryParse(tag,out var version))
            throw new InvalidDataException("No stable release version returned.");
        return version;
    }

    internal string Install(string root,byte[] original,byte[] replacement,Version expected)
    {
        var candidate=Identify(File,replacement);
        if(Version==null || candidate?.Version!=expected || expected<=Version)
            throw new InvalidDataException("The release banner must identify a newer version of the selected library.");
        var folder=Path.Combine(Path.GetTempPath(),"BeautifyCode","Backups",Guid.NewGuid().ToString("N"));
        return Replace(root,original,replacement,folder);
    }

    internal string Replace(string root,byte[] original,byte[] replacement,string folder)
    {
        var path=Path.GetFullPath(Path.Combine(root,File));
        if(!path.StartsWith(Path.GetFullPath(root).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))
            throw new IOException("Asset is outside the scan root.");
        for(FileSystemInfo info=new FileInfo(path);info!=null;info=Directory.GetParent(info.FullName))
            if((info.Attributes&FileAttributes.ReparsePoint)!=0) throw new IOException("Linked asset paths are excluded.");
        using var held=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
        using var snapshot=new MemoryStream();
        held.CopyTo(snapshot);
        if(!original.SequenceEqual(snapshot.ToArray())) throw new IOException("The selected asset changed. Rescan before updating.");
        var backup=Path.Combine(folder,File);
        Directory.CreateDirectory(Path.GetDirectoryName(backup));
        string temp=Path.Combine(Path.GetDirectoryName(path),Path.GetRandomFileName());
        try {
            System.IO.File.WriteAllBytes(temp,replacement);
            using(var saved=new FileStream(backup,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                saved.Write(original,0,original.Length);
                saved.Flush(true);
            }
            System.IO.File.Replace(temp,path,null);
        } finally {if(System.IO.File.Exists(temp)) System.IO.File.Delete(temp);}
        return backup;
    }
}


