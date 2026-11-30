using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BeautifyCode;

internal sealed class LibraryWindow : Form
{
    readonly string root;
    readonly DataGridView grid=new(){Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,MultiSelect=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells};
    readonly FlowLayoutPanel actions=new(){Dock=DockStyle.Top,AutoSize=true};
    readonly Label status=new(){Dock=DockStyle.Bottom,AutoSize=true};
    Scan inventory;
    public LibraryWindow(string root,Scan scan)
    {
        this.root=root;
        Text="jQuery and Bootstrap updates"; Width=1050;Height=480;
        var online=new Button{Text="Update all to latest...",AutoSize=true};
        var offline=new Button{Text="Install local release for selected file...",AutoSize=true};
        online.Click+=async (_,__)=>await UpdateAll();
        offline.Click+=async (_,__)=>await UpdateLocalAsset();
        var packages=new Button{Text="Update packages.config entries...",AutoSize=true,Visible=scan.LegacyPackages.Count>0};
        packages.Click+=async (_,__)=>await UpdateNuGet();
        actions.Controls.AddRange(new Control[]{online,offline,packages});
        Controls.AddRange(new Control[]{grid,actions,status});
        ReviewStyle.Apply(this,"jQuery and Bootstrap updates",online);
        ShowAssets(scan);
    }
    void ShowAssets(Scan scan)
    {
        inventory=scan;
        grid.DataSource=scan.Assets.OrderBy(x=>x.File).ToList();
        status.Text=$"{scan.Assets.Count} local assets. Update all checks every listed file. {scan.LegacyPackages.Count} classic NuGet library declarations.";
    }
    async Task UpdateNuGet()
    {
        if(inventory.LegacyPackages.Count==0){MessageBox.Show(this,"No jQuery or Bootstrap packages.config entries with a unique adjacent C# or VB project were found. For copied assets, select a local file in the library list.");return;}
        using var dialog=new Form{Text="Update a classic NuGet package",Width=850,Height=430,StartPosition=FormStartPosition.CenterParent};
        var list=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,MultiSelect=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells,DataSource=inventory.LegacyPackages};
        var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true};
        var version=new TextBox{Width=100};
        var copy=new Button{Text="Copy VS console command",AutoSize=true};
        var apply=new Button{Text="Update with NuGet.exe...",AutoSize=true};
        LegacyPackage Selected()=>list.CurrentRow?.DataBoundItem as LegacyPackage??throw new InvalidOperationException("Select a package.");
        copy.Click+=(_,__)=>{
            try{Clipboard.SetText(Selected().ConsoleCommand(version.Text));MessageBox.Show(dialog,"Paste the copied command in Visual Studio's Package Manager Console. Review the project name if your solution has duplicate names.");}
            catch(Exception e){MessageBox.Show(dialog,e.Message);}
        };
        apply.Click+=(_,__)=>{
            try{Selected().Target(version.Text);dialog.DialogResult=DialogResult.OK;}catch(Exception e){MessageBox.Show(dialog,e.Message);}
        };
        bar.Controls.AddRange(new Control[]{new Label{Text="Target version",AutoSize=true},version,copy,apply});
        dialog.Controls.AddRange(new Control[]{list,bar});
        ReviewStyle.Apply(dialog,"Update a NuGet package",apply);
        if(dialog.ShowDialog(this)!=DialogResult.OK)return;
        var package=Selected();
        string target=package.Target(version.Text);
        using var picker=new OpenFileDialog{Title="Select your installed NuGet CLI",Filter="NuGet CLI (nuget.exe)|nuget.exe"};
        if(picker.ShowDialog(this)!=DialogResult.OK)return;
        if(MessageBox.Show(this,$"{package.Project}\n{package.Package} {package.Installed} → {target}\n\nNuGet can update dependencies and project content. Review the source-control diff, bundle paths and shared layouts, then test validation, dropdowns and modals.","Apply package update?",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
        actions.Enabled=false;
        try{await package.Update(root,picker.FileName,target);status.Text="Updated "+package.Package+" to "+target;}
        catch(Exception e){MessageBox.Show(this,e.Message,"NuGet update");}
        finally{actions.Enabled=true;}
        try{ShowAssets(await Task.Run(()=>Scan.Run(root,null)));}
        catch(Exception e){MessageBox.Show(this,e.Message,"Rescan failed");}
    }
    async Task UpdateAll()
    {
        actions.Enabled=false;
        try
        {
            status.Text="Checking releases and preparing all files...";
            var batch=await LibraryBatch.Prepare(root,inventory.Assets,a=>a.Latest(),u=>ClientAsset.Fetch(u,8*1024*1024));
            using var preview=new Form{Text="Review library updates",Width=900,Height=520,StartPosition=FormStartPosition.CenterParent};
            var files=new TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,WordWrap=false,ScrollBars=ScrollBars.Both,Lines=batch.Preview.ToArray()};
            var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true};
            var apply=new Button{Text=$"Update {batch.Count} files",Enabled=batch.Count>0,DialogResult=DialogResult.OK};
            var cancel=new Button{Text="Close",DialogResult=DialogResult.Cancel};
            buttons.Controls.AddRange(new Control[]{apply,cancel});
            preview.Controls.AddRange(new Control[]{files,buttons});
            preview.CancelButton=cancel;
            ReviewStyle.Apply(preview,"Review jQuery and Bootstrap updates",apply);
            status.Text=$"{batch.Count} files eligible out of {inventory.Assets.Count}.";
            if(preview.ShowDialog(this)!=DialogResult.OK)return;
            var backup=await Task.Run(()=>batch.Apply(root));
            ShowAssets(await Task.Run(()=>Scan.Run(root,null)));
            status.Text=$"Updated {batch.Count} files. Backups: {backup}";
        }
        catch(Exception e){status.Text="Update all could not finish.";MessageBox.Show(this,e.Message,"Library updates");}
        finally{actions.Enabled=true;}
    }

    async Task UpdateLocalAsset()
    {
        if(!(grid.CurrentRow?.DataBoundItem is ClientAsset asset) || asset.Version==null)
        { MessageBox.Show(this,"Select a file with a recognized release banner.");return; }
        actions.Enabled=false;
        try {
            var original=File.ReadAllBytes(Path.Combine(root,asset.File));
            if(ClientAsset.Identify(asset.File,original)?.Version!=asset.Version) throw new IOException("Asset version changed. Reopen the library inventory.");
            byte[] bytes;
            Version target;
            string origin;
            using var dialog=new OpenFileDialog{Title="Select the approved release of the same distribution variant"};
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            origin=dialog.FileName;
            bytes=asset.ApprovedRelease(origin,out target);
            if(target<=asset.Version || ClientAsset.Identify(asset.File,bytes)?.Version!=target)
                throw new InvalidDataException("No matching newer release was found in the file.");
            var message=$"{asset.File}\n{asset.Library} {asset.Version} → {target}\nSource: {origin}\n\nReplace this local copy and keep its path? Review custom edits, SRI hashes, caching and companion CSS/JS files. Package restore may overwrite managed assets.";
            if(target.Major!=asset.Version.Major) message+="\n\nMajor upgrade: test layouts, plugins, validation and interactive components.";
            if(MessageBox.Show(this,message,"Review library update",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            string backup=asset.Install(root,original,bytes,target);
            var refreshed=await Task.Run(()=>Scan.Run(root,null));
            ShowAssets(refreshed);
            status.Text="Updated "+asset.File+". Backup: "+backup;
        } catch(Exception e){status.Text="Update failed for "+asset.File;MessageBox.Show(this,e.GetBaseException().Message,"Library update");}
        finally{actions.Enabled=true;}
    }
}
