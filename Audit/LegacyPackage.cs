using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using NuGet.Versioning;

namespace BeautifyCode;

internal sealed class LegacyPackage
{
    public string Project {get;private set;}
    public string Package {get;private set;}
    public string Installed {get;private set;}
    public string Manifest {get;private set;}

    internal static IEnumerable<LegacyPackage> Read(string root,string relative,string source)
    {
        var folder=Path.GetDirectoryName(Path.Combine(root,relative));
        var projects=Directory.GetFiles(folder,"*.*proj").Where(p=>new[]{".csproj",".vbproj"}.Contains(Path.GetExtension(p),StringComparer.OrdinalIgnoreCase)).ToList();
        if(projects.Count!=1)yield break;
        foreach(var entry in XDocument.Parse(source).Root.Elements("package"))
        {
            string id=(string)entry.Attribute("id");
            if(!string.Equals(id,"jquery",StringComparison.OrdinalIgnoreCase) && !string.Equals(id,"bootstrap",StringComparison.OrdinalIgnoreCase))continue;
            yield return new LegacyPackage{Project=Path.Combine(Path.GetDirectoryName(relative),Path.GetFileName(projects[0])),Package=id,Installed=(string)entry.Attribute("version"),Manifest=relative};
        }
    }

    internal string Target(string input)
    {
        if(!NuGetVersion.TryParseStrict(input.Trim(),out var next) || next.IsPrerelease || !NuGetVersion.TryParse(Installed,out var current) || next<=current)
            throw new ArgumentException("Enter a stable version newer than "+Installed+".");
        return next.ToNormalizedString();
    }
    internal string ConsoleCommand(string version)
    {
        string project=Path.GetFileNameWithoutExtension(Project).Replace("'","''");
        return $"Update-Package -Id '{Package}' -Version '{Target(version)}' -ProjectName '{project}'";
    }
    internal async Task Update(string root,string exe,string version)
    {
        string target=Target(version);
        string projectPath=Path.Combine(root,Project);
        string manifestPath=Path.Combine(root,Manifest);
        string Actual()=>Read(root,Manifest,File.ReadAllText(manifestPath)).Single(p=>p.Package==Package).Installed;
        if(Actual()!=Installed)throw new IOException("Package declaration changed. Reopen the updater.");
        var info=new ProcessStartInfo(exe,$"update \"{manifestPath}\" -Id {Package} -Version {target} -NonInteractive")
        {WorkingDirectory=Path.GetDirectoryName(projectPath),UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        using var process=Process.Start(info);
        var stdout=process.StandardOutput.ReadToEndAsync();
        var stderr=process.StandardError.ReadToEndAsync();
        await Task.WhenAll(stdout,stderr,Task.Run(()=>process.WaitForExit()));
        if(process.ExitCode!=0 || !NuGetVersion.TryParse(Actual(),out var actual) || actual!=NuGetVersion.Parse(target))
            throw new IOException("NuGet did not verify the requested version. Review the project diff.\n"+stderr.Result+"\n"+stdout.Result);
    }
}
