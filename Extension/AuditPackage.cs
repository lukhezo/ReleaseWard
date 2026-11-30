using System;
using System.ComponentModel.Design;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using EnvDTE;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace BeautifyCode.Extension;

[PackageRegistration(UseManagedResourcesOnly=true,AllowsBackgroundLoading=true)]
[ProvideMenuResource("Menus.ctmenu",1)]
[Guid("93c99537-d2f2-498f-b2cc-d8544cd09301")]
public sealed class AuditPackage : AsyncPackage
{
    protected override async Task InitializeAsync(CancellationToken token,IProgress<ServiceProgressData> progress)
    {
        var commands=await GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
        await JoinableTaskFactory.SwitchToMainThreadAsync(token);
        var dte=await GetServiceAsync(typeof(DTE)) as DTE;
        await JoinableTaskFactory.SwitchToMainThreadAsync(token);
        commands?.AddCommand(new MenuCommand((_,__)=>{
            ThreadHelper.ThrowIfNotOnUIThread();
            try {
                string solution=dte?.Solution?.FullName;
                if(string.IsNullOrEmpty(solution)) throw new InvalidOperationException("Open a saved solution to scan its directory.");
                var scanner=Path.Combine(Path.GetDirectoryName(typeof(AuditPackage).Assembly.Location),"Scanner","BeautifyCode.exe");
                var start=new ProcessStartInfo(scanner,"ui ."){WorkingDirectory=Path.GetDirectoryName(solution),UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
                start.EnvironmentVariables["BEAUTIFYCODE_VS_NAVIGATION"]="1";
                var process=System.Diagnostics.Process.Start(start);
                JoinableTaskFactory.RunAsync(()=>ReadNavigation(process,dte,start.WorkingDirectory));
            } catch(Exception e){VsShellUtilities.ShowMessageBox(this,e.Message,"BeautifyCode",OLEMSGICON.OLEMSGICON_WARNING,OLEMSGBUTTON.OLEMSGBUTTON_OK,OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);}
        },new CommandID(new Guid("1689a316-9857-4463-a92a-eb612e93512d"),0x0100)));
    }
    async Task ReadNavigation(System.Diagnostics.Process process,DTE dte,string root)
    {
        using(process)
        {
            string message;
            while((message=await process.StandardOutput.ReadLineAsync().ConfigureAwait(false))!=null)
            {
                var parts=message.Split('\t');
                if(parts.Length!=3 || parts[0]!="OPEN" || !int.TryParse(parts[1],out int line))continue;
                await JoinableTaskFactory.SwitchToMainThreadAsync();
                try
                {
                    string path=Path.GetFullPath(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(parts[2])));
                    if(!path.StartsWith(Path.GetFullPath(root).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
                        throw new IOException("The source file is no longer available.");
                    var window=dte.ItemOperations.OpenFile(path,EnvDTE.Constants.vsViewKindTextView);
                    window.Activate();
                    if(window.Document.Selection is TextSelection selection)
                        selection.GotoLine(Math.Max(1,Math.Min(line,selection.BottomPoint.Parent.EndPoint.Line)),false);
                    dte.MainWindow.Activate();
                }
                catch(Exception e){VsShellUtilities.ShowMessageBox(this,e.Message,"Open source file",OLEMSGICON.OLEMSGICON_WARNING,OLEMSGBUTTON.OLEMSGBUTTON_OK,OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);}
            }
        }
    }
}