$ErrorActionPreference='Stop'
$root=(New-Item -ItemType Directory (Join-Path $env:TEMP ('BeautifyCode-history-'+[guid]::NewGuid()))).FullName
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot/../Audit/bin/Release/net472/BeautifyCode.exe"))
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$history=$a.GetType('BeautifyCode.LibraryHistory')
$assetType=$a.GetType('BeautifyCode.ClientAsset')
$batchType=$a.GetType('BeautifyCode.LibraryBatch')
function Save-Change([byte[]]$before,[byte[]]$after,[string]$reason){
 $asset=$assetType.GetMethod('Identify',$flags).Invoke($null,@('jquery.js',$before))
 $batch=[Activator]::CreateInstance($batchType,$true)
 $instance=[Reflection.BindingFlags]'Instance,NonPublic'
 $null=$batchType.GetMethod('Stage',$instance).Invoke($batch,@($asset,$before,$after,'fixture source',$reason))
 $batchType.GetMethod('Apply',$instance).Invoke($batch,@($root,$null))
}
$old=[Text.Encoding]::UTF8.GetBytes('/*! jquery v1.0.0 (sample) */')
$new=[Text.Encoding]::UTF8.GetBytes('/*! jquery v2.0.0 (sample) */')
$path=Join-Path $root 'jquery.js'
[IO.File]::WriteAllBytes($path,$old)
$folder=Save-Change $old $new 'Approved test release'
if((Get-FileHash "$folder/jquery.js").Hash -ne $history.GetMethod('Hash',$flags).Invoke($null,(,$old))){throw 'Backup mismatch'}
$record=$history.GetMethod('Load',$flags).Invoke($null,@($root))[0]
if($record.Source -ne 'fixture source' -or $record.Installed -ne '2.0.0'){throw 'Receipt mismatch'}
$assets=[Activator]::CreateInstance([System.Collections.Generic.List`1].MakeGenericType($assetType))
$assets.Add($assetType.GetMethod('Identify',$flags).Invoke($null,@('jquery.js',$new)))
$checks=New-Object 'System.Collections.Generic.Dictionary[string,string]'
$html=$history.GetMethod('Report',$flags).Invoke($null,@($root,$assets.psobject.BaseObject,$checks.psobject.BaseObject))
if(!$html.Contains('Approved test release') -or !$html.Contains($record.AfterHash)){throw 'Report mismatch'}
$null=Save-Change $new ([IO.File]::ReadAllBytes($record.Backup)) 'Restore test'
if((Get-FileHash $path).Hash -ne $record.BeforeHash){throw 'Restored bytes differ'}
'Passed durable update receipt, report provenance and restore checks.'

