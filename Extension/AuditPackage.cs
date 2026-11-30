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
                System.Diagnostics.Process.Start(new ProcessStartInfo(scanner,"ui ."){WorkingDirectory=Path.GetDirectoryName(solution),UseShellExecute=false,CreateNoWindow=true});
            } catch(Exception e){VsShellUtilities.ShowMessageBox(this,e.Message,"BeautifyCode",OLEMSGICON.OLEMSGICON_WARNING,OLEMSGBUTTON.OLEMSGBUTTON_OK,OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);}
        },new CommandID(new Guid("1689a316-9857-4463-a92a-eb612e93512d"),0x0100)));
    }
}

