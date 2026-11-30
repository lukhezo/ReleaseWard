using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;

namespace BeautifyCode;

internal sealed class LibraryChange
{
    public string File, Previous, Installed, Source, Reason, BeforeHash, AfterHash;
    [JsonIgnore] public string Backup;
    public DateTime Utc;
}

internal static class LibraryHistory
{
    internal static string Hash(byte[] bytes)
    {
        using var sha=SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
    }

    static string DirectoryFor(string root)=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BeautifyCode","LibraryHistory",Hash(Encoding.UTF8.GetBytes(Path.GetFullPath(root).TrimEnd('\\').ToUpperInvariant())));
    internal static string NewFolder(string root)=>Path.Combine(DirectoryFor(root),Guid.NewGuid().ToString("N"));
    internal static LibraryChange Entry(ClientAsset asset,byte[] before,byte[] after,string source,string reason)=>
        new LibraryChange{File=asset.File,Previous=ClientAsset.Identify(asset.File,before)?.Version?.ToString(),
            Installed=ClientAsset.Identify(asset.File,after)?.Version?.ToString(),BeforeHash=Hash(before),AfterHash=Hash(after),
            Source=source,Reason=reason,Utc=DateTime.UtcNow};

    internal static void Save(string folder,List<LibraryChange> records)
    {
        string path=Path.Combine(folder,"library-history.json");
        File.WriteAllText(path,JsonConvert.SerializeObject(records,Formatting.Indented));
        using(File.Create(path+".complete")){}
    }

    internal static List<LibraryChange> Load(string root)
    {
        var entries=new List<LibraryChange>();
        var home=DirectoryFor(root);
        if(Directory.Exists(home))
            foreach(var folder in Directory.GetDirectories(home))
            {
                string manifest=Path.Combine(folder,"library-history.json");
                if(!File.Exists(manifest+".complete"))continue;
                foreach(var record in JsonConvert.DeserializeObject<List<LibraryChange>>(File.ReadAllText(manifest)))
                {
                    record.Backup=Path.GetFullPath(Path.Combine(folder,record.File));
                    if(!record.Backup.StartsWith(folder+"\\",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid backup path.");
                    entries.Add(record);
                }
            }
        return entries.OrderByDescending(r=>r.Utc).ToList();
    }

    internal static string Report(string root,IEnumerable<ClientAsset> assets,IDictionary<string,string> checks)
    {
        string E(string value)=>WebUtility.HtmlEncode(value);
        var history=Load(root);
        var html=new StringBuilder("<!doctype html><meta charset=utf-8><title>BeautifyCode library security report</title><style>body{font:15px Segoe UI,sans-serif;margin:3em;color:#183130}section{border-top:1px solid #999;break-inside:avoid}p{overflow-wrap:anywhere}@media print{button{display:none}body{margin:0}}</style><button onclick='window.print()'>Print report / Save as PDF</button><h1>Library security report</h1>");
        html.Append($"<p>{E(root)} · Generated {DateTime.UtcNow:u}</p>");
        foreach(var asset in assets.OrderBy(a=>a.File))
        {
            var bytes=File.ReadAllBytes(Path.Combine(root,asset.File));
            var hash=Hash(bytes);
            var record=history.FirstOrDefault(r=>r.File==asset.File && r.AfterHash==hash);
            html.Append($"<section><h2>{E(asset.File)}</h2><p>{E(asset.Library)} · Installed banner {E(ClientAsset.Identify(asset.File,bytes)?.Version?.ToString()??"unknown")} · Distribution {E(asset.Variant)}</p>");
            if(checks.TryGetValue(asset.File,out var check))html.Append($"<p>Last release check: {E(check)}</p>");
            if(record==null)html.Append("<p>Installation source and selection rationale are unknown for these bytes.</p>");
            else html.Append($"<p>{record.Utc:u} · {E(record.Previous)} → {E(record.Installed)}<br>Decision: {E(record.Reason)}<br>Source: {E(record.Source)}</p>");
            html.Append($"<p>Installed SHA-256: {hash}</p></section>");
        }
        return html.ToString();
    }
}
