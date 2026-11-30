using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BeautifyCode;

internal sealed partial class LibraryWindow
{
    readonly Dictionary<string,(int Percent,string Label)> stages=new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,string> checks=new(StringComparer.OrdinalIgnoreCase);

    ClientAsset Selected()=>grid.CurrentRow?.DataBoundItem as ClientAsset??throw new InvalidOperationException("Select a library file.");

    void Stage(ClientAsset asset,int percent,string text)
    {
        if(InvokeRequired){Invoke(new Action(()=>Stage(asset,percent,text)));return;}
        stages[asset.File]=(percent,text);
        grid.InvalidateColumn(grid.Columns["Progress"].Index);
        grid.Update();
    }
    void MarkInterrupted()
    {
        foreach(var asset in inventory.Assets)
            if(stages.TryGetValue(asset.File,out var stage) && stage.Percent>0 && stage.Percent<100)Stage(asset,0,"Interrupted");
    }
    void PaintProgress(object sender,DataGridViewCellPaintingEventArgs e)
    {
        if(e.RowIndex<0 || e.ColumnIndex!=grid.Columns["Progress"].Index ||
            !(grid.Rows[e.RowIndex].DataBoundItem is ClientAsset asset))return;
        e.PaintBackground(e.ClipBounds,true);
        if(!stages.TryGetValue(asset.File,out var state))state=(0,"Idle");
        var bounds=Rectangle.Inflate(e.CellBounds,-6,-3);
        var track=new Rectangle(bounds.Left,bounds.Bottom-4,bounds.Width,4);
        e.Graphics.FillRectangle(Brushes.DimGray,track);
        track.Width=track.Width*state.Percent/100;
        e.Graphics.FillRectangle(Brushes.MediumSeaGreen,track);
        TextRenderer.DrawText(e.Graphics,state.Label,e.CellStyle.Font,bounds,
            grid.Rows[e.RowIndex].Selected?e.CellStyle.SelectionForeColor:e.CellStyle.ForeColor,
            TextFormatFlags.Left|TextFormatFlags.Top|TextFormatFlags.EndEllipsis);
        e.Handled=true;
    }

    async Task Revert(bool originals)
    {
        actions.Enabled=false;
        try
        {
            var assets=originals?inventory.Assets.ToArray():new[]{Selected()};
            var history=LibraryHistory.Load(root);
            string legacy=null;
            if(!assets.Any(a=>history.Any(h=>h.File==a.File)))
            {
                using var pick=new FolderBrowserDialog{Description="Choose the earlier BeautifyCode backup folder containing the project-relative library paths.",SelectedPath=Path.Combine(Path.GetTempPath(),"BeautifyCode","Backups")};
                if(pick.ShowDialog(this)!=DialogResult.OK)return;
                legacy=pick.SelectedPath;
            }
            var batch=new LibraryBatch();
            var preview=new List<string>();
            foreach(var asset in assets)
            {
                var before=File.ReadAllBytes(Path.Combine(root,asset.File));
                string hash=LibraryHistory.Hash(before);
                var records=history.Where(r=>r.File==asset.File).ToList();
                var current=records.FirstOrDefault(r=>r.AfterHash==hash);
                var record=originals && current!=null?records.Last():current;
                string backup=record?.Backup??(legacy==null?null:Path.Combine(legacy,asset.File));
                if(backup==null || !File.Exists(backup)){preview.Add("Skipped (no matching backup): "+asset.File);continue;}
                var after=File.ReadAllBytes(backup);
                if(record!=null && LibraryHistory.Hash(after)!=record.BeforeHash)throw new IOException("Backup hash mismatch: "+asset.File);
                if(before.SequenceEqual(after)){preview.Add("Already restored: "+asset.File);continue;}
                var previous=ClientAsset.Identify(asset.File,after)?.Version;
                if(previous==null)throw new InvalidDataException("Unrecognized backup: "+backup);
                preview.Add($"{asset.File}: {asset.Version} → {previous}");
                batch.Stage(asset,before,after,backup,legacy!=null?"Restored from user-selected backup.":"Restored from recorded backup verified by SHA-256.");
            }
            if(batch.Count==0){MessageBox.Show(this,string.Join("\n",preview),"No files to restore");return;}
            if(MessageBox.Show(this,string.Join("\n",preview)+"\n\nReplace the listed files with these backed-up versions?",
                "Review restore",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            await Task.Run(()=>batch.Apply(root,Stage));
            ShowAssets(await Task.Run(()=>Scan.Run(root,null)));
            status.Text=$"Restore complete for {batch.Count} files.";
        }
        catch(Exception e){MarkInterrupted();MessageBox.Show(this,e.Message,"Restore libraries");}
        finally{actions.Enabled=true;}
    }

    async Task PrintReport()
    {
        try
        {
            using var save=new SaveFileDialog{FileName="BeautifyCode-library-security.html",Filter="Printable HTML report|*.html"};
            if(save.ShowDialog(this)!=DialogResult.OK)return;
            var verify=MessageBox.Show(this,"Compare installed files with their published distribution before printing? Choose No to use local records only.","Verify published files",MessageBoxButtons.YesNoCancel);
            if(verify==DialogResult.Cancel)return;
            actions.Enabled=false;
            var evidence=new Dictionary<string,string>(checks,StringComparer.OrdinalIgnoreCase);
            if(verify==DialogResult.Yes)
            {
                var hashes=new Dictionary<Uri,string>();
                foreach(var asset in inventory.Assets.Where(a=>a.Version!=null))
                {
                    var uri=asset.DownloadUri(asset.Version);
                    Stage(asset,35,"Checking source");
                    string result;
                    try
                    {
                        if(!hashes.TryGetValue(uri,out string hash))
                            hashes[uri]=hash=LibraryHistory.Hash(await ClientAsset.Fetch(uri,8*1024*1024));
                        bool match=hash==LibraryHistory.Hash(File.ReadAllBytes(Path.Combine(root,asset.File)));
                        result=match?"Published bytes match":"Installed bytes differ";
                        evidence.TryGetValue(asset.File,out string existing);
                        evidence[asset.File]=$"{existing} {DateTime.UtcNow:u} | {result} | {uri} | Published SHA-256 {hash}";
                    }
                    catch(Exception ex){result="Unverified";evidence[asset.File]=$"{result} | {uri} | {ex.GetBaseException().Message}";}
                    Stage(asset,100,result);
                }
            }
            File.WriteAllText(save.FileName,LibraryHistory.Report(root,inventory.Assets,evidence));
            Process.Start(new ProcessStartInfo(save.FileName){UseShellExecute=true});
            status.Text="Report saved. Choose Print report / Save as PDF in the report.";
        }
        catch(Exception e){MessageBox.Show(this,e.Message,"Security report");}
        finally{actions.Enabled=true;}
    }
}
