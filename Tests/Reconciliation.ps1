param([string]$Scanner=(Join-Path $PSScriptRoot '../Audit/bin/Release/net472/BeautifyCode.exe'))
$ErrorActionPreference='Stop'
$work=New-Item -ItemType Directory (Join-Path $env:TEMP ('rwc-'+[guid]::NewGuid().ToString('N').Substring(0,8)))
$project=New-Item -ItemType Directory "$work/Portal"
$assets=New-Item -ItemType Directory "$project/wwwroot/js" -Force
'/*! jQuery v3.4.1 | fixture */'|Set-Content "$assets/jquery.min.js"
$u='https://portal.example/page?key=PRIVATE'
$cdn='https://cdn.example/broken.js'
@"
Plugin ID,Plugin Name,URL,HTTP Method,Cookie Name,Resource URL,Plugin Output
112529,Missing nosniff,$u,GET,,,"multiline,
PRIVATE"
112553,Cache,$u,GET,,,
112551,CSP,$u,GET,,,
98060,Frame,$u,GET,,,
115540,Cookie,$u,GET,sid,,
114386,Resource,$u,GET,,$cdn,
112383,jQuery,https://portal.example/js/jquery.min.js,GET,,,
112529,Missing nosniff,https://portal.example/page?key=OTHER,GET,,,
112529,Missing nosniff,$u,POST,,,
999999,Unknown,$u,GET,,,
112529,Wrong host,https://other.example/page,GET,,,
112529,Repeat,$u,GET,,,
"@|Set-Content "$work/export.csv"
$html=@{request=@{url=$u;method='GET'};response=@{status=200;headers=@(@{name='Content-Type';value='text/html'},@{name='Set-Cookie';value='sid=PRIVATE; HttpOnly'})}}
$asset=@{request=@{url=$cdn;method='GET';headers=@(@{name='Referer';value=$u})};response=@{status=404;headers=@()}}
$har=@{log=@{entries=@($html,$asset)}}
$har|ConvertTo-Json -Depth 10|Set-Content "$work/before.har"
$html.response.headers+=@{name='X-Content-Type-Options';value='nosniff'}
$asset.response.status=200
$har|ConvertTo-Json -Depth 10|Set-Content "$work/after.har"
$report=& $Scanner reconcile $project.FullName portal.example "$work/export.csv" "$work/before.har" "$work/out" "$work/after.har"
if($LASTEXITCODE){throw 'Comparison failed'}
$json=Get-Content (Join-Path (Split-Path $report) comparison.json) -Raw
$r=$json|ConvertFrom-Json
if($r.records -ne 12 -or $r.rows[0].Retest -ne 'Control present in capture' -or $r.rows[5].Retest -ne 'Resource served in capture'){throw 'Incorrect remediation evidence'}
if(@($r.rows|Where-Object Baseline -eq 'Observed in HAR').Count -ne 7 -or $r.rows[6].Source -notlike 'Independently detected*'){throw 'Incorrect baseline or source evidence'}
if($r.rows[7].Baseline -ne 'Route or method not captured' -or $r.rows[8].Baseline -ne 'Route or method not captured' -or $r.rows[9].Baseline -ne 'Unmapped plugin' -or $r.rows[10].Baseline -ne 'Outside selected host'){throw 'Coverage overstated'}
if($json.Contains('PRIVATE') -or (Get-Content $report -Raw).Contains('PRIVATE')){throw 'Sensitive input leaked'}
'Passed CSV records, six Tour Ops rule families, source evidence, exact route/method, redaction and retest comparisons.'

