using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BeautifyCode;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        try {
            if(args.Length==0)
            {
                Application.EnableVisualStyles();
                using var picker=new FolderBrowserDialog{Description="Choose the project or solution folder to review in BeautifyCode"};
                if(picker.ShowDialog()!=DialogResult.OK)return 0;
                args=new[]{"ui",picker.SelectedPath};
            }
            if(args.Length==4 && args[0]=="handoff-local")
            {
                var evidence=Evidence.LocalResponse(args[3]).GetAwaiter().GetResult();
                return AssessmentReport.Write(args[1],args[2],null,Console.WriteLine,evidence);
            }
            if(args.Length>0 && args[0]=="handoff")
            {
                if(args.Length!=3 && args.Length!=5)throw new ArgumentException("Usage: handoff PROJECT OUTPUT [HAR-OR-TLS-REPORT HOST]");
                var evidence=args.Length==5?Evidence.Load(args[3],args[4]):null;
                return AssessmentReport.Write(args[1],args[2],null,Console.WriteLine,evidence);
            }
            if(args.Length>0 && args[0]=="reconcile")
            {
                if(args.Length!=6 && args.Length!=7)throw new ArgumentException("Usage: reconcile PROJECT HOST FINDINGS.csv BASELINE.har|- REPORT-DIRECTORY [RETEST.har]");
                Console.WriteLine(Reconciliation.Run(args[1],args[2],args[3],args[4],args[5],args.Length==7?args[6]:null));
                return 0;
            }
            if(args.Length==1 && args[0]=="score"){Console.WriteLine(AssessmentReport.Score);return 0;}
            if(args.Length>=1 && (args[0]=="assess" || args[0]=="assess-online"))
            {
                if(args.Length<3 || args.Length>(args[0]=="assess-online"?3:4))
                    throw new ArgumentException("Usage: assess ROOT REPORT-DIRECTORY [SNAPSHOT.json] or assess-online ROOT REPORT-DIRECTORY");
                if(args[0]=="assess")return AssessmentReport.Write(args[1],args[2],args.Length==4?args[3]:null,Console.WriteLine);
                var feed=Advisories.Refresh().GetAwaiter().GetResult();
                var temp=Path.GetTempFileName();
                try {File.WriteAllText(temp,feed.ToString());return AssessmentReport.Write(args[1],args[2],temp,Console.WriteLine);}
                finally{File.Delete(temp);}
            }
            if(args.Length==2 && args[0]=="refresh-feed")
            {
                var feed=Advisories.Refresh().GetAwaiter().GetResult();
                var path=Path.GetFullPath(args[1]);
                var temp=Path.Combine(Path.GetDirectoryName(path),Path.GetRandomFileName());
                try{File.WriteAllText(temp,feed.ToString());if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}
                finally{if(File.Exists(temp))File.Delete(temp);}
                return 0;
            }
            if(args.Length>=1 && args[0]=="update-library")
            {
                if((args.Length!=4 && args.Length!=5) || (args.Length==5 && args[4]!="--apply"))
                    throw new ArgumentException("Usage: update-library ROOT RELATIVE-ASSET APPROVED-RELEASE [--apply]");
                var scan=Scan.Run(args[1],null);
                string relative=args[2].Replace('/','\\');
                var asset=scan.Assets.SingleOrDefault(a=>a.File.Equals(relative,StringComparison.OrdinalIgnoreCase));
                if(asset==null) throw new InvalidDataException("Asset was not found in the scanned project.");
                var original=File.ReadAllBytes(Path.Combine(args[1],asset.File));
                var replacement=asset.ApprovedRelease(args[3],out var version);
                Console.WriteLine($"{asset.File}: {asset.Library} {asset.Version} -> {version}. Existing URL retained. Review companion files, integrity hashes and package declarations.");
                if(args.Length==5) Console.WriteLine("Backup: "+asset.Install(args[1],original,replacement,version));
                return 0;
            }
            if(args.Length==3 && args[0]=="evidence")
            {
                var report=Evidence.Load(args[1],args[2]);
                foreach(var f in report.Findings) Console.WriteLine($"{f.Rule} {f.File} — {f.Guidance}");
                Console.WriteLine(report.Summary);
                return report.Findings.Any(f=>f.Rule=="COVERAGE")?2:report.Findings.Count>0?1:0;
            }
            if(args.Length<2 || !new[]{"scan","fix","ui"}.Contains(args[0]) || args.Length>3)
            {
                Console.Error.WriteLine("Usage: BeautifyCode scan|fix|ui DIRECTORY [TRUSTED-PINS.tsv] or evidence REPORT HOSTNAME");
                return 2;
            }
            var root=Path.GetFullPath(args[1]);
            if(!Directory.Exists(root)) throw new DirectoryNotFoundException(root);
            var pins=args.Length==3?args[2]:null;
            if(args[0]=="ui")
            {
                Application.EnableVisualStyles();
                Application.Run(new Review(root,pins));
                return 0;
            }
            var result=Scan.Run(root,pins);
            if(args[0]=="fix")
            {
                Console.WriteLine($"Applied {result.Apply()} approved edit(s).");
                if(Directory.Exists(result.BackupFolder)) Console.WriteLine("Backups: "+result.BackupFolder);
                var previous=result.Errors.ToArray();
                result=Scan.Run(root,pins);
                result.Errors.AddRange(previous.Except(result.Errors).ToArray());
            }
            foreach(var asset in result.Assets)
                Console.WriteLine($"{asset.File}: {asset.Library} {asset.Version?.ToString()??"unknown"} (release banner)");
            foreach(var f in result.Findings)
                Console.WriteLine($"{f.File}({f.Line}): {f.Rule} [area={f.Area}] {f.Guidance} {(f.Fixable?"[fix available]":"[review]")}");
            foreach(var error in result.Errors) Console.Error.WriteLine(error);
            Console.WriteLine($"{result.Files} files scanned, {result.Assets.Count} client library files, {result.FindingCount} findings, {result.Errors.Count} errors.");
            return result.Errors.Count>0 || result.Findings.Any(x=>x.Rule=="COVERAGE")?2:result.FindingCount>0?1:0;
        } catch(Exception e){Console.Error.WriteLine(e.Message);return 2;}
    }
}
