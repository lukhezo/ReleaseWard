using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BeautifyCode;

internal sealed class Review : Form
{
    readonly DataGridView grid=new(){Dock=DockStyle.Fill,AutoGenerateColumns=false,EditMode=DataGridViewEditMode.EditOnEnter,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AllowUserToAddRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells};
    readonly FlowLayoutPanel bar=new(){Dock=DockStyle.Top,AutoSize=true};
    readonly Button scan=new(){Text="Scan",AutoSize=true};
    readonly Button libraries=new(){Text="jQuery / Bootstrap updates...",AutoSize=true,Enabled=false};
    readonly Button fix=new(){Text="Fix all approved",AutoSize=true,Enabled=false};
    readonly ProgressBar busy=new(){Dock=DockStyle.Bottom,Height=8,Style=ProgressBarStyle.Marquee,Visible=false};
    readonly Label status=new(){Dock=DockStyle.Bottom,AutoSize=true};
    readonly string root;
    string pins;
    Scan result;
    Evidence deployment;
    readonly List<Finding> sessionEdits=new();
    readonly Button selectedFix=new(){Text="Fix selected...",AutoSize=true};
    readonly Button export=new(){Text="Export CISO action list...",AutoSize=true};

    internal Review(string root,string pins)
    {
        this.root=root;
        this.pins=pins;
        Text="BeautifyCode — "+root;
        Width=1150; Height=600;
        grid.Columns.Add(new DataGridViewCheckBoxColumn{Name="Pick",HeaderText="Select fix",SortMode=DataGridViewColumnSortMode.NotSortable});
        foreach(string field in new[]{"Severity","Rule","File","Line","Area","Guidance"})
            grid.Columns.Add(new DataGridViewTextBoxColumn{Name=field,HeaderText=field,DataPropertyName=field,ReadOnly=true});
        var fileColumn=grid.Columns["File"];
        fileColumn.AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;
        fileColumn.FillWeight=40;
        fileColumn.MinimumWidth=220;
        var guidanceColumn=grid.Columns["Guidance"];
        guidanceColumn.AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;
        guidanceColumn.FillWeight=60;
        guidanceColumn.MinimumWidth=290;
        guidanceColumn.DefaultCellStyle.WrapMode=DataGridViewTriState.True;
        grid.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
        grid.CellMouseDoubleClick+=(_,e)=>{
            if(e.Button!=MouseButtons.Left || e.RowIndex<0 || e.ColumnIndex<0)return;
            var row=grid.Rows[e.RowIndex];
            if(row.Cells[e.ColumnIndex] is DataGridViewCheckBoxCell)return;
            if(row.DataBoundItem is Finding finding) OpenFinding(finding);
        };
        grid.CurrentCellDirtyStateChanged+=(_,__)=>{
            if(grid.IsCurrentCellDirty && grid.CurrentCell?.OwningColumn.Name=="Pick")
                grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        grid.CellValueChanged+=(_,e)=>{if(e.RowIndex>=0 && e.ColumnIndex==0)UpdateFixButton();};
        selectedFix.Enabled=false;
        status.Text="Select Scan to check this project.";
        var load=new Button{Text="Load trusted pins…",AutoSize=true};
        scan.Click+=async (_,__)=>await RefreshResults(false);
        load.Click+=async (_,__)=>{
            using var picker=new OpenFileDialog{Filter="Trusted pins (*.tsv)|*.tsv|All files|*.*"};
            if(picker.ShowDialog(this)==DialogResult.OK){this.pins=picker.FileName;await RefreshResults(false);}
        };
        selectedFix.Click+=async (_,__)=>{
            var selection=new HashSet<Finding>(CheckedFixes());
            if(selection.Count==0){MessageBox.Show(this,"Select one or more rows that have an automatic fix.");return;}
            var preview=string.Join(Environment.NewLine,selection.Select(f=>$"{f.File} ({f.Line}) — {f.Guidance}"));
            if(MessageBox.Show(this,preview,"Apply selected fixes and rescan?",MessageBoxButtons.OKCancel)==DialogResult.OK)
                await RefreshResults(true,selection);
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
                deployment=report;
                BindFindings(report.Findings);
                status.Text=report.Summary;
                selectedFix.Enabled=fix.Enabled=false;
            } catch(Exception e){MessageBox.Show(this,e.Message,"Evidence import");}
            finally{bar.Enabled=true;}
        };

        libraries.Click+=async (_,__)=>{
            if(result==null)return;
            using(var window=new LibraryWindow(root,result))window.ShowDialog(this);
            await RefreshResults(false);
        };
        var checklist=new Button{Text="CISO checklist",AutoSize=true};
        checklist.Click+=(_,__)=>{
            using var view=new Form{Text="CISO checklist | "+AssessmentReport.Score,Width=1150,Height=620};
            view.Controls.Add(new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AllowUserToAddRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells,DataSource=SecurityCatalog.Rows});
            ReviewStyle.Apply(view,"CISO checklist");
            view.ShowDialog(this);
        };
        export.Click+=async (_,__)=>{
            using var picker=new FolderBrowserDialog{Description="Save the CISO action list outside the source tree"};
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            var output=picker.SelectedPath;
            bar.Enabled=false;
            try{
                string report=null;
                int code=await Task.Run(()=>AssessmentReport.Write(root,output,null,path=>report=path,deployment,sessionEdits,pins));
                string folder=System.IO.Path.GetDirectoryName(report);
                if(MessageBox.Show(this,$"Saved the HTML report and ciso-actions.csv in:\n{folder}\n"+
                    (code==2?"Coverage exceptions are listed separately.\n":"")+"Open the folder?","CISO handoff",MessageBoxButtons.YesNo)==DialogResult.Yes)
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder){UseShellExecute=true});
            }catch(Exception ex){MessageBox.Show(this,ex.Message,"Export failed");}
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
        var local=new Button{Text="Check local page...",AutoSize=true};
        local.Click+=async (_,__)=>{
            using var dialog=new Form{Text="Check one running development page",Width=530,Height=140,StartPosition=FormStartPosition.CenterParent};
            var address=new TextBox{Dock=DockStyle.Top,Text="https://localhost:",AccessibleName="Development page URL"};
            var go=new Button{Dock=DockStyle.Bottom,Text="Read response headers",DialogResult=DialogResult.OK};
            dialog.Controls.Add(address);dialog.Controls.Add(go);dialog.AcceptButton=go;
            dialog.Height=260;
            ReviewStyle.Apply(dialog,"Check local page",go);
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            bar.Enabled=false;
            try{deployment=await Evidence.LocalResponse(address.Text.Trim());BindFindings(deployment.Findings);status.Text=deployment.Summary;selectedFix.Enabled=fix.Enabled=false;}
            catch(Exception ex){MessageBox.Show(this,ex.Message,"Local page check failed");}
            finally{bar.Enabled=true;}
        };
        var advanced=new Button{Text="More tools...",AutoSize=true};
        var more=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,Visible=false};
        bar.EnabledChanged+=(_,__)=>more.Enabled=bar.Enabled;
        var clear=new Button{Text="Clear deployment evidence",AutoSize=true};
        clear.Click+=async (_,__)=>{deployment=null;await RefreshResults(false);};
        var shortcut=new Button{Text="Add to Windows Start menu",AutoSize=true};
        shortcut.Click+=(_,__)=>{
            try
            {
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
                string programs=Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                dynamic link=shell.CreateShortcut(System.IO.Path.Combine(programs,"BeautifyCode.lnk"));
                link.TargetPath=Application.ExecutablePath;
                link.IconLocation=Application.ExecutablePath+",0";
                link.Description="Review project security with BeautifyCode";
                link.Save();
                status.Text="BeautifyCode added to your Start menu.";
            }
            catch(Exception e){MessageBox.Show(this,e.Message,"Windows Start menu");}
        };
        more.Controls.AddRange(new System.Windows.Forms.Control[]{fix,load,checklist,new Label{Text="Application host",AutoSize=true},hostname,evidence,clear,reconcile,shortcut});
        advanced.Click+=(_,__)=>more.Visible=!more.Visible;
        bar.Controls.AddRange(new System.Windows.Forms.Control[]{scan,selectedFix,libraries,local,export,advanced});

        Controls.AddRange(new Control[]{grid,more,bar,busy,status});
        ReviewStyle.Apply(this,"Security findings",scan);

    }
    void OpenFinding(Finding finding)
    {
        try
        {
            if(deployment?.Findings.Contains(finding)==true || string.IsNullOrEmpty(finding.File))
                throw new InvalidOperationException("This finding has no source file.");
            string folder=System.IO.Path.GetFullPath(root).TrimEnd('\\')+"\\";
            string path=System.IO.Path.GetFullPath(System.IO.Path.Combine(folder,finding.File));
            if(!path.StartsWith(folder,StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(path))
                throw new System.IO.IOException("Source file unavailable: "+finding.File);
            if(Environment.GetEnvironmentVariable("BEAUTIFYCODE_VS_NAVIGATION")=="1" && Console.IsOutputRedirected)
            {
                string encoded=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(path));
                Console.WriteLine($"OPEN\t{Math.Max(1,finding.Line)}\t{encoded}");
                Console.Out.Flush();
            }
            else System.Diagnostics.Process.Start("notepad.exe","\""+path+"\"");
        }
        catch(Exception ex){MessageBox.Show(this,ex.Message,"Open source file");}
    }

    IEnumerable<Finding> CheckedFixes() => grid.Rows.Cast<DataGridViewRow>()
        .Where(row=>row.Cells["Pick"].Value is true)
        .Select(row=>row.DataBoundItem as Finding).Where(f=>f?.Fixable==true);

    void UpdateFixButton()
    {
        int count=CheckedFixes().Count();
        selectedFix.Enabled=count>0;
        selectedFix.Text=count==0?"Fix selected...":$"Fix selected ({count})...";
    }

    void BindFindings(List<Finding> findings)
    {
        grid.DataSource=findings;
        foreach(DataGridViewRow row in grid.Rows)
        {
            if(row.DataBoundItem is Finding f && f.Fixable)row.Cells["Pick"].Value=false;
            else
            {
                // The checkbox column supplies a Boolean null display value. A text cell needs a string.
                row.Cells["Pick"]=new DataGridViewTextBoxCell{
                    Value="Review",ValueType=typeof(string),Style=new DataGridViewCellStyle{NullValue="Review"},
                    ToolTipText="Manual review"
                };
                row.Cells["Pick"].ReadOnly=true;
            }
            if(row.DataBoundItem is Finding item)
            {
                string help=FindingHelp.Describe(item);
                foreach(DataGridViewCell cell in row.Cells)cell.ToolTipText=help;
            }
        }
        grid.ClearSelection();
        UpdateFixButton();
    }

    async Task RefreshResults(bool apply,ISet<Finding> selected=null)
    {
        bar.Enabled=false;
        busy.Visible=true;
        scan.Text=apply?"Applying fixes...":"Scanning...";
        status.Text=apply?"Applying selected edits...":"Scanning project files for findings and installed libraries...";
        status.Refresh();
        try {
            int applied=0;
            string backup=result?.BackupFolder;
            string[] errors=Array.Empty<string>();
            if(apply){applied=await Task.Run(()=>result.Apply(selected));sessionEdits.AddRange(result.Applied);errors=result.Errors.ToArray();}
            result=await Task.Run(()=>Scan.Run(root,pins,null,true));
            BindFindings(result.Findings.OrderByDescending(x=>x.Fixable).ThenBy(x=>x.File).ThenBy(x=>x.Line).ToList());
            scan.Text="Rescan";
            libraries.Enabled=true;
            fix.Enabled=result.Findings.Any(x=>x.Fixable);
            var problems=errors.Concat(result.Errors).Distinct().ToArray();
            status.Text=$"{result.Files} files scanned. {result.Assets.Count} client library files. {result.FindingCount} findings. {problems.Length} errors."+(apply?$" Applied {applied} edits.":"");
            if(applied>0) status.Text+=" Backups: "+backup;
            if(problems.Length>0) MessageBox.Show(this,string.Join(Environment.NewLine,problems),"Scan errors");
        } catch(Exception e){selectedFix.Enabled=fix.Enabled=false;grid.DataSource=null;status.Text=e.Message;}
        finally{bar.Enabled=true;busy.Visible=false;scan.Text=result==null?"Scan":"Rescan";}
    }
}
