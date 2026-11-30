param([string]$Collector=(Join-Path $PSScriptRoot '../Operations/Get-HostEvidence.ps1'))
$ErrorActionPreference='Stop'
# Fixed management responses exercise the collector without querying a production host.
function Get-CimInstance($ClassName){[pscustomobject]@{Caption='Fixture';Version='10.0';BuildNumber='100'}}
function Get-NetNeighbor{[pscustomobject]@{IPAddress='192.0.2.12';InterfaceIndex=2;State='Reachable'}}
function Get-Process{[pscustomobject]@{Id=42;ProcessName='ExampleService'}}
function Get-NetTCPConnection($State){[pscustomobject]@{LocalAddress='127.0.0.1';LocalPort=8080;OwningProcess=42}}
function Get-HotFix{[pscustomobject]@{HotFixID='KB-Test';Description='Fixture'}}
function New-Object($ComObject){
 if($ComObject -ne 'Microsoft.Update.Session'){throw "Unexpected COM request $ComObject"}
 $session=[pscustomobject]@{}
 $session | Add-Member ScriptMethod CreateUpdateSearcher {
  $search=[pscustomobject]@{Online=$true}
  $search | Add-Member ScriptMethod Search {
   param($query)
   if($this.Online -or $query -notmatch 'IsInstalled=0'){throw 'Incorrect offline update query'}
   [pscustomobject]@{ResultCode=2;Updates=@([pscustomobject]@{Title='Test security update';Categories=@([pscustomobject]@{CategoryID='0fa1201d-4330-4fa8-8ae9-b877473b6441'});KBArticleIDs=@('900001');MsrcSeverity='Important'})}
  }
  $search
 }
 $session
}
$p=Join-Path $env:TEMP ('rw-host-test-'+[guid]::NewGuid()+'.json')
& $Collector -OutputFile $p
$d=Get-Content $p -Raw | ConvertFrom-Json
if(!$d.complete -or $d.cachedNeighbors.Count -ne 1 -or $d.tcpListeners[0].ProcessName -ne 'ExampleService' -or $d.cachedMissingSecurityUpdates[0].KB[0] -ne '900001'){throw 'Incorrect inventory collection'}
'Verified local host evidence mapping with simulated Windows management responses.'

