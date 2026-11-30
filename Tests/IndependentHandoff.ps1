param([string]$Scanner=(Join-Path $PSScriptRoot '../Audit/bin/Release/net472/BeautifyCode.exe'))
$ErrorActionPreference='Stop'
$base=Join-Path $env:TEMP ('rwh-'+[guid]::NewGuid().ToString('N').Substring(0,8))
$root=New-Item -ItemType Directory "$base/app" -Force
$view=Join-Path $root 'View.cshtml'
'<script src="https://code.jquery.com/jquery-3.4.1.slim.min.js" integrity="sha256-pasqAKBDmFT4eHoN2ndd6lN370kFiGUFyTiUHWhU7k8=" crossorigin="anonymous"></script>' | Set-Content $view
$report=& $Scanner handoff $root "$base/reports"
if($LASTEXITCODE -ne 1){throw 'Expected source finding'}
$csv=Join-Path (Split-Path $report) 'ciso-actions.csv'
$rows=@(Import-Csv $csv)
if($rows.Count -ne 1 -or $rows[0].Status -ne 'Review automatic fix'){throw 'Source handoff missing fix'}
$output=& $Scanner fix $root
if($LASTEXITCODE -ne 0 -or !($output -match 'Applied 1 approved') -or (Get-Content $view -Raw) -notmatch 'jquery-3.7.1.slim.min.js'){throw 'Pinned update failed'}
$har=@{log=@{entries=@(@{request=@{url='https://example.test/fixture?secret=PRIVATE'};response=@{status=200;headers=@(@{name='Content-Type';value='text/html'});content=@{mimeType='text/html'}}})}}
$har|ConvertTo-Json -Depth 10 | Set-Content "$base/test.har"
$report=& $Scanner handoff $root "$base/reports" "$base/test.har" example.test
if($LASTEXITCODE -ne 1){throw 'Expected deployment findings'}
$rows=@(Import-Csv (Join-Path (Split-Path $report) ciso-actions.csv))
if(!($rows|Where-Object {$_.Rule -eq 'NOSNIFF-MISSING' -and $_.Evidence -eq 'Deployment evidence'}) -or (Get-Content $report -Raw).Contains('PRIVATE')){throw 'Deployment handoff failed'}
'Verified independent source and deployment handoffs, CSV and pinned jQuery remediation.'
