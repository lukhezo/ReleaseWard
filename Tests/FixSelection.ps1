param([Parameter(Mandatory)][string]$Scanner)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path $Scanner).Path)
$type=$assembly.GetType('BeautifyCode.Review')
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$form=$type.GetConstructors($flags)[0].Invoke(@($PSScriptRoot,$null))
try {
    $scan=$type.GetField('scan',$flags).GetValue($form)
    if($scan.Text -ne 'Scan'){throw 'Expected Scan at startup'}
    $form.BindingContext=New-Object System.Windows.Forms.BindingContext
    $list=New-Object 'System.Collections.Generic.List[BeautifyCode.Finding]'
    foreach($eligible in $true,$true,$false){
        $finding=New-Object BeautifyCode.Finding
        $finding.Rule='CVE-2020-11022'
        if($eligible){$finding.GetType().GetField('Insert',$flags).SetValue($finding,'replacement')}
        $list.Add($finding)
    }
    $bind=$type.GetMethod('BindFindings',$flags)
    $parameters=[object[]]::new(1)
    $parameters[0]=$list.psobject.BaseObject
    $bind.Invoke($form,$parameters)
    $grid=$type.GetField('grid',$flags).GetValue($form)
    foreach($row in $grid.Rows){
        if($row.Cells["Rule"].ToolTipText -notmatch 'Common Vulnerabilities and Exposures' -or
           $row.Cells["Guidance"].ToolTipText -notmatch 'github.com/jquery/jquery/security/advisories'){throw 'Missing advisory tooltip'}
    }
    $button=$type.GetField('selectedFix',$flags).GetValue($form)
    $formatErrors=New-Object 'System.Collections.Generic.List[string]'
    $grid.add_DataError({param($sender,$eventArgs) $formatErrors.Add($eventArgs.Exception.Message)})
    foreach($row in $grid.Rows){
        foreach($cell in $row.Cells){$null=$cell.FormattedValue}
    }
    if($formatErrors.Count){throw "Findings grid formatting failed: $formatErrors"}
    if($button.Enabled -or !$grid.Rows[2].Cells[0].ReadOnly){throw 'Unexpected initial selection'}
    $grid.Rows[0].Cells[0].Value=$true
    $grid.Rows[1].Cells[0].Value=$true
    if(!$button.Enabled -or $button.Text -notlike '*(2)*'){throw 'Multiple selection failed'}
    $grid.Rows[0].Cells[0].Value=$false
    if($button.Text -notlike '*(1)*'){throw 'Deselection failed'}
    $bind.Invoke($form,$parameters)
    if($button.Enabled){throw 'Selection persisted after rescan'}
    'Verified WinForms checkbox selection, deselection, manual-review row and reset.'
} finally {$form.Dispose()}
