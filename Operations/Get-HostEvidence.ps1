[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputFile)
$ErrorActionPreference='Stop'
$errors=[Collections.Generic.List[string]]::new()
function Collect([string]$section,[scriptblock]$query){
 try { & $query } catch {$errors.Add($section+' - '+$_.Exception.Message)}
}
$os=@(Collect 'Operating system' {Get-CimInstance Win32_OperatingSystem | Select-Object Caption,Version,BuildNumber})
$neighbors=@(Collect 'Neighbor cache' {Get-NetNeighbor | Where-Object {$_.State -in 'Reachable','Stale','Delay','Probe'} | Select-Object IPAddress,InterfaceIndex,State})
$listeners=@(Collect 'TCP listeners' {
 $processes=@{}
 Get-Process | ForEach-Object {$processes[$_.Id]=$_.ProcessName}
 Get-NetTCPConnection -State Listen | ForEach-Object {
  [pscustomobject]@{Address=$_.LocalAddress;Port=$_.LocalPort;ProcessId=$_.OwningProcess;ProcessName=$processes[[int]$_.OwningProcess]}
 }
})
if(!$listeners.Count -and ($errors | Where-Object {$_ -like 'TCP listeners -*'})){
 $listeners=@(Collect 'TCP endpoint fallback' {
  [Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners() | ForEach-Object {
   [pscustomobject]@{Address=$_.Address.ToString();Port=$_.Port;ProcessId=$null;ProcessName=$null}
  }
 })
}
$installed=@(Collect 'Installed hotfix inventory' {Get-HotFix | Select-Object HotFixID,Description})
$missing=@(Collect 'Cached Windows Update assessment' {
 $session=New-Object -ComObject Microsoft.Update.Session
 $search=$session.CreateUpdateSearcher()
 $search.Online=$false
 $results=$search.Search("IsInstalled=0 and Type='Software' and IsHidden=0")
 if([int]$results.ResultCode -ne 2){throw "Incomplete Windows Update search ($($results.ResultCode))."}
 foreach($update in $results.Updates){
  if(@($update.Categories | ForEach-Object CategoryID) -contains '0fa1201d-4330-4fa8-8ae9-b877473b6441'){
   [pscustomobject]@{Title=$update.Title;KB=@($update.KBArticleIDs);Severity=$update.MsrcSeverity}
  }
 }
})
$data=[ordered]@{schema=1;utc=[DateTimeOffset]::UtcNow.ToString('o');hostName=$env:COMPUTERNAME;complete=($errors.Count -eq 0);errors=@($errors.ToArray());os=$os;cachedNeighbors=$neighbors;tcpListeners=$listeners;installedHotfixes=$installed;cachedMissingSecurityUpdates=$missing}
$path=[IO.Path]::GetFullPath($OutputFile)
$stream=[IO.File]::Open($path,[IO.FileMode]::CreateNew)
try{$writer=[IO.StreamWriter]::new($stream);try{$writer.Write(($data | ConvertTo-Json -Depth 6))}finally{$writer.Dispose()}}finally{$stream.Dispose()}
if($errors.Count){Write-Warning 'Partial host evidence. See errors in the JSON.';exit 2}



