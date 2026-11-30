using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Newtonsoft.Json.Linq;

namespace BeautifyCode;

internal static class ProjectInventory
{
    internal static bool Manifest(string name)=>new[]{"packages.config","package.json","libman.json","directory.packages.props"}.Contains(name,StringComparer.OrdinalIgnoreCase) ||
        name.EndsWith(".csproj",StringComparison.OrdinalIgnoreCase) || name.EndsWith(".vbproj",StringComparison.OrdinalIgnoreCase);

    internal static List<Finding> Inspect(string path,string source)
    {
        var findings=new List<Finding>();
        void Declare(string name,string version,string manager)
        {
            if(!new[]{"jquery","bootstrap"}.Contains(name,StringComparer.OrdinalIgnoreCase)) return;
            findings.Add(new Finding{File=path,Rule="LIBRARY-DECLARATION",Guidance=$"{manager} declares {name} {version}. Update through {manager}, restore, then check the files actually served."});
        }
        switch(Path.GetFileName(path).ToLowerInvariant())
        {
            case "package.json":
                var npm=JObject.Parse(source);
                foreach(var group in new[]{"dependencies","devDependencies","peerDependencies","optionalDependencies"})
                    if(npm[group] is JObject entries)
                        foreach(var entry in entries.Properties()) Declare(entry.Name,entry.Value.ToString(),"npm");
                break;
            case "libman.json":
                foreach(var entry in JObject.Parse(source)["libraries"] as JArray??new JArray())
                {
                    var parts=((string)entry["library"]??"").Split('@');
                    if(parts.Length==2) Declare(parts[0],parts[1],"LibMan");
                }
                break;
            default:
                var doc=XDocument.Parse(source);
                foreach(var node in doc.Descendants())
                {
                    string value=node.Value.Trim();
                    switch(node.Name.LocalName)
                    {
                        case "TargetFrameworkVersion": case "TargetFramework": case "TargetFrameworks":
                            if(value.Split(';').Any(t=>new[]{"v4.6","net46"}.Contains(t.Trim(),StringComparer.OrdinalIgnoreCase)))
                                findings.Add(new Finding{File=path,Rule="FRAMEWORK-46",Guidance="Project targets retired .NET Framework 4.6. Verify installed production runtime and plan retargeting."});
                            break;
                        case "package": Declare((string)node.Attribute("id"),(string)node.Attribute("version"),"NuGet");break;
                        case "PackageReference": case "PackageVersion":
                            Declare((string)(node.Attribute("Include")??node.Attribute("Update")),(string)node.Attribute("Version")??node.Elements().FirstOrDefault(e=>e.Name.LocalName=="Version")?.Value??"(centrally managed)","NuGet");break;
                    }
                }
                break;
        }
        return findings;
    }
}
