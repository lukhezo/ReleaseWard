$ErrorActionPreference='Stop'
$cli=Join-Path $PSScriptRoot '..\Audit\bin\Release\net472\BeautifyCode.exe'
$dir=Join-Path ([IO.Path]::GetTempPath()) ('WebAuditReports-'+[guid]::NewGuid())
New-Item -Type Directory $dir | Out-Null
function Save-Report($name,$value){$value | ConvertTo-Json -Depth 12 | Set-Content (Join-Path $dir $name)}
function Check-Rules($output,$rules){foreach($rule in $rules){if(!($output -match ("^"+[regex]::Escape($rule)+" "))){throw "Expected $rule in $output"}}}
$entry=@{request=@{url='https://portal.example/home?token=SECRET'};response=@{status=200;content=@{mimeType='text/html'};headers=@(
@{name='Set-Cookie';value='session=SECRET; Secure'},@{name='Server';value='server/1.0'},@{name='Strict-Transport-Security';value='max-age=60'})}}
$http=@{request=@{url='http://portal.example/home'};response=@{status=200;content=@{mimeType='text/html'};headers=@()}}
$missing=@{request=@{url='https://portal.example/login'};response=@{status=200;content=@{mimeType='text/html'};headers=@()}}
$external=@{_resourceType='script';request=@{url='https://cdn.example/asset.js';headers=@(@{name='Referer';value='https://portal.example/home'})};response=@{status=404;headers=@()}}
Save-Report 'test.har' @{log=@{entries=@($entry,$http,$missing,$external)}}
$out=& $cli evidence "$dir/test.har" portal.example
if($LASTEXITCODE -ne 1 -or ($out -match 'SECRET')){throw "Bad HAR result: $out"}
Check-Rules $out @('COOKIE-SAMESITE','COOKIE-HTTPONLY','HEADER-DISCLOSURE','CACHE-MISSING','CSP-MISSING','NOSNIFF-MISSING','FRAME-MISSING','HSTS-MISSING','HSTS-PERMISSIVE','HTTP-REDIRECT','EXTERNAL-BROKEN')
$entry.response.headers=@(@{name='Set-Cookie';value='session=SECRET; SameSite=Lax; HttpOnly'},@{name='Strict-Transport-Security';value='max-age=31536000; includeSubDomains'})
foreach($header in @('Cache-Control','Content-Security-Policy','X-Frame-Options','X-Content-Type-Options')){$entry.response.headers+=@{name=$header;value='present'}}
Save-Report 'present.har' @{log=@{entries=@($entry)}}
& $cli evidence "$dir/present.har" portal.example | Out-Null
if($LASTEXITCODE -ne 0){throw 'Unexpected missing-header result'}
$tls=@{host='portal.example';status='READY';endpoints=@(@{statusMessage='Ready';ipAddress='192.0.2.1';details=@{forwardSecrecy=0;suites=@(@{list=@(@{name='TLS_RSA_WITH_RC4_128_SHA';q=0})})}})}
Save-Report 'tls.json' $tls
$out=& $cli evidence "$dir/tls.json" portal.example
Check-Rules $out @('TLS-WEAK','TLS-FS-MISSING')
$views=New-Item -Type Directory "$dir/Areas/Billing/Views/Shared" -Force
$layout=Join-Path $views '_Layout.cshtml'
@"
<script src="https://cdn.example/bootstrap/4.6.2/js/bootstrap.min.js" integrity="broken"></script>
<script src="/js/jquery-1.2.0.min.js"></script>
"@ | Set-Content $layout
'<Project/>' | Set-Content "$dir/Test.csproj"
'<configuration><system.webServer><modules/></system.webServer></configuration>' | Set-Content "$dir/web.config"
$pin='sha384-'+[Convert]::ToBase64String([byte[]]::new(48))
("https://cdn.example/bootstrap/4.6.2/js/bootstrap.min.js"+[char]9+$pin) | Set-Content "$dir/pins.tsv"
$out=& $cli scan $dir "$dir/pins.tsv"
foreach($label in @('BOOTSTRAP-WAS-114899','BOOTSTRAP-EOL','INVALID-SRI','JQUERY-WAS-112383','IIS-NOSNIFF')){if(!($out -match $label)){throw "Missing $label in $out"}}
$out=& $cli fix $dir "$dir/pins.tsv"
if(!($out -match 'Applied 3 approved') -or (Get-Content $layout -Raw) -notmatch [regex]::Escape($pin)){throw "SRI or IIS fix failed: $out"}
[xml]$config=Get-Content "$dir/web.config" -Raw
if($config.configuration.'system.webServer'.httpProtocol.customHeaders.add.value -ne 'nosniff'){throw 'Invalid IIS header edit'}
$out=& $cli fix $dir "$dir/pins.tsv"
if(!($out -match 'Applied 0 approved')){throw 'Repeated config or SRI edit'}
Write-Output 'Report coverage tests passed.'

