using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ReleaseWard;

internal sealed class Review : Form
{
    readonly DataGridView grid=new(){Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells};
    readonly FlowLayoutPanel bar=new(){Dock=DockStyle.Top,AutoSize=true};
    readonly Button fix=new(){Text="Fix all approved",AutoSize=true};
    readonly Label status=new(){Dock=DockStyle.Bottom,AutoSize=true};
    readonly string root;
    string pins;
    Scan result;

    internal Review(string root,string pins)
    {
        this.root=root;
        this.pins=pins;
        Text="ReleaseWard — "+root;
        Width=1150; Height=600;
        var scan=new Button{Text="Rescan",AutoSize=true};
        var load=new Button{Text="Load trusted pins…",AutoSize=true};
        scan.Click+=async (_,__)=>await RefreshResults(false);
        load.Click+=async (_,__)=>{
            using var picker=new OpenFileDialog{Filter="Trusted pins (*.tsv)|*.tsv|All files|*.*"};
            if(picker.ShowDialog(this)==DialogResult.OK){this.pins=picker.FileName;await RefreshResults(false);}
        };
        fix.Click+=async (_,__)=>{
            if(MessageBox.Show(this,"Apply every available edit shown in this scan? Backups will be saved under your temporary folder.","Apply approved fixes",MessageBoxButtons.OKCancel)==DialogResult.OK)
                await RefreshResults(true);
        };
        var hostname=new TextBox{Width=170,AccessibleName="Application hostname"};
        var evidence=new Button{Text="Open HAR or TLS report...",AutoSize=true};
        evidence.Click+=async (_,__)=>{
            using var picker=new OpenFileDialog{Filter="Evidence (*.har, *.json)|*.har;*.json"};
            if(picker.ShowDialog(this)!=DialogResult.OK) return;
            string host=hostname.Text.Trim();
            bar.Enabled=false;
            try {
                var report=await Task.Run(()=>Evidence.Load(picker.FileName,host));
                grid.DataSource=report.Findings;
                status.Text=report.Summary;
                fix.Enabled=false;
            } catch(Exception e){MessageBox.Show(this,e.Message,"Evidence import");}
            finally{bar.Enabled=true;}
        };
        var libraries=new Button{Text="jQuery / Bootstrap updates...",AutoSize=true};
        libraries.Click+=async (_,__)=>{
            if(result==null)return;
            using(var window=new LibraryWindow(root,result))window.ShowDialog(this);
            await RefreshResults(false);
        };
        var checklist=new Button{Text="CISO checklist",AutoSize=true};
        checklist.Click+=(_,__)=>{
            using var view=new Form{Text="CISO checklist | "+AssessmentReport.Score,Width=1150,Height=620};
            view.Controls.Add(new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells,DataSource=SecurityCatalog.Rows});
            view.ShowDialog(this);
        };
        var export=new Button{Text="CISO report...",AutoSize=true};
        export.Click+=async (_,__)=>{
            using var picker=new FolderBrowserDialog{Description="Choose an assessment history directory outside the source tree"};
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            string output=picker.SelectedPath;
            var choice=MessageBox.Show(this,"Include an offline NuGet advisory snapshot? Choose No for a source and configuration assessment.","Report coverage",MessageBoxButtons.YesNoCancel);
            if(choice==DialogResult.Cancel)return;
            string feed=null;
            if(choice==DialogResult.Yes){
                using var file=new OpenFileDialog{Filter="Advisory snapshot|*.json"};
                if(file.ShowDialog(this)!=DialogResult.OK)return;
                feed=file.FileName;
            }
            bar.Enabled=false;
            try{
                string report=null;
                int code=await Task.Run(()=>AssessmentReport.Write(root,output,feed,path=>report=path));
                MessageBox.Show(this,report+(code==2?"\nIncomplete coverage. See report exceptions.":""),"Assessment saved");
            }catch(Exception ex){MessageBox.Show(this,ex.Message,"Assessment failed");}
            finally{bar.Enabled=true;}
        };
        var reconcile=new Button{Text="Compare Tenable CSV...",AutoSize=true};
        reconcile.Click+=async (_,__)=>{
            string host=hostname.Text.Trim();
            if(Uri.CheckHostName(host)==UriHostNameType.Unknown){MessageBox.Show(this,"Enter the application hostname first.");return;}
            using var file=new OpenFileDialog{Title="Select detailed Tenable findings",Filter="CSV files|*.csv"};
            if(file.ShowDialog(this)!=DialogResult.OK)return;
            string csv=file.FileName;
            file.Filter="HTTP archives|*.har;*.json";file.Title="Select baseline HAR (Cancel for source only)";file.FileName="";
            string baseline=file.ShowDialog(this)==DialogResult.OK?file.FileName:"-";
            file.Title="Select retest HAR (Cancel to skip)";file.FileName="";
            string retest=file.ShowDialog(this)==DialogResult.OK?file.FileName:null;
            using var folder=new FolderBrowserDialog{Description="Choose a comparison report directory outside the project"};
            if(folder.ShowDialog(this)!=DialogResult.OK)return;
            string output=folder.SelectedPath;
            bar.Enabled=false;
            try{var report=await Task.Run(()=>Reconciliation.Run(root,host,csv,baseline,output,retest));MessageBox.Show(this,report,"Comparison saved");}
            catch(Exception ex){MessageBox.Show(this,ex.Message,"Comparison failed");}
            finally{bar.Enabled=true;}
        };
        bar.Controls.AddRange(new Control[]{scan,libraries,checklist,export,reconcile,load,fix,new Label{Text="Application host",AutoSize=true},hostname,evidence});
        Controls.AddRange(new Control[]{grid,bar,status});
        Shown+=async (_,__)=>await RefreshResults(false);
    }
    async Task RefreshResults(bool apply)
    {
        bar.Enabled=false;
        status.Text=apply?"Applying edits…":"Scanning…";
        try {
            int applied=0;
            string backup=result?.BackupFolder;
            string[] errors=Array.Empty<string>();
            if(apply){applied=await Task.Run(()=>result.Apply());errors=result.Errors.ToArray();}
            result=await Task.Run(()=>Scan.Run(root,pins));
            grid.DataSource=result.Findings.OrderBy(x=>x.File).ThenBy(x=>x.Line).ToList();
            fix.Enabled=result.Findings.Any(x=>x.Fixable);
            var problems=errors.Concat(result.Errors).Distinct().ToArray();
            status.Text=$"{result.Files} files scanned. {result.Assets.Count} client library files. {result.FindingCount} findings. {problems.Length} errors."+(apply?$" Applied {applied} edits.":"");
            if(applied>0) status.Text+=" Backups: "+backup;
            if(problems.Length>0) MessageBox.Show(this,string.Join(Environment.NewLine,problems),"Scan errors");
        } catch(Exception e){fix.Enabled=false;grid.DataSource=null;status.Text=e.Message;}
        finally{bar.Enabled=true;}
    }
}
