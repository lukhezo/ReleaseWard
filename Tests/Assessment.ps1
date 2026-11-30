param([string]$Scanner)
$ErrorActionPreference='Stop'
if(!$Scanner){$Scanner=(Resolve-Path "$PSScriptRoot/../Audit/bin/Release/net472/BeautifyCode.exe").Path}
$dir=New-Item -ItemType Directory (Join-Path $env:TEMP ('rwa-'+[guid]::NewGuid().ToString('N').Substring(0,8)))
$root=New-Item -ItemType Directory "$dir/source"
$out="$dir/reports"
'<Project/>' | Set-Content "$root/Portal.csproj"
'<configuration><system.web><compilation debug="true"/><trace enabled="false"/><customErrors mode="On"/></system.web></configuration>' | Set-Content "$root/web.config"
'{"dependencies":{"net11.0":{"Example.A":{"type":"Transitive","resolved":"1.1.0"},"Example.B":{"type":"Direct","resolved":"2.0.0"}}}}' | Set-Content "$root/packages.lock.json"
$feed=@{updated=[DateTimeOffset]::UtcNow.ToString('o');packages=@{'example.a'=@(@{versions='[1.0,2.0)';severity=3;url='https://example.invalid/<review>'});'example.b'=@(@{versions='[1.0,2.0)';severity=1;url='https://example.invalid/fixed'})}}
$feed | ConvertTo-Json -Depth 8 | Set-Content "$dir/feed.json"
function Run-Assessment {
 $html=& $Scanner assess $root.FullName $out "$dir/feed.json"
 if($LASTEXITCODE -ne 1){throw "Unexpected assessment exit code $LASTEXITCODE $html"}
 $data=Get-Content (Join-Path (Split-Path $html) 'assessment.json') -Raw | ConvertFrom-Json
 if(!$data.complete -or $data.count -ne 2 -or $data.packageVersionsChecked -ne 2 -or $data.findings[0].Severity -ne 'Critical'){throw 'Incorrect coverage or priority'}
 if((Get-Content $html -Raw) -match '<review>'){throw 'Unescaped HTML'}
 if(@($data.controls | Where-Object Status -eq 'Pass').Count -ne 2 -or @($data.controls | Where-Object Status -like 'Review*').Count -ne 1){throw 'Unexpected baseline results'}
 return $data
}
$a=Run-Assessment
$b=Run-Assessment
if($a.previous.Count -ne 0 -or $b.previous.Count -ne 1){throw 'History mismatch'}
$feed.updated=[DateTimeOffset]::UtcNow.AddDays(-10).ToString('o')
$feed | ConvertTo-Json -Depth 8 | Set-Content "$dir/feed.json"
$html=& $Scanner assess $root.FullName $out "$dir/feed.json"
if($LASTEXITCODE -ne 2){throw 'Stale feed must mark coverage incomplete'}
[xml]$plan=& "$PSScriptRoot/../Operations/Register-Assessment.ps1" -Scanner $Scanner -ProjectRoot $root.FullName -ReportDirectory $out -Preview -RefreshAdvisories
if($plan.Task.Actions.Exec.Arguments -notlike 'assess-online *' -or $plan.Task.Triggers.CalendarTrigger.ScheduleByDay.DaysInterval -ne '1'){throw 'Incorrect scheduler definition'}
Write-Output 'Verified advisory ranges, priority, baseline, HTML escaping, history, stale feeds and daily task preview.'

