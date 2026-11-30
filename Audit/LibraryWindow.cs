using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ReleaseWard;

internal sealed class LibraryWindow : Form
{
    readonly string root;
    readonly DataGridView grid=new(){Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,MultiSelect=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells};
    readonly FlowLayoutPanel actions=new(){Dock=DockStyle.Top,AutoSize=true};
    readonly Label status=new(){Dock=DockStyle.Bottom,AutoSize=true};
    public LibraryWindow(string root,Scan scan)
    {
        this.root=root;
        Text="jQuery and Bootstrap updates"; Width=1050;Height=480;
        var online=new Button{Text="Check latest and update...",AutoSize=true};
        var offline=new Button{Text="Install approved local release...",AutoSize=true};
        online.Click+=async (_,__)=>await UpdateAsset(true);
        offline.Click+=async (_,__)=>await UpdateAsset(false);
        actions.Controls.AddRange(new Control[]{online,offline});
        Controls.AddRange(new Control[]{grid,actions,status});
        ShowAssets(scan);
    }
    void ShowAssets(Scan scan)
    {
        grid.DataSource=scan.Assets.OrderBy(x=>x.File).ToList();
        status.Text=$"{scan.Assets.Count} local assets. Select the distribution file to update. Package declarations appear in the main scan.";
    }
    async Task UpdateAsset(bool online)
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
            if(online)
            {
                target=await asset.Latest();
                if(target<=asset.Version){status.Text=$"Installed {asset.Version}. Registry latest is {target}.";return;}
                var url=asset.DownloadUri(target);
                origin=url.ToString();
                bytes=await ClientAsset.Fetch(url,8*1024*1024);
            }
            else
            {
                using var dialog=new OpenFileDialog{Title="Select the approved release of the same distribution variant"};
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                origin=dialog.FileName;
                bytes=asset.ApprovedRelease(origin,out target);
            }
            if(target<=asset.Version || ClientAsset.Identify(asset.File,bytes)?.Version!=target)
                throw new InvalidDataException("No matching newer release was found in the file.");
            var message=$"{asset.File}\n{asset.Library} {asset.Version} → {target}\nSource: {origin}\n\nReplace this local copy and keep its path? Review custom edits, SRI hashes, caching and companion CSS/JS files. Package restore may overwrite managed assets.";
            if(target.Major!=asset.Version.Major) message+="\n\nMajor upgrade: test layouts, plugins, validation and interactive components.";
            if(MessageBox.Show(this,message,"Review library update",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            string backup=asset.Install(root,original,bytes,target);
            var refreshed=await Task.Run(()=>Scan.Run(root,null));
            ShowAssets(refreshed);
            status.Text="Updated "+asset.File+". Backup: "+backup;
        } catch(Exception e){MessageBox.Show(this,e.Message,"Library update");}
        finally{actions.Enabled=true;}
    }
}

