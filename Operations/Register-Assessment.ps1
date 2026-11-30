[CmdletBinding(SupportsShouldProcess)]
param(
 [Parameter(Mandatory)][string]$Scanner,
 [Parameter(Mandatory)][string]$ProjectRoot,
 [Parameter(Mandatory)][string]$ReportDirectory,
 [ValidatePattern('^(?:[01]\d|2[0-3]):[0-5]\d$')][string]$At='09:00',
 [switch]$RefreshAdvisories,
 [switch]$Preview
)
$ErrorActionPreference='Stop'
$exe=(Get-Item -LiteralPath $Scanner).FullName
$root=(Get-Item -LiteralPath $ProjectRoot).FullName
$out=[IO.Path]::GetFullPath($ReportDirectory)
if(!(Test-Path -LiteralPath $root -PathType Container)){throw 'Expected a project directory.'}
if(($out.TrimEnd('\')+'\').StartsWith($root.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Choose an output directory outside the scanned tree.'}
function Quote-Argument([string]$value){'"'+($value -replace '(\\+)$','$1$1')+'"'}
$verb=if($RefreshAdvisories){'assess-online'}else{'assess'}
$arguments="$verb $(Quote-Argument $root) $(Quote-Argument $out)"
[xml]$task=@"
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
<Triggers><CalendarTrigger><StartBoundary>2000-01-01T09:00:00</StartBoundary><Enabled>true</Enabled><ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay></CalendarTrigger></Triggers>
<Principals><Principal id="User"><UserId/><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><StartWhenAvailable>true</StartWhenAvailable><ExecutionTimeLimit>PT2H</ExecutionTimeLimit></Settings>
<Actions Context="User"><Exec><Command/><Arguments/></Exec></Actions></Task>
"@
$task.Task.Triggers.CalendarTrigger.StartBoundary=(Get-Date).ToString('yyyy-MM-dd')+'T'+$At+':00'
$task.Task.Principals.Principal.UserId=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$task.Task.Actions.Exec.Command=$exe
$task.Task.Actions.Exec.Arguments=$arguments
$hash=[Security.Cryptography.SHA256]::Create()
try{$key=[BitConverter]::ToString($hash.ComputeHash([Text.Encoding]::UTF8.GetBytes($root.ToUpperInvariant()))).Replace('-','').Substring(0,12)}finally{$hash.Dispose()}
$name="BeautifyCode-$key"
if($Preview){$task.OuterXml;return}
if($PSCmdlet.ShouldProcess($name,'Register daily assessment for current signed-in user')){
 Register-ScheduledTask -TaskName $name -Xml $task.OuterXml -ErrorAction Stop
}

