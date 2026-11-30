using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using Newtonsoft.Json.Linq;
using NuGet.Versioning;

namespace BeautifyCode;

internal sealed class Advisories
{
    internal JObject Packages {get;}
    internal DateTimeOffset Updated {get;}
    internal int Checked;
    Advisories(JObject snapshot)
    {
        Updated=snapshot["updated"]?.ToObject<DateTimeOffset>()??default;
        Packages=snapshot["packages"] as JObject;
        if(Updated==default || Updated>DateTimeOffset.UtcNow.AddDays(1) || Packages==null || !Packages.HasValues)
            throw new InvalidDataException("Incomplete advisory snapshot.");
    }
    internal static Advisories Load(string file)=>new(JObject.Parse(File.ReadAllText(file)));
    internal static async Task<JObject> Refresh()
    {
        async Task<string> Read(Uri url)=>System.Text.Encoding.UTF8.GetString(await ClientAsset.Fetch(url,64*1024*1024));
        var index=JArray.Parse(await Read(new Uri("https://api.nuget.org/v3/vulnerabilities/index.json")));
        if(index.Count==0)throw new InvalidDataException("Empty NuGet advisory index.");
        var packages=new JObject();
        DateTimeOffset updated=default;
        foreach(var page in index)
        {
            var uri=new Uri((string)page["@id"]);
            if(uri.Scheme!="https" || uri.Host!="api.nuget.org" || !uri.IsDefaultPort)
                throw new InvalidDataException("Unexpected advisory page origin.");
            var pageDate=page["@updated"].ToObject<DateTimeOffset>();
            if(pageDate>updated)updated=pageDate;
            foreach(var entry in JObject.Parse(await Read(uri)).Properties())
            {
                string key=entry.Name.ToLowerInvariant();
                if(packages[key]==null)packages[key]=new JArray();
                foreach(var record in (JArray)entry.Value)((JArray)packages[key]).Add(record);
            }
        }
        var snapshot=new JObject{["updated"]=updated,["packages"]=packages};
        _=new Advisories(snapshot);
        return snapshot;
    }
    internal List<Finding> Inspect(string file,string source)
    {
        var items=new HashSet<(string,string)>();
        if(Path.GetFileName(file).Equals("packages.config",StringComparison.OrdinalIgnoreCase))
        {
            foreach(var p in XDocument.Parse(source).Root.Elements("package"))
                items.Add(((string)p.Attribute("id"),(string)p.Attribute("version")));
        }
        else
        {
            var dependencies=JObject.Parse(source)["dependencies"] as JObject??throw new InvalidDataException("Missing lockfile dependencies.");
            foreach(var framework in dependencies.Properties())
                foreach(var p in ((JObject)framework.Value).Properties())
                    if(!string.Equals((string)p.Value["type"],"Project",StringComparison.OrdinalIgnoreCase))
                        items.Add((p.Name,(string)p.Value["resolved"]));
        }
        var results=new List<Finding>();
        foreach(var (id,value) in items)
        {
            if(string.IsNullOrWhiteSpace(id) || !NuGetVersion.TryParse(value,out var version))
                throw new InvalidDataException("Unresolved NuGet identity in "+file);
            Checked++;
            if(!(Packages[id.ToLowerInvariant()] is JArray records))continue;
            foreach(var group in records.Where(a=>VersionRange.Parse((string)a["versions"]).Satisfies(version)).GroupBy(a=>(string)a["url"]))
            {
                int severity=group.Max(a=>(int)a["severity"]);
                if(severity<0 || severity>3)throw new InvalidDataException("Unknown NuGet advisory severity.");
                results.Add(new Finding{Rule="NUGET-ADVISORY",File=file,Severity=new[]{"Low","Moderate","High","Critical"}[severity],
                    Guidance=$"{id} {value} matches {group.Key}. Upgrade the dependency or its parent, restore and reassess."});
            }
        }
        return results;
    }
}

